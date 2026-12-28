using System.Text.Json.Nodes;
using QuanTriQLPT.Api;
using QuanTriQLPT.Ui;

namespace QuanTriQLPT.Pages
{
    /// <summary>
    /// HỢP ĐỒNG: danh sách (lọc trạng thái, tìm tức thì) + khung chi tiết bên phải cập nhật theo dòng chọn.
    /// Thao tác: ký mới (Ctrl+N), gia hạn, sửa điều khoản, tiền cọc, TRẢ PHÒNG một bước, khóa / mở tài khoản, xuất CSV.
    /// </summary>
    public class TrangHopDong : Trang
    {
        public override string TieuDe => "Hợp đồng thuê";

        private static readonly (string v, string t)[] Loc =
            { ("ALL", "Tất cả"), ("ACTIVE", "Đang hiệu lực"), ("EXPIRING", "Sắp hết hạn / quá hạn"), ("DEBT", "Còn nợ"), ("ENDED", "Đã kết thúc") };

        private readonly ComboBox _loc = Theme.Chon(200, Loc.Select(x => x.t).ToArray());
        private readonly TextBox _tim = Theme.OTim("Tìm tên, phòng, số HĐ, SĐT…  (Ctrl+F)", 280);
        private readonly Label _dem = NhanDem();
        private readonly BangDL _bang = new();
        private readonly ListView _ct = new()
        {
            Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.None, BorderStyle = BorderStyle.None,
            ShowItemToolTips = true,
        };
        private readonly Button _bGiaHan = Theme.Nut("Gia hạn"), _bSua = Theme.Nut("Sửa điều khoản"), _bCoc = Theme.Nut("Tiền cọc"),
            _bTra = Theme.Nut("Trả phòng / Chấm dứt", Theme.Loi), _bKhoa = Theme.Nut("Khóa tài khoản"), _bXem = Theme.Nut("Xem đầy đủ");
        private readonly System.Windows.Forms.Timer _hoan = new() { Interval = 250 };
        private JsonNode _chiTiet;
        private CancellationTokenSource _huyCt;

        public TrangHopDong()
        {
            var kyMoi = Theme.Nut("Ký hợp đồng mới  (Ctrl+N)", Theme.Chinh);
            var csv = Theme.Nut("Xuất CSV");
            var thanh = Theme.ThanhCongCu(kyMoi, Theme.Nhan("Lọc:", null, Theme.ChuPhu), _loc, _tim, csv, _dem);

            _bang.Chu("code", "Số HĐ", 80).Chu("tenant", "Người thuê", 95).Chu("phone", "Điện thoại", 60).Chu("room", "Phòng", 45)
                .Chu("prop", "Khu trọ", 70).Ngay("start", "Bắt đầu", 55).Ngay("end", "Kết thúc", 55).So("days", "Còn (ngày)", 45)
                .Tien("rent", "Giá thuê", 60).Tien("debt", "Công nợ", 55).Chu("status", "Trạng thái", 70, true);

            _ct.Columns.Add("Trường", 150);
            _ct.Columns.Add("Giá trị", 300);
            _ct.Resize += (_, _) => { if (_ct.Columns.Count == 2) _ct.Columns[1].Width = Math.Max(120, _ct.ClientSize.Width - 160); };
            var nutCt = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(0, 8, 0, 0), BackColor = Theme.Khung };
            foreach (var b in new[] { _bTra, _bGiaHan, _bSua, _bCoc, _bKhoa, _bXem }) { b.Margin = new Padding(0, 0, 6, 6); nutCt.Controls.Add(b); }
            var kCt = new KhungNoiDung("Chi tiết hợp đồng") { Dock = DockStyle.Fill };
            kCt.Than.Controls.Add(_ct);
            kCt.Than.Controls.Add(nutCt);

            // Bảng bên trái, chi tiết cố định bên phải (rộng 480)
            var trai = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 12, 10, 16) };
            trai.Controls.Add(Boc(null, _bang.G));
            var phai = new Panel { Dock = DockStyle.Right, Width = 490, Padding = new Padding(0, 12, 20, 16) };
            phai.Controls.Add(kCt);

            Controls.Add(trai);
            Controls.Add(phai);
            Controls.Add(thanh);

            kyMoi.Click += async (_, _) => { if (await KyMoiAsync(FindForm(), null)) await LamMoiAsync(); };
            csv.Click += (_, _) => _bang.XuatCsv(FindForm(), "hop-dong");
            _loc.SelectedIndexChanged += async (_, _) => await LamMoiAsync();
            _tim.TextChanged += (_, _) => { _bang.Loc(_tim.Text); _dem.Text = DemText(); };
            _bang.DoiChon += _ => { _hoan.Stop(); _hoan.Start(); };
            _bang.NhapDup += _ => XemDayDu();
            _hoan.Tick += async (_, _) => { _hoan.Stop(); await NapChiTietAsync(); };
            _bGiaHan.Click += async (_, _) => await GiaHanAsync();
            _bSua.Click += async (_, _) => await SuaAsync();
            _bCoc.Click += async (_, _) => await CocAsync();
            _bTra.Click += async (_, _) => { if (_chiTiet != null && await TraPhongAsync(FindForm(), _chiTiet.S2("summary", "id"))) await LamMoiAsync(); };
            _bKhoa.Click += async (_, _) => await KhoaAsync();
            _bXem.Click += (_, _) => XemDayDu();
            BatNut(false);
        }

        private string DemText() => _bang.SoDong == _bang.Tong ? _bang.Tong + " hợp đồng" : _bang.SoDong + " / " + _bang.Tong + " hợp đồng";

        public override void NhanThamSo(string t)
        {
            if (t == "NEW") { _ = KyMoiTuNgoai(); return; }
            if (t.StartsWith("Q:")) { _loc.SelectedIndex = 1; _tim.Text = t[2..]; return; }
            int i = Array.FindIndex(Loc, x => x.v == t);
            if (i >= 0) _loc.SelectedIndex = i;
        }

        private async Task KyMoiTuNgoai()
        {
            if (await KyMoiAsync(FindForm(), null)) await LamMoiAsync();
        }

        public override bool XuLyPhim(Keys k)
        {
            if (k == (Keys.Control | Keys.N)) { _ = KyMoiTuNgoai(); return true; }
            if (k == (Keys.Control | Keys.F)) { _tim.Focus(); _tim.SelectAll(); return true; }
            return false;
        }

        protected override async Task NapAsync(CancellationToken ct)
        {
            var f = Loc[Math.Max(0, _loc.SelectedIndex)].v;
            var ds = await ApiClient.GetAsync("/api/landlord/contracts?filter=" + f, ct);
            ct.ThrowIfCancellationRequested();
            _bang.Nap(ds.Items(), c => new object[]
            {
                c.S("contractCode"), c.S("tenantName"), c.S("tenantPhone"), c.S("roomNumber"), c.S("propertyName"),
                c.S("startDate"), c.S("endDate"), c.LN("daysRemaining"), c.D("monthlyRent"), c.D("outstandingDebt"),
                (c.B("tampered") ? "SAI CHỮ KÝ · " : "") + TenTrangThai(c.S("displayStatus")),
            }, c => c.S("id"));
            _tim.Text = _tim.Text; // giữ bộ lọc chữ
            _bang.Loc(_tim.Text);
            _dem.Text = DemText();
            await NapChiTietAsync();
        }

        internal static string TenTrangThai(string s) => s switch
        {
            "ACTIVE" => "Hiệu lực",
            "EXPIRING" => "Sắp hết hạn",
            "OVERDUE" => "Quá hạn",
            "EXPIRED" => "Hết hạn",
            "TERMINATED" => "Đã chấm dứt",
            _ => s
        };

        private void BatNut(bool coChon)
        {
            bool hl = coChon && _chiTiet?["summary"]?.S("status") == "ACTIVE";
            _bGiaHan.Enabled = _bSua.Enabled = _bCoc.Enabled = _bTra.Enabled = hl;
            _bKhoa.Enabled = _bXem.Enabled = coChon;
            _bKhoa.Text = _chiTiet?["summary"]?.S("tenantStatus") == "BLOCKED" ? "Mở khóa tài khoản" : "Khóa tài khoản";
        }

        private async Task NapChiTietAsync()
        {
            var c = _bang.Chon;
            _huyCt?.Cancel();
            if (c == null) { _chiTiet = null; _ct.Items.Clear(); BatNut(false); return; }
            _huyCt = new CancellationTokenSource();
            var tk = _huyCt.Token;
            try
            {
                var d = await ApiClient.GetAsync("/api/landlord/contracts/" + c.S("id"), tk);
                if (tk.IsCancellationRequested) return;
                _chiTiet = d;
                HienChiTiet(d);
                BatNut(true);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { BaoTrangThai(ex.Message, true); }
        }

        private void HienChiTiet(JsonNode d)
        {
            var s = d["summary"];
            _ct.BeginUpdate();
            _ct.Items.Clear();
            _ct.Groups.Clear();
            ListViewGroup Nhom(string t) { var g = new ListViewGroup(t); _ct.Groups.Add(g); return g; }
            void Dong(ListViewGroup g, string k, string v, Color? mau = null)
            {
                var it = new ListViewItem(new[] { k, string.IsNullOrEmpty(v) ? "—" : v }, g) { UseItemStyleForSubItems = false, ToolTipText = v };
                it.SubItems[0].ForeColor = Theme.ChuPhu;
                if (mau is Color m) it.SubItems[1].ForeColor = m;
                _ct.Items.Add(it);
            }
            var g1 = Nhom("Hợp đồng");
            Dong(g1, "Số hợp đồng", s.S("contractCode"));
            Dong(g1, "Trạng thái", TenTrangThai(s.S("displayStatus")), Theme.MauNhan(TenTrangThai(s.S("displayStatus"))));
            Dong(g1, "Phòng", "Phòng " + s.S("roomNumber") + " · " + s.S("propertyName"));
            Dong(g1, "Thời hạn", Fmt.Ngay(s.S("startDate")) + " → " + (s.S("endDate") == "" ? "không thời hạn" : Fmt.Ngay(s.S("endDate"))));
            if (s.LN("daysRemaining") is long dr && s.S("status") == "ACTIVE") Dong(g1, "Còn lại", dr >= 0 ? dr + " ngày" : "Quá hạn " + (-dr) + " ngày", dr < 0 ? Theme.Loi : null);
            Dong(g1, "Giá thuê", Fmt.Tien(s.D("monthlyRent")) + " / tháng");
            Dong(g1, "Tiền cọc", Fmt.Tien(s.D("depositAmount")) + " · " + TenCoc(s.S("depositStatus")));
            Dong(g1, "Công nợ", Fmt.Tien(s.D("outstandingDebt")), s.D("outstandingDebt") > 0 ? Theme.CanhBao : null);
            Dong(g1, "Ngày đóng tiền", d.S("paymentDay") == "" ? "—" : "Ngày " + d.S("paymentDay") + " hằng tháng");
            Dong(g1, "Số người tối đa", d.S("maxOccupants"));
            Dong(g1, "Báo trước", d.S("noticeDays") == "" ? "—" : d.S("noticeDays") + " ngày");
            Dong(g1, "Ký lúc", Fmt.NgayGio(d.S("signedAt")));
            if (d.S("terminatedAt") != "")
            {
                Dong(g1, "Chấm dứt lúc", Fmt.NgayGio(d.S("terminatedAt")));
                Dong(g1, "Lý do", TenLoaiCham(d.S("terminationType")) + " — " + d.S("terminationReason"));
                Dong(g1, "Quyết toán cọc", "Khấu trừ " + Fmt.Tien(d.D("depositDeduction")) + " · Hoàn " + Fmt.Tien(d.D("depositRefund")));
            }
            var g2 = Nhom("Người thuê");
            Dong(g2, "Họ tên", s.S("tenantName"));
            Dong(g2, "Điện thoại", s.S("tenantPhone"));
            Dong(g2, "Email", d.S("tenantEmail"));
            Dong(g2, "CCCD", d.S("tenantIdentity"));
            Dong(g2, "Tài khoản", s.S("tenantStatus") == "BLOCKED" ? "Đang bị khóa" : "Hoạt động", s.S("tenantStatus") == "BLOCKED" ? Theme.Loi : Theme.Thanh);
            var g3 = Nhom("Thẻ · tủ đồ · người ở ghép");
            foreach (var c in d.A("cards").Items()) Dong(g3, "Thẻ " + c.S("maskedUid"), TenTrangThaiThe(c.S("status")) + (c.LN("lastKnownBalance") is long bl ? " · số dư " + Fmt.Tien(bl * 1000) : ""));
            if (d.A("cards").Count == 0) Dong(g3, "Thẻ", "Chưa cấp thẻ");
            Dong(g3, "Tủ bưu kiện", string.Join(", ", d.A("lockers").Items().Select(x => x.ToString())));
            Dong(g3, "Người ở ghép", string.Join(", ", d.A("roommates").Items().Select(r => r.S("fullName") + (r.S("status") == "MOVED_OUT" ? " (đã đi)" : ""))));
            var g4 = Nhom("Hóa đơn gần đây");
            foreach (var i in d.A("invoices").Items().Take(8))
                Dong(g4, "Kỳ " + i.S("billingCycle"), Fmt.Tien(i.D("totalAmount")) + " · " + TrangHoaDon.TenTrangThaiHd(i.S("status")) + " · hạn " + Fmt.Ngay(i.S("dueDate")),
                    i.S("status") == "PAID" ? Theme.Thanh : Theme.CanhBao);
            var g5 = Nhom("Toàn vẹn dữ liệu");
            Dong(g5, "Chữ ký số", s.B("tampered") ? "KHÔNG hợp lệ – dữ liệu bị sửa ngoài hệ thống" : "RSA-2048 hợp lệ", s.B("tampered") ? Theme.Loi : Theme.Thanh);
            Dong(g5, "Mã băm SHA-256", d.S("contentHash"), d.B("hashValid") ? Theme.Thanh : Theme.Loi);
            var g6 = Nhom("Lịch sử");
            foreach (var h in d.A("history").Items().Take(12))
                Dong(g6, Fmt.NgayGio(h.S("at")), h.S("reason") + (h.S("changedBy") != "" ? " · " + h.S("changedBy") : ""));
            _ct.EndUpdate();
        }

        internal static string TenCoc(string s) => s switch { "PAID" => "đã nhận", "REFUNDED" => "đã hoàn", "FORFEITED" => "mất cọc", _ => "chưa nhận" };
        internal static string TenLoaiCham(string s) => s switch
        {
            "LANDLORD" => "Chủ trọ chấm dứt", "TENANT_REQUEST" => "Người thuê trả phòng", "EXPIRED" => "Hết hạn", "VIOLATION" => "Vi phạm hợp đồng", _ => s
        };
        internal static string TenTrangThaiThe(string s) => s switch { "ACTIVE" => "Hoạt động", "LOCKED" => "Đang khóa", "REVOKED" => "Đã thu hồi", _ => s };

        private void XemDayDu()
        {
            if (_chiTiet == null) return;
            var d = _chiTiet; var s = d["summary"];
            using var w = new CuaSoChiTiet("Hợp đồng " + s.S("contractCode"), 820, 760);
            w.Muc("Tóm tắt", new[]
            {
                ("Người thuê", s.S("tenantName") + " · " + s.S("tenantPhone")),
                ("Phòng", "Phòng " + s.S("roomNumber") + " · " + s.S("propertyName")),
                ("Thời hạn", Fmt.Ngay(s.S("startDate")) + " → " + (s.S("endDate") == "" ? "không thời hạn" : Fmt.Ngay(s.S("endDate")))),
                ("Giá thuê / cọc", Fmt.Tien(s.D("monthlyRent")) + " / " + Fmt.Tien(s.D("depositAmount"))),
                ("Trạng thái", TenTrangThai(s.S("displayStatus"))),
            });
            w.VanBan("Điều khoản", d.S("terms"), 300);
            w.VanBan("Ghi chú nội bộ (người thuê không thấy)", d.S("note"), 100);
            w.VanBan("Mã băm SHA-256 nội dung", d.S("contentHash"), 70, true);
            w.ShowDialog(FindForm());
        }

        // ============================ THAO TÁC ============================
        private long Id => _chiTiet?["summary"]?.L("id") ?? 0;

        private async Task GiaHanAsync()
        {
            if (_chiTiet == null) return;
            var s = _chiTiet["summary"];
            var goc = DateTime.TryParse(s.S("endDate") != "" ? s.S("endDate") : s.S("startDate"), out var g) ? g : DateTime.Today;
            if (goc < DateTime.Today) goc = DateTime.Today;
            var h = new HopThoai("Gia hạn hợp đồng " + s.S("contractCode"), 520, "Gia hạn")
                .GhiChu("Hết hạn hiện tại: " + (s.S("endDate") == "" ? "không thời hạn" : Fmt.Ngay(s.S("endDate"))) + ". Thẻ thông minh của phòng được gia hạn theo.")
                .Chon("thang", "Gia hạn thêm", new[] { ("3", "3 tháng"), ("6", "6 tháng"), ("12", "12 tháng"), ("24", "24 tháng"), ("0", "Tự chọn ngày") }, "12")
                .Ngay("ngay", "Ngày kết thúc mới", goc.AddMonths(12))
                .So("gia", "Giá thuê mới", s.D("monthlyRent"), true, 1, 1_000_000_000, "đ")
                .Chu("lydo", "Ghi chú", "", false, 300);
            ((ComboBox)h.O("thang")).SelectedIndexChanged += (o, _) =>
            {
                var v = (((ComboBox)o).SelectedItem as MucChon)?.GiaTri;
                if (int.TryParse(v, out int m) && m > 0) ((DateTimePicker)h.O("ngay")).Value = goc.AddMonths(m);
            };
            h.KhiLuu = () => ApiClient.PostAsync($"/api/landlord/contracts/{Id}/renew",
                new { newEndDate = h.DateIso("ngay"), newMonthlyRent = h.Dec("gia"), reason = h.Str("lydo") });
            await MoHopThoaiAsync(h, "Đã gia hạn hợp đồng " + s.S("contractCode"));
        }

        private async Task SuaAsync()
        {
            if (_chiTiet == null) return;
            var d = _chiTiet; var s = d["summary"];
            var h = new HopThoai("Sửa hợp đồng " + s.S("contractCode"), 680)
                .So("gia", "Giá thuê", s.D("monthlyRent"), true, 1, 1_000_000_000, "đ")
                .So("coc", "Tiền cọc", s.D("depositAmount"), true, 0, 1_000_000_000, "đ")
                .So("ngay", "Ngày đóng tiền", d["paymentDay"] == null ? null : d.D("paymentDay"), false, 1, 28)
                .So("nguoi", "Số người tối đa", d["maxOccupants"] == null ? null : d.D("maxOccupants"), false, 1, 20)
                .So("bao", "Báo trước khi chấm dứt", d["noticeDays"] == null ? null : d.D("noticeDays"), false, 0, 180, "ngày")
                .NhieuDong("dk", "Điều khoản", d.S("terms"), 200)
                .NhieuDong("note", "Ghi chú nội bộ", d.S("note"), 60, 1000)
                .Chu("lydo", "Lý do thay đổi", "", true, 300)
                .GhiChu("Điều khoản & ghi chú được mã hóa AES-256-GCM; hợp đồng được ký số lại và cập nhật mã băm.");
            h.KhiLuu = () => ApiClient.PutAsync($"/api/landlord/contracts/{Id}", new
            {
                monthlyRent = h.Dec("gia"), depositAmount = h.Dec("coc"), paymentDay = h.Int("ngay"), maxOccupants = h.Int("nguoi"),
                noticeDays = h.Int("bao"), terms = h.Str("dk"), note = h.Str("note"), reason = h.Str("lydo"),
            });
            await MoHopThoaiAsync(h, "Đã cập nhật hợp đồng " + s.S("contractCode"));
        }

        private async Task CocAsync()
        {
            if (_chiTiet == null) return;
            var s = _chiTiet["summary"];
            var h = new HopThoai("Tiền cọc – " + s.S("contractCode"), 520)
                .GhiChu("Số tiền cọc theo hợp đồng: " + Fmt.Tien(s.D("depositAmount")))
                .Chon("st", "Trạng thái cọc", new[] { ("UNPAID", "Chưa nhận cọc"), ("PAID", "Đã nhận cọc"), ("REFUNDED", "Đã hoàn cọc"), ("FORFEITED", "Mất cọc") }, s.S("depositStatus"))
                .So("tien", "Số tiền (nếu thay đổi)", s.D("depositAmount"), false, 0, 1_000_000_000, "đ")
                .Chu("note", "Ghi chú", "", false, 300);
            h.KhiLuu = () => ApiClient.PostAsync($"/api/landlord/contracts/{Id}/deposit", new { status = h.Str("st"), amount = h.Dec("tien"), note = h.Str("note") });
            await MoHopThoaiAsync(h, "Đã cập nhật tiền cọc");
        }

        private async Task KhoaAsync()
        {
            if (_chiTiet == null) return;
            var s = _chiTiet["summary"];
            long tid = s.L("tenantId");
            if (s.S("tenantStatus") == "BLOCKED")
            {
                if (!HopThoai.XacNhan(FindForm(), "Mở khóa tài khoản của " + s.S("tenantName") + "?")) return;
                await ThucHienAsync(() => ApiClient.PostAsync($"/api/landlord/tenants/{tid}/unlock"), "Đã mở khóa tài khoản " + s.S("tenantName"));
            }
            else
            {
                var lyDo = HopThoai.Hoi(FindForm(), "Khóa tài khoản " + s.S("tenantName"), "Lý do khóa");
                if (lyDo == null) return;
                await ThucHienAsync(() => ApiClient.PostAsync($"/api/landlord/tenants/{tid}/lock", new { reason = lyDo }), "Đã khóa tài khoản " + s.S("tenantName") + " (mất phiên đăng nhập ngay)");
            }
        }

        // ============================ DÙNG CHUNG (gọi từ trang Phòng) ============================

        /// <summary>Ký hợp đồng mới; <paramref name="roomId"/> chọn sẵn phòng. Trả true nếu đã ký.</summary>
        public static async Task<bool> KyMoiAsync(IWin32Window owner, long? roomId)
        {
            JsonNode o;
            try { o = await ApiClient.GetAsync("/api/landlord/contracts/options"); }
            catch (Exception ex) { HopThoai.Loi(owner, ex.Message); return false; }
            var phong = o.A("availableRooms").Items().ToList();
            var nguoi = o.A("tenants").Items().ToList();
            if (phong.Count == 0) { HopThoai.ThongBao(owner, "Không còn phòng trống để ký hợp đồng."); return false; }
            if (nguoi.Count == 0) { HopThoai.ThongBao(owner, "Chưa có người thuê nào sẵn sàng (chưa có hợp đồng). Hãy tạo người thuê trước ở mục Người thuê."); return false; }

            var h = new HopThoai("Ký hợp đồng mới", 720, "Ký hợp đồng")
                .Chon("phong", "Phòng trống", phong.Select(p => (p.S("id"), p.S("label") + "  ·  " + p.S("sub"))), roomId?.ToString())
                .Chon("nguoi", "Người thuê", nguoi.Select(t => (t.S("id"), t.S("label") + "  ·  " + t.S("sub"))))
                .Ngay("bd", "Ngày bắt đầu", DateTime.Today)
                .Chon("han", "Thời hạn", new[] { ("6", "6 tháng"), ("12", "12 tháng"), ("24", "24 tháng"), ("0", "Không thời hạn") }, "12")
                .So("gia", "Giá thuê", null, true, 1, 1_000_000_000, "đ")
                .So("coc", "Tiền cọc", null, true, 0, 1_000_000_000, "đ")
                .Tick("dacoc", "Tiền cọc", true, "Đã nhận tiền cọc")
                .So("ngay", "Ngày đóng tiền", 5, false, 1, 28)
                .So("songuoi", "Số người tối đa", 2, false, 1, 20)
                .So("bao", "Báo trước khi chấm dứt", 30, false, 0, 180, "ngày")
                .NhieuDong("dk", "Điều khoản", o.S("defaultTerms"), 170)
                .NhieuDong("note", "Ghi chú nội bộ", "", 50, 1000)
                .GhiChu("Hợp đồng được ký số RSA-2048, lưu mã băm SHA-256; điều khoản mã hóa AES-256-GCM. Người thuê nhận thông báo ngay.");
            void DienGia()
            {
                var id = h.Str("phong");
                var p = phong.FirstOrDefault(x => x.S("id") == id);
                if (p == null || p["price"] == null) return;
                ((NumericUpDown)h.O("gia")).Value = p.D("price");
                ((NumericUpDown)h.O("coc")).Value = p.D("price");
            }
            ((ComboBox)h.O("phong")).SelectedIndexChanged += (_, _) => DienGia();
            DienGia();
            h.KhiLuu = () =>
            {
                var bd = h.Date("bd") ?? DateTime.Today;
                int thang = int.TryParse(h.Str("han"), out var m) ? m : 12;
                return ApiClient.PostAsync("/api/landlord/contracts", new
                {
                    roomId = long.Parse(h.Str("phong")), tenantId = long.Parse(h.Str("nguoi")), startDate = Fmt.Iso(bd),
                    endDate = thang > 0 ? Fmt.Iso(bd.AddMonths(thang)) : null, monthlyRent = h.Dec("gia"), depositAmount = h.Dec("coc"),
                    depositPaid = h.Bool("dacoc"), paymentDay = h.Int("ngay"), maxOccupants = h.Int("songuoi"), noticeDays = h.Int("bao"),
                    terms = h.Str("dk"), note = h.Str("note"),
                });
            };
            using (h)
            {
                if (h.ShowDialog(owner) != DialogResult.OK) return false;
            }
            BaoTrangThai("Đã ký hợp đồng mới", false);
            return true;
        }

        /// <summary>TRẢ PHÒNG: xem trước (việc hệ thống sẽ làm, cảnh báo, gợi ý quyết toán cọc) rồi xác nhận một lần.</summary>
        public static async Task<bool> TraPhongAsync(IWin32Window owner, string contractId)
        {
            JsonNode p;
            try { p = await ApiClient.GetAsync($"/api/landlord/contracts/{contractId}/checkout-preview"); }
            catch (Exception ex) { HopThoai.Loi(owner, ex.Message); return false; }
            bool giuCoc = p.S("depositStatus") == "PAID";
            decimal coc = p.D("depositAmount"), no = p.D("outstandingDebt");
            bool conHdKhac = p.B("tenantHasOtherContracts");

            var h = new HopThoai($"Trả phòng {p.S("roomNumber")} · {p.S("tenantName")}", 720, "Xác nhận trả phòng");
            h.NutOk.BackColor = Theme.Loi; h.NutOk.FlatAppearance.BorderColor = Theme.Loi;
            h.GhiChu("Hệ thống sẽ tự động:\n• " + string.Join("\n• ", p.A("actions").Items().Select(x => x.ToString())), Theme.Chu);
            if (p.A("warnings").Count > 0)
                h.GhiChu("Lưu ý:\n• " + string.Join("\n• ", p.A("warnings").Items().Select(x => x.ToString())), Theme.CanhBao);
            h.Chon("loai", "Hình thức", new[] { ("TENANT_REQUEST", "Người thuê trả phòng"), ("EXPIRED", "Hết hạn hợp đồng"), ("LANDLORD", "Chủ trọ chấm dứt"), ("VIOLATION", "Vi phạm hợp đồng") }, "TENANT_REQUEST")
             .Ngay("ngay", "Ngày trả phòng", DateTime.Today)
             .Chu("lydo", "Lý do", "Trả phòng", true, 500);
            if (giuCoc)
                h.So("tru", "Khấu trừ từ cọc", p.D("suggestedDeduction"), true, 0, coc, "đ")
                 .GhiChu($"Tiền cọc {Fmt.Tien(coc)} · gợi ý khấu trừ {Fmt.Tien(p.D("suggestedDeduction"))} · hoàn lại {Fmt.Tien(p.D("suggestedRefund"))}");
            else
                h.GhiChu("Chưa ghi nhận đã thu cọc – không quyết toán cọc.");
            if (no > 0) h.Tick("no", "Công nợ", false, $"Vẫn chấm dứt dù còn nợ {Fmt.Tien(no)}");
            h.Tick("the", "Thẻ thông minh", true, "Thu hồi thẻ của phòng");
            h.Tick("khoa", "Tài khoản", !conHdKhac, conHdKhac ? "Người thuê còn hợp đồng khác – giữ tài khoản" : "Khóa tài khoản người thuê");
            if (conHdKhac) h.O("khoa").Enabled = false;
            h.KiemTra = () => no > 0 && !h.Bool("no") ? "Còn nợ " + Fmt.Tien(no) + ": tick \"Vẫn chấm dứt dù còn nợ\" để tiếp tục." : null;
            JsonNode kq = null;
            h.KhiLuu = async () =>
            {
                kq = await ApiClient.PostAsync($"/api/landlord/contracts/{contractId}/terminate", new
                {
                    type = h.Str("loai"), reason = h.Str("lydo"), endDate = h.DateIso("ngay"), depositDeduction = giuCoc ? h.Dec("tru") : null,
                    allowDebt = no > 0 && h.Bool("no"), lockAccount = h.Bool("khoa"), revokeCards = h.Bool("the"),
                });
            };
            using (h)
            {
                if (h.ShowDialog(owner) != DialogResult.OK) return false;
            }
            HopThoai.ThongBao(owner, kq?.S("message") is string m && m != "" ? m
                : "Đã chấm dứt hợp đồng. Hoàn cọc " + Fmt.Tien(kq.D("depositRefund")) + ".", "Trả phòng hoàn tất");
            BaoTrangThai("Đã trả phòng " + p.S("roomNumber"), false);
            return true;
        }
    }

    internal static class JExt
    {
        public static string S2(this JsonNode n, string a, string b) => n?[a]?.S(b) ?? "";
    }
}

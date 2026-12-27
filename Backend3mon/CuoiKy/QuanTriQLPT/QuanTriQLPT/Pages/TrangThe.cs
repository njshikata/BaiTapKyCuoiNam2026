using System.Text.Json.Nodes;
using QuanTriQLPT.Api;
using QuanTriQLPT.Ui;

namespace QuanTriQLPT.Pages
{
    /// <summary>
    /// THẺ THÔNG MINH: danh sách thẻ (lọc trạng thái), cấp thẻ cho phòng (thẻ trắng trong đầu đọc), chi tiết,
    /// nhật ký ra vào, giao dịch ví, khóa / mở / thu hồi, ghi lại chip, đặt lại PIN (mã xác nhận từ app người thuê),
    /// nạp ví (OTP gửi về điện thoại người thuê), đọc & đối chiếu chip với server.
    /// Mỗi thẻ có cặp khóa RSA riêng; khóa công khai lưu mã hóa AES-256-GCM + ký số trên server để chống thẻ giả.
    /// </summary>
    public class TrangThe : Trang
    {
        public override string TieuDe => "Thẻ thông minh";

        private readonly ComboBox _loc = Theme.Chon(150, "Mọi trạng thái", "Hoạt động", "Đang khóa", "Đã thu hồi");
        private readonly TextBox _tim = Theme.OTim("Tìm UID, chủ thẻ, phòng…  (Ctrl+F)", 240);
        private readonly Label _dem = NhanDem();
        private readonly Label _dauDoc = new() { AutoSize = true, ForeColor = Theme.ChuPhu, Margin = new Padding(12, 10, 0, 0) };
        private readonly BangDL _bang = new();
        private readonly Button _bCt = Theme.Nut("Chi tiết"), _bLog = Theme.Nut("Ra vào"), _bGd = Theme.Nut("Giao dịch ví"), _bKhoa = Theme.Nut("Khóa thẻ"),
            _bThuHoi = Theme.Nut("Thu hồi"), _bNap = Theme.Nut("Nạp ví"), _bPin = Theme.Nut("Đặt lại PIN"), _bSync = Theme.Nut("Ghi lại chip"), _bDoc = Theme.Nut("Đọc & đối chiếu chip");

        public TrangThe()
        {
            var cap = Theme.Nut("Cấp thẻ cho phòng", Theme.Chinh);
            var csv = Theme.Nut("Xuất CSV");
            _bang.Chu("uid", "UID thẻ", 95).Chu("holder", "Chủ thẻ", 85).Chu("room", "Phòng", 70).Chu("status", "Trạng thái", 55, true)
                .Ngay("exp", "Hết hạn", 50).Tien("bal", "Số dư ví", 50).Chu("sync", "Chip", 60, true).Ngay("seen", "Dùng gần nhất", 65, true);
            var than = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 12, 20, 16) };
            than.Controls.Add(Boc(null, _bang.G));
            Controls.Add(than);
            var t2 = Theme.ThanhCongCu(_bCt, _bLog, _bGd, _bNap, _bKhoa, _bThuHoi, _bPin, _bSync, _bDoc);
            t2.Padding = new Padding(16, 0, 16, 10);
            Controls.Add(t2);
            Controls.Add(Theme.ThanhCongCu(cap, _loc, _tim, csv, _dem, _dauDoc));

            cap.Click += (_, _) => CapThe();
            csv.Click += (_, _) => _bang.XuatCsv(FindForm(), "the-thong-minh");
            _loc.SelectedIndexChanged += async (_, _) => await LamMoiAsync();
            _tim.TextChanged += (_, _) => { _bang.Loc(_tim.Text); _dem.Text = _bang.SoDong + " thẻ"; };
            _bang.DoiChon += _ => BatNut();
            _bang.NhapDup += x => _ = ChiTietAsync();
            _bCt.Click += async (_, _) => await ChiTietAsync();
            _bLog.Click += (_, _) => NhatKy();
            _bGd.Click += (_, _) => GiaoDich();
            _bKhoa.Click += async (_, _) => await KhoaAsync();
            _bThuHoi.Click += async (_, _) => await ThuHoiAsync();
            _bNap.Click += async (_, _) => await NapViAsync();
            _bPin.Click += async (_, _) => await DatLaiPinAsync();
            _bSync.Click += async (_, _) => await GhiChipAsync();
            _bDoc.Click += async (_, _) => await DocChipAsync();
            BatNut();
        }

        public override void NhanThamSo(string t) { if (t == "ISSUE") CapThe(); }

        public override bool XuLyPhim(Keys k)
        {
            if (k == (Keys.Control | Keys.F)) { _tim.Focus(); return true; }
            return false;
        }

        private static string TenTt(string s) => TrangHopDong.TenTrangThaiThe(s);

        protected override async Task NapAsync(CancellationToken ct)
        {
            string st = _loc.SelectedIndex switch { 1 => "ACTIVE", 2 => "LOCKED", 3 => "REVOKED", _ => "" };
            var tReader = ApiClient.GetAsync("/api/landlady/cards/reader", ct);
            var tat = new List<JsonNode>();
            for (int page = 0; page < 50; page++) // tải hết theo trang 100
            {
                var p = await ApiClient.GetAsync($"/api/landlady/cards?status={st}&page={page}&size=100", ct);
                tat.AddRange(p.A("items").Items().Select(x => x.DeepClone()));
                if (!p.B("hasNext")) break;
            }
            ct.ThrowIfCancellationRequested();
            _bang.Nap(tat, c => new object[]
            {
                // Phòng / hạn / số dư nằm trong chip đã mã hóa: chỉ hiện sau khi người thuê nhập PIN ("Đọc & đối chiếu chip")
                c.S("cardUid"), c.S("holderName"), c.S("roomNumber") == "" ? "Ẩn (cần PIN)" : "P." + c.S("roomNumber") + " · " + c.S("propertyName"),
                (c.B("expired") ? "Hết hạn · " : "") + TenTt(c.S("status")), c.S("expiryDate"), c["lastKnownBalance"] == null ? null : c.D("lastKnownBalance") * 1000,
                c.B("chipSyncPending") ? "Chờ ghi lại" : c.B("inReader") ? "Trong đầu đọc" : "Đã đồng bộ", c.S("lastSeenAt"),
            }, c => c.S("id"));
            _bang.Loc(_tim.Text);
            _dem.Text = _bang.SoDong + " thẻ · phòng, hạn, số dư hiện khi người thuê nhập PIN";
            try
            {
                var r = await tReader;
                bool co = r.B("cardPresent");
                _dauDoc.Text = "Đầu đọc: " + (co ? "có thẻ " + r.S("cardUid") + (r.S("cardState") == "BLANK" ? " (thẻ trắng)" : "") : "trống");
                _dauDoc.ForeColor = co ? Theme.Thanh : Theme.ChuPhu;
            }
            catch (ApiException ex) { _dauDoc.Text = "Đầu đọc: " + ex.Message; _dauDoc.ForeColor = Theme.CanhBao; }
            BatNut();
        }

        private JsonNode The => _bang.Chon;

        private void BatNut()
        {
            var c = The;
            bool co = c != null, thuHoi = c?.S("status") == "REVOKED";
            _bCt.Enabled = _bLog.Enabled = _bGd.Enabled = co;
            _bKhoa.Enabled = _bNap.Enabled = _bPin.Enabled = _bSync.Enabled = _bDoc.Enabled = _bThuHoi.Enabled = co && !thuHoi;
            _bKhoa.Text = c?.S("status") == "LOCKED" ? "Mở khóa thẻ" : "Khóa thẻ";
        }

        private static string Pin(IWin32Window o, string tieuDe, string goiY = "PIN của người thuê (người thuê tự nhập)")
        {
            using var h = new HopThoai(tieuDe, 460, "Tiếp tục").Chu("pin", goiY, "", true, 8, true)
                .GhiChu("PIN được chip tự kiểm tra; nhập sai nhiều lần thẻ sẽ tự khóa.");
            h.KiemTra = () => System.Text.RegularExpressions.Regex.IsMatch(h.Str("pin"), @"^\d{4,8}$") ? null : "PIN gồm 4–8 chữ số";
            return h.ShowDialog(o) == DialogResult.OK ? h.Str("pin") : null;
        }

        private async Task ChiTietAsync()
        {
            var c = The;
            if (c == null) return;
            try
            {
                var d = await ApiClient.GetAsync("/api/landlady/cards/" + c.S("id"));
                var k = d["card"];
                using var w = new CuaSoChiTiet("Thẻ " + k.S("cardUid"), 760, 620);
                w.Muc("Thẻ", new[]
                {
                    ("UID", k.S("cardUid")), ("Trạng thái", TenTt(k.S("status")) + (k.B("expired") ? " · đã hết hạn" : "")),
                    ("Chủ thẻ", k.S("holderName")), ("Ngày sinh", Fmt.Ngay(d.S("dateOfBirth"))), ("Email", d.S("tenantEmail")),
                    ("Phòng", "P." + k.S("roomNumber") + " · " + k.S("propertyName")), ("Cấp ngày", Fmt.Ngay(d.S("issuedDate"))),
                    ("Hết hạn", Fmt.Ngay(k.S("expiryDate"))), ("Số dư ví (lần đọc gần nhất)", k["lastKnownBalance"] == null ? "—" : Fmt.Tien(k.D("lastKnownBalance") * 1000)),
                    ("Hợp đồng", d.S("contractId")), ("Chip", k.B("chipSyncPending") ? "Hồ sơ đã đổi – chờ ghi lại chip" : "Đã đồng bộ"),
                    ("Phiên bản thông tin / ảnh", k.S("infoVersion") + " / " + k.S("photoVersion")),
                    ("Dùng gần nhất", Fmt.NgayGio(k.S("lastSeenAt"))), ("Tạo lúc", Fmt.NgayGio(d.S("createdAt"))),
                });
                w.ShowDialog(FindForm());
            }
            catch (Exception ex) { HopThoai.Loi(FindForm(), ex.Message); }
        }

        private void NhatKy()
        {
            var c = The;
            if (c == null) return;
            using var w = new CuaSoDanhSach("Nhật ký ra vào – thẻ " + c.S("cardUid"),
                async () => (await ApiClient.GetAsync($"/api/landlady/cards/{c.S("id")}/logs?page=0&size=200")).A("items").Items(),
                l => new object[] { l.S("createdAt"), l.S("action"), l.B("granted") ? "Cho phép" : "Từ chối", l.S("reason"), l.S("deviceId"), l.S("note") },
                l => l.S("id"), 980, 560);
            w.Bang.Ngay("t", "Thời gian", 70, true).Chu("a", "Hành động", 60).Chu("g", "Kết quả", 50, true).Chu("r", "Lý do", 100).Chu("d", "Thiết bị", 60).Chu("n", "Ghi chú", 80);
            w.ShowDialog(FindForm());
        }

        private void GiaoDich()
        {
            var c = The;
            if (c == null) return;
            using var w = new CuaSoDanhSach("Giao dịch ví – thẻ " + c.S("cardUid"),
                async () => (await ApiClient.GetAsync($"/api/landlady/cards/{c.S("id")}/transactions?page=0&size=200")).A("items").Items(),
                t => new object[] { t.S("createdAt"), t.S("type") == "CREDIT" ? "Nạp" : t.S("type") == "DEBIT" ? "Trừ" : t.S("type"), t.D("amount") * 1000,
                    t["balanceAfter"] == null ? null : t.D("balanceAfter") * 1000, t.B("macValid") ? "Chữ ký chip hợp lệ" : "Sai chữ ký chip", t.S("description") },
                t => t.S("id"), 980, 560);
            w.Bang.Ngay("t", "Thời gian", 70, true).Chu("k", "Loại", 40).Tien("a", "Số tiền", 55).Tien("b", "Số dư sau", 55).Chu("m", "Xác thực", 70, true).Chu("d", "Nội dung", 110);
            w.ShowDialog(FindForm());
        }

        private async Task KhoaAsync()
        {
            var c = The;
            if (c == null) return;
            if (c.S("status") == "LOCKED")
            {
                if (!HopThoai.XacNhan(FindForm(), "Mở khóa thẻ " + c.S("cardUid") + " (" + c.S("holderName") + ")?")) return;
                await ThucHienAsync(() => ApiClient.PutAsync($"/api/landlady/cards/{c.S("id")}/status", new { status = "ACTIVE" }), "Đã mở khóa thẻ");
                return;
            }
            var pin = Pin(FindForm(), "Khóa thẻ " + c.S("cardUid"));
            if (pin == null) return;
            await ThucHienAsync(() => ApiClient.PutAsync($"/api/landlady/cards/{c.S("id")}/status", new { status = "LOCKED", pin }), "Đã khóa thẻ (ghi vào chip)");
        }

        private async Task ThuHoiAsync()
        {
            var c = The;
            if (c == null) return;
            if (!HopThoai.XacNhan(FindForm(), "Thu hồi vĩnh viễn thẻ " + c.S("cardUid") + " của " + c.S("holderName") + "?\nThẻ không dùng được nữa (ra vào, ví).", "Thu hồi thẻ", true)) return;
            await ThucHienAsync(() => ApiClient.PutAsync($"/api/landlady/cards/{c.S("id")}/status", new { status = "REVOKED" }), "Đã thu hồi thẻ");
        }

        private async Task NapViAsync()
        {
            var c = The;
            if (c == null) return;
            using var h = new HopThoai("Nạp tiền ví – " + c.S("holderName"), 500, "Gửi OTP")
                .So("tien", "Số tiền nạp", null, true, 1_000, 30_000_000, "đ")
                .Chu("nd", "Nội dung", "Nạp tiền tại quầy", false, 200)
                .GhiChu("Hệ thống gửi mã OTP 6 số về ứng dụng của người thuê; người thuê đọc mã để xác nhận. Thẻ phải đang nằm trong đầu đọc.");
            // Chip/server tính tiền theo đơn vị 1.000đ (MAX 30.000 = 30 triệu). Trước đây gửi thẳng số đồng:
            // nạp 500.000đ bị server từ chối, còn gõ 20.000 (tưởng 20 nghìn) thì thẻ được cộng 20 triệu.
            h.KiemTra = () => (h.Int("tien") ?? 0) % 1000 != 0 ? "Số tiền nạp phải tròn nghìn (VD 500.000)" : null;
            JsonNode otp = null;
            h.KhiLuu = async () => otp = await ApiClient.PostAsync($"/api/landlady/cards/{c.S("id")}/wallet/otp", new { type = "CREDIT", amount = (h.Int("tien") ?? 0) / 1000 });
            if (h.ShowDialog(FindForm()) != DialogResult.OK) return;
            int soTien = h.Int("tien") ?? 0;
            string nd = h.Str("nd");
            using var x = new HopThoai("Nhập OTP – nạp " + Fmt.Tien(soTien), 460, "Xác nhận nạp")
                .Chu("otp", "Mã OTP người thuê đọc", "", true, 6);
            JsonNode kq = null;
            x.KhiLuu = async () => kq = await ApiClient.PostAsync($"/api/landlady/cards/{c.S("id")}/credit",
                new { amount = soTien / 1000, requestId = otp.S("requestId"), otp = x.Str("otp"), description = nd });
            if (x.ShowDialog(FindForm()) != DialogResult.OK) return;
            HopThoai.ThongBao(FindForm(), "Đã nạp " + Fmt.Tien(soTien) + ". Số dư mới: " + Fmt.Tien(kq.D("balance") * 1000) +
                (kq.B("macValid") ? "\nBiên nhận có chữ ký của chip: hợp lệ." : ""), "Nạp ví thành công");
            await LamMoiAsync();
        }

        private async Task DatLaiPinAsync()
        {
            var c = The;
            if (c == null) return;
            if (!HopThoai.XacNhan(FindForm(), "Gửi mã xác nhận đặt lại PIN về ứng dụng của " + c.S("holderName") + "?")) return;
            try
            {
                var r = await ApiClient.PostAsync($"/api/landlady/cards/{c.S("id")}/pin/reset/request");
                using var h = new HopThoai("Đặt lại PIN – " + c.S("holderName"), 480, "Đặt lại PIN")
                    .GhiChu("Đã gửi mã 6 số về ứng dụng người thuê (hiệu lực " + r.S("expiresInSeconds") + " giây). Thẻ phải nằm trong đầu đọc.")
                    .Chu("ma", "Mã người thuê đọc", "", true, 6);
                JsonNode kq = null;
                h.KhiLuu = async () => kq = await ApiClient.PostAsync($"/api/landlady/cards/{c.S("id")}/pin/reset/confirm", new { requestId = r.S("requestId"), code = h.Str("ma") });
                if (h.ShowDialog(FindForm()) != DialogResult.OK) return;
                HopThoai.ThongBao(FindForm(), "PIN mới: " + kq.S("newPin") + "\n\n" + kq.S("message") + "\n(PIN chỉ hiện một lần.)", "Đã đặt lại PIN");
                BaoTrangThai("Đã đặt lại PIN thẻ " + c.S("cardUid"), false);
            }
            catch (Exception ex) { HopThoai.Loi(FindForm(), ex.Message); }
        }

        private async Task GhiChipAsync()
        {
            var c = The;
            if (c == null) return;
            var pin = Pin(FindForm(), "Ghi lại thông tin lên chip – " + c.S("holderName"));
            if (pin == null) return;
            JsonNode kq = null;
            if (await ThucHienAsync(async () => kq = await ApiClient.PostAsync($"/api/landlady/cards/{c.S("id")}/sync", new { pin }), null))
                HopThoai.ThongBao(FindForm(), kq?.S("message") is string m && m != "" ? m : "Đã ghi lại chip.");
        }

        private async Task DocChipAsync()
        {
            var c = The;
            if (c == null) return;
            var pin = Pin(FindForm(), "Đọc chip – " + c.S("holderName"));
            if (pin == null) return;
            try
            {
                var r = await ApiClient.PostAsync($"/api/landlady/cards/{c.S("id")}/read", new { pin, includeImage = false });
                string Khop(string k) => r[k] == null ? "—" : r.B(k) ? "Khớp server" : "KHÔNG khớp server";
                using var w = new CuaSoChiTiet("Dữ liệu trên chip – " + r.S("cardUid"), 720, 600);
                w.Muc("Đối chiếu", new[] { ("Tổng thể", Khop("matchesServer")), ("Thông tin", Khop("infoMatchesServer")), ("Ảnh", Khop("photoMatchesServer")),
                    ("Lượt nhập PIN còn lại", r.S("pinTriesRemaining")), ("Số dư ví", Fmt.Tien(r.D("balance") * 1000)) });
                w.Muc("Thông tin trong chip", new[] { ("Chủ thẻ", r.S("holderName")), ("Ngày sinh", r.S("dateOfBirth")), ("CCCD", r.S("identityNumber")),
                    ("Điện thoại", r.S("phoneNumber")), ("Quê quán", r.S("hometown")), ("Phòng", r.S("roomNumber") + " · " + r.S("propertyName")),
                    ("Tủ bưu kiện", r.S("lockerNumbers")), ("Cấp / hết hạn", r.S("issuedDate") + " → " + r.S("expiryDate")) });
                w.ShowDialog(FindForm());
            }
            catch (Exception ex) { HopThoai.Loi(FindForm(), ex.Message); }
        }

        private void CapThe()
        {
            using var w = new CuaSoDanhSach("Cấp thẻ cho phòng (cần thẻ trắng trong đầu đọc)",
                async () => (await ApiClient.GetAsync("/api/landlady/cards/issue/candidates")).Items(),
                x => new object[] { "P." + x.S("roomNumber") + " · " + x.S("propertyName"), x.S("fullName"), x.S("phoneNumber"),
                    x.S("currentCardId") == "" ? "Chưa có" : TenTt(x.S("currentCardStatus")),
                    x.A("missing").Count == 0 ? "Sẵn sàng" : "Thiếu: " + string.Join(", ", x.A("missing").Items().Select(m => m.ToString())), x.S("expiryDate") },
                x => x.S("roomId"), 1000, 560);
            w.Bang.Chu("r", "Phòng", 90).Chu("n", "Người thuê", 80).Chu("p", "Điện thoại", 55).Chu("c", "Thẻ hiện tại", 55, true).Chu("m", "Hồ sơ thẻ", 120, true).Ngay("e", "Hạn thẻ", 50);
            w.Nut("Cấp thẻ", async x =>
            {
                if (x.A("missing").Count > 0)
                {
                    HopThoai.ThongBao(w, "Hồ sơ còn thiếu: " + string.Join(", ", x.A("missing").Items().Select(m => m.ToString())) + "\nBổ sung ở mục Người thuê trước khi cấp thẻ.");
                    return false;
                }
                using var h = new HopThoai("Cấp thẻ – Phòng " + x.S("roomNumber") + " · " + x.S("fullName"), 560, "Cấp thẻ")
                    .Chu("ten", "Tên in trên thẻ", x.S("fullName"), true, 60)
                    .Ngay("han", "Hạn thẻ", DateTime.TryParse(x.S("expiryDate"), out var e) ? e : DateTime.Today.AddYears(1))
                    .GhiChu("Đặt thẻ TRẮNG vào đầu đọc. Hệ thống sinh cặp khóa RSA riêng trên chip, lưu khóa công khai (mã hóa + ký số) trên server, ghi hồ sơ & ảnh lên chip và tạo PIN ban đầu.");
                JsonNode kq = null;
                h.KhiLuu = async () => kq = await ApiClient.PostAsync("/api/landlady/cards/issue/auto",
                    new { roomId = x.L("roomId"), holderName = h.Str("ten"), expiryDate = h.DateIso("han") });
                if (h.ShowDialog(w) != DialogResult.OK) return false;
                var pin = kq?["initialPin"]?.ToString() ?? kq?["detail"]?.S("initialPin");
                HopThoai.ThongBao(w, "Đã cấp thẻ " + (kq?["card"]?.S("cardUid") ?? "") + (string.IsNullOrEmpty(pin) ? "" : "\nPIN ban đầu: " + pin + " (đưa cho người thuê, nhắc đổi PIN)"), "Cấp thẻ thành công");
                return true;
            }, true, Theme.Chinh);
            w.ShowDialog(FindForm());
            _ = LamMoiAsync();
        }
    }
}

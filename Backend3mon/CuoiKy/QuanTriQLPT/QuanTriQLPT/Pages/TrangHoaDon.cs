using System.Text.Json.Nodes;
using QuanTriQLPT.Api;
using QuanTriQLPT.Ui;

namespace QuanTriQLPT.Pages
{
    /// <summary>
    /// DỊCH VỤ & HÓA ĐƠN: tình trạng thu tiền từng phòng kỳ này; chốt số điện nước (kèm ảnh công tơ) => lập hóa đơn;
    /// lịch sử hóa đơn + thu tiền mặt; dịch vụ riêng của phòng (thêm / đổi giá / bỏ); danh mục dịch vụ.
    /// </summary>
    public class TrangHoaDon : Trang
    {
        public override string TieuDe => "Dịch vụ & hóa đơn";

        private readonly ComboBox _loc = Theme.Chon(170, "Tất cả phòng", "Chưa thanh toán", "Đã thanh toán");
        private readonly TextBox _tim = Theme.OTim("Tìm phòng, người thuê, SĐT…  (Ctrl+F)", 260);
        private readonly Label _dem = NhanDem();
        private readonly Label _tong = new() { AutoSize = true, Font = Theme.FDam, ForeColor = Theme.Chu, Margin = new Padding(12, 10, 0, 0) };
        private readonly BangDL _bang = new();
        private List<JsonNode> _ds = new();
        private string _chonPhong;
        private readonly Button _bChot = Theme.Nut("Chốt điện nước  (Ctrl+E)", Theme.Chinh), _bLs = Theme.Nut("Hóa đơn & thu tiền"), _bDv = Theme.Nut("Dịch vụ của phòng");

        public TrangHoaDon()
        {
            var danhMuc = Theme.Nut("Danh mục dịch vụ");
            var csv = Theme.Nut("Xuất CSV");
            _bang.Chu("prop", "Khu trọ", 70).Chu("room", "Phòng", 40).Chu("tenant", "Người thuê", 85).Chu("phone", "Điện thoại", 55)
                .Chu("cycle", "Kỳ", 45).So("elec", "Điện (kWh)", 45).So("water", "Nước (m³)", 45).Tien("total", "Tổng kỳ", 60)
                .Chu("paid", "Thanh toán", 60, true).Chu("dv", "Dịch vụ", 90);
            var than = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 12, 20, 16) };
            than.Controls.Add(Boc(null, _bang.G));
            Controls.Add(than);
            Controls.Add(Theme.ThanhCongCu(_bChot, _bLs, _bDv, danhMuc, _loc, _tim, csv, _dem, _tong));

            _bChot.Click += async (_, _) => await ChotAsync();
            _bLs.Click += (_, _) => HoaDon();
            _bDv.Click += (_, _) => DichVu();
            danhMuc.Click += (_, _) => DanhMuc();
            csv.Click += (_, _) => _bang.XuatCsv(FindForm(), "hoa-don-ky-nay");
            _loc.SelectedIndexChanged += (_, _) => Hien();
            _tim.TextChanged += (_, _) => { _bang.Loc(_tim.Text); _dem.Text = _bang.SoDong + " phòng"; };
            _bang.DoiChon += _ => BatNut();
            _bang.NhapDup += _ => HoaDon();
            BatNut();
        }

        public override bool XuLyPhim(Keys k)
        {
            if (k == (Keys.Control | Keys.E)) { _ = ChotAsync(); return true; }
            if (k == (Keys.Control | Keys.F)) { _tim.Focus(); return true; }
            return false;
        }

        public override void NhanThamSo(string t)
        {
            if (!t.StartsWith("R:")) return;
            _chonPhong = t[2..];
            _loc.SelectedIndex = 0;
            Chon(_chonPhong);
        }

        private void Chon(string roomId)
        {
            foreach (DataGridViewRow r in _bang.G.Rows)
            {
                if (r.DataBoundItem is System.Data.DataRowView v && v["__k"]?.ToString() == roomId)
                {
                    _bang.G.CurrentCell = r.Cells[2];
                    _chonPhong = null;
                    return;
                }
            }
        }

        internal static string TenTrangThaiHd(string s) => s switch
        {
            "PAID" => "Đã thanh toán", "PARTIALLY_PAID" => "Trả một phần", "OVERDUE" => "Quá hạn", "UNPAID" => "Chưa thanh toán", _ => s
        };

        protected override async Task NapAsync(CancellationToken ct)
        {
            var d = await ApiClient.GetAsync("/api/landlord/room-services/billing-status", ct);
            ct.ThrowIfCancellationRequested();
            _ds = d.Items().ToList();
            Hien();
            if (_chonPhong != null) Chon(_chonPhong);
        }

        private void Hien()
        {
            var ds = _ds.Where(r => _loc.SelectedIndex switch
            {
                1 => !r.B("isPaidThisMonth") && r.S("tenantName") != "" && r.S("billingCycle") != "",
                2 => r.B("isPaidThisMonth"),
                _ => true
            }).ToList();
            _bang.Nap(ds, r => new object[]
            {
                r.S("propertyName"), r.S("roomNumber"), r.S("tenantName"), r.S("tenantPhone"), r.S("billingCycle"),
                r["electricUsage"] == null ? null : r.L("electricUsage"), r["waterUsage"] == null ? null : r.L("waterUsage"),
                r["totalAmount"] == null ? null : r.D("totalAmount"),
                r.S("tenantName") == "" ? "Phòng trống" : r.S("billingCycle") == "" ? "Chưa chốt" : r.B("isPaidThisMonth") ? "Đã thanh toán" : "Chưa thanh toán",
                string.Join(", ", r.A("services").Items().Select(s => s.S("serviceName"))),
            }, r => r.S("roomId"));
            _bang.Loc(_tim.Text);
            _dem.Text = _bang.SoDong + " phòng";
            // Phòng chưa chốt số (billingCycle rỗng) chỉ có tiền TẠM TÍNH – không cộng vào "chưa thu"
            var daChot = ds.Where(r => r.S("billingCycle") != "").ToList();
            decimal tong = daChot.Sum(r => r.D("totalAmount")), chua = daChot.Where(r => !r.B("isPaidThisMonth")).Sum(r => r.D("totalAmount"));
            int soChuaChot = ds.Count(r => r.S("billingCycle") == "" && r.S("tenantName") != "");
            _tong.Text = "Tổng kỳ: " + Fmt.Tien(tong) + " · chưa thu: " + Fmt.Tien(chua) + (soChuaChot > 0 ? $" · {soChuaChot} phòng chưa chốt số" : "");
            BatNut();
        }

        private void BatNut()
        {
            var r = _bang.Chon;
            _bChot.Enabled = r != null && r.S("tenantName") != "";
            _bLs.Enabled = _bDv.Enabled = r != null;
        }

        private async Task ChotAsync()
        {
            var r = _bang.Chon;
            if (r == null || r.S("tenantName") == "") return;
            var nay = DateTime.Today;
            var h = new HopThoai($"Chốt điện nước – Phòng {r.S("roomNumber")} · {r.S("tenantName")}", 640, "Lập hóa đơn")
                .Chu("ky", "Kỳ hóa đơn (MM-yyyy)", nay.ToString("MM-yyyy"), true, 7)
                .Ngay("ngay", "Ngày chốt", nay)
                .Ngay("han", "Hạn thanh toán", null, true)
                .So("dcu", "Số điện cũ", r.D("lastElectricity"), true, 0, 99_999_999)
                .So("dmoi", "Số điện mới", null, true, 0, 99_999_999)
                .So("ncu", "Số nước cũ", r.D("lastWater"), true, 0, 99_999_999)
                .So("nmoi", "Số nước mới", null, true, 0, 99_999_999)
                .Tick("reset", "Công tơ", false, "Công tơ vừa thay / quay về 0")
                .So("gd", "Đổi giá điện", null, false, 0, 100_000, "đ/kWh")
                .So("gn", "Đổi giá nước", null, false, 0, 1_000_000, "đ/m³")
                .So("gp", "Đổi giá phòng", null, false, 0, 1_000_000_000, "đ")
                .Anh("anh", "Ảnh công tơ", true)
                .GhiChu("Hạn thanh toán bỏ trống (không tick) = theo ngày đóng tiền ghi trong hợp đồng. Bỏ trống ô đổi giá để dùng giá hiện tại. " +
                         "Ảnh công tơ được lưu làm bằng chứng; người thuê nhận thông báo hóa đơn ngay.");
            h.KiemTra = () =>
            {
                if (!System.Text.RegularExpressions.Regex.IsMatch(h.Str("ky"), @"^(0[1-9]|1[0-2])-\d{4}$")) return "Kỳ hóa đơn phải có dạng MM-yyyy (VD " + nay.ToString("MM-yyyy") + ")";
                if (!h.Bool("reset") && (h.Dec("dmoi") < h.Dec("dcu") || h.Dec("nmoi") < h.Dec("ncu"))) return "Số mới nhỏ hơn số cũ. Nếu công tơ vừa thay, tick \"Công tơ vừa thay\".";
                return null;
            };
            JsonNode kq = null;
            h.KhiLuu = async () =>
            {
                var data = new
                {
                    billingCycle = h.Str("ky"), readingDate = h.DateIso("ngay"), dueDate = h.DateIso("han"),
                    oldElectricity = h.Int("dcu"), newElectricity = h.Int("dmoi"), oldWater = h.Int("ncu"), newWater = h.Int("nmoi"),
                    isMeterReset = h.Bool("reset"), newElecPrice = h.Dec("gd"), newWaterPrice = h.Dec("gn"), newRoomPrice = h.Dec("gp"),
                };
                kq = await ApiClient.PostMultipartAsync($"/api/landlord/room-services/room/{r.S("roomId")}/record-utility", data,
                    ("image", "cong-to.jpg", h.Bytes("anh"), "image/jpeg"));
            };
            if (await MoHopThoaiAsync(h, "Đã lập hóa đơn phòng " + r.S("roomNumber")) && kq is JsonObject)
                HopThoai.ThongBao(FindForm(),
                    $"Kỳ {kq.S("billingCycle")}\nĐiện: {kq.S("electricUsage")} kWh = {Fmt.Tien(kq.D("electricTotal"))}\nNước: {kq.S("waterUsage")} m³ = {Fmt.Tien(kq.D("waterTotal"))}\nTỔNG: {Fmt.Tien(kq.D("grandTotal"))}",
                    "Đã lập hóa đơn");
        }

        private void HoaDon()
        {
            var r = _bang.Chon;
            if (r == null) return;
            string rid = r.S("roomId");
            using var w = new CuaSoDanhSach($"Hóa đơn – Phòng {r.S("roomNumber")} · {r.S("propertyName")}",
                async () => (await ApiClient.GetAsync($"/api/landlord/room-services/room/{rid}/history")).Items(),
                i => new object[] { i.S("billingCycle"), i.S("readingDate"), i.S("dueDate"), i["electricUsage"] == null ? null : i.L("electricUsage"),
                    i["waterUsage"] == null ? null : i.L("waterUsage"), i.D("totalAmount"), TenTrangThaiHd(i.S("status")) },
                i => i.S("invoiceId"), 960, 560);
            w.Bang.Chu("c", "Kỳ", 50).Ngay("r", "Ngày chốt", 60).Ngay("d", "Hạn trả", 60).So("e", "Điện", 40).So("w", "Nước", 40).Tien("t", "Tổng tiền", 70).Chu("s", "Trạng thái", 70, true);
            w.Nut("Thu tiền mặt", async i =>
            {
                if (i.S("status") == "PAID") { HopThoai.ThongBao(w, "Hóa đơn này đã thanh toán."); return false; }
                if (!HopThoai.XacNhan(w, $"Xác nhận đã thu tiền mặt {Fmt.Tien(i.D("totalAmount"))} cho kỳ {i.S("billingCycle")}?")) return false;
                await ApiClient.PutAsync($"/api/landlord/room-services/invoice/{i.S("invoiceId")}/pay-cash");
                BaoTrangThai("Đã ghi nhận thu tiền mặt kỳ " + i.S("billingCycle"), false);
                return true;
            }, true, Theme.Chinh);
            w.Nut("Xem ảnh công tơ", async i =>
            {
                var url = i.S("meterImageUrl");
                if (url == "") { HopThoai.ThongBao(w, "Hóa đơn này không có ảnh công tơ."); return false; }
                var bytes = await ApiClient.GetBytesAsync(url.StartsWith("http") ? new Uri(url).PathAndQuery : url);
                using var ms = new MemoryStream(bytes);
                using var img = Image.FromStream(ms);
                using var f = new Form { Text = "Ảnh công tơ kỳ " + i.S("billingCycle"), Size = new Size(720, 620), StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false };
                f.Controls.Add(new PictureBox { Dock = DockStyle.Fill, Image = img, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Black });
                f.ShowDialog(w);
                return false;
            });
            w.ShowDialog(FindForm());
            _ = LamMoiAsync();
        }

        private void DichVu()
        {
            var r = _bang.Chon;
            if (r == null) return;
            string rid = r.S("roomId");
            using var w = new CuaSoDanhSach($"Dịch vụ – Phòng {r.S("roomNumber")}",
                async () => (await ApiClient.GetAsync($"/api/landlord/room-services/room/{rid}")).A("services").Items(),
                s => new object[] { s.S("serviceName"), s.S("unit"), s.D("defaultPrice"), s["customPrice"] == null ? null : s.D("customPrice"), s.D("appliedPrice") },
                s => s.S("roomServiceId"), 820, 480);
            w.Bang.Chu("n", "Dịch vụ", 100).Chu("u", "Đơn vị", 50).Tien("d", "Giá chung", 60).Tien("c", "Giá riêng", 60).Tien("a", "Đang áp dụng", 60);
            w.Nut("+ Thêm dịch vụ", async _ =>
            {
                var cat = (await ApiClient.GetAsync("/api/landlord/room-services/catalog")).Items().ToList();
                using var h = new HopThoai("Thêm dịch vụ cho phòng " + r.S("roomNumber"), 520)
                    .Chon("sv", "Dịch vụ", cat.Select(c => (c.S("id"), c.S("name") + " · " + Fmt.Tien(c.D("defaultPrice")) + "/" + c.S("unit"))))
                    .So("gia", "Giá riêng cho phòng", null, false, 0, 100_000_000, "đ");
                h.KhiLuu = () => ApiClient.PostAsync($"/api/landlord/room-services/room/{rid}", new { serviceId = long.Parse(h.Str("sv")), customPrice = h.Dec("gia") });
                return h.ShowDialog(w) == DialogResult.OK;
            }, false, Theme.Chinh);
            w.Nut("Đổi giá riêng", async s =>
            {
                using var h = new HopThoai("Giá riêng – " + s.S("serviceName"), 480)
                    .So("gia", "Giá riêng", s["customPrice"] == null ? null : s.D("customPrice"), false, 0, 100_000_000, "đ")
                    .GhiChu("Bỏ trống để dùng giá chung " + Fmt.Tien(s.D("defaultPrice")));
                h.KhiLuu = () => ApiClient.PutAsync($"/api/landlord/room-services/{s.S("roomServiceId")}/price" +
                    (h.Dec("gia") is decimal g ? "?customPrice=" + g.ToString(System.Globalization.CultureInfo.InvariantCulture) : ""));
                await Task.CompletedTask;
                return h.ShowDialog(w) == DialogResult.OK;
            });
            w.Nut("Bỏ dịch vụ", async s =>
            {
                if (!HopThoai.XacNhan(w, "Bỏ dịch vụ " + s.S("serviceName") + " khỏi phòng?")) return false;
                await ApiClient.DeleteAsync($"/api/landlord/room-services/{s.S("roomServiceId")}");
                return true;
            });
            w.ShowDialog(FindForm());
            _ = LamMoiAsync();
        }

        private void DanhMuc()
        {
            using var w = new CuaSoDanhSach("Danh mục dịch vụ",
                async () => (await ApiClient.GetAsync("/api/landlord/room-services/catalog")).Items(),
                c => new object[] { c.S("name"), c.S("unit"), c.D("defaultPrice") }, c => c.S("id"), 640, 460);
            w.Bang.Chu("n", "Tên dịch vụ", 120).Chu("u", "Đơn vị", 60).Tien("p", "Giá mặc định", 70);
            w.Nut("+ Thêm dịch vụ", async _ =>
            {
                using var h = new HopThoai("Thêm dịch vụ vào danh mục", 500)
                    .Chu("ten", "Tên dịch vụ", "", true).Chu("dv", "Đơn vị (kWh, m³, tháng…)", "", true, 50)
                    .So("gia", "Giá mặc định", null, true, 0, 100_000_000, "đ");
                h.KhiLuu = () => ApiClient.PostAsync("/api/landlord/room-services/catalog", new { name = h.Str("ten"), unit = h.Str("dv"), defaultPrice = h.Dec("gia") });
                await Task.CompletedTask;
                return h.ShowDialog(w) == DialogResult.OK;
            }, false, Theme.Chinh);
            w.ShowDialog(FindForm());
        }
    }
}

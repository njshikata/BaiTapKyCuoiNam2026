using System.Text.Json.Nodes;
using QuanTriQLPT.Api;
using QuanTriQLPT.Ui;

namespace QuanTriQLPT.Pages
{
    /// <summary>
    /// NHÀ TRỌ & PHÒNG: danh sách khu trọ bên trái (kèm số phòng trống), bảng phòng bên phải.
    /// Thao tác: thêm khu trọ, thêm 1 / nhiều phòng, sửa (giá, trạng thái bảo trì…), xóa, ký hợp đồng cho phòng trống,
    /// trả phòng, mở dịch vụ của phòng.
    /// </summary>
    public class TrangPhong : Trang
    {
        public override string TieuDe => "Nhà trọ & phòng";

        private readonly ListBox _khu = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, IntegralHeight = false, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 48 };
        private readonly ComboBox _tt = Theme.Chon(150, "Mọi trạng thái", "Đang thuê", "Trống", "Bảo trì");
        private readonly TextBox _tim = Theme.OTim("Tìm số phòng, người thuê, SĐT…  (Ctrl+F)", 260);
        private readonly Label _dem = NhanDem();
        private readonly BangDL _bang = new();
        private List<JsonNode> _ds = new();
        private readonly Button _bKy = Theme.Nut("Ký hợp đồng", Theme.Chinh), _bTra = Theme.Nut("Trả phòng"), _bSua = Theme.Nut("Sửa phòng"),
            _bXoa = Theme.Nut("Xóa phòng"), _bDv = Theme.Nut("Dịch vụ phòng");

        private record Khu(long Id, string Ten, string DiaChi, int Tong, int Trong)
        {
            public override string ToString() => Ten;
        }

        public TrangPhong()
        {
            var themKhu = Theme.Nut("+ Khu trọ");
            var themPhong = Theme.Nut("+ Phòng  (Ctrl+N)", Theme.Chinh);
            var themNhieu = Theme.Nut("+ Nhiều phòng");
            var csv = Theme.Nut("Xuất CSV");
            var thanh = Theme.ThanhCongCu(themPhong, themNhieu, themKhu, _tt, _tim, _bKy, _bTra, _bSua, _bDv, _bXoa, csv, _dem);

            _bang.Chu("prop", "Khu trọ", 80).Chu("room", "Phòng", 45).Tien("price", "Giá thuê", 55).Chu("status", "Trạng thái", 55, true)
                .Chu("tenant", "Người thuê", 90).Chu("phone", "Điện thoại", 60).Chu("email", "Email", 100);

            var trai = new Panel { Dock = DockStyle.Left, Width = 270, Padding = new Padding(20, 12, 8, 16) };
            trai.Controls.Add(Boc("Khu trọ", _khu));
            var phai = new Panel { Dock = DockStyle.Fill, Padding = new Padding(4, 12, 20, 16) };
            phai.Controls.Add(Boc(null, _bang.G));
            Controls.Add(phai);
            Controls.Add(trai);
            Controls.Add(thanh);

            _khu.DrawItem += VeKhu;
            _khu.SelectedIndexChanged += (_, _) => HienPhong();
            _tt.SelectedIndexChanged += (_, _) => HienPhong();
            _tim.TextChanged += (_, _) => { _bang.Loc(_tim.Text); CapNhatDem(); };
            _bang.DoiChon += _ => BatNut();
            _bang.NhapDup += x => { if (Phong?.S("status") == "AVAILABLE") _ = KyAsync(); else _ = SuaAsync(); };
            themKhu.Click += async (_, _) => await ThemKhuAsync();
            themPhong.Click += async (_, _) => await ThemPhongAsync();
            themNhieu.Click += async (_, _) => await ThemNhieuAsync();
            _bKy.Click += async (_, _) => await KyAsync();
            _bTra.Click += async (_, _) => await TraAsync();
            _bSua.Click += async (_, _) => await SuaAsync();
            _bXoa.Click += async (_, _) => await XoaAsync();
            _bDv.Click += (_, _) => { if (Phong != null) ChuyenMuc("hoadon", "R:" + Phong.S("id")); };
            csv.Click += (_, _) => _bang.XuatCsv(FindForm(), "phong");
            BatNut();
        }

        private JsonNode Phong => _bang.Chon?["room"];

        public override bool XuLyPhim(Keys k)
        {
            if (k == (Keys.Control | Keys.N)) { _ = ThemPhongAsync(); return true; }
            if (k == (Keys.Control | Keys.F)) { _tim.Focus(); return true; }
            if (k == Keys.Delete && _bang.G.Focused) { _ = XoaAsync(); return true; }
            return false;
        }

        private void VeKhu(object s, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            var k = (Khu)_khu.Items[e.Index];
            bool chon = (e.State & DrawItemState.Selected) != 0;
            using (var b = new SolidBrush(chon ? Theme.ChinhNhat : Theme.Khung)) e.Graphics.FillRectangle(b, e.Bounds);
            if (chon) using (var b = new SolidBrush(Theme.Chinh)) e.Graphics.FillRectangle(b, e.Bounds.X, e.Bounds.Y, 3, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, k.Ten, Theme.FDam, new Rectangle(e.Bounds.X + 10, e.Bounds.Y + 5, e.Bounds.Width - 14, 20), Theme.Chu, TextFormatFlags.EndEllipsis);
            var phu = k.Id == 0 ? $"{k.Tong} phòng · {k.Trong} trống" : $"{k.Tong} phòng · {k.Trong} trống · {k.DiaChi}";
            TextRenderer.DrawText(e.Graphics, phu, Theme.FNho, new Rectangle(e.Bounds.X + 10, e.Bounds.Y + 25, e.Bounds.Width - 14, 18), Theme.ChuPhu, TextFormatFlags.EndEllipsis);
        }

        protected override async Task NapAsync(CancellationToken ct)
        {
            var d = await ApiClient.GetAsync("/api/landlord/properties/dashboard", ct);
            ct.ThrowIfCancellationRequested();
            _ds = d.Items().ToList();
            long dangChon = (_khu.SelectedItem as Khu)?.Id ?? 0;
            _khu.BeginUpdate();
            _khu.Items.Clear();
            int tong = 0, trong = 0;
            var ds = new List<Khu>();
            foreach (var p in _ds)
            {
                var r = p.A("rooms").Items().ToList();
                int t = r.Count(x => x.S("status") == "AVAILABLE");
                ds.Add(new Khu(p.L("id"), p.S("name"), p.S("address"), r.Count, t));
                tong += r.Count; trong += t;
            }
            _khu.Items.Add(new Khu(0, "Tất cả khu trọ", "", tong, trong));
            foreach (var k in ds) _khu.Items.Add(k);
            _khu.EndUpdate();
            int idx = _khu.Items.Cast<Khu>().ToList().FindIndex(k => k.Id == dangChon);
            _khu.SelectedIndex = Math.Max(0, idx);
            HienPhong();
        }

        private static string TenTt(string s) => s switch { "RENTED" => "Đang thuê", "AVAILABLE" => "Trống", "MAINTENANCE" => "Bảo trì", _ => s };

        private void HienPhong()
        {
            long kid = (_khu.SelectedItem as Khu)?.Id ?? 0;
            string loc = _tt.SelectedIndex switch { 1 => "RENTED", 2 => "AVAILABLE", 3 => "MAINTENANCE", _ => null };
            var dong = new List<JsonNode>();
            foreach (var p in _ds.Where(p => kid == 0 || p.L("id") == kid))
                foreach (var r in p.A("rooms").Items().Where(r => loc == null || r.S("status") == loc))
                    dong.Add(new JsonObject { ["prop"] = p.S("name"), ["propId"] = p.L("id"), ["room"] = r.DeepClone() });
            _bang.Nap(dong, x =>
            {
                var r = x["room"]; var t = r["currentTenant"];
                return new object[] { x.S("prop"), r.S("roomNumber"), r.D("basePrice"), TenTt(r.S("status")), t?.S("fullName"), t?.S("phoneNumber"), t?.S("email") };
            }, x => x["room"].S("id"));
            _bang.Loc(_tim.Text);
            CapNhatDem();
            BatNut();
        }

        private void CapNhatDem() => _dem.Text = _bang.SoDong + " phòng";

        private void BatNut()
        {
            var p = Phong;
            _bKy.Enabled = p?.S("status") == "AVAILABLE";
            _bTra.Enabled = p?.S("status") == "RENTED";
            _bSua.Enabled = _bDv.Enabled = p != null;
            _bXoa.Enabled = p != null && p.S("status") != "RENTED";
        }

        private IEnumerable<(string, string)> DsKhu() => _ds.Select(p => (p.S("id"), p.S("name")));
        private string KhuChon => (_khu.SelectedItem as Khu)?.Id is long id && id > 0 ? id.ToString() : _ds.FirstOrDefault()?.S("id");

        private async Task ThemKhuAsync()
        {
            var h = new HopThoai("Thêm khu trọ", 620)
                .Chu("ten", "Tên khu trọ", "", true)
                .Chu("dc", "Địa chỉ", "", true)
                .So("chot", "Ngày chốt điện nước", 1, false, 1, 31)
                .So("han", "Ngày đóng tiền hằng tháng", 10, false, 1, 28)
                .NhieuDong("mota", "Mô tả", "", 60, 2000)
                .NhieuDong("noiquy", "Nội quy", "", 100, 2000);
            h.KhiLuu = () => ApiClient.PostAsync("/api/landlord/manage/properties", new
            {
                name = h.Str("ten"), address = h.Str("dc"), billingDay = h.Int("chot"), paymentDeadlineDay = h.Int("han"),
                description = h.Str("mota"), rules = h.Str("noiquy"),
            });
            await MoHopThoaiAsync(h, "Đã thêm khu trọ");
        }

        private async Task ThemPhongAsync()
        {
            if (_ds.Count == 0) { HopThoai.ThongBao(FindForm(), "Hãy thêm khu trọ trước."); return; }
            var h = new HopThoai("Thêm phòng", 560)
                .Chon("khu", "Khu trọ", DsKhu(), KhuChon)
                .Chu("so", "Số phòng", "", true, 20)
                .So("gia", "Giá thuê", null, true, 1, 1_000_000_000, "đ")
                .So("dt", "Diện tích", null, false, 1, 1000, "m²")
                .So("nguoi", "Số người tối đa", 2, false, 1, 20)
                .Chu("tien", "Tiện nghi", "", false, 500);
            h.KhiLuu = () => ApiClient.PostAsync("/api/landlord/manage/rooms", new
            {
                propertyId = long.Parse(h.Str("khu")), roomNumber = h.Str("so"), basePrice = h.Dec("gia"), area = h.Dec("dt"),
                maxCapacity = h.Int("nguoi"), amenities = h.Str("tien"),
            });
            await MoHopThoaiAsync(h, "Đã thêm phòng");
        }

        private async Task ThemNhieuAsync()
        {
            if (_ds.Count == 0) { HopThoai.ThongBao(FindForm(), "Hãy thêm khu trọ trước."); return; }
            var h = new HopThoai("Thêm nhiều phòng theo tầng", 560, "Tạo phòng")
                .Chon("khu", "Khu trọ", DsKhu(), KhuChon)
                .So("tang", "Số tầng", 3, true, 1, 50)
                .So("moi", "Số phòng mỗi tầng", 5, true, 1, 50)
                .So("gia", "Giá thuê", null, true, 1, 1_000_000_000, "đ")
                .So("dt", "Diện tích", null, false, 1, 1000, "m²")
                .So("nguoi", "Số người tối đa", 2, false, 1, 20)
                .Chu("tien", "Tiện nghi", "", false, 500)
                .GhiChu("Phòng được đánh số tự động theo tầng (VD tầng 1: 101, 102…).");
            h.KhiLuu = () => ApiClient.PostAsync("/api/landlord/manage/rooms/bulk", new
            {
                propertyId = long.Parse(h.Str("khu")), numberOfFloors = h.Int("tang"), roomsPerFloor = h.Int("moi"), basePrice = h.Dec("gia"),
                area = h.Dec("dt"), maxCapacity = h.Int("nguoi"), amenities = h.Str("tien"),
            });
            await MoHopThoaiAsync(h, "Đã tạo phòng hàng loạt");
        }

        private async Task SuaAsync()
        {
            var p = Phong;
            if (p == null) return;
            var tts = new List<(string, string)> { ("AVAILABLE", "Trống"), ("MAINTENANCE", "Bảo trì") };
            if (p.S("status") == "RENTED") tts = new() { ("RENTED", "Đang thuê (đổi qua Trả phòng)") };
            var h = new HopThoai("Sửa phòng " + p.S("roomNumber"), 560)
                .Chu("so", "Số phòng", p.S("roomNumber"), true, 20)
                .So("gia", "Giá thuê", p.D("basePrice"), true, 1, 1_000_000_000, "đ")
                .Chon("tt", "Trạng thái", tts, p.S("status"))
                .So("dt", "Diện tích", null, false, 1, 1000, "m²")
                .So("nguoi", "Số người tối đa", null, false, 1, 20)
                .Chu("tien", "Tiện nghi", "", false, 500)
                .GhiChu("Bỏ trống diện tích / số người / tiện nghi để giữ nguyên.");
            h.KhiLuu = () => ApiClient.PutAsync("/api/landlord/manage/rooms/" + p.S("id"), new
            {
                roomNumber = h.Str("so"), basePrice = h.Dec("gia"), status = h.Str("tt"), area = h.Dec("dt"), maxCapacity = h.Int("nguoi"),
                amenities = string.IsNullOrEmpty(h.Str("tien")) ? null : h.Str("tien"),
            });
            await MoHopThoaiAsync(h, "Đã cập nhật phòng " + p.S("roomNumber"));
        }

        private async Task XoaAsync()
        {
            var p = Phong;
            if (p == null || p.S("status") == "RENTED") return;
            if (!HopThoai.XacNhan(FindForm(), "Xóa phòng " + p.S("roomNumber") + "? Hóa đơn cũ vẫn được giữ lại.", "Xóa phòng", true)) return;
            await ThucHienAsync(() => ApiClient.DeleteAsync("/api/landlord/properties/rooms/" + p.S("id")), "Đã xóa phòng " + p.S("roomNumber"));
        }

        private async Task KyAsync()
        {
            var p = Phong;
            if (p == null) return;
            if (await TrangHopDong.KyMoiAsync(FindForm(), p.L("id"))) await LamMoiAsync();
        }

        private async Task TraAsync()
        {
            var p = Phong;
            if (p == null) return;
            try
            {
                var ds = await ApiClient.GetAsync("/api/landlord/contracts?filter=ACTIVE");
                var hd = ds.Items().FirstOrDefault(c => c.L("roomId") == p.L("id"));
                if (hd == null) { HopThoai.ThongBao(FindForm(), "Phòng này không có hợp đồng đang hiệu lực."); return; }
                if (await TrangHopDong.TraPhongAsync(FindForm(), hd.S("id"))) await LamMoiAsync();
            }
            catch (Exception ex) { HopThoai.Loi(FindForm(), ex.Message); }
        }
    }
}

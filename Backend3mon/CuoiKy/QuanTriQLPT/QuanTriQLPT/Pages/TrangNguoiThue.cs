using QuanTriQLPT.Api;
using QuanTriQLPT.Ui;

namespace QuanTriQLPT.Pages
{
    /// <summary>
    /// NGƯỜI THUÊ: danh sách (phòng đang thuê, đã đóng tiền tháng này, trạng thái tài khoản), thêm mới kèm ảnh chân dung
    /// (ghi lên thẻ), sửa hồ sơ, lịch sử thuê, khóa / mở khóa tài khoản (mất phiên ngay).
    /// </summary>
    public class TrangNguoiThue : Trang
    {
        public override string TieuDe => "Người thuê";

        private readonly TextBox _tim = Theme.OTim("Tìm tên, email, SĐT, CCCD, phòng…  (Ctrl+F)", 300);
        private readonly ComboBox _loc = Theme.Chon(170, "Tất cả", "Đang thuê phòng", "Chưa thuê phòng", "Bị khóa");
        private readonly Label _dem = NhanDem();
        private readonly BangDL _bang = new();
        private List<System.Text.Json.Nodes.JsonNode> _ds = new();
        private readonly Button _bSua = Theme.Nut("Sửa hồ sơ"), _bLs = Theme.Nut("Lịch sử thuê"), _bKhoa = Theme.Nut("Khóa tài khoản"), _bKy = Theme.Nut("Ký hợp đồng");

        public TrangNguoiThue()
        {
            var them = Theme.Nut("+ Người thuê  (Ctrl+N)", Theme.Chinh);
            var csv = Theme.Nut("Xuất CSV");
            _bang.Chu("name", "Họ tên", 90).Chu("email", "Email", 110).Chu("phone", "Điện thoại", 60).Chu("cccd", "CCCD", 60)
                .Chu("room", "Đang thuê", 110).Chu("paid", "Tháng này", 60, true).Chu("photo", "Ảnh thẻ", 40).Chu("status", "Tài khoản", 55, true);
            var than = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 12, 20, 16) };
            than.Controls.Add(Boc(null, _bang.G));
            Controls.Add(than);
            Controls.Add(Theme.ThanhCongCu(them, _loc, _tim, _bSua, _bLs, _bKy, _bKhoa, csv, _dem));

            them.Click += async (_, _) => await ThemAsync();
            _bSua.Click += async (_, _) => await SuaAsync();
            _bLs.Click += async (_, _) => await LichSuAsync();
            _bKhoa.Click += async (_, _) => await KhoaAsync();
            _bKy.Click += async (_, _) => { if (await TrangHopDong.KyMoiAsync(FindForm(), null)) await LamMoiAsync(); };
            csv.Click += (_, _) => _bang.XuatCsv(FindForm(), "nguoi-thue");
            _tim.TextChanged += (_, _) => { _bang.Loc(_tim.Text); _dem.Text = _bang.SoDong + " người"; };
            _loc.SelectedIndexChanged += (_, _) => Hien();
            _bang.DoiChon += _ => BatNut();
            _bang.NhapDup += x => _ = SuaAsync();
            BatNut();
        }

        public override bool XuLyPhim(Keys k)
        {
            if (k == (Keys.Control | Keys.N)) { _ = ThemAsync(); return true; }
            if (k == (Keys.Control | Keys.F)) { _tim.Focus(); return true; }
            return false;
        }

        public override void NhanThamSo(string t) { if (t == "NEW") _ = ThemAsync(); }

        protected override async Task NapAsync(CancellationToken ct)
        {
            var d = await ApiClient.GetAsync("/api/landlady/users", ct);
            ct.ThrowIfCancellationRequested();
            _ds = d.Items().Where(u => u.S("role") != "LANDLORD").ToList();
            Hien();
        }

        private void Hien()
        {
            var ds = _ds.Where(u => _loc.SelectedIndex switch
            {
                1 => u.A("rentedRooms").Count > 0,
                2 => u.A("rentedRooms").Count == 0,
                3 => u.S("status") == "BLOCKED",
                _ => true
            });
            _bang.Nap(ds, u =>
            {
                var r = u.A("rentedRooms").Items().ToList();
                string phong = string.Join(", ", r.Select(x => "P." + x.S("roomNumber") + " · " + x.S("propertyName")));
                string tra = r.Count == 0 ? "" : r.All(x => x.B("isPaidThisMonth")) ? "Đã thanh toán" : "Chưa thanh toán";
                return new object[] { u.S("fullName"), u.S("email"), u.S("phoneNumber"), u.S("identityCard"), phong, tra, u.B("hasPhoto") ? "Có" : "Thiếu", TenTk(u.S("status")) };
            }, u => u.S("id"));
            _bang.Loc(_tim.Text);
            _dem.Text = _bang.SoDong + " người";
            BatNut();
        }

        private static string TenTk(string s) => s switch { "ACTIVE" => "Hoạt động", "BLOCKED" => "Bị khóa", "INACTIVE" => "Ngừng", _ => s };

        private void BatNut()
        {
            var u = _bang.Chon;
            _bSua.Enabled = _bLs.Enabled = _bKhoa.Enabled = u != null;
            _bKhoa.Text = u?.S("status") == "BLOCKED" ? "Mở khóa tài khoản" : "Khóa tài khoản";
        }

        private static string Anh(byte[] b) => b == null ? null : Convert.ToBase64String(b);

        private async Task ThemAsync()
        {
            var h = new HopThoai("Thêm người thuê", 640, "Tạo tài khoản")
                .Chu("ten", "Họ tên", "", true, 100)
                .Chu("email", "Email đăng nhập", "", true, 255)
                .Chu("mk", "Mật khẩu ban đầu", "", true, 72, true)
                .Chu("sdt", "Số điện thoại", "", true, 15)
                .Chu("cccd", "CCCD / CMND", "", true, 12)
                .Ngay("ns", "Ngày sinh", new DateTime(2000, 1, 1))
                .Chu("que", "Quê quán", "", true, 100)
                .Anh("anh", "Ảnh chân dung", true)
                .GhiChu("Ảnh chân dung, ngày sinh, quê quán được ghi lên thẻ thông minh khi cấp thẻ. Thông tin cá nhân lưu mã hóa AES-256-GCM.");
            h.KiemTra = () =>
            {
                if (!System.Text.RegularExpressions.Regex.IsMatch(h.Str("email"), @"^[^@\s]+@[^@\s]+\.[^@\s]+$")) return "Email không hợp lệ";
                if (h.Str("mk").Length < 6) return "Mật khẩu tối thiểu 6 ký tự";
                if (!System.Text.RegularExpressions.Regex.IsMatch(h.Str("sdt"), @"^0\d{9}$")) return "Số điện thoại gồm 10 số, bắt đầu bằng 0";
                if (!System.Text.RegularExpressions.Regex.IsMatch(h.Str("cccd"), @"^(\d{9}|\d{12})$")) return "CCCD gồm 9 hoặc 12 chữ số";
                return null;
            };
            h.KhiLuu = () => ApiClient.PostAsync("/api/landlady/users", new
            {
                fullName = h.Str("ten"), email = h.Str("email"), password = h.Str("mk"), phoneNumber = h.Str("sdt"), identityCard = h.Str("cccd"),
                dateOfBirth = h.DateIso("ns"), hometown = h.Str("que"), photoBase64 = Anh(h.Bytes("anh")), role = "TENANT", status = "ACTIVE",
            });
            await MoHopThoaiAsync(h, "Đã tạo tài khoản người thuê");
        }

        private async Task SuaAsync()
        {
            var u = _bang.Chon;
            if (u == null) return;
            System.Text.Json.Nodes.JsonNode d;
            try { d = await ApiClient.GetAsync("/api/landlady/users/" + u.S("id")); }
            catch (Exception ex) { HopThoai.Loi(FindForm(), ex.Message); return; }
            DateTime? ns = DateTime.TryParse(d.S("dateOfBirth"), out var x) ? x : null;
            var h = new HopThoai("Sửa hồ sơ – " + d.S("fullName"), 640)
                .Chu("ten", "Họ tên", d.S("fullName"), true, 100)
                .Chu("sdt", "Số điện thoại", d.S("phoneNumber"), false, 15)
                .Chu("cccd", "CCCD / CMND", d.S("identityCard"), false, 12)
                .Ngay("ns", "Ngày sinh", ns ?? new DateTime(2000, 1, 1))
                .Chu("que", "Quê quán", d.S("hometown"), true, 100)
                .Anh("anh", "Ảnh chân dung mới")
                .Chu("mk", "Đặt lại mật khẩu", "", false, 72, true)
                .GhiChu("Bỏ trống ảnh / mật khẩu để giữ nguyên. Đổi ảnh, ngày sinh, quê quán => thẻ của người thuê được đánh dấu cần ghi lại chip.");
            h.KiemTra = () => h.Str("mk").Length is > 0 and < 6 ? "Mật khẩu tối thiểu 6 ký tự" : null;
            System.Text.Json.Nodes.JsonNode kq = null;
            h.KhiLuu = async () => kq = await ApiClient.PutAsync("/api/landlady/users/" + u.S("id"), new
            {
                fullName = h.Str("ten"), email = d.S("email"), phoneNumber = h.Str("sdt"), identityCard = h.Str("cccd"), dateOfBirth = h.DateIso("ns"),
                hometown = h.Str("que"), photoBase64 = Anh(h.Bytes("anh")), password = h.Str("mk") == "" ? null : h.Str("mk"),
                role = d.S("role") == "" ? "TENANT" : d.S("role"), status = d.S("status") == "" ? "ACTIVE" : d.S("status"),
            });
            if (await MoHopThoaiAsync(h, "Đã cập nhật hồ sơ " + h.Str("ten")) && kq?.S("cardSyncMessage") is string m && m != "")
                HopThoai.ThongBao(FindForm(), m, "Thẻ thông minh");
        }

        private async Task LichSuAsync()
        {
            var u = _bang.Chon;
            if (u == null) return;
            try
            {
                var d = await ApiClient.GetAsync($"/api/landlady/users/{u.S("id")}/history");
                var b = new BangDL();
                b.Chu("p", "Phòng", 80).Ngay("s", "Bắt đầu", 55).Ngay("e", "Kết thúc", 55).Chu("st", "Trạng thái", 55, true).Tien("dep", "Cọc", 55)
                    .So("inv", "Hóa đơn", 40).So("un", "Chưa trả", 40).Tien("paid", "Đã trả", 60).Tien("unpaid", "Còn nợ", 60);
                b.Nap(d.Items(), h => new object[]
                {
                    "P." + h.S("roomNumber") + " · " + h.S("propertyName"), h.S("startDate"), h.S("endDate"), TrangHopDong.TenTrangThai(h.S("contractStatus")),
                    h.D("depositAmount"), h.L("totalInvoices"), h.L("unpaidInvoices"), h.D("totalPaidAmount"), h.D("totalUnpaidAmount"),
                });
                using var w = new CuaSoChiTiet("Lịch sử thuê – " + u.S("fullName"), 980, 520);
                w.Muc("Người thuê", new[] { ("Họ tên", u.S("fullName")), ("Email", u.S("email")), ("Điện thoại", u.S("phoneNumber")), ("Tài khoản", TenTk(u.S("status"))) });
                w.Bang("Các hợp đồng (" + d.Items().Count() + ")", b.G, 260);
                w.ShowDialog(FindForm());
            }
            catch (Exception ex) { HopThoai.Loi(FindForm(), ex.Message); }
        }

        private async Task KhoaAsync()
        {
            var u = _bang.Chon;
            if (u == null) return;
            if (u.S("status") == "BLOCKED")
            {
                if (!HopThoai.XacNhan(FindForm(), "Mở khóa tài khoản " + u.S("fullName") + "?")) return;
                await ThucHienAsync(() => ApiClient.PostAsync($"/api/landlord/tenants/{u.S("id")}/unlock"), "Đã mở khóa " + u.S("fullName"));
            }
            else
            {
                var lyDo = HopThoai.Hoi(FindForm(), "Khóa tài khoản " + u.S("fullName"), "Lý do khóa");
                if (lyDo == null) return;
                await ThucHienAsync(() => ApiClient.PostAsync($"/api/landlord/tenants/{u.S("id")}/lock", new { reason = lyDo }), "Đã khóa " + u.S("fullName"));
            }
        }
    }
}

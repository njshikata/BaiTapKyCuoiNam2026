using QuanTriQLPT.Api;
using QuanTriQLPT.Ui;

namespace QuanTriQLPT.Pages
{
    /// <summary>
    /// BẢO MẬT & TÀI KHOẢN: kiểm tra toàn vẹn toàn bộ dữ liệu (chữ ký số RSA từng dòng), thông tin phiên,
    /// các cơ chế bảo mật đang áp dụng, đăng nhập gần đây (từ nhật ký bảo mật).
    /// </summary>
    public class TrangBaoMat : Trang
    {
        public override string TieuDe => "Bảo mật & tài khoản";

        private readonly Label _kq = new() { AutoSize = true, Font = Theme.FMuc, Margin = new Padding(0, 4, 0, 4) };
        private readonly BangDL _sai = new();
        private readonly BangDL _dn = new();

        public TrangBaoMat()
        {
            var cuon = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(20, 16, 20, 16) };

            var kTk = new KhungNoiDung("Tài khoản & phiên làm việc") { Dock = DockStyle.Top, Height = 196 };
            var doiMk = Theme.Nut("Đổi mật khẩu…", Theme.Chinh);
            doiMk.Click += (_, _) => DoiMatKhau();
            var hangNut = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44 };
            hangNut.Controls.Add(doiMk);
            kTk.Than.Controls.Add(hangNut);
            kTk.Than.Controls.Add(new Label
            {
                Dock = DockStyle.Fill, ForeColor = Theme.Chu,
                Text = $"Họ tên: {ApiClient.FullName}\r\nEmail: {ApiClient.Email}\r\nVai trò: Chủ trọ\r\n" +
                       $"Đăng nhập lúc: {ApiClient.DangNhapLuc:dd/MM/yyyy HH:mm} · tự khóa sau {ApiClient.IdleLockMinutes} phút không thao tác · máy chủ {ApiClient.BaseUrl}",
            });

            var kKt = new KhungNoiDung("Kiểm tra toàn vẹn dữ liệu (chữ ký số)") { Dock = DockStyle.Top, Height = 300, Margin = new Padding(0, 12, 0, 0) };
            var kiemTra = Theme.Nut("Quét toàn bộ dữ liệu ngay", Theme.Chinh);
            kiemTra.Click += async (_, _) => await LamMoiAsync();
            var dau = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
            dau.Controls.Add(kiemTra); dau.Controls.Add(_kq);
            _sai.Chu("t", "Bảng", 60).Chu("id", "Mã dòng", 40).Chu("ly", "Mô tả", 200);
            kKt.Than.Controls.Add(_sai.G);
            kKt.Than.Controls.Add(dau);

            var kDn = new KhungNoiDung("Đăng nhập & sự kiện bảo mật 30 ngày") { Dock = DockStyle.Top, Height = 280 };
            _dn.Ngay("at", "Thời gian", 60, true).Chu("t", "Sự kiện", 80, true).Chu("a", "Tài khoản", 80).Chu("ip", "IP", 50);
            kDn.Than.Controls.Add(_dn.G);

            var kCc = new KhungNoiDung("Cơ chế bảo mật đang áp dụng") { Dock = DockStyle.Top, Height = 270 };
            kCc.Than.Controls.Add(new Label
            {
                Dock = DockStyle.Fill, ForeColor = Theme.Chu,
                Text =
                    "•  Đăng nhập: captcha số dùng 1 lần (hạn 2 phút) · khóa 15 phút sau 5 lần sai · giới hạn tần suất theo IP.\r\n" +
                    "•  Mỗi request: bắt tay RSA-2048 (mã hóa thời điểm, chống phát lại ±60 giây) + JWT; JWT chỉ giữ trong RAM của ứng dụng.\r\n" +
                    "•  Tài khoản bị khóa / chấm dứt hợp đồng / đổi mật khẩu => mọi phiên cũ mất hiệu lực ngay (JWT mang dấu vân tay mật khẩu).\r\n" +
                    "•  Dữ liệu nhạy cảm mã hóa AES-256-GCM: thông tin cá nhân, email (tất định để tìm kiếm), UID thẻ, khóa công khai thẻ,\r\n" +
                    "    PIN ban đầu, điều khoản / ghi chú hợp đồng, mã cửa, FCM token. Khóa ký số lưu dạng mã hóa.\r\n" +
                    "•  Toàn vẹn: chữ ký số RSA-2048 trên từng dòng dữ liệu quan trọng + mã băm SHA-256 hợp đồng; sửa trực tiếp CSDL bị phát hiện.\r\n" +
                    "•  Thẻ thông minh: cặp khóa RSA riêng mỗi thẻ, khóa công khai lưu mã hóa + ký số trên server; PIN do chip tự kiểm.\r\n" +
                    "•  Ứng dụng quản trị tự đăng xuất khi không thao tác; mọi thao tác quản trị được ghi nhật ký kèm IP.",
            });

            cuon.Controls.Add(kCc);
            cuon.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 12 });
            cuon.Controls.Add(kDn);
            cuon.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 12 });
            cuon.Controls.Add(kKt);
            cuon.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 12 });
            cuon.Controls.Add(kTk);
            Controls.Add(cuon);
        }

        /// <summary>
        /// Chủ trọ tự đổi mật khẩu. Server kiểm mật khẩu hiện tại (sai 5 lần => khóa 15 phút), đăng xuất mọi máy khác
        /// và trả token mới cho máy này. Đọc nguyên văn ô mật khẩu (không Trim) – khoảng trắng là một phần mật khẩu.
        /// </summary>
        private void DoiMatKhau()
        {
            using var h = new HopThoai("Đổi mật khẩu", 540, "Xác nhận")
                .Chu("cu", "Mật khẩu hiện tại", "", true, 72, true)
                .Chu("moi", "Mật khẩu mới", "", true, 72, true)
                .Chu("lai", "Nhập lại mật khẩu mới", "", true, 72, true)
                .GhiChu("6–72 ký tự, khác mật khẩu hiện tại. Đổi xong, các máy khác đang đăng nhập tài khoản này sẽ bị đăng xuất.");
            string Tho(string k) => ((TextBox)h.O(k)).Text;
            h.KiemTra = () =>
                Tho("moi").Length < 6 ? "Mật khẩu mới tối thiểu 6 ký tự"
                : Tho("moi") != Tho("moi").Trim() ? "Mật khẩu mới không được bắt đầu / kết thúc bằng khoảng trắng"
                : Tho("moi") == Tho("cu") ? "Mật khẩu mới phải khác mật khẩu hiện tại"
                : Tho("lai") != Tho("moi") ? "Mật khẩu nhập lại không khớp"
                : null;
            h.KhiLuu = async () =>
            {
                var kq = await ApiClient.PutAsync("/api/landlady/doi-mat-khau", new { matKhauCu = Tho("cu"), matKhauMoi = Tho("moi") });
                ApiClient.DoiToken(kq.S("token"));
            };
            if (h.ShowDialog(FindForm()) == DialogResult.OK)
                HopThoai.ThongBao(FindForm(), "Đã đổi mật khẩu. Các máy khác đang đăng nhập tài khoản này đã bị đăng xuất.", "Bảo mật");
        }

        protected override async Task NapAsync(CancellationToken ct)
        {
            var tKt = ApiClient.GetAsync("/api/landlady/kiem-tra-du-lieu", ct);
            var tDn = ApiClient.GetAsync("/api/landlord/history?category=SECURITY&days=30&page=0&size=100", ct);
            var kt = await tKt;
            bool hopLe = kt.B("hopLe");
            _kq.Text = hopLe ? "✓ Toàn bộ dữ liệu hợp lệ – không có dòng nào bị sửa ngoài hệ thống" : "Phát hiện " + kt.L("soDongBiSua") + " dòng dữ liệu bị sửa ngoài hệ thống!";
            _kq.ForeColor = hopLe ? Theme.Thanh : Theme.Loi;
            _sai.Nap(kt.A("dongBiSua").Items(), d => new object[] { d.S("bang") != "" ? d.S("bang") : d.S("table"), d.S("id"), d.ToJsonString() });
            var dn = await tDn;
            _dn.Nap(dn.A("items").Items(), e => new object[] { e.S("at"), e.S("title"), e.S("actor"), e.S("ip") });
        }
    }
}

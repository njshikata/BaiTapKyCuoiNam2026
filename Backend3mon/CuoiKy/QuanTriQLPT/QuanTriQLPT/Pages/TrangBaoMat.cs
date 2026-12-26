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

            var kTk = new KhungNoiDung("Tài khoản & phiên làm việc") { Dock = DockStyle.Top, Height = 150 };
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
                    "•  Tài khoản bị khóa / chấm dứt hợp đồng => mất phiên ngay lập tức (server trả 401 + X-Account-Locked).\r\n" +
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

using QuanTriQLPT.Api;
using QuanTriQLPT.Ui;

namespace QuanTriQLPT
{
    /// <summary>
    /// ĐĂNG NHẬP QUẢN TRỊ: email + mật khẩu + CAPTCHA số (ảnh do server vẽ, dùng 1 lần, hạn 2 phút).
    /// Server khóa 15 phút sau 5 lần sai; chỉ tài khoản CHỦ TRỌ được vào ứng dụng quản trị.
    /// </summary>
    public class FormDangNhap : Form
    {
        private readonly TextBox _email = new() { BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 11f) };
        private readonly TextBox _mk = new() { BorderStyle = BorderStyle.FixedSingle, UseSystemPasswordChar = true, Font = new Font("Segoe UI", 11f) };
        private readonly TextBox _ma = new() { BorderStyle = BorderStyle.FixedSingle, MaxLength = 8, Font = new Font("Segoe UI", 11f) };
        private readonly PictureBox _anh = new() { SizeMode = PictureBoxSizeMode.StretchImage, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White };
        private readonly Label _loi = new() { ForeColor = Theme.Loi, AutoSize = false, Height = 44 };
        private readonly Button _nut = Theme.Nut("Đăng nhập", Theme.Chinh);
        private string _captchaId;
        private int _doDai = 5;

        public string ThongBaoBanDau { get; set; }

        public FormDangNhap()
        {
            Text = "QLPT – Quản trị nhà trọ";
            Font = Theme.F;
            ClientSize = new Size(1000, 600);
            MinimumSize = new Size(760, 520);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Nen;
            AutoScaleMode = AutoScaleMode.Dpi;

            // ---------- Cột trái: giới thiệu ----------
            var trai = new Panel { Dock = DockStyle.Left, Width = 420, BackColor = Theme.Sidebar, Padding = new Padding(40, 60, 30, 30) };
            var gioiThieu = new Label
            {
                Dock = DockStyle.Fill, ForeColor = Theme.SidebarChu, Font = new Font("Segoe UI", 10.5f), UseMnemonic = false,
                Text = "Hệ thống quản lý nhà trọ & thẻ thông minh\r\n\r\n" +
                       "•  Hợp đồng: ký, gia hạn, trả phòng một bước\r\n" +
                       "•  Phòng, người thuê, dịch vụ, hóa đơn, công nợ\r\n" +
                       "•  Thẻ thông minh RSA, ra vào, ví điện tử\r\n" +
                       "•  Tủ bưu kiện, đồ dùng chung, mã cửa\r\n" +
                       "•  Nhật ký đầy đủ, xuất báo cáo CSV\r\n\r\n" +
                       "Bảo mật: captcha · bắt tay RSA-2048 · JWT trong RAM · AES-256-GCM · chữ ký số từng dòng dữ liệu",
            };
            var ten = new Label { Dock = DockStyle.Top, Height = 56, Text = "QLPT", ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 26f) };
            var phu = new Label { Dock = DockStyle.Top, Height = 40, AutoEllipsis = true, Text = "Ứng dụng quản trị dành cho chủ trọ", ForeColor = Theme.SidebarChu, Font = new Font("Segoe UI", 11f) };
            trai.Controls.Add(gioiThieu);
            trai.Controls.Add(phu);
            trai.Controls.Add(ten);

            // ---------- Cột phải: biểu mẫu ----------
            var phai = new Panel { Dock = DockStyle.Fill, Padding = new Padding(60, 50, 60, 30) };
            var f = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, MaximumSize = new Size(420, 0), Width = 420 };
            Control Nhan(string t) => new Label { Text = t, AutoSize = true, ForeColor = Theme.ChuPhu, Margin = new Padding(0, 10, 0, 4) };
            f.Controls.Add(new Label { Text = "Đăng nhập", AutoSize = true, Font = new Font("Segoe UI Semibold", 20f), ForeColor = Theme.Chu });
            f.Controls.Add(new Label { Text = "Máy chủ: " + ApiClient.BaseUrl, AutoSize = true, ForeColor = Theme.ChuPhu, Margin = new Padding(0, 2, 0, 12) });
            f.Controls.Add(Nhan("Email"));
            _email.Width = 400; f.Controls.Add(_email);
            f.Controls.Add(Nhan("Mật khẩu"));
            var hangMk = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
            _mk.Width = 320;
            var hien = new CheckBox { Text = "Hiện", AutoSize = true, Margin = new Padding(10, 6, 0, 0) };
            hien.CheckedChanged += (_, _) => _mk.UseSystemPasswordChar = !hien.Checked;
            hangMk.Controls.Add(_mk); hangMk.Controls.Add(hien);
            f.Controls.Add(hangMk);
            f.Controls.Add(Nhan("Mã xác nhận (nhập các chữ số trong ảnh)"));
            var hangMa = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
            _ma.Width = 110;
            _anh.Size = new Size(160, 48); _anh.Margin = new Padding(8, 0, 6, 0);
            var doi = Theme.Nut("Đổi mã");
            doi.Click += async (_, _) => await TaiCaptchaAsync();
            hangMa.Controls.Add(_ma); hangMa.Controls.Add(_anh); hangMa.Controls.Add(doi);
            _ma.KeyPress += (_, e) => { if (!char.IsDigit(e.KeyChar) && !char.IsControl(e.KeyChar)) e.Handled = true; };
            f.Controls.Add(hangMa);
            _loi.Width = 400; _loi.Margin = new Padding(0, 10, 0, 0);
            f.Controls.Add(_loi);
            _nut.AutoSize = false; _nut.Size = new Size(400, 42); _nut.Margin = new Padding(0, 4, 0, 0);
            f.Controls.Add(_nut);
            f.Controls.Add(new Label
            {
                Text = "Người thuê dùng ứng dụng điện thoại / web. Đăng nhập sai 5 lần sẽ bị khóa 15 phút.",
                AutoSize = true, MaximumSize = new Size(400, 0), ForeColor = Theme.ChuPhu, Margin = new Padding(0, 14, 0, 0),
            });
            phai.Controls.Add(f);

            Controls.Add(phai);
            Controls.Add(trai);
            AcceptButton = _nut;
            _nut.Click += async (_, _) => await DangNhapAsync();
            Shown += async (_, _) =>
            {
                if (!string.IsNullOrEmpty(ThongBaoBanDau)) _loi.Text = ThongBaoBanDau;
                _email.Focus();
                await TaiCaptchaAsync();
            };
        }

        private async Task TaiCaptchaAsync()
        {
            _ma.Clear();
            try
            {
                var j = await ApiClient.GetAsync("/api/auth/captcha");
                _captchaId = j.S("captchaId");
                _doDai = (int)Math.Max(4, j.L("length"));
                var bytes = Convert.FromBase64String(j.S("image"));
                var cu = _anh.Image;
                using (var ms = new MemoryStream(bytes)) _anh.Image = Image.FromStream(ms);
                cu?.Dispose();
            }
            catch (Exception ex)
            {
                _captchaId = null;
                _loi.Text = ex.Message;
            }
        }

        private async Task DangNhapAsync()
        {
            _loi.Text = "";
            var email = _email.Text.Trim();
            if (email.Length == 0 || _mk.Text.Length == 0) { _loi.Text = "Vui lòng nhập email và mật khẩu."; return; }
            if (_captchaId == null || _ma.Text.Length != _doDai) { _loi.Text = "Vui lòng nhập đủ " + _doDai + " chữ số mã xác nhận."; _ma.Focus(); return; }
            _nut.Enabled = false; _nut.Text = "Đang đăng nhập…"; UseWaitCursor = true;
            try
            {
                var j = await ApiClient.PostAsync("/api/auth/login", new { email, password = _mk.Text, captchaId = _captchaId, captchaCode = _ma.Text });
                var role = j.S("role");
                if (role != "LANDLORD")
                {
                    _loi.Text = "Ứng dụng quản trị chỉ dành cho tài khoản chủ trọ. Người thuê vui lòng dùng ứng dụng điện thoại / web.";
                    await TaiCaptchaAsync();
                    return;
                }
                ApiClient.DatPhien(j.S("token"), j.S("email"), j.S("fullName"), role);
                _mk.Clear();
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                _loi.Text = ex.Message;
                await TaiCaptchaAsync(); // captcha chỉ dùng 1 lần
                _ma.Focus();
            }
            finally
            {
                if (!IsDisposed) { _nut.Enabled = true; _nut.Text = "Đăng nhập"; UseWaitCursor = false; }
            }
        }
    }
}

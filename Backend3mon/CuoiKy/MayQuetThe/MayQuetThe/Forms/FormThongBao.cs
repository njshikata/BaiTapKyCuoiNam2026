namespace MayQuetThe.Forms
{
    /// <summary>Thông báo nhanh giữa màn hình (xanh = cho phép, đỏ = từ chối), tự tắt sau 2 giây.</summary>
    public partial class FormThongBao : Form
    {
        public FormThongBao(string noiDung, bool ok)
        {
            InitializeComponent();
            GiaoDien.NgungTuDong(this);
            _ok = ok;
            DoubleBuffered = true;
            BackColor = Color.White;
            ClientSize = new Size(540, 112);
            Padding = new Padding(92, 38, 24, 14);
            lblNoiDung.Text = GiaoDien.BoTrangTri(noiDung);
            lblNoiDung.Font = Mau.F(11);
            lblNoiDung.ForeColor = Mau.Chu;
            lblNoiDung.BackColor = Color.White;
            lblNoiDung.Padding = Padding.Empty;
            lblNoiDung.TextAlign = ContentAlignment.TopLeft;
            lblNoiDung.UseMnemonic = false;
            lblNoiDung.AutoEllipsis = true;
            Paint += VeKhung;
            Click += (_, _) => Close();
        }

        private readonly bool _ok;

        /// <summary>Thẻ thông báo: vạch màu bên trái, biểu tượng tròn, tiêu đề Cho phép / Từ chối.</summary>
        private void VeKhung(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var mau = _ok ? Mau.Thanh : Mau.Loi;
            using (var b = new SolidBrush(mau)) g.FillRectangle(b, 0, 0, 6, Height);
            var o = new RectangleF(26, (Height - 48) / 2f, 48, 48);
            using (var b = new SolidBrush(Mau.Pha(mau, 30))) g.FillEllipse(b, o);
            using (var f = Mau.Icon(18))
                TextRenderer.DrawText(g, _ok ? Mau.IcDung : Mau.IcSai, f, Rectangle.Round(o), mau, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            using (var f = Mau.FDam(13)) TextRenderer.DrawText(g, _ok ? "Thành công" : "Không thực hiện được", f, new Point(90, 10), mau);
            using var pen = new Pen(Mau.Vien);
            g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }

        public static void Hien(Form owner, string noiDung, bool ok)
        {
            var f = new FormThongBao(noiDung, ok);
            f.Show(); // không owner: màn kia đóng thì thông báo vẫn hiện hết 2 giây
            f.Location = new Point(owner.Left + (owner.Width - f.Width) / 2, owner.Top + (owner.Height - f.Height) / 2);
        }

        private void tmrDong_Tick(object sender, EventArgs e) => Close();

        private void lblNoiDung_Click(object sender, EventArgs e) => Close();
    }
}

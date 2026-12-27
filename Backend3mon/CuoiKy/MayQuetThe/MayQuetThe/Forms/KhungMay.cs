using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace MayQuetThe.Forms
{
    /// <summary>
    /// BỘ GIAO DIỆN MÁY QUẸT THẺ: thanh đầu (trạm, kết nối, đồng hồ), thanh 3 bước, hình thẻ vẽ tay,
    /// ô chấm PIN, nút bo góc, ô chức năng có biểu tượng. Chỉ lo phần hiển thị – mọi logic thẻ / PIN / chip giữ nguyên.
    /// </summary>
    internal static class Mau
    {
        public static readonly Color Nen = Color.FromArgb(242, 244, 247);
        public static readonly Color Khung = Color.White;
        public static readonly Color Vien = Color.FromArgb(221, 225, 231);
        public static readonly Color Than = Color.FromArgb(21, 42, 72);           // xanh than đậm (thanh đầu, thẻ)
        public static readonly Color Chinh = Color.FromArgb(31, 58, 95);
        public static readonly Color ChinhSang = Color.FromArgb(45, 82, 130);
        public static readonly Color Chu = Color.FromArgb(25, 32, 45);
        public static readonly Color ChuPhu = Color.FromArgb(104, 112, 125);
        public static readonly Color ChuMo = Color.FromArgb(160, 166, 176);
        public static readonly Color Thanh = Color.FromArgb(22, 128, 82);
        public static readonly Color Loi = Color.FromArgb(185, 38, 28);
        public static readonly Color CanhBao = Color.FromArgb(181, 106, 10);
        public static readonly Color ThongTin = Color.FromArgb(37, 99, 160);
        public static readonly Color Tim = Color.FromArgb(94, 72, 160);

        public static readonly string FontIcon =
            new InstalledFontCollection().Families.Any(f => f.Name == "Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";

        public static Font F(float co, FontStyle k = FontStyle.Regular) => new("Segoe UI", co, k);
        public static Font FDam(float co) => new("Segoe UI Semibold", co);
        public static Font Icon(float co) => new(FontIcon, co);

        public static Color Pha(Color c, int alpha) => Color.FromArgb(alpha, c);
        public static Color Toi(Color c, double k) => Color.FromArgb(c.A, (int)(c.R * (1 - k)), (int)(c.G * (1 - k)), (int)(c.B * (1 - k)));
        public static Color Sang(Color c, double k) => Color.FromArgb(c.A, c.R + (int)((255 - c.R) * k), c.G + (int)((255 - c.G) * k), c.B + (int)((255 - c.B) * k));

        public static GraphicsPath Bo(RectangleF r, float ban)
        {
            var p = new GraphicsPath();
            float d = Math.Min(ban * 2, Math.Min(r.Width, r.Height));
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        /// <summary>Bật vẽ đệm đôi cho control có sẵn (Button, Panel…) – hết nháy khi vẽ lại.</summary>
        public static void ChongNhay(Control c)
        {
            typeof(Control).GetMethod("SetStyle", BindingFlags.NonPublic | BindingFlags.Instance)!
                .Invoke(c, new object[] { ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true });
        }

        public static Color NenCha(Control c)
        {
            for (var x = c.Parent; x != null; x = x.Parent)
                if (x.BackColor.A == 255) return x.BackColor;
            return Nen;
        }

        // Mã biểu tượng (Segoe MDL2 Assets / Segoe Fluent Icons)
        public const string IcThe = "\uE8C7", IcNha = "\uE80F", IcHop = "\uE7B8", IcMuon = "\uE896", IcTra = "\uE7A7",
            IcKhoa = "\uE72E", IcMoKhoa = "\uE785", IcKey = "\uE8D7", IcTien = "\uE825", IcRut = "\uE7E8", IcXoa = "\uE750",
            IcDung = "\uE73E", IcSai = "\uE711", IcCanhBao = "\uE7BA", IcThongTin = "\uE946", IcKhien = "\uEA18",
            IcChip = "\uE950", IcNguoi = "\uE77B", IcDongHo = "\uE121", IcMang = "\uE968", IcMuiTen = "\uE76C";
    }

    // =====================================================================================================
    // THANH ĐẦU: logo + tên trạm | trạng thái kết nối + đồng hồ
    // =====================================================================================================
    internal sealed class ThanhDau : Control
    {
        private readonly System.Windows.Forms.Timer _dongHo = new() { Interval = 1000 };
        private string _tt = "Đang kết nối…";
        private Color _mauTt = Mau.CanhBao;
        public string TieuDe { get; set; } = "Máy quẹt thẻ thông minh";
        public string Phu { get; set; } = "";

        public ThanhDau()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Dock = DockStyle.Top;
            Height = 66;
            _dongHo.Tick += (_, _) => Invalidate();
            _dongHo.Start();
            Disposed += (_, _) => _dongHo.Dispose();
        }

        public void TrangThai(string text, Color mau)
        {
            if (_tt == text && _mauTt == mau) return;
            _tt = text; _mauTt = mau; Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Mau.Than);
            // logo
            var logo = new RectangleF(20, (Height - 38) / 2f, 38, 38);
            using (var p = Mau.Bo(logo, 9)) using (var b = new SolidBrush(Color.FromArgb(40, 255, 255, 255))) g.FillPath(b, p);
            using (var f = Mau.Icon(17)) TextRenderer.DrawText(g, Mau.IcThe, f, Rectangle.Round(logo), Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            using (var f = Mau.FDam(13)) TextRenderer.DrawText(g, TieuDe, f, new Point(70, 12), Color.White);
            using (var f = Mau.F(9)) TextRenderer.DrawText(g, Phu, f, new Point(71, 37), Color.FromArgb(170, 188, 212));

            // đồng hồ
            var now = DateTime.Now;
            using var fGio = Mau.FDam(15);
            using var fNgay = Mau.F(8.5f);
            string gio = now.ToString("HH:mm"), ngay = now.ToString("dd/MM/yyyy");
            int wGio = TextRenderer.MeasureText(gio, fGio).Width, wNgay = TextRenderer.MeasureText(ngay, fNgay).Width;
            int wDh = Math.Max(wGio, wNgay);
            int xDh = Width - 20 - wDh;
            TextRenderer.DrawText(g, gio, fGio, new Point(xDh + wDh - wGio, 9), Color.White);
            TextRenderer.DrawText(g, ngay, fNgay, new Point(xDh + wDh - wNgay, 38), Color.FromArgb(170, 188, 212));

            // trạng thái kết nối (viên thuốc)
            using var fTt = Mau.F(9);
            int wTt = TextRenderer.MeasureText(_tt, fTt).Width;
            var vien = new RectangleF(xDh - 24 - (wTt + 34), (Height - 28) / 2f, wTt + 34, 28);
            using (var p = Mau.Bo(vien, 14))
            {
                using (var b = new SolidBrush(Color.FromArgb(30, 255, 255, 255))) g.FillPath(b, p);
                using (var pen = new Pen(Color.FromArgb(60, 255, 255, 255))) g.DrawPath(pen, p);
            }
            using (var b = new SolidBrush(Mau.Sang(_mauTt, 0.25))) g.FillEllipse(b, vien.X + 12, vien.Y + 10, 8, 8);
            TextRenderer.DrawText(g, _tt, fTt, new Point((int)vien.X + 25, (int)vien.Y + 5), Color.White);
        }
    }

    // =====================================================================================================
    // THANH BƯỚC: 1 Cắm thẻ → 2 Xác thực PIN → 3 Giao dịch
    // =====================================================================================================
    internal sealed class ThanhBuoc : Control
    {
        private static readonly string[] Ten = { "Cắm thẻ", "Xác thực PIN", "Giao dịch" };
        private int _buoc = 1;

        public int Buoc
        {
            get => _buoc;
            set { if (_buoc != value) { _buoc = Math.Clamp(value, 1, 3); Invalidate(); } }
        }

        public ThanhBuoc()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Dock = DockStyle.Top;
            Height = 58;
            BackColor = Mau.Khung;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            using (var p = new Pen(Mau.Vien)) g.DrawLine(p, 0, Height - 1, Width, Height - 1);
            int dai = Math.Min(Width - 80, 760);
            int x0 = (Width - dai) / 2, cy = Height / 2;
            using var fSo = Mau.FDam(10);
            using var fTen = Mau.F(10);
            using var fTenDam = Mau.FDam(10);
            float buocW = dai / 3f;
            for (int i = 0; i < 3; i++)
            {
                int so = i + 1;
                bool xong = so < _buoc, dang = so == _buoc;
                float cx = x0 + buocW * i + 14;
                // đường nối sang bước sau
                if (i < 2)
                {
                    var tenW = TextRenderer.MeasureText(Ten[i], dang ? fTenDam : fTen).Width;
                    float a = cx + 22 + tenW + 14, b = x0 + buocW * (i + 1) + 14 - 22;
                    if (b > a)
                        using (var p = new Pen(xong ? Mau.Thanh : Mau.Vien, 2)) g.DrawLine(p, a, cy, b, cy);
                }
                var o = new RectangleF(cx - 14, cy - 14, 28, 28);
                if (xong)
                {
                    using var b = new SolidBrush(Mau.Thanh); g.FillEllipse(b, o);
                    using var f = Mau.Icon(10);
                    TextRenderer.DrawText(g, Mau.IcDung, f, Rectangle.Round(o), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                else if (dang)
                {
                    using (var vong = new SolidBrush(Mau.Pha(Mau.Chinh, 35))) g.FillEllipse(vong, RectangleF.Inflate(o, 4, 4));
                    using var b = new SolidBrush(Mau.Chinh); g.FillEllipse(b, o);
                    TextRenderer.DrawText(g, so.ToString(), fSo, Rectangle.Round(o), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                else
                {
                    using var b = new SolidBrush(Mau.Khung); g.FillEllipse(b, o);
                    using var p = new Pen(Mau.Vien, 1.5f); g.DrawEllipse(p, o);
                    TextRenderer.DrawText(g, so.ToString(), fSo, Rectangle.Round(o), Mau.ChuMo, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                TextRenderer.DrawText(g, Ten[i], dang ? fTenDam : fTen, new Point((int)cx + 22, cy - 10),
                    dang ? Mau.Chu : xong ? Mau.Thanh : Mau.ChuMo);
            }
        }
    }

    // =====================================================================================================
    // HÌNH THẺ: vẽ thẻ cư dân (chip, sóng không tiếp xúc, mã thẻ) đặt trên khe đầu đọc, có đèn trạng thái.
    // =====================================================================================================
    internal enum CheDoThe { Cho, CoThe, Trang, Khoa }

    internal sealed class HinhThe : Control
    {
        private readonly System.Windows.Forms.Timer _hoatHinh = new() { Interval = 40 };
        private CheDoThe _cheDo = CheDoThe.Cho;
        private float _pha;
        public string Uid { get; set; } = "";
        public string Dong1 { get; set; } = "";
        public string NhanTrangThai { get; set; } = "";

        public CheDoThe CheDo
        {
            get => _cheDo;
            set { _cheDo = value; CapNhatHoatHinh(); Invalidate(); }
        }

        public HinhThe()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
                     | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            _hoatHinh.Tick += (_, _) => { _pha += 0.06f; Invalidate(); };
            VisibleChanged += (_, _) => CapNhatHoatHinh();
            Disposed += (_, _) => _hoatHinh.Dispose();
        }

        private void CapNhatHoatHinh()
        {
            bool chay = _cheDo == CheDoThe.Cho && Visible && !IsDisposed;
            if (chay && !_hoatHinh.Enabled) _hoatHinh.Start();
            if (!chay && _hoatHinh.Enabled) _hoatHinh.Stop();
        }

        public void Dat(CheDoThe cheDo, string uid, string dong1, string nhan)
        {
            Uid = uid ?? ""; Dong1 = dong1 ?? ""; NhanTrangThai = nhan ?? "";
            CheDo = cheDo;
        }

        private static string NhomUid(string uid)
        {
            if (string.IsNullOrEmpty(uid)) return "";
            var s = uid.ToUpperInvariant();
            // UID dạng "00555627122026-QLPT-18E3E356-0111E66B" (37 ký tự) tràn mép thẻ, bị cắt thành "…26-Q LPT-":
            // in phần định danh riêng (2 khối hex cuối) như số thẻ ngân hàng – UID đầy đủ có ở thanh tiêu đề.
            var khoi = s.Split('-');
            if (khoi.Length >= 3) s = khoi[^2] + khoi[^1];
            return string.Join(" ", Enumerable.Range(0, (s.Length + 3) / 4).Select(i => s.Substring(i * 4, Math.Min(4, s.Length - i * 4))));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(BackColor.A == 255 ? BackColor : Mau.NenCha(this));

            // khe đầu đọc ở dưới
            float slotW = Math.Min(Width - 40, 430), slotH = 22;
            var slot = new RectangleF((Width - slotW) / 2, Height - slotH - 6, slotW, slotH);
            float maxCardW = Math.Min(slotW - 50, (slot.Y - 20) * 1.586f);
            float cw = Math.Max(120, maxCardW), ch = cw / 1.586f;
            float bob = _cheDo == CheDoThe.Cho ? (float)(Math.Sin(_pha) * 6) : 0;
            var the = new RectangleF((Width - cw) / 2, slot.Y - ch + 8 + bob - (_cheDo == CheDoThe.Cho ? 22 : 0), cw, ch);

            // bóng
            if (_cheDo != CheDoThe.Cho)
                using (var p = Mau.Bo(new RectangleF(the.X + 4, the.Y + 8, the.Width, the.Height), 14))
                using (var b = new SolidBrush(Color.FromArgb(28, 0, 0, 0))) g.FillPath(b, p);

            switch (_cheDo)
            {
                case CheDoThe.Cho: VeCho(g, the); break;
                case CheDoThe.Trang: VeTrang(g, the); break;
                default: VeThe(g, the, _cheDo == CheDoThe.Khoa); break;
            }

            // khe: thân máy + rãnh + đèn
            using (var p = Mau.Bo(slot, 8)) using (var b = new SolidBrush(Color.FromArgb(46, 52, 64))) g.FillPath(b, p);
            using (var b = new SolidBrush(Color.FromArgb(20, 24, 31))) g.FillRectangle(b, slot.X + 30, slot.Y + 7, slot.Width - 60, 5);
            Color den = _cheDo switch
            {
                CheDoThe.CoThe => Color.FromArgb(52, 211, 153),
                CheDoThe.Khoa => Color.FromArgb(248, 113, 113),
                CheDoThe.Trang => Color.FromArgb(251, 191, 36),
                _ => (int)(_pha * 3) % 2 == 0 ? Color.FromArgb(251, 191, 36) : Color.FromArgb(120, 100, 60),
            };
            using (var b = new SolidBrush(Mau.Pha(den, 70))) g.FillEllipse(b, slot.Right - 22, slot.Y + 5, 12, 12);
            using (var b = new SolidBrush(den)) g.FillEllipse(b, slot.Right - 19, slot.Y + 8, 6, 6);
        }

        private void VeCho(Graphics g, RectangleF r)
        {
            using (var p = Mau.Bo(r, 14))
            {
                using (var b = new SolidBrush(Color.FromArgb(250, 251, 253))) g.FillPath(b, p);
                using var pen = new Pen(Color.FromArgb(176, 186, 200), 2) { DashStyle = DashStyle.Dash };
                g.DrawPath(pen, p);
            }
            using (var f = Mau.Icon(r.Height / 4.2f))
                TextRenderer.DrawText(g, Mau.IcThe, f, new Rectangle((int)r.X, (int)(r.Y + r.Height * 0.16f), (int)r.Width, (int)(r.Height * 0.4f)),
                    Color.FromArgb(150, 162, 178), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            using (var f = Mau.FDam(12))
                TextRenderer.DrawText(g, "Đưa thẻ vào khe đọc", f, new Rectangle((int)r.X, (int)(r.Y + r.Height * 0.58f), (int)r.Width, 26),
                    Mau.ChuPhu, TextFormatFlags.HorizontalCenter);
            // mũi tên chỉ xuống khe
            float ax = r.X + r.Width / 2, ay = r.Bottom + 6 + (float)(Math.Sin(_pha * 1.6) + 1) * 3;
            using var b2 = new SolidBrush(Color.FromArgb(150, 162, 178));
            g.FillPolygon(b2, new[] { new PointF(ax - 9, ay), new PointF(ax + 9, ay), new PointF(ax, ay + 9) });
        }

        private void VeTrang(Graphics g, RectangleF r)
        {
            using (var p = Mau.Bo(r, 14))
            {
                using (var b = new SolidBrush(Color.White)) g.FillPath(b, p);
                using var pen = new Pen(Mau.Vien, 1.5f); g.DrawPath(pen, p);
            }
            VeChip(g, r, Color.FromArgb(214, 196, 150));
            using (var f = Mau.FDam(r.Height / 11)) TextRenderer.DrawText(g, "THẺ TRẮNG", f, new Point((int)(r.X + r.Width * 0.07f), (int)(r.Y + r.Height * 0.08f)), Mau.ChuPhu);
            using (var f = new Font("Consolas", r.Height / 12, FontStyle.Bold))
                TextRenderer.DrawText(g, NhomUid(Uid), f, new Point((int)(r.X + r.Width * 0.07f), (int)(r.Y + r.Height * 0.62f)), Mau.Chu);
            using (var f = Mau.F(r.Height / 17)) TextRenderer.DrawText(g, "Chưa cấp cho người thuê", f, new Point((int)(r.X + r.Width * 0.07f), (int)(r.Y + r.Height * 0.80f)), Mau.ChuPhu);
        }

        private void VeThe(Graphics g, RectangleF r, bool khoa)
        {
            Color nen = khoa ? Color.FromArgb(70, 76, 88) : Mau.Than;
            using (var p = Mau.Bo(r, 14))
            {
                using (var b = new LinearGradientBrush(r, Mau.Sang(nen, 0.12), nen, 35f)) g.FillPath(b, p);
                // dải sáng chéo nhẹ tạo chiều sâu
                var cu = g.Clip;
                g.SetClip(p);
                using (var b = new SolidBrush(Color.FromArgb(16, 255, 255, 255)))
                    g.FillEllipse(b, r.X + r.Width * 0.45f, r.Y - r.Height * 0.6f, r.Width * 0.9f, r.Height * 1.5f);
                g.Clip = cu;
            }
            float px = r.X + r.Width * 0.07f;
            using (var f = Mau.FDam(r.Height / 10.5f)) TextRenderer.DrawText(g, "QLPT", f, new Point((int)px, (int)(r.Y + r.Height * 0.07f)), Color.White);
            using (var f = Mau.F(r.Height / 20)) TextRenderer.DrawText(g, "THẺ CƯ DÂN THÔNG MINH", f, new Point((int)px + 1, (int)(r.Y + r.Height * 0.25f)), Color.FromArgb(175, 192, 215));
            // sóng không tiếp xúc
            using (var pen = new Pen(Color.FromArgb(150, 255, 255, 255), Math.Max(1.5f, r.Height / 90)))
            {
                float cx = r.Right - r.Width * 0.1f, cy = r.Y + r.Height * 0.17f;
                for (int i = 1; i <= 3; i++)
                {
                    float rr = r.Height * 0.035f * i;
                    g.DrawArc(pen, cx - rr, cy - rr, rr * 2, rr * 2, -50, 100);
                }
            }
            VeChip(g, r, Color.FromArgb(214, 190, 128));
            using (var f = new Font("Consolas", r.Height / 11.5f, FontStyle.Bold))
                TextRenderer.DrawText(g, NhomUid(Uid), f, new Point((int)px, (int)(r.Y + r.Height * 0.59f)), Color.White);
            float xBadge = r.Right - r.Width * 0.06f;
            if (!string.IsNullOrEmpty(NhanTrangThai))
            {
                using var f = Mau.FDam(r.Height / 19);
                var sz = TextRenderer.MeasureText(NhanTrangThai, f);
                var o = new RectangleF(r.Right - r.Width * 0.06f - sz.Width - 16, r.Y + r.Height * 0.79f, sz.Width + 16, sz.Height + 4);
                xBadge = o.X;
                Color mb = khoa ? Mau.Loi : Mau.Thanh;
                using (var p = Mau.Bo(o, o.Height / 2)) using (var b = new SolidBrush(mb)) g.FillPath(b, p);
                TextRenderer.DrawText(g, NhanTrangThai, f, Rectangle.Round(o), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            using (var f = Mau.F(r.Height / 19))
                TextRenderer.DrawText(g, Dong1.ToUpperInvariant(), f, new Rectangle((int)px, (int)(r.Y + r.Height * 0.80f), (int)(xBadge - px - 8), (int)(r.Height * 0.12f)),
                    Color.FromArgb(200, 212, 228), TextFormatFlags.EndEllipsis);
            if (khoa)
                using (var f = Mau.Icon(r.Height / 7))
                    TextRenderer.DrawText(g, Mau.IcKhoa, f, new Point((int)(r.Right - r.Width * 0.2f), (int)(r.Y + r.Height * 0.40f)), Color.FromArgb(252, 165, 165));
        }

        private static void VeChip(Graphics g, RectangleF r, Color mau)
        {
            var c = new RectangleF(r.X + r.Width * 0.07f, r.Y + r.Height * 0.39f, r.Width * 0.12f, r.Height * 0.16f);
            using (var p = Mau.Bo(c, c.Height * 0.18f))
            {
                using (var b = new LinearGradientBrush(c, Mau.Sang(mau, 0.3), mau, 60f)) g.FillPath(b, p);
                using var pen = new Pen(Mau.Toi(mau, 0.3), 1f);
                g.DrawPath(pen, p);
                g.DrawLine(pen, c.X, c.Y + c.Height / 3, c.Right, c.Y + c.Height / 3);
                g.DrawLine(pen, c.X, c.Y + c.Height * 2 / 3, c.Right, c.Y + c.Height * 2 / 3);
                g.DrawLine(pen, c.X + c.Width / 2, c.Y, c.X + c.Width / 2, c.Bottom);
            }
        }
    }

    // =====================================================================================================
    // Ô CHẤM PIN: hiển thị số chữ số đã nhập (không bao giờ hiện số), gắn với TextBox ẩn nhận bàn phím.
    // =====================================================================================================
    internal sealed class ODauPin : Control
    {
        private readonly TextBox _nguon;

        public ODauPin(TextBox nguon)
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            _nguon = nguon;
            Height = 64;
            Cursor = Cursors.IBeam;
            nguon.TextChanged += (_, _) => Invalidate();
            nguon.GotFocus += (_, _) => Invalidate();
            nguon.LostFocus += (_, _) => Invalidate();
            Click += (_, _) => nguon.Focus();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Mau.NenCha(this));
            var r = new RectangleF(1, 1, Width - 3, Height - 3);
            bool focus = _nguon.Focused;
            using (var p = Mau.Bo(r, 10))
            {
                using (var b = new SolidBrush(Color.FromArgb(248, 250, 252))) g.FillPath(b, p);
                using var pen = new Pen(focus ? Mau.ChinhSang : Mau.Vien, focus ? 2f : 1.5f);
                g.DrawPath(pen, p);
            }
            int max = Math.Max(4, _nguon.MaxLength > 0 ? Math.Min(_nguon.MaxLength, 8) : 8);
            int n = _nguon.TextLength;
            float d = 16, k = 16, tong = max * d + (max - 1) * k;
            float x = (Width - tong) / 2, y = (Height - d) / 2;
            for (int i = 0; i < max; i++)
            {
                var o = new RectangleF(x + i * (d + k), y, d, d);
                if (i < n)
                {
                    using var b = new SolidBrush(Mau.Chinh); g.FillEllipse(b, o);
                }
                else
                {
                    using var pen = new Pen(i < 4 ? Color.FromArgb(170, 180, 194) : Color.FromArgb(214, 219, 226), 1.6f);
                    g.DrawEllipse(pen, o);
                }
            }
        }
    }

    // =====================================================================================================
    // NÚT VẼ LẠI: bo góc, có trạng thái rê chuột / nhấn / vô hiệu, kèm biểu tượng.
    // =====================================================================================================
    internal enum KieuNut { Chinh, Phu, NguyHiem, Phim, Lien, Thanh }

    internal static class VeNut
    {
        private sealed class TT
        {
            public bool Tren, Nhan;
            public KieuNut Kieu;
            public string Icon;
            // ô chức năng
            public bool LaO;
            public string TieuDe, MoTa;
            public Color MauO;
            /// <summary>Lý do ô bị tắt (VD offline chưa ủy quyền). null = tắt tạm (đang xử lý / có hộp thoại) => vẫn hiện mô tả.</summary>
            public string LyDoTat;
        }

        private static readonly ConditionalWeakTable<Button, TT> Bang = new();

        public static void Ap(Button b, KieuNut kieu, string icon = null)
        {
            var tt = Gan(b);
            tt.Kieu = kieu;
            tt.Icon = icon;
            b.Invalidate();
        }

        /// <summary>Biến nút thành Ô CHỨC NĂNG lớn: biểu tượng tròn + tiêu đề + mô tả.</summary>
        public static void O(Button b, string icon, string tieuDe, string moTa, Color mau)
        {
            var tt = Gan(b);
            tt.LaO = true; tt.Icon = icon; tt.TieuDe = tieuDe; tt.MoTa = moTa; tt.MauO = mau;
            b.Invalidate();
        }

        /// <summary>Ghi lý do ô chức năng bị tắt; null khi chỉ tắt tạm lúc đang xử lý.</summary>
        public static void LyDoTat(Button b, string lyDo)
        {
            if (!Bang.TryGetValue(b, out var tt) || tt.LyDoTat == lyDo) return;
            tt.LyDoTat = lyDo;
            b.Invalidate();
        }

        private static TT Gan(Button b)
        {
            if (Bang.TryGetValue(b, out var tt)) return tt;
            tt = new TT();
            Bang.Add(b, tt);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = Color.Transparent;
            b.FlatAppearance.MouseDownBackColor = Color.Transparent;
            b.UseVisualStyleBackColor = false;
            b.Cursor = Cursors.Hand;
            Mau.ChongNhay(b);
            b.MouseEnter += (_, _) => { tt.Tren = true; b.Invalidate(); };
            b.MouseLeave += (_, _) => { tt.Tren = false; tt.Nhan = false; b.Invalidate(); };
            b.MouseDown += (_, _) => { tt.Nhan = true; b.Invalidate(); };
            b.MouseUp += (_, _) => { tt.Nhan = false; b.Invalidate(); };
            b.EnabledChanged += (_, _) => b.Invalidate();
            b.TextChanged += (_, _) => b.Invalidate();
            b.GotFocus += (_, _) => b.Invalidate();
            b.LostFocus += (_, _) => b.Invalidate();
            b.Paint += Ve;
            return tt;
        }

        private static void Ve(object s, PaintEventArgs e)
        {
            var b = (Button)s;
            if (!Bang.TryGetValue(b, out var tt)) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Mau.NenCha(b));
            if (tt.LaO) { VeO(g, b, tt); return; }

            var r = new RectangleF(0.5f, 0.5f, b.Width - 1.5f, b.Height - 1.5f);
            bool bat = b.Enabled;
            Color nen, vien, chu;
            switch (tt.Kieu)
            {
                case KieuNut.Chinh:
                case KieuNut.Thanh:
                    var goc = tt.Kieu == KieuNut.Thanh ? Mau.Thanh : Mau.Chinh;
                    nen = !bat ? Color.FromArgb(203, 209, 218) : tt.Nhan ? Mau.Toi(goc, 0.15) : tt.Tren ? Mau.Sang(goc, 0.12) : goc;
                    vien = nen; chu = Color.White;
                    break;
                case KieuNut.NguyHiem:
                    nen = !bat ? Color.FromArgb(246, 247, 249) : tt.Nhan ? Color.FromArgb(250, 220, 217) : tt.Tren ? Color.FromArgb(253, 236, 234) : Color.White;
                    vien = bat ? Mau.Pha(Mau.Loi, 160) : Mau.Vien; chu = bat ? Mau.Loi : Mau.ChuMo;
                    break;
                case KieuNut.Lien:
                    nen = Mau.NenCha(b); vien = nen; chu = bat ? (tt.Tren ? Mau.ChinhSang : Mau.Chinh) : Mau.ChuMo;
                    break;
                case KieuNut.Phim:
                    nen = !bat ? Color.FromArgb(246, 247, 249) : tt.Nhan ? Color.FromArgb(226, 233, 243) : tt.Tren ? Color.FromArgb(244, 247, 251) : Color.White;
                    vien = tt.Tren && bat ? Color.FromArgb(180, 192, 210) : Mau.Vien; chu = bat ? Mau.Chu : Mau.ChuMo;
                    break;
                default:
                    nen = !bat ? Color.FromArgb(246, 247, 249) : tt.Nhan ? Color.FromArgb(232, 237, 244) : tt.Tren ? Color.FromArgb(244, 247, 251) : Color.White;
                    vien = tt.Tren && bat ? Mau.ChinhSang : Mau.Vien; chu = bat ? Mau.Chu : Mau.ChuMo;
                    break;
            }
            float ban = tt.Kieu == KieuNut.Phim ? 10 : 7;
            if (tt.Kieu == KieuNut.Phim && bat)
                using (var p = Mau.Bo(new RectangleF(r.X, r.Y + 2, r.Width, r.Height), ban))
                using (var sb = new SolidBrush(Color.FromArgb(18, 0, 0, 0))) g.FillPath(sb, p);
            using (var p = Mau.Bo(tt.Kieu == KieuNut.Phim ? new RectangleF(r.X, r.Y, r.Width, r.Height - 2) : r, ban))
            {
                using (var br = new SolidBrush(nen)) g.FillPath(br, p);
                if (tt.Kieu != KieuNut.Lien) using (var pen = new Pen(vien, 1f)) g.DrawPath(pen, p);
            }
            if (b.Focused && bat && tt.Kieu != KieuNut.Lien && b.FindForm()?.ContainsFocus == true && tt.Kieu != KieuNut.Phim)
                using (var p = Mau.Bo(RectangleF.Inflate(r, -3, -3), ban - 2))
                using (var pen = new Pen(Mau.Pha(tt.Kieu is KieuNut.Chinh or KieuNut.Thanh ? Color.White : Mau.ChinhSang, 120), 1.5f) { DashStyle = DashStyle.Dot })
                    g.DrawPath(pen, p);

            string text = GiaoDien.BoTrangTri(b.Text ?? "");
            var font = b.Font;
            var vung = new Rectangle(0, 0, b.Width, b.Height - (tt.Kieu == KieuNut.Phim ? 2 : 0));
            if (string.IsNullOrEmpty(tt.Icon))
            {
                var fl = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak;
                if (tt.Kieu == KieuNut.Lien && tt.Tren) using (var fu = new Font(font, font.Style | FontStyle.Underline)) TextRenderer.DrawText(g, text, fu, vung, chu, fl);
                else TextRenderer.DrawText(g, text, font, vung, chu, fl);
                return;
            }
            using var fi = Mau.Icon(Math.Max(10, font.Size * 0.95f));
            var si = TextRenderer.MeasureText(g, tt.Icon, fi, Size.Empty, TextFormatFlags.NoPadding);
            var st = string.IsNullOrEmpty(text) ? Size.Empty : TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.NoPadding);
            int khoang = st.IsEmpty ? 0 : 8;
            int x = (vung.Width - (si.Width + khoang + st.Width)) / 2;
            TextRenderer.DrawText(g, tt.Icon, fi, new Rectangle(x, 0, si.Width, vung.Height), chu, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            if (!st.IsEmpty)
                TextRenderer.DrawText(g, text, font, new Rectangle(x + si.Width + khoang, 0, st.Width + 2, vung.Height), chu, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        private static void VeO(Graphics g, Button b, TT tt)
        {
            bool bat = b.Enabled;
            var r = new RectangleF(0.5f, 0.5f, b.Width - 1.5f, b.Height - 1.5f);
            Color nen = !bat ? Color.FromArgb(247, 248, 250) : tt.Nhan ? Mau.Sang(tt.MauO, 0.88) : tt.Tren ? Mau.Sang(tt.MauO, 0.94) : Color.White;
            using (var p = Mau.Bo(r, 12))
            {
                using (var br = new SolidBrush(nen)) g.FillPath(br, p);
                using var pen = new Pen(bat && tt.Tren ? Mau.Pha(tt.MauO, 170) : Mau.Vien, bat && tt.Tren ? 1.5f : 1f);
                g.DrawPath(pen, p);
            }
            Color mau = bat ? tt.MauO : Mau.ChuMo;
            int pad = 18;
            var vong = new RectangleF(pad, pad, 46, 46);
            using (var br = new SolidBrush(Mau.Pha(mau, bat ? 26 : 18))) g.FillEllipse(br, vong);
            using (var fi = Mau.Icon(18))
                TextRenderer.DrawText(g, tt.Icon, fi, Rectangle.Round(vong), mau, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            using (var ft = Mau.FDam(12.5f))
                TextRenderer.DrawText(g, tt.TieuDe, ft, new Rectangle(pad, pad + 58, b.Width - pad * 2, 26), bat ? Mau.Chu : Mau.ChuMo, TextFormatFlags.EndEllipsis);
            using (var fm = Mau.F(9.25f))
                // Trước đây ô tắt nào cũng ghi "offline – chưa được ủy quyền", kể cả khi đang trực tuyến mà chỉ tạm tắt
                // lúc mở hộp thoại / đang xử lý giao dịch => người thuê tưởng mất mạng.
                TextRenderer.DrawText(g, bat || tt.LyDoTat == null ? tt.MoTa : tt.LyDoTat, fm,
                    new Rectangle(pad, pad + 86, b.Width - pad * 2, b.Height - pad - 86 - 8), Mau.ChuPhu, TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
            if (bat)
                using (var fi = Mau.Icon(11))
                    TextRenderer.DrawText(g, Mau.IcMuiTen, fi, new Point(b.Width - pad - 14, pad + 16), tt.Tren ? tt.MauO : Mau.ChuMo);
        }
    }

    // =====================================================================================================
    // Các khối dựng giao diện dùng chung
    // =====================================================================================================
    internal static class Dung
    {
        /// <summary>Khung trắng bo góc có viền (vẽ), đệm trong.</summary>
        public static Panel The(Padding? dem = null)
        {
            var p = new Panel { BackColor = Mau.Nen, Padding = dem ?? new Padding(22, 18, 22, 18) };
            Mau.ChongNhay(p);
            p.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var r = new RectangleF(0.5f, 0.5f, p.Width - 1.5f, p.Height - 1.5f);
                using var path = Mau.Bo(r, 12);
                using (var b = new SolidBrush(Mau.Khung)) e.Graphics.FillPath(b, path);
                using var pen = new Pen(Mau.Vien);
                e.Graphics.DrawPath(pen, path);
            };
            p.Resize += (_, _) => p.Invalidate();
            p.ControlAdded += (_, e) => { if (e.Control is Label or CheckBox or RadioButton) e.Control.BackColor = Mau.Khung; };
            return p;
        }

        /// <summary>Thanh dưới: nền trắng, viền trên.</summary>
        public static Panel ThanhDuoi(int cao = 72)
        {
            var p = new Panel { Dock = DockStyle.Bottom, Height = cao, BackColor = Mau.Khung, Padding = new Padding(24, 14, 24, 14) };
            p.Paint += (_, e) => { using var pen = new Pen(Mau.Vien); e.Graphics.DrawLine(pen, 0, 0, p.Width, 0); };
            return p;
        }

        public static Label Nhan(string text, Font f, Color mau, DockStyle dock = DockStyle.Top, int cao = 0) => new()
        {
            Text = text, Font = f, ForeColor = mau, Dock = dock, AutoSize = cao == 0 && dock == DockStyle.None,
            Height = cao > 0 ? cao : f.Height + 6, BackColor = Color.Transparent, UseMnemonic = false,
        };

        /// <summary>Dòng ghi chú có biểu tượng ở đầu (mục hướng dẫn / bảo mật).</summary>
        public static Control DongGhiChu(string icon, string tieuDe, string moTa, Color mau)
        {
            var c = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Mau.Khung };
            Mau.ChongNhay(c);
            c.Paint += (_, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var o = new RectangleF(0, 4, 32, 32);
                using (var b = new SolidBrush(Mau.Pha(mau, 26))) g.FillEllipse(b, o);
                using (var fi = char.IsDigit(icon[0]) ? Mau.FDam(11) : Mau.Icon(12))
                    TextRenderer.DrawText(g, icon, fi, Rectangle.Round(o), mau, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                using (var ft = Mau.FDam(10)) TextRenderer.DrawText(g, tieuDe, ft, new Point(44, 2), Mau.Chu);
                using (var fm = Mau.F(9))
                    TextRenderer.DrawText(g, moTa, fm, new Rectangle(44, 22, c.Width - 46, 40), Mau.ChuPhu, TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
            };
            c.Resize += (_, _) => c.Invalidate();
            return c;
        }

        /// <summary>Đặt control vào khung căn giữa (giữ kích thước).</summary>
        public static Panel GiuaTam(Control c)
        {
            var p = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
            p.Controls.Add(c);
            void Can() => c.Location = new Point(Math.Max(0, (p.Width - c.Width) / 2), Math.Max(0, (p.Height - c.Height) / 2));
            p.Resize += (_, _) => Can();
            c.Resize += (_, _) => Can();
            return p;
        }

        /// <summary>Áp kiểu hộp thoại: dải màu trên cùng, nút OK chính / Hủy phụ, ô nhập lớn dễ đọc.</summary>
        public static void HopThoai(Form f, Color? dai = null)
        {
            f.BackColor = Mau.Khung;
            var vach = new Panel { Dock = DockStyle.Top, Height = 4, BackColor = dai ?? Mau.Chinh };
            f.Controls.Add(vach);
            vach.SendToBack();
            foreach (var c in TatCa(f))
            {
                switch (c)
                {
                    case Button b:
                        bool chinh = b.DialogResult is DialogResult.OK or DialogResult.Yes || b.Name is "btnOk" || f.AcceptButton == b;
                        bool huy = b.DialogResult is DialogResult.Cancel or DialogResult.No || b.Name is "btnHuy";
                        VeNut.Ap(b, chinh ? KieuNut.Chinh : huy ? KieuNut.Phu : KieuNut.Phu);
                        if (b.Font.Size < 10.5f) b.Font = Mau.FDam(10.5f);
                        break;
                    case TextBox t:
                        t.BorderStyle = BorderStyle.FixedSingle;
                        t.BackColor = Color.FromArgb(250, 251, 253);
                        if (t.Font.Size < 12) t.Font = new Font(t.Font.FontFamily, 12f, t.Font.Style);
                        break;
                    case Label l:
                        if (l.BackColor.A == 255 && l.BackColor != Mau.Khung && l.BackColor.GetBrightness() > 0.8f) l.BackColor = Mau.Khung;
                        if (l.Font.Bold && l.Font.Size > 13) { l.Font = Mau.FDam(13); l.ForeColor = Mau.Chu; }
                        else if (!l.Font.Bold && l.ForeColor.GetBrightness() < 0.35f) l.ForeColor = Mau.Chu;
                        l.UseMnemonic = false;
                        break;
                }
            }
        }

        public static IEnumerable<Control> TatCa(Control goc)
        {
            foreach (Control c in goc.Controls)
            {
                yield return c;
                foreach (var x in TatCa(c)) yield return x;
            }
        }

        /// <summary>Xếp các control từ trên xuống (Dock Top) – WinForms dock ngược thứ tự thêm nên thêm từ dưới lên.</summary>
        public static void XepDoc(Control cha, params Control[] tuTrenXuong)
        {
            for (int i = tuTrenXuong.Length - 1; i >= 0; i--)
            {
                var c = tuTrenXuong[i];
                c.Parent?.Controls.Remove(c);
                c.Dock = DockStyle.Top;
                cha.Controls.Add(c);
            }
        }

        public static Control Cach(int cao) => new Panel { Dock = DockStyle.Top, Height = cao, BackColor = Color.Transparent };

        /// <summary>Bỏ control khỏi cha cũ để đặt vào bố cục mới.</summary>
        public static T Tach<T>(T c) where T : Control
        {
            c.Parent?.Controls.Remove(c);
            c.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            return c;
        }
    }

    // =====================================================================================================
    // CHỈ BÁO LƯỢT NHẬP PIN CÒN LẠI (5 vạch)
    // =====================================================================================================
    internal sealed class ChiBaoLuot : Control
    {
        private int? _con;
        public int Tong { get; set; } = 5;

        public ChiBaoLuot()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 50;
        }

        public void Dat(int? con) { _con = con; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Mau.NenCha(this));
            int con = _con ?? Tong;
            Color mau = con <= 1 ? Mau.Loi : con <= 2 ? Mau.CanhBao : Mau.Thanh;
            using (var f = Mau.FDam(9.5f)) TextRenderer.DrawText(g, "Lượt nhập PIN còn lại", f, new Point(0, 0), Mau.Chu);
            string so = _con.HasValue ? con + " / " + Tong : "tối đa " + Tong;
            using (var f = Mau.F(9.5f))
            {
                int w = TextRenderer.MeasureText(so, f).Width;
                TextRenderer.DrawText(g, so, f, new Point(Width - w, 0), _con.HasValue ? mau : Mau.ChuPhu);
            }
            float k = 6, w1 = (Width - k * (Tong - 1)) / Tong;
            for (int i = 0; i < Tong; i++)
            {
                var r = new RectangleF(i * (w1 + k), 28, w1, 8);
                using var p = Mau.Bo(r, 4);
                using var b = new SolidBrush(i < con ? (_con.HasValue ? mau : Mau.Pha(Mau.Thanh, 150)) : Color.FromArgb(226, 230, 236));
                g.FillPath(b, p);
            }
        }
    }

    // =====================================================================================================
    // ẢNH ĐẠI DIỆN tròn (ảnh giải mã từ chip; không có ảnh => chữ cái đầu tên)
    // =====================================================================================================
    internal sealed class AnhDaiDien : Control
    {
        private Image _anh;
        private string _ten = "";

        public AnhDaiDien()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Size = new Size(112, 112);
        }

        public void Dat(Image anh, string ten) { _anh = anh; _ten = ten ?? ""; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.Clear(Mau.NenCha(this));
            var r = new RectangleF(3, 3, Width - 7, Height - 7);
            using (var vong = new Pen(Mau.Vien, 3)) g.DrawEllipse(vong, r);
            using var path = new GraphicsPath();
            path.AddEllipse(RectangleF.Inflate(r, -4, -4));
            if (_anh != null)
            {
                var cu = g.Clip;
                g.SetClip(path);
                var o = path.GetBounds();
                float tl = Math.Max(o.Width / _anh.Width, o.Height / _anh.Height);
                float w = _anh.Width * tl, h = _anh.Height * tl;
                g.DrawImage(_anh, o.X + (o.Width - w) / 2, o.Y + (o.Height - h) / 2, w, h);
                g.Clip = cu;
                return;
            }
            using (var b = new SolidBrush(Color.FromArgb(226, 233, 243))) g.FillPath(b, path);
            var chu = string.Concat(_ten.Split(' ', StringSplitOptions.RemoveEmptyEntries).TakeLast(2).Select(x => char.ToUpper(x[0])));
            using var f = Mau.FDam(Height / 4.2f);
            TextRenderer.DrawText(g, chu.Length == 0 ? "?" : chu, f, Rectangle.Round(path.GetBounds()), Mau.Chinh,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    // =====================================================================================================
    // BẢNG THÔNG TIN "Khóa: giá trị" (mỗi dòng 1 mục, có vạch ngăn)
    // =====================================================================================================
    internal sealed class BangThongTin : Control
    {
        private List<(string k, string v)> _dong = new();

        public BangThongTin()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        /// <summary>Nạp từ chuỗi nhiều dòng "Khóa: giá trị".</summary>
        public void Nap(string text)
        {
            _dong = (text ?? "").Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).Select(x =>
            {
                int i = x.IndexOf(':');
                return i < 0 ? ("", x) : (x[..i].Trim(), x[(i + 1)..].Trim());
            }).ToList();
            Height = _dong.Count * 30 + 4;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Mau.NenCha(this));
            using var fk = Mau.F(9.5f);
            using var fv = Mau.FDam(9.5f);
            using var pen = new Pen(Color.FromArgb(238, 240, 244));
            for (int i = 0; i < _dong.Count; i++)
            {
                int y = i * 30;
                TextRenderer.DrawText(g, _dong[i].k, fk, new Rectangle(0, y, 110, 30), Mau.ChuPhu, TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(g, _dong[i].v, fv, new Rectangle(110, y, Width - 110, 30), Mau.Chu,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.EndEllipsis);
                if (i < _dong.Count - 1) g.DrawLine(pen, 0, y + 29, Width, y + 29);
            }
        }
    }

    // =====================================================================================================
    // HỘP SỐ DƯ VÍ TRÊN THẺ
    // =====================================================================================================
    internal sealed class HopSoDu : Control
    {
        private string _soDu = "—";

        public HopSoDu()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 78;
        }

        public void Dat(string soDu) { _soDu = string.IsNullOrWhiteSpace(soDu) ? "—" : soDu; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Mau.NenCha(this));
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var p = Mau.Bo(r, 10))
            {
                using (var b = new SolidBrush(Color.FromArgb(240, 246, 252))) g.FillPath(b, p);
                using var pen = new Pen(Color.FromArgb(214, 226, 240)); g.DrawPath(pen, p);
            }
            using (var fi = Mau.Icon(16)) TextRenderer.DrawText(g, Mau.IcTien, fi, new Rectangle(14, 0, 30, Height), Mau.ChinhSang, TextFormatFlags.VerticalCenter);
            using (var f = Mau.F(9)) TextRenderer.DrawText(g, "Số dư ví trên thẻ", f, new Point(52, 14), Mau.ChuPhu);
            using (var f = Mau.FDam(17)) TextRenderer.DrawText(g, _soDu, f, new Point(50, 32), Mau.Chinh);
        }
    }
}
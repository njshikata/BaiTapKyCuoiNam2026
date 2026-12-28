using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Reflection;

namespace QuanTriQLPT.Ui
{
    /// <summary>Bảng màu, font và các control dựng sẵn – phong cách phẳng, trung tính, dễ đọc lâu.</summary>
    public static class Theme
    {
        public static readonly Color Nen = Color.FromArgb(244, 245, 247);
        public static readonly Color Khung = Color.White;
        public static readonly Color Vien = Color.FromArgb(222, 226, 231);
        public static readonly Color Chinh = Color.FromArgb(31, 58, 95);
        public static readonly Color ChinhNhat = Color.FromArgb(232, 238, 245);
        public static readonly Color Chu = Color.FromArgb(29, 36, 51);
        public static readonly Color ChuPhu = Color.FromArgb(107, 114, 128);
        public static readonly Color Thanh = Color.FromArgb(30, 123, 79);
        public static readonly Color CanhBao = Color.FromArgb(180, 105, 14);
        public static readonly Color Loi = Color.FromArgb(180, 35, 24);
        public static readonly Color ThongTin = Color.FromArgb(47, 93, 138);
        public static readonly Color Sidebar = Color.FromArgb(23, 32, 46);
        public static readonly Color SidebarChon = Color.FromArgb(38, 52, 74);
        public static readonly Color SidebarChu = Color.FromArgb(201, 209, 220);

        public static readonly Font F = new("Segoe UI", 9.75f);
        public static readonly Font FDam = new("Segoe UI Semibold", 9.75f);
        public static readonly Font FNho = new("Segoe UI", 8.75f);
        public static readonly Font FTieuDe = new("Segoe UI Semibold", 15f);
        public static readonly Font FMuc = new("Segoe UI Semibold", 11f);
        public static readonly Font FSo = new("Segoe UI Semibold", 15.5f);
        public static readonly Font FMono = new("Consolas", 9.5f);

        // ============================ NÚT ============================
        public static Button Nut(string text, Color? mau = null, int rong = 0)
        {
            var b = new NutPhang
            {
                Text = text,
                AutoSize = rong == 0,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Height = 34,
                MinimumSize = new Size(0, 34),
                Padding = new Padding(10, 0, 10, 0),
                FlatStyle = FlatStyle.Flat,
                Font = FDam,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 8, 0),
                UseVisualStyleBackColor = false,
                UseMnemonic = false,
            };
            if (rong > 0) b.Width = rong;
            if (mau is Color c)
            {
                b.BackColor = c; b.ForeColor = Color.White;
                b.FlatAppearance.BorderColor = c;
                b.FlatAppearance.MouseOverBackColor = Toi(c, 0.12);
                b.FlatAppearance.MouseDownBackColor = Toi(c, 0.22);
            }
            else
            {
                b.BackColor = Khung; b.ForeColor = Chu;
                b.FlatAppearance.BorderColor = Vien;
                b.FlatAppearance.MouseOverBackColor = Color.FromArgb(240, 242, 245);
                b.FlatAppearance.MouseDownBackColor = Color.FromArgb(228, 231, 235);
            }
            return b;
        }

        public static Color Toi(Color c, double k) => Color.FromArgb(c.A, (int)(c.R * (1 - k)), (int)(c.G * (1 - k)), (int)(c.B * (1 - k)));

        public static Label Nhan(string text, Font f = null, Color? mau = null) =>
            new() { Text = text, AutoSize = true, UseMnemonic = false, Font = f ?? F, ForeColor = mau ?? Chu, Margin = new Padding(0, 6, 8, 0) };

        public static TextBox OTim(string goiY, int rong = 260) =>
            new() { PlaceholderText = goiY, Width = rong, Font = F, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 4, 8, 0) };

        public static ComboBox Chon(int rong, params string[] muc)
        {
            var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = rong, Font = F, FlatStyle = FlatStyle.Flat, Margin = new Padding(0, 4, 8, 0) };
            c.Items.AddRange(muc);
            if (muc.Length > 0) c.SelectedIndex = 0;
            return c;
        }

        /// <summary>Thanh công cụ: các control xếp ngang, tự xuống dòng khi hẹp.</summary>
        public static FlowLayoutPanel ThanhCongCu(params Control[] cs)
        {
            var p = new FlowLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true,
                Padding = new Padding(16, 12, 16, 10), BackColor = Khung,
            };
            p.Controls.AddRange(cs);
            return p;
        }

        // ============================ BẢNG ============================
        public static DataGridView Bang()
        {
            var g = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Khung,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = Color.FromArgb(236, 238, 241),
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = 36,
                EnableHeadersVisualStyles = false,
                Font = F,
                StandardTab = true,
            };
            g.RowTemplate.Height = 34;
            g.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.FromArgb(248, 249, 250), ForeColor = ChuPhu, Font = FDam,
                SelectionBackColor = Color.FromArgb(248, 249, 250), SelectionForeColor = ChuPhu,
                Padding = new Padding(8, 0, 4, 0), Alignment = DataGridViewContentAlignment.MiddleLeft,
            };
            g.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Khung, ForeColor = Chu, SelectionBackColor = ChinhNhat, SelectionForeColor = Chu,
                Padding = new Padding(8, 0, 4, 0), Font = F, FormatProvider = new CultureInfo("vi-VN"),
            };
            g.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(252, 252, 253);
            // Bật double buffering (thuộc tính protected) => cuộn mượt với hàng nghìn dòng
            typeof(DataGridView).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(g, true);
            g.CellPainting += VeNhanTrangThai;
            return g;
        }

        /// <summary>Thêm cột; <paramref name="ten"/> là khóa dữ liệu.</summary>
        public static DataGridViewColumn Cot(this DataGridView g, string ten, string tieuDe, int trongSo = 100, bool soPhai = false, bool nhan = false)
        {
            var c = new DataGridViewTextBoxColumn { Name = ten, HeaderText = tieuDe, DataPropertyName = ten, FillWeight = trongSo, SortMode = DataGridViewColumnSortMode.Automatic };
            // Độ rộng tối thiểu theo trọng số: thiếu chỗ thì bảng cuộn ngang thay vì cắt hết chữ thành "HD-2026…", "Phạm Thị Ki…"
            c.MinimumWidth = Math.Max(44, trongSo * 8 / 5);
            if (soPhai) c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            if (nhan) c.Tag = "badge";
            g.Columns.Add(c);
            return c;
        }

        /// <summary>Màu nhãn trạng thái theo chữ hiển thị.</summary>
        public static Color MauNhan(string s)
        {
            if (string.IsNullOrEmpty(s)) return ChuPhu;
            s = s.ToLowerInvariant();
            if (s.Contains("quá hạn") || s.Contains("khóa") || s.Contains("thu hồi") || s.Contains("chưa thanh") || s.Contains("từ chối") || s.Contains("nghiêm") || s.Contains("sai"))
                return Loi;
            if (s.Contains("sắp") || s.Contains("cảnh báo") || s.Contains("một phần") || s.Contains("bảo trì") || s.Contains("chờ") || s.Contains("nợ"))
                return CanhBao;
            if (s.Contains("hiệu lực") || s.Contains("hoạt động") || s.Contains("đã thanh") || s.Contains("đang thuê") || s.Contains("hợp lệ") || s.Contains("cho phép") || s.Contains("đã nhận"))
                return Thanh;
            if (s.Contains("trống") || s.Contains("thông tin")) return ThongTin;
            return ChuPhu;
        }

        private static void VeNhanTrangThai(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            var g = (DataGridView)sender;
            if (!"badge".Equals(g.Columns[e.ColumnIndex].Tag)) return;
            var text = e.FormattedValue?.ToString();
            e.PaintBackground(e.CellBounds, true);
            if (!string.IsNullOrEmpty(text))
            {
                var mau = MauNhan(text);
                var sz = TextRenderer.MeasureText(text, FNho);
                var r = new Rectangle(e.CellBounds.X + 8, e.CellBounds.Y + (e.CellBounds.Height - 22) / 2, sz.Width + 8, 22);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = BoGoc(r, 4))
                using (var nen = new SolidBrush(Color.FromArgb(24, mau)))
                using (var vien = new Pen(Color.FromArgb(70, mau)))
                {
                    e.Graphics.FillPath(nen, path);
                    e.Graphics.DrawPath(vien, path);
                }
                TextRenderer.DrawText(e.Graphics, text, FNho, r, mau, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            e.Handled = true;
        }

        public static GraphicsPath BoGoc(Rectangle r, int ban)
        {
            var p = new GraphicsPath();
            int d = ban * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    /// <summary>Nút phẳng không vẽ khung focus (giao diện gọn); vẫn dùng bàn phím bình thường.</summary>
    public class NutPhang : Button
    {
        protected override bool ShowFocusCues => false;

        // Nút phẳng của WinForms giữ nguyên màu nền khi bị vô hiệu (VD nút đỏ "Trả phòng / Chấm dứt" của hợp đồng
        // đã chấm dứt vẫn đỏ rực, trông như bấm được). Vô hiệu => nền xám nhạt, chữ xám; bật lại => trả màu cũ.
        private Color? _nen, _chu, _vien;

        protected override void OnEnabledChanged(EventArgs e)
        {
            if (!Enabled && _nen == null)
            {
                _nen = BackColor; _chu = ForeColor; _vien = FlatAppearance.BorderColor;
                BackColor = Color.FromArgb(241, 243, 246); ForeColor = Color.FromArgb(150, 157, 168);
                FlatAppearance.BorderColor = Color.FromArgb(222, 226, 232);
                Cursor = Cursors.Default;
            }
            else if (Enabled && _nen is Color nen)
            {
                BackColor = nen; ForeColor = _chu!.Value; FlatAppearance.BorderColor = _vien!.Value;
                _nen = _chu = _vien = null;
                Cursor = Cursors.Hand;
            }
            base.OnEnabledChanged(e);
        }
    }

    /// <summary>Định dạng tiền / ngày kiểu Việt Nam.</summary>
    public static class Fmt
    {
        private static readonly CultureInfo Vi = new("vi-VN");
        public static string Tien(decimal v) => v.ToString("#,0", Vi) + " đ";
        public static string So(decimal v) => v.ToString("#,0", Vi);

        public static string Ngay(string iso)
        {
            if (string.IsNullOrWhiteSpace(iso)) return "—";
            return DateTime.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d.ToString("dd/MM/yyyy") : iso;
        }

        public static string NgayGio(string iso)
        {
            if (string.IsNullOrWhiteSpace(iso)) return "—";
            return DateTime.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d.ToString("dd/MM/yyyy HH:mm") : iso;
        }

        public static string Iso(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        public static string Rut(decimal v)
        {
            if (v >= 1_000_000_000) return (v / 1_000_000_000m).ToString("0.#", Vi) + " tỷ";
            if (v >= 1_000_000) return (v / 1_000_000m).ToString("0.#", Vi) + " tr";
            if (v >= 1_000) return (v / 1_000m).ToString("0", Vi) + "k";
            return v.ToString("0", Vi);
        }
    }

    /// <summary>Khung nội dung trắng có tiêu đề.</summary>
    public class KhungNoiDung : Panel
    {
        private readonly Label _tieuDe;
        public Panel Than { get; }

        public KhungNoiDung(string tieuDe)
        {
            BackColor = Theme.Khung;
            Padding = new Padding(16, 12, 16, 14);
            Than = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Khung };
            _tieuDe = new Label { Text = tieuDe, Dock = DockStyle.Top, Height = 30, Font = Theme.FMuc, ForeColor = Theme.Chu };
            Controls.Add(Than);
            Controls.Add(_tieuDe);
            if (string.IsNullOrEmpty(tieuDe)) _tieuDe.Visible = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using var p = new Pen(Theme.Vien);
            e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        }
    }

    /// <summary>Ô số liệu tổng quan (bấm được).</summary>
    public class OSoLieu : Control
    {
        public string Nhan { get; set; } = "";
        public string GiaTri { get; set; } = "";
        public string Phu { get; set; } = "";
        public Color Mau { get; set; } = Theme.Chinh;
        private bool _hover;

        public OSoLieu()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 104; BackColor = Theme.Khung; Cursor = Cursors.Hand; Margin = new Padding(0, 0, 12, 12);
        }

        public void Dat(string giaTri, string phu, Color? mau = null)
        {
            GiaTri = giaTri; Phu = phu; if (mau is Color c) Mau = c; Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(_hover ? Color.FromArgb(250, 251, 252) : Theme.Khung);
            using (var p = new Pen(_hover ? Theme.Chinh : Theme.Vien)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            using (var b = new SolidBrush(Mau)) g.FillRectangle(b, 0, 0, 4, Height);
            TextRenderer.DrawText(g, Nhan, Theme.F, new Rectangle(16, 12, Width - 24, 20), Theme.ChuPhu, TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, GiaTri, Theme.FSo, new Rectangle(14, 32, Width - 22, 40), Theme.Chu, TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, Phu, Theme.FNho, new Rectangle(16, 76, Width - 24, 20), Theme.ChuPhu, TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>Biểu đồ cột đôi (đã lập / đã thu) tự vẽ, có chú giải và nhãn giá trị.</summary>
    public class BieuDoCot : Control
    {
        public List<(string nhan, decimal a, decimal b)> DuLieu { get; set; } = new();
        public string TenA { get; set; } = "Đã lập hóa đơn";
        public string TenB { get; set; } = "Đã thu";
        /// <summary>Chỉ vẽ chuỗi B (VD sản lượng kWh) – khi đó TenA bị bỏ qua.</summary>
        public bool MotChuoi { get; set; }
        public Color MauB { get; set; } = Theme.Chinh;
        /// <summary>Định dạng nhãn trục / giá trị (mặc định rút gọn tiền: 1,2 tr).</summary>
        public Func<decimal, string> DinhDang { get; set; } = Fmt.Rut;

        public BieuDoCot()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Khung;
        }

        /// <summary>Làm tròn lên mốc đẹp (1, 2, 5 × 10^k) để trục dễ đọc; chưa có dữ liệu => 1 triệu.</summary>
        private static decimal TronLen(decimal v)
        {
            if (v <= 0) return 1_000_000;
            decimal m = 1;
            while (m * 10 <= v) m *= 10;
            foreach (var k in new[] { 1m, 2m, 4m, 5m, 10m }) if (m * k >= v) return m * k;
            return m * 10;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var mauA = Color.FromArgb(203, 213, 225);
            var mauB = MauB;
            // chú giải
            int x0 = MotChuoi ? Width - TextRenderer.MeasureText(TenB, Theme.FNho).Width - 30 : Width - 260;
            if (!MotChuoi)
            {
                using (var ba = new SolidBrush(mauA)) g.FillRectangle(ba, x0, 6, 10, 10);
                TextRenderer.DrawText(g, TenA, Theme.FNho, new Point(x0 + 14, 3), Theme.ChuPhu);
                x0 += 130;
            }
            using (var bb = new SolidBrush(mauB)) g.FillRectangle(bb, x0, 6, 10, 10);
            TextRenderer.DrawText(g, TenB, Theme.FNho, new Point(x0 + 14, 3), Theme.ChuPhu);
            if (DuLieu.Count == 0) return;

            int top = 30, bottom = Height - 26, left = 50, right = Width - 10;
            decimal max = TronLen(DuLieu.Max(d => MotChuoi ? d.b : Math.Max(d.a, d.b)));
            if (DinhDang != Fmt.Rut && max == 1_000_000 && DuLieu.All(d => d.b <= 0)) max = 10;
            // lưới ngang
            using var luoi = new Pen(Color.FromArgb(238, 240, 243));
            for (int i = 0; i <= 4; i++)
            {
                int y = bottom - (bottom - top) * i / 4;
                g.DrawLine(luoi, left, y, right, y);
                TextRenderer.DrawText(g, DinhDang(max * i / 4), Theme.FNho, new Rectangle(0, y - 8, left - 6, 16), Theme.ChuPhu, TextFormatFlags.Right);
            }
            float w = (right - left) / (float)DuLieu.Count;
            float cot = MotChuoi ? Math.Min(36, w / 2) : Math.Min(22, w / 3);
            bool nhanThua = w < 34; // quá nhiều cột -> chỉ in nhãn cách quãng
            for (int i = 0; i < DuLieu.Count; i++)
            {
                var d = DuLieu[i];
                float cx = left + w * i + w / 2;
                float ha = (float)((bottom - top) * (double)(d.a / max));
                float hb = (float)((bottom - top) * (double)(d.b / max));
                if (MotChuoi)
                {
                    using var bb = new SolidBrush(mauB); g.FillRectangle(bb, cx - cot / 2, bottom - hb, cot, Math.Max(1, hb));
                }
                else
                {
                    using (var ba = new SolidBrush(mauA)) g.FillRectangle(ba, cx - cot - 2, bottom - ha, cot, Math.Max(1, ha));
                    using (var bb = new SolidBrush(mauB)) g.FillRectangle(bb, cx + 2, bottom - hb, cot, Math.Max(1, hb));
                }
                if (!nhanThua || i % (int)Math.Ceiling(34 / Math.Max(1, w)) == 0)
                    TextRenderer.DrawText(g, d.nhan, Theme.FNho, new Rectangle((int)(cx - 40), bottom + 4, 80, 18), Theme.ChuPhu, TextFormatFlags.HorizontalCenter);
                if (d.b > 0 && w >= 44)
                    TextRenderer.DrawText(g, DinhDang(d.b), Theme.FNho, new Rectangle((int)(cx - w / 2), (int)(bottom - hb - 18), (int)w, 16), Theme.Chu, TextFormatFlags.HorizontalCenter);
            }
        }
    }

    /// <summary>Biểu đồ thanh ngang: nhãn · thanh tỷ lệ · giá trị · phần trăm (cơ cấu doanh thu, tuổi nợ…).</summary>
    public class BieuDoNgang : Control
    {
        public List<(string nhan, decimal gt, double pt, Color mau)> DuLieu { get; set; } = new();
        public Func<decimal, string> DinhDang { get; set; } = Fmt.Tien;
        public int RongNhan { get; set; } = 170;

        public static readonly Color[] Bang =
        {
            Theme.Chinh, Color.FromArgb(47, 93, 138), Color.FromArgb(30, 123, 79), Color.FromArgb(180, 105, 14),
            Color.FromArgb(109, 76, 150), Color.FromArgb(14, 116, 144), Color.FromArgb(146, 64, 14), Color.FromArgb(100, 116, 139),
        };

        public BieuDoNgang()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Khung;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            if (DuLieu.Count == 0)
            {
                TextRenderer.DrawText(g, "Chưa có dữ liệu trong kỳ", Theme.F, ClientRectangle, Theme.ChuPhu, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }
            int hang = Math.Max(22, Math.Min(34, (Height - 4) / DuLieu.Count));
            int rongGt = 190, x1 = RongNhan + 8, x2 = Width - rongGt;
            decimal max = Math.Max(1, DuLieu.Max(d => Math.Abs(d.gt)));
            for (int i = 0; i < DuLieu.Count; i++)
            {
                var d = DuLieu[i];
                int y = 2 + i * hang;
                if (y + hang > Height) break;
                TextRenderer.DrawText(g, d.nhan, Theme.F, new Rectangle(0, y, RongNhan, hang), Theme.Chu, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                using (var nen = new SolidBrush(Color.FromArgb(241, 243, 246))) g.FillRectangle(nen, x1, y + hang / 2 - 6, Math.Max(10, x2 - x1 - 10), 12);
                int w = (int)((x2 - x1 - 10) * (double)(Math.Abs(d.gt) / max));
                using (var b = new SolidBrush(d.mau)) g.FillRectangle(b, x1, y + hang / 2 - 6, Math.Max(w, d.gt != 0 ? 2 : 0), 12);
                TextRenderer.DrawText(g, DinhDang(d.gt) + "  ·  " + d.pt.ToString("0.0") + "%", Theme.FNho, new Rectangle(x2, y, rongGt, hang), Theme.Chu,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
            }
        }
    }

    /// <summary>Lưới ô tự chia cột theo bề rộng (ô số liệu).</summary>
    public class LuoiTuDong : Panel
    {
        public int RongToiThieu { get; set; } = 230;
        public int Cach { get; set; } = 12;

        public LuoiTuDong() { DoubleBuffered = true; }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            var cs = Controls.Cast<Control>().Where(c => c.Visible).ToList();
            if (cs.Count == 0) return;
            int w = ClientSize.Width - Padding.Horizontal;
            int cot = Math.Max(1, Math.Min(cs.Count, (w + Cach) / (RongToiThieu + Cach)));
            int rong = (w - Cach * (cot - 1)) / cot;
            int y = Padding.Top, h = 0;
            for (int i = 0; i < cs.Count; i++)
            {
                int c = i % cot;
                if (c == 0 && i > 0) { y += h + Cach; h = 0; }
                cs[i].SetBounds(Padding.Left + c * (rong + Cach), y, rong, cs[i].Height);
                h = Math.Max(h, cs[i].Height);
            }
            int cao = y + h + Padding.Bottom;
            if (Height != cao) Height = cao;
        }
    }
}

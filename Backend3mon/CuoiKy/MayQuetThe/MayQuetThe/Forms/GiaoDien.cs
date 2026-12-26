using System.Text.RegularExpressions;

namespace MayQuetThe.Forms
{
    /// <summary>
    /// GIAO DIỆN CHUNG của máy quẹt thẻ: bảng màu trung tính (nền sáng, xanh than, chữ xám đậm), nút phẳng,
    /// font Segoe UI. Các form vẫn giữ nguyên Designer cũ; <see cref="Ap"/> ánh xạ bảng màu tối/cam cũ sang
    /// bảng màu mới cho toàn bộ cây control (kể cả control thêm sau qua ControlAdded).
    /// </summary>
    internal static class GiaoDien
    {
        // ---------------- Bảng màu ----------------
        public static readonly Color Nen = Color.FromArgb(243, 245, 247);       // nền cửa sổ
        public static readonly Color Khung = Color.White;                       // khung / panel
        public static readonly Color Vien = Color.FromArgb(209, 213, 219);      // viền
        public static readonly Color Chinh = Color.FromArgb(31, 58, 95);        // xanh than (nút chính, tiêu đề)
        public static readonly Color Chu = Color.FromArgb(29, 36, 51);          // chữ thường
        public static readonly Color ChuPhu = Color.FromArgb(107, 114, 128);    // chữ phụ
        public static readonly Color Thanh = Color.FromArgb(30, 123, 79);       // thành công
        public static readonly Color Loi = Color.FromArgb(180, 35, 24);         // lỗi / nguy hiểm
        public static readonly Color CanhBao = Color.FromArgb(180, 105, 14);    // cảnh báo
        public static readonly Color ThongTin = Color.FromArgb(47, 93, 138);    // thông tin
        public static readonly Color NenPhu = Color.FromArgb(229, 231, 235);    // ô không hoạt động

        public const string Font = "Segoe UI";

        /// <summary>Màu cũ -> màu mới cho nền.</summary>
        private static readonly Dictionary<int, Color> MapNen = new()
        {
            [Argb(20, 28, 38)] = Nen,
            [Argb(21, 32, 44)] = Nen,
            [Argb(30, 42, 56)] = Nen,
            [Argb(38, 54, 74)] = Khung,
            [Argb(245, 166, 35)] = Chinh,
            [Argb(214, 69, 69)] = Loi,
            [Argb(46, 158, 91)] = Thanh,
            [Argb(123, 91, 214)] = ThongTin,
            [Argb(59, 125, 216)] = ThongTin,
            [Argb(59, 90, 140)] = ThongTin,
            [Argb(60, 66, 76)] = NenPhu,
            [Argb(0, 0, 0)] = Khung,
        };

        /// <summary>Màu cũ -> màu mới cho chữ (khi nền là màu sáng).</summary>
        private static readonly Dictionary<int, Color> MapChu = new()
        {
            [Argb(159, 176, 194)] = ChuPhu,
            [Argb(245, 166, 35)] = Chinh,
            [Argb(214, 69, 69)] = Loi,
            [Argb(46, 158, 91)] = Thanh,
            [Argb(240, 200, 90)] = CanhBao,
        };

        private static int Argb(int r, int g, int b) => Color.FromArgb(r, g, b).ToArgb();

        private static readonly Regex KyTuTrangTri = new(@"[\u2460-\u24FF\u2300-\u23FF\u2600-\u27BF\u2B00-\u2BFF]|[\uD800-\uDBFF][\uDC00-\uDFFF]",
            RegexOptions.Compiled);

        /// <summary>Form đã được dựng lại bố cục riêng (KhungMay): không tự đổi màu / viền control thêm sau nữa.</summary>
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Form, object> DaThietKe = new();

        public static void NgungTuDong(Form f) => DaThietKe.AddOrUpdate(f, true);

        private static bool BoQua(Control c) => c.FindForm() is Form f && DaThietKe.TryGetValue(f, out _);

        /// <summary>Áp giao diện cho cả form (gọi ngay sau InitializeComponent).</summary>
        public static void Ap(Form f)
        {
            f.BackColor = DoiNen(f.BackColor) ?? Nen;
            f.ForeColor = Chu;
            f.Font = DoiFont(f.Font);
            foreach (Control c in f.Controls) ApControl(c);
            f.ControlAdded += (_, e) => { if (e.Control != null && !DaThietKe.TryGetValue(f, out _)) ApControl(e.Control); };
        }

        private static void ApControl(Control c)
        {
            var nenMoi = DoiNen(c.BackColor);
            if (nenMoi.HasValue && c.BackColor != Color.Transparent) c.BackColor = nenMoi.Value;
            var nen = NenThat(c);
            bool nenToi = DoSang(nen) < 0.55;

            c.ForeColor = DoiChu(c.ForeColor, nenToi);
            c.Font = DoiFont(c.Font);
            if (!string.IsNullOrEmpty(c.Text) && c is not TextBoxBase) c.Text = BoTrangTri(c.Text);

            switch (c)
            {
                case Button b:
                    b.FlatStyle = FlatStyle.Flat;
                    b.FlatAppearance.BorderSize = 1;
                    b.FlatAppearance.BorderColor = nenToi ? nen : Vien;
                    b.FlatAppearance.MouseOverBackColor = Toi(nen, nenToi ? 0.12 : 0.04);
                    b.FlatAppearance.MouseDownBackColor = Toi(nen, nenToi ? 0.2 : 0.08);
                    b.Cursor = Cursors.Hand;
                    if (b.BackColor == Khung || b.BackColor == Nen || b.BackColor == SystemColors.Control) b.UseVisualStyleBackColor = false;
                    break;
                case TextBoxBase t:
                    t.BorderStyle = BorderStyle.FixedSingle;
                    if (DoSang(t.BackColor) < 0.55) { t.BackColor = Khung; t.ForeColor = Chu; }
                    break;
                case ListBox lb:
                    lb.BorderStyle = BorderStyle.FixedSingle;
                    if (DoSang(lb.BackColor) < 0.55) { lb.BackColor = Khung; lb.ForeColor = Chu; }
                    break;
                case ListView lv:
                    if (DoSang(lv.BackColor) < 0.55) { lv.BackColor = Khung; lv.ForeColor = Chu; }
                    break;
                case Panel p when p.BorderStyle == BorderStyle.Fixed3D:
                    p.BorderStyle = BorderStyle.FixedSingle;
                    break;
            }

            foreach (Control con in c.Controls) ApControl(con);
            c.ControlAdded += (_, e) => { if (e.Control != null && !BoQua(c)) ApControl(e.Control); };
        }

        /// <summary>Bỏ ký hiệu trang trí / emoji khỏi chuỗi hiển thị.</summary>
        public static string BoTrangTri(string s)
        {
            var r = KyTuTrangTri.Replace(s, "");
            return r.Length == s.Length ? s : Regex.Replace(r, @"^\s+", "");
        }

        private static Color? DoiNen(Color c) =>
            c.IsEmpty || c.A == 0 ? null : MapNen.TryGetValue(Color.FromArgb(c.R, c.G, c.B).ToArgb(), out var m) ? m : null;

        private static Color DoiChu(Color c, bool nenToi)
        {
            if (nenToi) return Color.White;
            var k = Color.FromArgb(c.R, c.G, c.B).ToArgb();
            if (MapChu.TryGetValue(k, out var m)) return m;
            return DoSang(c) > 0.7 ? Chu : c; // chữ trắng / sáng trên nền sáng => chữ đậm
        }

        private static Font DoiFont(Font f) =>
            f.FontFamily.Name is "Consolas" or "Courier New" || f.FontFamily.Name.StartsWith(Font) || f.FontFamily.Name == Mau.FontIcon ? f : new Font(Font, f.Size, f.Style, f.Unit);

        private static Color NenThat(Control c)
        {
            for (var x = c; x != null; x = x.Parent)
                if (x.BackColor.A > 0 && x.BackColor != Color.Transparent) return x.BackColor;
            return Nen;
        }

        private static double DoSang(Color c) => (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0;

        private static Color Toi(Color c, double k) =>
            Color.FromArgb(c.A, (int)(c.R * (1 - k)), (int)(c.G * (1 - k)), (int)(c.B * (1 - k)));
    }
}

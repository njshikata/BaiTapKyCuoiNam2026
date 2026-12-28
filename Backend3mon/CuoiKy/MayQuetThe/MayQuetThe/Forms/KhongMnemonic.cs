using System.Runtime.CompilerServices;

namespace MayQuetThe.Forms
{
    /// <summary>
    /// Label của WinForms mặc định coi "&amp;" là phím tắt: "Tài khoản &amp; phiên làm việc" hiện thành "Tài khoản _phiên…"
    /// (mất "&amp;", gạch chân chữ sau). Chữ động (lỗi từ server, tên món đồ "Bàn &amp; ghế", nội dung giao dịch…) cũng bị.
    /// Gắn 1 lần ở Program: mỗi khi ứng dụng rảnh, form mới mở được duyệt – tắt UseMnemonic cho mọi Label – và theo dõi
    /// control thêm sau. (Nút bấm vẫn giữ phím tắt kiểu "&amp;Lưu" nếu có.)
    /// </summary>
    internal static class KhongMnemonic
    {
        private static readonly ConditionalWeakTable<Control, object> _daGan = new();

        public static void BatDau() => Application.Idle += (_, _) =>
        {
            foreach (Form f in Application.OpenForms) Gan(f);
        };

        public static void Gan(Control c)
        {
            if (_daGan.TryGetValue(c, out _)) return;
            _daGan.Add(c, null);
            if (c is Label l) l.UseMnemonic = false;
            c.ControlAdded += (_, e) => { if (e.Control != null) Gan(e.Control); };
            foreach (Control con in c.Controls) Gan(con);
        }
    }
}

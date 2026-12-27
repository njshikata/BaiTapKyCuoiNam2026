using QuanTriQLPT.Api;

namespace QuanTriQLPT
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            ApplicationConfiguration.Initialize();
            QuanTriQLPT.Ui.KhongMnemonic.BatDau(); // "&" trong chữ hiển thị đúng
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (_, e) =>
                MessageBox.Show(e.Exception.Message, "Lỗi không mong muốn", MessageBoxButtons.OK, MessageBoxIcon.Error);

            string thongBao = null;
            while (true)
            {
                using (var dn = new FormDangNhap { ThongBaoBanDau = thongBao })
                {
                    if (dn.ShowDialog() != DialogResult.OK) return;
                }
                using var chinh = new FormChinh();
                Application.Run(chinh);
                ApiClient.XoaPhien(); // JWT chỉ có trong RAM: xóa hẳn khi rời cửa sổ chính
                if (!chinh.DangXuat) return; // bấm X = thoát ứng dụng
                thongBao = chinh.LyDoDong;
            }
        }
    }
}

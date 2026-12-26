using QuanTriQLPT.Api;
using QuanTriQLPT.Ui;

namespace QuanTriQLPT.Pages
{
    /// <summary>
    /// LỚP CƠ SỞ cho mỗi mục quản trị: nạp dữ liệu bất đồng bộ (không đơ giao diện), chống nạp chồng,
    /// báo lỗi thống nhất, gửi thông báo ngắn ra thanh trạng thái.
    /// </summary>
    public abstract class Trang : UserControl
    {
        public abstract string TieuDe { get; }
        /// <summary>Thông báo ra thanh trạng thái của cửa sổ chính.</summary>
        public static Action<string, bool> BaoTrangThai = (_, _) => { };
        /// <summary>Chuyển sang mục khác (key, tham số).</summary>
        public static Action<string, string> ChuyenMuc = (_, _) => { };

        private bool _daNap;
        private int _phienNap;
        private CancellationTokenSource _huy;
        protected bool DangNap { get; private set; }

        protected Trang()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Nen;
            Font = Theme.F;
            DoubleBuffered = true;
        }

        /// <summary>Gọi khi trang được mở: lần đầu nạp, các lần sau giữ nguyên (F5 để làm mới).</summary>
        public async Task MoAsync()
        {
            if (_daNap) return;
            _daNap = true;
            await LamMoiAsync();
        }

        public async Task LamMoiAsync()
        {
            _huy?.Cancel();
            _huy = new CancellationTokenSource();
            int phien = ++_phienNap;
            DangNap = true;
            UseWaitCursor = true;
            try
            {
                await NapAsync(_huy.Token);
                if (phien == _phienNap) BaoTrangThai("Đã cập nhật " + TieuDe.ToLowerInvariant() + " lúc " + DateTime.Now.ToString("HH:mm:ss"), false);
            }
            catch (OperationCanceledException) { /* đã có lần nạp mới hơn */ }
            catch (ApiException ex) when (ex.Status == 401) { /* cửa sổ chính xử lý */ }
            catch (Exception ex)
            {
                if (phien == _phienNap) BaoTrangThai("Lỗi tải " + TieuDe.ToLowerInvariant() + ": " + ex.Message, true);
            }
            finally
            {
                if (phien == _phienNap) { DangNap = false; UseWaitCursor = false; }
            }
        }

        protected abstract Task NapAsync(CancellationToken ct);

        /// <summary>Phím tắt riêng của trang (Ctrl+N tạo mới, Ctrl+F tìm…). Trả true nếu đã xử lý.</summary>
        public virtual bool XuLyPhim(Keys k) => false;

        /// <summary>Tham số khi được chuyển đến từ trang khác (VD bộ lọc).</summary>
        public virtual void NhanThamSo(string thamSo) { }

        /// <summary>Chạy 1 thao tác gọi server: lỗi => hộp báo lỗi; thành công => thông báo + làm mới.</summary>
        protected async Task<bool> ThucHienAsync(Func<Task> viec, string thanhCong, bool lamMoi = true)
        {
            UseWaitCursor = true;
            try
            {
                await viec();
                if (thanhCong != null) BaoTrangThai(thanhCong, false);
                if (lamMoi) await LamMoiAsync();
                return true;
            }
            catch (ApiException ex) when (ex.Status == 401) { return false; }
            catch (Exception ex)
            {
                HopThoai.Loi(FindForm(), ex.Message);
                return false;
            }
            finally { UseWaitCursor = false; }
        }

        /// <summary>Mở hộp thoại; lưu thành công => thông báo + làm mới.</summary>
        protected async Task<bool> MoHopThoaiAsync(HopThoai h, string thanhCong)
        {
            using (h)
            {
                if (h.ShowDialog(FindForm()) != DialogResult.OK) return false;
            }
            if (thanhCong != null) BaoTrangThai(thanhCong, false);
            await LamMoiAsync();
            return true;
        }

        protected static Label NhanDem() => new() { AutoSize = true, ForeColor = Theme.ChuPhu, Margin = new Padding(8, 10, 8, 0) };

        /// <summary>Khung có tiêu đề bọc 1 control, Dock Fill.</summary>
        protected static KhungNoiDung Boc(string tieuDe, Control c)
        {
            var k = new KhungNoiDung(tieuDe) { Dock = DockStyle.Fill };
            c.Dock = DockStyle.Fill;
            k.Than.Controls.Add(c);
            return k;
        }
    }
}

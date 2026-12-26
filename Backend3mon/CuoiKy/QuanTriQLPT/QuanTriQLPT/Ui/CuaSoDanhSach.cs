using System.Text.Json.Nodes;
using QuanTriQLPT.Api;

namespace QuanTriQLPT.Ui
{
    /// <summary>Cửa sổ con: bảng dữ liệu + nút thao tác, tự nạp lại sau mỗi thao tác thành công.</summary>
    public class CuaSoDanhSach : Form
    {
        public BangDL Bang { get; } = new();
        private readonly FlowLayoutPanel _thanh;
        private readonly Label _tt = new() { Dock = DockStyle.Bottom, Height = 26, ForeColor = Theme.ChuPhu, Padding = new Padding(16, 4, 0, 0) };
        private readonly Func<Task<IEnumerable<JsonNode>>> _nap;
        private readonly Func<JsonNode, object[]> _dong;
        private readonly Func<JsonNode, string> _khoa;

        public CuaSoDanhSach(string tieuDe, Func<Task<IEnumerable<JsonNode>>> nap, Func<JsonNode, object[]> dong, Func<JsonNode, string> khoa = null,
            int rong = 900, int cao = 560)
        {
            Text = tieuDe; Font = Theme.F; BackColor = Theme.Nen; Size = new Size(rong, cao); StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; ShowInTaskbar = false; KeyPreview = true;
            _nap = nap; _dong = dong; _khoa = khoa;
            _thanh = Theme.ThanhCongCu();
            var than = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 10, 16, 6) };
            var k = new KhungNoiDung(null) { Dock = DockStyle.Fill };
            Bang.G.Dock = DockStyle.Fill;
            k.Than.Controls.Add(Bang.G);
            than.Controls.Add(k);
            Controls.Add(than);
            Controls.Add(_thanh);
            Controls.Add(_tt);
            KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); if (e.KeyCode == Keys.F5) _ = NapAsync(); };
            Shown += async (_, _) => await NapAsync();
        }

        /// <summary>Thêm nút; <paramref name="canChon"/> = chỉ bật khi đã chọn dòng.</summary>
        public Button Nut(string ten, Func<JsonNode, Task<bool>> viec, bool canChon = true, Color? mau = null)
        {
            var b = Theme.Nut(ten, mau);
            b.Click += async (_, _) =>
            {
                var c = Bang.Chon;
                if (canChon && c == null) return;
                try
                {
                    if (await viec(c)) await NapAsync();
                }
                catch (ApiException ex) when (ex.Status == 401) { Close(); }
                catch (Exception ex) { HopThoai.Loi(this, ex.Message); }
            };
            if (canChon)
            {
                b.Enabled = false;
                Bang.DoiChon += c => b.Enabled = c != null;
            }
            _thanh.Controls.Add(b);
            return b;
        }

        public void ThemControl(Control c) => _thanh.Controls.Add(c);

        public async Task NapAsync()
        {
            UseWaitCursor = true;
            try
            {
                var ds = (await _nap()).ToList();
                Bang.Nap(ds, _dong, _khoa);
                _tt.Text = ds.Count + " dòng · cập nhật " + DateTime.Now.ToString("HH:mm:ss");
                _tt.ForeColor = Theme.ChuPhu;
            }
            catch (ApiException ex) when (ex.Status == 401) { Close(); }
            catch (Exception ex) { _tt.Text = ex.Message; _tt.ForeColor = Theme.Loi; }
            finally { UseWaitCursor = false; }
        }
    }
}

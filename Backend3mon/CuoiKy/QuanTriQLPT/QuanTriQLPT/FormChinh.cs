using QuanTriQLPT.Api;
using QuanTriQLPT.Pages;
using QuanTriQLPT.Ui;

namespace QuanTriQLPT
{
    /// <summary>
    /// CỬA SỔ CHÍNH: menu trái (Ctrl+1..9, Ctrl+0), tiêu đề mục + Làm mới (F5), thanh trạng thái.
    /// Mỗi mục chỉ tạo khi mở lần đầu và giữ nguyên khi chuyển qua lại.
    /// Bảo mật: không thao tác quá N phút (quantri.json) => tự đăng xuất; server báo 401 / tài khoản khóa => về đăng nhập.
    /// </summary>
    public class FormChinh : Form, IMessageFilter
    {
        private record Muc(string Key, string Ten, Func<Trang> Tao);

        private readonly List<Muc> _muc = new()
        {
            new("tongquan", "Tổng quan", () => new TrangTongQuan()),
            new("baocao", "Báo cáo & thống kê", () => new TrangBaoCao()),
            new("phong", "Nhà trọ & phòng", () => new TrangPhong()),
            new("hopdong", "Hợp đồng", () => new TrangHopDong()),
            new("nguoithue", "Người thuê", () => new TrangNguoiThue()),
            new("hoadon", "Dịch vụ & hóa đơn", () => new TrangHoaDon()),
            new("the", "Thẻ thông minh", () => new TrangThe()),
            new("tienich", "Tủ đồ & mã cửa", () => new TrangTienIch()),
            new("lichsu", "Nhật ký", () => new TrangLichSu()),
            new("baomat", "Bảo mật & tài khoản", () => new TrangBaoMat()),
        };

        private readonly Dictionary<string, Trang> _trang = new();
        private readonly List<Button> _nutMenu = new();
        private readonly Panel _noiDung = new() { Dock = DockStyle.Fill, BackColor = Theme.Nen };
        private readonly Label _tieuDe = new() { AutoSize = true, UseMnemonic = false, Font = Theme.FTieuDe, ForeColor = Theme.Chu, Location = new Point(20, 14) };
        private readonly ToolStripStatusLabel _tt = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        private readonly ToolStripStatusLabel _phien = new();
        private readonly System.Windows.Forms.Timer _dongHo = new() { Interval = 15_000 };
        private DateTime _lanCuoi = DateTime.Now;
        private int _dangChon = -1;

        /// <summary>Lý do đóng (hiện ở màn đăng nhập), null = người dùng tự đăng xuất / thoát.</summary>
        public string LyDoDong { get; private set; }
        public bool DangXuat { get; private set; }

        public FormChinh()
        {
            Text = "QLPT – Quản trị nhà trọ";
            Font = Theme.F;
            BackColor = Theme.Nen;
            WindowState = FormWindowState.Maximized;
            MinimumSize = new Size(1100, 680);
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            AutoScaleMode = AutoScaleMode.Dpi;

            // ---------- Menu trái ----------
            var menu = new Panel { Dock = DockStyle.Left, Width = 262, BackColor = Theme.Sidebar };
            var logo = new Label
            {
                Dock = DockStyle.Top, Height = 74, Text = "  QLPT\r\n  Quản trị nhà trọ", ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 12.5f), Padding = new Padding(12, 14, 0, 0),
            };
            var dsNut = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(10, 8, 10, 8), AutoScroll = true };
            for (int i = 0; i < _muc.Count; i++)
            {
                int idx = i;
                var b = new NutPhang
                {
                    Text = "  " + _muc[i].Ten, Tag = "Ctrl+" + (i + 1) % 10, Width = 240, UseMnemonic = false, Height = 42, FlatStyle = FlatStyle.Flat, TextAlign = ContentAlignment.MiddleLeft,
                    ForeColor = Theme.SidebarChu, BackColor = Theme.Sidebar, Font = new Font("Segoe UI", 10.5f), Cursor = Cursors.Hand, Margin = new Padding(0, 1, 0, 1),
                    UseVisualStyleBackColor = false,
                };
                b.FlatAppearance.BorderSize = 0;
                b.FlatAppearance.MouseOverBackColor = Color.FromArgb(32, 44, 62);
                b.FlatAppearance.MouseDownBackColor = Theme.SidebarChon;
                b.Paint += (_, e) => TextRenderer.DrawText(e.Graphics, (string)b.Tag, Theme.FNho, new Rectangle(0, 0, b.Width - 10, b.Height),
                    Color.FromArgb(91, 106, 128), TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                b.Click += async (_, _) => await ChonAsync(idx);
                _nutMenu.Add(b);
                dsNut.Controls.Add(b);
            }
            var nguoi = new Panel { Dock = DockStyle.Bottom, Height = 66, BackColor = Color.FromArgb(19, 27, 39) };
            var ten = new Label
            {
                Text = (ApiClient.FullName ?? "Chủ trọ") + "\r\n" + (ApiClient.Email ?? ""), ForeColor = Theme.SidebarChu, Font = Theme.FNho,
                Location = new Point(14, 14), Size = new Size(150, 40), AutoEllipsis = true, UseMnemonic = false,
            };
            var thoat = new Button
            {
                Text = "Đăng xuất", FlatStyle = FlatStyle.Flat, ForeColor = Theme.SidebarChu, BackColor = Color.FromArgb(19, 27, 39), Size = new Size(90, 30),
                Location = new Point(164, 18), Font = Theme.FNho, Cursor = Cursors.Hand, UseVisualStyleBackColor = false,
            };
            thoat.FlatAppearance.BorderColor = Color.FromArgb(52, 64, 84);
            thoat.Click += (_, _) => DangXuatHoi();
            nguoi.Controls.Add(ten); nguoi.Controls.Add(thoat);
            menu.Controls.Add(dsNut);
            menu.Controls.Add(nguoi);
            menu.Controls.Add(logo);

            // ---------- Thanh tiêu đề ----------
            var dau = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = Theme.Khung };
            dau.Paint += (_, e) => { using var p = new Pen(Theme.Vien); e.Graphics.DrawLine(p, 0, dau.Height - 1, dau.Width, dau.Height - 1); };
            var lamMoi = Theme.Nut("Làm mới (F5)");
            lamMoi.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            lamMoi.Location = new Point(dau.Width - 140, 12);
            lamMoi.Click += async (_, _) => await LamMoiAsync();
            var baoMat = new Label
            {
                Text = "● Kết nối bảo mật RSA + JWT", AutoSize = true, ForeColor = Theme.Thanh, Font = Theme.FNho,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            dau.Controls.Add(_tieuDe); dau.Controls.Add(lamMoi); dau.Controls.Add(baoMat);
            dau.Resize += (_, _) =>
            {
                lamMoi.Left = dau.Width - lamMoi.Width - 20;
                baoMat.Location = new Point(lamMoi.Left - baoMat.Width - 16, 21);
            };

            // ---------- Thanh trạng thái ----------
            var ss = new StatusStrip { BackColor = Theme.Khung, SizingGrip = false, Font = Theme.FNho };
            ss.Items.Add(_tt);
            ss.Items.Add(new ToolStripStatusLabel("Máy chủ: " + ApiClient.BaseUrl) { ForeColor = Theme.ChuPhu, BorderSides = ToolStripStatusLabelBorderSides.Left });
            ss.Items.Add(_phien);
            _phien.ForeColor = Theme.ChuPhu;
            _phien.BorderSides = ToolStripStatusLabelBorderSides.Left;

            Controls.Add(_noiDung);
            Controls.Add(dau);
            Controls.Add(menu);
            Controls.Add(ss);

            Trang.BaoTrangThai = (msg, loi) =>
            {
                if (IsDisposed) return;
                _tt.Text = (msg ?? "").Replace("&", "&&");
                _tt.ForeColor = loi ? Theme.Loi : Theme.ChuPhu;
            };
            Trang.ChuyenMuc = async (key, thamSo) =>
            {
                int i = _muc.FindIndex(m => m.Key == key);
                if (i < 0) return;
                await ChonAsync(i);
                if (thamSo != null) _trang[key].NhanThamSo(thamSo);
            };

            ApiClient.PhienKetThuc += KhiPhienKetThuc;
            Application.AddMessageFilter(this);
            _dongHo.Tick += (_, _) => KiemTraNhanRoi();
            _dongHo.Start();
            Shown += async (_, _) => await ChonAsync(0);
            FormClosed += (_, _) =>
            {
                Application.RemoveMessageFilter(this);
                ApiClient.PhienKetThuc -= KhiPhienKetThuc;
                _dongHo.Stop();
            };
            CapNhatPhien();
        }

        private async Task ChonAsync(int i)
        {
            if (i == _dangChon) return;
            var m = _muc[i];
            if (!_trang.TryGetValue(m.Key, out var t))
            {
                t = m.Tao();
                _trang[m.Key] = t;
                t.Visible = false;
                _noiDung.Controls.Add(t);
            }
            _noiDung.SuspendLayout();
            foreach (Control c in _noiDung.Controls) c.Visible = c == t;
            _noiDung.ResumeLayout();
            for (int k = 0; k < _nutMenu.Count; k++)
            {
                _nutMenu[k].BackColor = k == i ? Theme.SidebarChon : Theme.Sidebar;
                _nutMenu[k].ForeColor = k == i ? Color.White : Theme.SidebarChu;
                _nutMenu[k].Font = new Font(k == i ? "Segoe UI Semibold" : "Segoe UI", 10.5f);
            }
            _dangChon = i;
            _tieuDe.Text = t.TieuDe;
            await t.MoAsync();
        }

        private Task LamMoiAsync() => _dangChon >= 0 ? _trang[_muc[_dangChon].Key].LamMoiAsync() : Task.CompletedTask;

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F5) { _ = LamMoiAsync(); return true; }
            if ((keyData & Keys.Control) == Keys.Control)
            {
                var k = keyData & ~Keys.Control;
                if (k >= Keys.D1 && k <= Keys.D9 && k - Keys.D1 < _muc.Count) { _ = ChonAsync(k - Keys.D1); return true; }
                if (k == Keys.D0 && _muc.Count >= 10) { _ = ChonAsync(9); return true; }
                if (k == Keys.L) { DangXuatHoi(); return true; }
            }
            if (_dangChon >= 0 && _trang[_muc[_dangChon].Key].XuLyPhim(keyData)) return true;
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // ---------- Phiên làm việc ----------
        public bool PreFilterMessage(ref Message m)
        {
            // chuột / bàn phím => còn thao tác
            if (m.Msg is 0x0100 or 0x0104 or 0x0201 or 0x0204 or 0x020A or 0x0200) _lanCuoi = DateTime.Now;
            return false;
        }

        private void KiemTraNhanRoi()
        {
            CapNhatPhien();
            if ((DateTime.Now - _lanCuoi).TotalMinutes >= ApiClient.IdleLockMinutes)
            {
                LyDoDong = "Phiên đã tự khóa sau " + ApiClient.IdleLockMinutes + " phút không thao tác. Vui lòng đăng nhập lại.";
                DangXuat = true;
                ApiClient.XoaPhien();
                Close();
            }
        }

        private void CapNhatPhien()
        {
            var con = ApiClient.IdleLockMinutes - (int)(DateTime.Now - _lanCuoi).TotalMinutes;
            _phien.Text = "Đăng nhập lúc " + ApiClient.DangNhapLuc.ToString("HH:mm") + " · tự khóa sau " + Math.Max(0, con) + " phút không thao tác";
        }

        private void KhiPhienKetThuc(string msg)
        {
            if (IsDisposed) return;
            BeginInvoke(() =>
            {
                if (IsDisposed || DangXuat) return;
                LyDoDong = msg;
                DangXuat = true;
                Close();
            });
        }

        private void DangXuatHoi()
        {
            if (!HopThoai.XacNhan(this, "Đăng xuất khỏi ứng dụng quản trị?")) return;
            DangXuat = true;
            ApiClient.XoaPhien();
            Close();
        }
    }
}

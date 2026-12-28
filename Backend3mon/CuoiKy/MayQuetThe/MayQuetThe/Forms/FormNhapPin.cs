using MayQuetThe.Api;

namespace MayQuetThe.Forms
{
    /// <summary>
    /// MÀN 2 – NHẬP PIN.
    /// Có server: PIN -> server -> đầu đọc -> CHIP tự so PIN, đúng mới giải mã thông tin + ảnh + số dư.
    /// Mất server: PIN gửi thẳng đầu đọc, chip tự kiểm PIN rồi trả CỜ ỦY QUYỀN người thuê đã cho (server ký ghi vào chip)
    /// => chỉ chạy các chức năng được ủy quyền; thông tin chủ thẻ chỉ giải mã khi được ủy quyền "xem thông tin".
    /// Sai: chip trừ 1 lượt (còn x lần); 0 lượt: thẻ bị khóa, máy đẩy thẻ ra.
    /// </summary>
    public partial class FormNhapPin : Form
    {
        private readonly PhienThe _phien;

        public FormNhapPin(PhienThe phien, int? soLanConLai, string canhBao)
        {
            InitializeComponent();
            GiaoDien.Ap(this);
            _phien = phien;
            // Chưa có PIN => chưa đọc được gì trong chip ngoài mã thẻ
            lblHoTen.Text = "Thẻ #" + phien.CardUid;
            lblPhong.Text = "Thông tin chủ thẻ được mã hóa trong chip – nhập PIN để giải mã";
            lblThongBao.Text = canhBao != null ? "" + canhBao
                             : soLanConLai.HasValue ? "Còn " + soLanConLai + " lần nhập PIN" : "";
            BoCuc(soLanConLai, canhBao != null);
        }

        // ============================ Bố cục ============================
        private readonly ChiBaoLuot _luot = new();
        private ThanhDau _dau;
        private System.Windows.Forms.Timer _kiemServer;

        /// <summary>
        /// Thẻ cắm đúng lúc server chậm / chập mạng (VD máy vừa bật, request đầu quá 4 giây) => phiên bị đánh dấu offline
        /// và trước đây KẸT offline tới khi rút thẻ, dù server đã sống lại. Giờ: đang offline thì 5 giây hỏi lại server 1 lần,
        /// và hỏi lần nữa ngay khi bấm OK; có server => chuyển phiên về online (đủ chức năng, server kiểm PIN).
        /// </summary>
        private async Task<bool> ThuKetNoiLaiAsync()
        {
            if (!_phien.Offline) return true;
            try
            {
                await Program.Api.DocDauDocAsync();
            }
            catch (ApiException)
            {
                return false;
            }
            _phien.Offline = false;
            _dau?.TrangThai("Đã kết nối server", Mau.Thanh);
            if (lblThongBao.Text.StartsWith("Mất kết nối server"))
            {
                lblThongBao.Text = "Đã kết nối lại server – nhập PIN để tiếp tục";
                lblThongBao.ForeColor = Mau.Thanh; // sau TextChanged (handler tô đỏ mọi thông báo lạ)
            }
            return true;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (!_phien.Offline) return;
            _kiemServer = new System.Windows.Forms.Timer { Interval = 5000 };
            _kiemServer.Tick += async (_, _) =>
            {
                _kiemServer.Stop();
                if (!await ThuKetNoiLaiAsync() && !IsDisposed) _kiemServer.Start();
            };
            _kiemServer.Start();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _kiemServer?.Dispose();
            base.OnFormClosed(e);
        }

        private void BoCuc(int? soLanConLai, bool canhBao)
        {
            SuspendLayout();
            GiaoDien.NgungTuDong(this);
            ClientSize = new Size(1040, 740);
            MinimumSize = new Size(940, 700);
            BackColor = Mau.Nen;
            Text = "Nhập mã PIN – thẻ #" + _phien.CardUid;
            var dau = new ThanhDau { Phu = "Thẻ #" + _phien.CardUid + "  ·  PIN được kiểm tra trực tiếp trên chip" };
            _dau = dau;
            dau.TrangThai(_phien.Offline ? "Offline – chip tự kiểm PIN" : "Đã kết nối server", _phien.Offline ? Mau.CanhBao : Mau.Thanh);
            var buoc = new ThanhBuoc { Buoc = 2 };

            // ---- Trái: thẻ + lượt còn lại + ghi chú ----
            var trai = Dung.The(new Padding(26, 20, 26, 18));
            trai.Dock = DockStyle.Fill;
            trai.Margin = new Padding(0, 0, 10, 0);
            var hinh = new HinhThe { Height = 214, BackColor = Mau.Khung };
            hinh.Dat(CheDoThe.CoThe, _phien.CardUid, "Mã hóa AES", "ĐÃ NHẬN");
            _luot.Dat(soLanConLai);
            Dung.Tach(lblHoTen); Dung.Tach(lblPhong);
            lblHoTen.Visible = false;
            lblPhong.Text = "Đúng PIN chip mới giải mã thông tin chủ thẻ"; lblPhong.Font = Mau.F(9); lblPhong.ForeColor = Mau.ChuPhu; lblPhong.TextAlign = ContentAlignment.MiddleCenter; lblPhong.AutoSize = false; lblPhong.Height = 34;
            Dung.XepDoc(trai,
                Dung.Nhan("Thẻ của bạn", Mau.FDam(12), Mau.Chu, cao: 30),
                hinh,
                lblPhong,
                Dung.Cach(8),
                _luot,
                Dung.Cach(6),
                Dung.DongGhiChu(Mau.IcKhien, "PIN không rời khỏi thẻ", "Chip tự so PIN, máy không lưu PIN; rút thẻ là xóa khỏi bộ nhớ.", Mau.Thanh),
                Dung.DongGhiChu(Mau.IcKhoa, "Sai 5 lần thẻ tự khóa", "Khi bị khóa, liên hệ chủ trọ để mở khóa.", Mau.Loi));

            // ---- Phải: ô PIN + bàn phím ----
            var phai = Dung.The(new Padding(34, 24, 34, 22));
            phai.Dock = DockStyle.Fill;
            phai.Margin = new Padding(10, 0, 0, 0);
            Dung.Tach(lblTieuDe); Dung.Tach(lblMoTa); Dung.Tach(lblThongBao); Dung.Tach(txtPin);
            lblTieuDe.Text = "Nhập mã PIN"; lblTieuDe.Font = Mau.FDam(18); lblTieuDe.ForeColor = Mau.Chu; lblTieuDe.AutoSize = false; lblTieuDe.Height = 42;
            lblMoTa.Text = "4–8 chữ số · gõ bàn phím số hoặc bấm trên màn hình";
            lblMoTa.Font = Mau.F(9.5f); lblMoTa.ForeColor = Mau.ChuPhu; lblMoTa.AutoSize = false; lblMoTa.Height = 26;
            lblThongBao.Font = Mau.FDam(10); lblThongBao.AutoSize = false; lblThongBao.Height = 32; lblThongBao.TextAlign = ContentAlignment.MiddleCenter;
            lblThongBao.ForeColor = canhBao ? Mau.CanhBao : Mau.ChuPhu;
            lblThongBao.TextChanged += (_, _) => lblThongBao.ForeColor =
                lblThongBao.Text.StartsWith("Còn ") || lblThongBao.Text.Contains("nhập PIN mới", StringComparison.OrdinalIgnoreCase) ? Mau.ChuPhu
                : lblThongBao.Text.Contains("đặt lại", StringComparison.OrdinalIgnoreCase) ? Mau.Thanh : Mau.Loi;
            var cham = new ODauPin(txtPin);
            // ô nhập thật nằm ngoài vùng nhìn thấy: vẫn nhận bàn phím, màn hình chỉ hiện chấm
            txtPin.Dock = DockStyle.None; txtPin.Location = new Point(-400, -400); txtPin.Size = new Size(10, 10); txtPin.TabIndex = 0;
            phai.Controls.Add(txtPin);

            var phim = new TableLayoutPanel { ColumnCount = 3, RowCount = 4, Height = 276, BackColor = Mau.Khung, Padding = new Padding(0, 6, 0, 0) };
            for (int i = 0; i < 3; i++) phim.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            for (int i = 0; i < 4; i++) phim.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
            var nut = new[] { btnSo1, btnSo2, btnSo3, btnSo4, btnSo5, btnSo6, btnSo7, btnSo8, btnSo9, btnXoa, btnSo0, btnOk };
            for (int i = 0; i < nut.Length; i++)
            {
                var b = Dung.Tach(nut[i]);
                b.Dock = DockStyle.Fill; b.Margin = new Padding(6);
                b.Font = Mau.FDam(b == btnXoa || b == btnOk ? 12 : 17);
                if (b == btnOk) { b.Text = "OK"; VeNut.Ap(b, KieuNut.Chinh, Mau.IcDung); }
                else if (b == btnXoa) { b.Text = "Xóa"; VeNut.Ap(b, KieuNut.Phim, Mau.IcXoa); }
                else VeNut.Ap(b, KieuNut.Phim);
                b.TabStop = false;
                phim.Controls.Add(b, i % 3, i / 3);
            }
            var khoiPhim = new Panel { Height = 280, BackColor = Mau.Khung };
            phim.Width = 380; phim.Height = 276;
            khoiPhim.Controls.Add(phim);
            khoiPhim.Resize += (_, _) => phim.Left = (khoiPhim.Width - phim.Width) / 2;
            var khoiCham = new Panel { Height = 64, BackColor = Mau.Khung };
            cham.Width = 380;
            khoiCham.Controls.Add(cham);
            khoiCham.Resize += (_, _) => cham.Left = (khoiCham.Width - cham.Width) / 2;
            Dung.XepDoc(phai, lblTieuDe, lblMoTa, Dung.Cach(8), khoiCham, lblThongBao, khoiPhim);

            var than = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(24, 20, 24, 20), BackColor = Mau.Nen };
            than.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 43));
            than.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 57));
            than.Controls.Add(trai, 0, 0);
            than.Controls.Add(phai, 1, 0);

            // ---- Thanh dưới ----
            var duoi = Dung.ThanhDuoi();
            Dung.Tach(btnQuenPin); Dung.Tach(btnRutThe);
            btnQuenPin.Dock = DockStyle.Left; btnQuenPin.Width = 150; btnQuenPin.Text = "Quên PIN?"; btnQuenPin.Font = Mau.FDam(10.5f);
            VeNut.Ap(btnQuenPin, KieuNut.Lien, Mau.IcKey);
            btnRutThe.Dock = DockStyle.Right; btnRutThe.Width = 160; btnRutThe.Text = "Rút thẻ"; btnRutThe.Font = Mau.FDam(10.5f);
            VeNut.Ap(btnRutThe, KieuNut.NguyHiem, Mau.IcRut);
            var meo = Dung.Nhan("Enter: xác nhận   ·   Esc: rút thẻ", Mau.F(9), Mau.ChuMo, DockStyle.Fill);
            meo.TextAlign = ContentAlignment.MiddleCenter; meo.BackColor = Mau.Khung;
            duoi.Controls.Add(meo);
            duoi.Controls.Add(btnQuenPin);
            duoi.Controls.Add(btnRutThe);

            Controls.Clear();
            Controls.Add(than);
            Controls.Add(duoi);
            Controls.Add(buoc);
            Controls.Add(dau);
            AcceptButton = btnOk;
            CancelButton = btnRutThe;
            ResumeLayout(true);
        }

        private void FormNhapPin_Shown(object sender, EventArgs e) => txtPin.Focus();

        /// <summary>Bàn phím số trên màn hình: 1 handler cho cả 10 nút số.</summary>
        private void btnSo_Click(object sender, EventArgs e)
        {
            if (txtPin.Text.Length < txtPin.MaxLength) txtPin.Text += ((Button)sender).Text;
            txtPin.Focus();
            txtPin.SelectionStart = txtPin.Text.Length;
        }

        private void btnXoa_Click(object sender, EventArgs e)
        {
            txtPin.Clear();
            txtPin.Focus();
        }

        /// <summary>Chỉ cho gõ chữ số.</summary>
        private void txtPin_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (!char.IsDigit(e.KeyChar) && !char.IsControl(e.KeyChar)) e.Handled = true;
        }

        /// <summary>Quên PIN: tự đặt lại nhiều lớp ngay tại máy (thẻ vẫn trong khe).</summary>
        private async void btnQuenPin_Click(object sender, EventArgs e)
        {
            using var f = new FormQuenPin(_phien.CardUid, _phien.HoTen);
            if (await CuaSo.MoAsync(f, this) == DialogResult.OK && !IsDisposed)
            {
                lblThongBao.Text = "PIN đã được đặt lại – nhập PIN mới";
                txtPin.Clear();
                txtPin.Focus();
            }
        }

        private async void btnOk_Click(object sender, EventArgs e)
        {
            string pin = txtPin.Text;
            if (pin.Length < 4)
            {
                lblThongBao.Text = "PIN gồm 4-8 chữ số";
                return;
            }
            Enabled = false;
            UseWaitCursor = true;
            try
            {
                _kiemServer?.Stop();
                await ThuKetNoiLaiAsync();
                if (!_phien.Offline)
                {
                    try
                    {
                        _phien.NapTuChip(await Program.Api.NhapPinAsync(_phien.CardUid, pin));
                    }
                    catch (ApiException ex) when (ex.Status == 0)
                    {
                        _phien.Offline = true; // server vừa mất kết nối
                    }
                }
                // Cờ ủy quyền + số tủ + hóa đơn chờ trả trong chip (chip kiểm PIN trước khi trả).
                // Có server cũng đọc luôn: lỡ mất server giữa phiên vẫn biết được làm gì.
                try
                {
                    _phien.NapVungOffline((await Program.DauDoc.DocVungOfflineAsync(_phien.CardUid, pin))["offlineHex"]?.ToString());
                }
                catch (ApiException ex) when (!_phien.Offline && ex.PinTriesRemaining == null)
                {
                    _phien.NapVungOffline(null); // có server: không đọc được vùng offline cũng không sao
                }
                if (_phien.Offline)
                {
                    if (_phien.Duoc(PhienThe.OffXem)) _phien.NapTuDauDoc(await Program.DauDoc.DocChipAsync(_phien.CardUid, pin));
                    else _phien.DangNhapOffline();
                }
                _phien.Pin = pin;
                DialogResult = DialogResult.OK; // sang màn chức năng
            }
            catch (ApiException ex)
            {
                txtPin.Clear();
                lblThongBao.Text = "" + ex.ThongBao;
                if (ex.PinTriesRemaining.HasValue) _luot.Dat(ex.PinTriesRemaining);
                if (ex.PinTriesRemaining == 0 || ex.Message.Contains("khóa", StringComparison.OrdinalIgnoreCase))
                {
                    FormThongBao.Hien(this, "Thẻ bị khóa – liên hệ chủ trọ để mở khóa", false);
                    DialogResult = DialogResult.Cancel; // đẩy thẻ ra
                }
            }
            finally
            {
                UseWaitCursor = false;
                Enabled = true;
                if (Visible) txtPin.Focus();
                if (_phien.Offline && DialogResult == DialogResult.None && !IsDisposed) _kiemServer?.Start();
            }
        }
    }
}

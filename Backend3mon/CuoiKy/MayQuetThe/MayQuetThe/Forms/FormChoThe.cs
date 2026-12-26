using System.Text.Json.Nodes;
using MayQuetThe.Api;

namespace MayQuetThe.Forms
{
    /// <summary>
    /// MÀN 1 – MỜI CẮM THẺ (giống cây quẹt thật).
    ///  • Máy tự dò đầu đọc mỗi giây. Bên cửa sổ thẻ bấm "Cắm thẻ" => máy hiện thẻ đó + bàn phím PIN.
    ///  • PIN đúng (chip tự kiểm) mới hiện các chức năng.
    ///  • Rút thẻ bên cửa sổ thẻ => phiên kết thúc ngay (đóng mọi màn, xóa PIN khỏi RAM).
    ///  • Bấm "Rút thẻ" trên máy / hết giờ / thẻ bị khóa => máy đẩy thẻ ra khỏi đầu đọc.
    ///  • Mỗi phiên đúng 1 thẻ: mọi lệnh gửi kèm mã thẻ của phiên, đầu đọc từ chối nếu thẻ khác.
    /// Cây dò khe thẻ THẲNG ở đầu đọc (trạng thái chip, khóa nằm trong chip). Server chạy nền: vừa cắm thẻ thì
    /// server ghi khóa xuống chip, tải mã cửa mới, nhận các lượt mở cổng lúc offline.
    /// Server sập => thẻ không bị khóa + PIN (chip tự kiểm) dùng được chức năng người thuê ủy quyền (cờ trong chip).
    /// </summary>
    public partial class FormChoThe : Form
    {
        private bool _dangDoc;          // đang gọi server dò đầu đọc
        private bool _trongPhien;       // đang có phiên (màn PIN / chức năng đang mở)
        private long _seqPhien = -1;    // lượt cắm thẻ của phiên hiện tại
        private long _seqDaXuLy = -1;   // lượt cắm thẻ đã xử lý (tránh mở lại phiên cho cùng 1 lần cắm)
        private string _lyDoNgoai;      // thẻ bị rút ra giữa phiên
        private bool _matKetNoi;        // lần dò trước không tới được server / đầu đọc
        private bool _dangDongBo;       // đang tải mã cửa / gửi nhật ký offline
        private bool _dangKiemServer;   // nhịp kiểm server đang chạy
        private bool _coServer;         // lần kiểm server gần nhất thành công

        public FormChoThe()
        {
            InitializeComponent();
            GiaoDien.Ap(this);
            Text = "Máy quẹt thẻ thông minh – " + Program.Api?.TerminalId;
            BoCuc();
        }

        // ============================ Bố cục ============================
        private readonly ThanhDau _dau = new();
        private readonly ThanhBuoc _buoc = new();
        private readonly HinhThe _hinh = new() { Dock = DockStyle.Fill };

        private void BoCuc()
        {
            SuspendLayout();
            GiaoDien.NgungTuDong(this);
            ClientSize = new Size(1040, 740);
            MinimumSize = new Size(940, 700);
            BackColor = Mau.Nen;
            _dau.Phu = "Trạm " + (Program.Api?.TerminalId ?? "—") + "  ·  Đầu đọc thẻ chip, xác thực RSA-1024";

            // ---- Khu thẻ (trái) ----
            var trai = Dung.The(new Padding(28, 22, 28, 22));
            trai.Dock = DockStyle.Fill;
            trai.Margin = new Padding(0, 0, 10, 0);
            Dung.Tach(lblTieuDe); Dung.Tach(lblKhe); Dung.Tach(lblChuThe); Dung.Tach(lblMoTa); Dung.Tach(pnlKhe);
            lblTieuDe.AutoSize = false; lblTieuDe.Height = 40; lblTieuDe.Font = Mau.FDam(17); lblTieuDe.ForeColor = Mau.Chu;
            lblKhe.Dock = DockStyle.Bottom; lblKhe.Height = 40; lblKhe.Font = Mau.FDam(15); lblKhe.TextAlign = ContentAlignment.MiddleCenter;
            lblChuThe.Dock = DockStyle.Bottom; lblChuThe.Height = 64; lblChuThe.Font = Mau.F(10.5f); lblChuThe.ForeColor = Mau.ChuPhu;
            lblChuThe.TextAlign = ContentAlignment.TopCenter;
            trai.Controls.Add(_hinh);
            trai.Controls.Add(lblKhe);
            trai.Controls.Add(lblChuThe);
            lblTieuDe.Dock = DockStyle.Top;
            trai.Controls.Add(lblTieuDe);
            foreach (var l in new[] { lblTieuDe, lblKhe, lblChuThe }) { l.BackColor = Mau.Khung; l.UseMnemonic = false; }
            _hinh.BackColor = Mau.Khung;

            // ---- Hướng dẫn + bảo mật (phải) ----
            var phai = Dung.The(new Padding(24, 20, 20, 16));
            phai.Dock = DockStyle.Fill;
            phai.Margin = new Padding(10, 0, 0, 0);
            Dung.XepDoc(phai,
                Dung.Nhan("Cách sử dụng", Mau.FDam(12), Mau.Chu, cao: 32),
                Dung.DongGhiChu("1", "Cắm thẻ vào đầu đọc", "Bên cửa sổ thẻ: chọn thẻ rồi bấm \"Cắm thẻ\". Máy tự nhận thẻ.", Mau.Chinh),
                Dung.DongGhiChu("2", "Nhập mã PIN", "Chip tự kiểm PIN. Đúng PIN chip mới giải mã thông tin chủ thẻ.", Mau.Chinh),
                Dung.DongGhiChu("3", "Chọn giao dịch", "Mở cổng, tủ bưu kiện, mượn / trả đồ, trả điện nước, đổi PIN.", Mau.Chinh),
                Dung.Cach(10),
                Dung.Nhan("Bảo mật", Mau.FDam(12), Mau.Chu, cao: 32),
                Dung.DongGhiChu(Mau.IcKhien, "Mỗi phiên đúng 1 thẻ", "Rút thẻ ở bất kỳ bước nào là kết thúc phiên, PIN bị xóa khỏi bộ nhớ.", Mau.Thanh),
                Dung.DongGhiChu(Mau.IcKhoa, "Sai PIN 5 lần – khóa thẻ", "Khóa nằm trong chip, chỉ chủ trọ mở được.", Mau.Loi),
                Dung.DongGhiChu(Mau.IcMang, "Hoạt động cả khi mất mạng", "Dùng các chức năng người thuê đã ủy quyền; có mạng lại tự gửi lên server.", Mau.ThongTin));

            var than = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(24, 20, 24, 20), BackColor = Mau.Nen };
            than.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 63));
            than.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 37));
            than.Controls.Add(trai, 0, 0);
            than.Controls.Add(phai, 1, 0);

            // ---- Thanh dưới ----
            var duoi = Dung.ThanhDuoi();
            Dung.Tach(lblThongBao); Dung.Tach(btnRutThe);
            btnRutThe.Dock = DockStyle.Right; btnRutThe.Width = 176; btnRutThe.Text = "Đẩy thẻ ra"; btnRutThe.Font = Mau.FDam(10.5f);
            VeNut.Ap(btnRutThe, KieuNut.NguyHiem, Mau.IcRut);
            lblThongBao.Dock = DockStyle.Fill; lblThongBao.TextAlign = ContentAlignment.MiddleLeft; lblThongBao.Font = Mau.F(10.5f);
            lblThongBao.ForeColor = Mau.Chu; lblThongBao.BackColor = Mau.Khung; lblThongBao.UseMnemonic = false; lblThongBao.AutoEllipsis = true;
            duoi.Controls.Add(lblThongBao);
            duoi.Controls.Add(btnRutThe);

            Controls.Clear();
            Controls.Add(than);
            Controls.Add(duoi);
            Controls.Add(_buoc);
            Controls.Add(_dau);
            ResumeLayout(true);
        }

        /// <summary>Cập nhật viên trạng thái kết nối trên thanh đầu.</summary>
        private void CapNhatKetNoi()
        {
            if (_matKetNoi) _dau.TrangThai("Không đọc được đầu đọc", Mau.Loi);
            else if (_coServer) _dau.TrangThai("Đã kết nối server", Mau.Thanh);
            else _dau.TrangThai("Mất kết nối server – chế độ offline", Mau.CanhBao);
        }

        private void FormChoThe_Load(object sender, EventArgs e)
        {
            HienCho();
            // Mở màn giả lập cổng / tủ / kho ngay cạnh cây quẹt
            Program.GiaLap = new FormGiaLap();
            var man = Screen.FromControl(this).WorkingArea;
            Program.GiaLap.Location = new Point(Math.Min(Right + 8, man.Right - Program.GiaLap.Width), Top);
            Program.GiaLap.Show(); // không owner: cửa sổ độc lập, bấm vào là nổi lên
            FormClosed += (_, _) => { Program.GiaLap.ChoPhepDong = true; Program.GiaLap.Close(); };
            tmrDauDoc.Start();
        }

        // ============================ Dò đầu đọc (thẳng, không qua server) ============================
        private async void tmrDauDoc_Tick(object sender, EventArgs e)
        {
            _ = KiemServerAsync(); // chạy nền, không bao giờ chặn việc đọc thẻ
            if (_dangDoc) return;
            _dangDoc = true;
            try
            {
                JsonObject r = await DocDauDocAsync();
                if (_matKetNoi)
                {
                    _matKetNoi = false;
                    lblThongBao.Text = _coServer ? "" : ThongBaoOffline;
                }
                bool coThe = r["cardPresent"]?.GetValue<bool>() == true;
                long seq = r["insertSeq"]?.GetValue<long>() ?? 0;

                if (_trongPhien)
                {
                    // Thẻ bị rút ra (hoặc đổi thẻ khác) giữa phiên => kết thúc phiên ngay
                    if (!coThe || seq != _seqPhien) KetThucTuNgoai("Thẻ đã được rút ra – kết thúc phiên");
                    return;
                }
                if (!coThe)
                {
                    _seqDaXuLy = seq;
                    HienCho();
                    return;
                }
                if (seq == _seqDaXuLy) return; // lần cắm này đã xử lý, chờ rút thẻ

                // Vừa cắm thẻ + có server => server ghi khóa + cờ ủy quyền/số tủ/hóa đơn xuống chip trước, rồi đọc lại chip
                if (_coServer && await DongBoTheVuaCamAsync()) r = await DocDauDocAsync();
                HienThe(r);
                string chip = r["chipState"]?.ToString();
                if (chip == "BLANK")
                {
                    // KHÔNG đánh dấu đã xử lý: thẻ trắng nằm trong máy để chủ trọ cấp, cấp xong lần dò sau tự mở phiên
                    lblThongBao.Text = _coServer
                        ? "Thẻ TRẮNG – để nguyên trong máy, chủ trọ bấm \"Cấp thẻ\" trên app (cấp xong máy tự nhận)"
                        : "Thẻ TRẮNG – mất kết nối server nên chưa cấp được, hãy rút thẻ ra";
                    btnRutThe.Enabled = true;
                    return;
                }
                _seqDaXuLy = seq;
                if (chip == "LOCKED")
                {
                    // Khóa nằm TRONG CHIP: có hay không có server cũng không mở phiên, chỉ admin mở khóa
                    lblThongBao.Text = "Thẻ đang bị KHÓA – liên hệ admin (chủ trọ) mở khóa rồi cắm lại";
                    btnRutThe.Enabled = true;
                    return;
                }
                if (chip != "PERSONALIZED")
                {
                    lblThongBao.Text = "Chip ở trạng thái lạ (" + chip + ") – hãy rút thẻ ra";
                    btnRutThe.Enabled = true;
                    return;
                }
                lblThongBao.Text = _coServer ? "" : ThongBaoOffline;
                _trongPhien = true;
                _seqPhien = seq;
                _lyDoNgoai = null;
                // Mở phiên SAU khi Tick kết thúc: timer vẫn phải dò tiếp để biết thẻ bị rút
                BeginInvoke(new Action(async () => await BatDauPhienAsync(r, !_coServer)));
            }
            catch (ApiException ex)
            {
                _matKetNoi = true;
                lblThongBao.Text = "Không đọc được đầu đọc của cây – đang tự thử lại… (" + ex.ThongBao + ")";
            }
            finally
            {
                _dangDoc = false;
                CapNhatKetNoi();
            }
        }

        private long _verTu = long.MinValue; // version dãy tủ lần tải trước

        private const string ThongBaoOffline =
            "MẤT KẾT NỐI SERVER – thẻ (không bị khóa) + PIN dùng được các chức năng người thuê đã ủy quyền offline.";

        /// <summary>
        /// NHỊP SERVER (chạy nền mỗi giây): biết server còn sống không, tải mã cửa mới, gửi việc làm lúc offline.
        /// Server sập / sống lại => chỉ đổi dòng thông báo, cây vẫn đọc thẻ bình thường.
        /// </summary>
        private async Task KiemServerAsync()
        {
            if (_dangKiemServer) return;
            _dangKiemServer = true;
            try
            {
                JsonObject r = await Program.Api.DocDauDocAsync();
                if (!_coServer)
                {
                    _coServer = true;
                    lblThongBao.Text = "Đã kết nối server";
                    _ = Program.GiaLap?.TaiSoDoTuAsync();
                    _ = DongBoMaCuaAsync();
                }
                // Mã cửa đổi trên server => version khác => cập nhật NGAY; có việc offline chờ gửi => gửi luôn
                // Chủ trọ thêm / xóa / giao tủ trong app => version dãy tủ đổi => vẽ lại dãy tủ bên màn giả lập ngay
                long verTu = r["lockerVersion"]?.GetValue<long>() ?? 0;
                if (verTu != _verTu)
                {
                    _verTu = verTu;
                    _ = Program.GiaLap?.TaiSoDoTuAsync();
                }
                long ver = r["doorCodeVersion"]?.GetValue<long>() ?? 0;
                if (ver != MaCua.Version || MaCua.LanDongBo == DateTime.MinValue || MaCua.ChoGui() != null) _ = DongBoMaCuaAsync();
            }
            catch (ApiException)
            {
                if (_coServer || !_daBaoOffline)
                {
                    _daBaoOffline = true;
                    if (!_trongPhien) lblThongBao.Text = ThongBaoOffline;
                }
                _coServer = false;
            }
            finally
            {
                _dangKiemServer = false;
            }
        }

        private bool _daBaoOffline;

        /// <summary>Thẻ vừa cắm: gọi server 1 lần để server ghi khóa xuống chip. true = server đã xử lý.</summary>
        private async Task<bool> DongBoTheVuaCamAsync()
        {
            try
            {
                await Program.Api.DocDauDocAsync();
                return true;
            }
            catch (ApiException)
            {
                _coServer = false;
                return false;
            }
        }

        /// <summary>Hỏi THẲNG đầu đọc: có thẻ không, mã thẻ, trạng thái chip (BLANK / PERSONALIZED / LOCKED).</summary>
        private static async Task<JsonObject> DocDauDocAsync()
        {
            JsonObject s = await Program.DauDoc.TrangThaiAsync();
            string uid = s["cardUid"]?.ToString() ?? "";
            bool coThe = s["cardPresent"]?.GetValue<bool>() == true && uid.Length > 0;
            return new JsonObject
            {
                ["cardPresent"] = coThe,
                ["cardUid"] = coThe ? uid : null,
                ["insertSeq"] = s["insertSeq"]?.GetValue<long>() ?? 0,
                ["chipState"] = s["cardState"]?.ToString(),
                ["pinTriesRemaining"] = s["pinTriesRemaining"]?.DeepClone()
            };
        }

        /// <summary>Tải mã cửa (bản băm) + thẻ bị khóa từ server, gửi nhật ký mở cổng lúc offline.</summary>
        private async Task DongBoMaCuaAsync()
        {
            if (_dangDongBo) return;
            _dangDongBo = true;
            try
            {
                long cu = MaCua.Version;
                MaCua.CapNhat(await Program.Api.DongBoMaCuaAsync());
                if (cu >= 0 && cu != MaCua.Version) lblThongBao.Text = "Mã cửa vừa được đổi trên server – đã cập nhật";
                // Gửi việc đã làm lúc mất server
                JsonArray log = MaCua.ChoGui();
                if (log != null)
                {
                    int n = log.Count;
                    var r = await Program.Api.DongBoOfflineAsync(log);
                    MaCua.DaGui(n);
                    var cb = r["warnings"] as JsonArray;
                    lblThongBao.Text = "Đã gửi " + n + " việc làm lúc offline lên server"
                        + (cb != null && cb.Count > 0 ? "  " + string.Join(" | ", cb.Select(x => x?.ToString())) : "");
                }
            }
            catch (ApiException)
            {
                // lần dò sau thử lại
            }
            finally
            {
                _dangDongBo = false;
            }
        }

        // ============================ Phiên 1 thẻ ============================
        private async Task BatDauPhienAsync(JsonObject r, bool offline)
        {
            string uid = r["cardUid"]?.ToString();
            btnRutThe.Enabled = false;
            // Chưa nhập PIN: chỉ biết MÃ THẺ (họ tên, phòng… mã hóa trong chip, đúng PIN mới đọc ra)
            var phien = new PhienThe { CardUid = uid, Offline = offline };
            string lyDo = "Đã rút thẻ – phiên làm việc kết thúc";
            try
            {
                string canhBao = offline ? "Mất kết nối server – chỉ dùng được chức năng bạn đã ủy quyền offline" : null;
                int? tries = r["pinTriesRemaining"] is JsonValue tv && tv.TryGetValue(out int t) ? t : null;

                while (true)
                {
                    // ② Nhập PIN – đúng PIN mới sang màn chức năng
                    // Các màn mở KHÔNG CHẶN: kéo tự do, bấm màn nào màn đó nổi lên (cây quẹt, giả lập vẫn dùng được)
                    bool pinDung;
                    using (var f = new FormNhapPin(phien, tries, canhBao))
                    {
                        pinDung = await CuaSo.MoAsync(f, this, khoaNutCuaCanh: false) == DialogResult.OK;
                    }
                    if (!pinDung || _lyDoNgoai != null) break;

                    // ③ Chức năng – đến khi rút thẻ / hết giờ / thẻ bị khóa / đổi PIN
                    using var g = new FormChucNang(phien);
                    await CuaSo.MoAsync(g, this, khoaNutCuaCanh: false);
                    lyDo = g.LyDoKetThuc ?? lyDo;
                    if (!g.CanNhapLaiPin || _lyDoNgoai != null) break;

                    // Vừa đổi PIN: đăng xuất, thẻ vẫn trong khe => quay lại màn nhập PIN (phiên mới, PIN cũ đã xóa)
                    phien.Xoa();
                    phien = new PhienThe { CardUid = uid, Offline = phien.Offline };
                    tries = null;
                    canhBao = "Đã đổi PIN – nhập PIN MỚI để tiếp tục";
                }
            }
            finally
            {
                phien.Xoa(); // PIN không còn trong bộ nhớ
                _trongPhien = false;
            }

            if (_lyDoNgoai != null)
            {
                lyDo = _lyDoNgoai; // người dùng đã rút thẻ ở đầu đọc
            }
            else
            {
                await DayTheRaAsync(); // kết thúc trên máy => máy đẩy thẻ ra
            }
            lblThongBao.Text = lyDo;
            HienCho();
        }

        /// <summary>Thẻ bị rút khỏi đầu đọc: đóng mọi màn đang mở của phiên.</summary>
        private void KetThucTuNgoai(string lyDo)
        {
            _lyDoNgoai = lyDo;
            foreach (Form f in Application.OpenForms.Cast<Form>().Reverse().ToList())
            {
                if (f != this && f is not FormGiaLap && !f.IsDisposed) f.Close();
            }
        }

        private async void btnRutThe_Click(object sender, EventArgs e) => await DayTheRaAsync();

        private async Task DayTheRaAsync()
        {
            try
            {
                await Program.DauDoc.DayTheRaAsync(); // cây tự đẩy thẻ ra qua đầu đọc, không cần server
                btnRutThe.Enabled = false;
            }
            catch (ApiException ex)
            {
                lblThongBao.Text = "Không đẩy được thẻ ra: " + ex.ThongBao;
                btnRutThe.Enabled = true;
            }
        }

        // ============================ Hiển thị ============================
        private void HienCho()
        {
            lblTieuDe.Text = "Mời cắm thẻ";
            lblKhe.Text = "Đang chờ thẻ…";
            lblKhe.ForeColor = Mau.ChuPhu;
            lblChuThe.Text = "Máy tự nhận thẻ và mở bàn phím nhập PIN";
            _hinh.Dat(CheDoThe.Cho, null, null, null);
            _buoc.Buoc = 1;
            btnRutThe.Enabled = false;
        }

        private void HienThe(JsonObject r)
        {
            // Chỉ hiện dữ liệu đọc từ THẺ: mã thẻ + trạng thái chip. Thông tin chủ thẻ nằm mã hóa trong chip.
            bool reg = r["chipState"]?.ToString() == "PERSONALIZED";
            string chip = r["chipState"]?.ToString() switch
            {
                "PERSONALIZED" => "đã cá nhân hóa",
                "BLANK" => "thẻ trắng",
                "LOCKED" => "BỊ KHÓA",
                var s => s ?? "—"
            };
            string st = r["chipState"]?.ToString();
            lblTieuDe.Text = reg ? "Đã nhận thẻ" : st == "LOCKED" ? "Thẻ đang bị khóa" : st == "BLANK" ? "Thẻ chưa được cấp" : "Không dùng được thẻ này";
            lblKhe.Text = "Thẻ #" + r["cardUid"];
            lblKhe.ForeColor = reg ? Mau.Chinh : Mau.Loi;
            lblChuThe.Text = "Chip: " + chip
                + (reg ? "\nThông tin chủ thẻ được mã hóa trong chip – nhập PIN để chip giải mã"
                       : st == "LOCKED" ? "\nKhóa lưu trong chip – chỉ chủ trọ mở được" : "\nChủ trọ cấp thẻ trên ứng dụng quản trị");
            _hinh.Dat(st == "BLANK" ? CheDoThe.Trang : st == "LOCKED" ? CheDoThe.Khoa : CheDoThe.CoThe,
                r["cardUid"]?.ToString(), reg ? "Mã hóa AES" : "", reg ? "SẴN SÀNG" : st == "LOCKED" ? "BỊ KHÓA" : "");
            _buoc.Buoc = reg ? 2 : 1;
        }
    }
}

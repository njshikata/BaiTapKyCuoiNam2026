using System.Globalization;
using QuanTriQLPT.Api;

namespace QuanTriQLPT.Ui
{
    /// <summary>
    /// HỘP THOẠI NHẬP LIỆU dựng nhanh: khai báo trường => tự xếp nhãn / ô nhập, kiểm tra bắt buộc, gọi server khi bấm Lưu.
    /// Server báo lỗi => hiện ngay trong hộp, KHÔNG mất dữ liệu đã nhập. Enter = Lưu (trừ ô nhiều dòng), Esc = Hủy.
    /// </summary>
    public class HopThoai : Form
    {
        private readonly TableLayoutPanel _bang;
        private readonly Label _loi;
        private readonly Button _ok;
        private readonly Dictionary<string, Control> _o = new();
        private readonly HashSet<string> _batBuoc = new();
        private readonly Dictionary<string, string> _nhanTruong = new();

        /// <summary>Gọi server khi bấm Lưu; ném ApiException/Exception => hiện lỗi, giữ hộp thoại.</summary>
        public Func<Task> KhiLuu { get; set; }
        /// <summary>Kiểm tra phía máy (trả về thông báo lỗi hoặc null).</summary>
        public Func<string> KiemTra { get; set; }

        public HopThoai(string tieuDe, int rong = 560, string nutOk = "Lưu")
        {
            Text = tieuDe;
            Font = Theme.F;
            BackColor = Theme.Khung;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            Width = rong;
            KeyPreview = true;

            var cuon = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(20, 16, 20, 4) };
            _bang = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, GrowStyle = TableLayoutPanelGrowStyle.AddRows };
            _bang.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
            _bang.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            cuon.Controls.Add(_bang);

            _loi = new Label { Dock = DockStyle.Top, AutoSize = false, Height = 0, ForeColor = Theme.Loi, Padding = new Padding(20, 4, 20, 0) };

            var day = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 58, Padding = new Padding(16, 12, 12, 12),
                BackColor = Color.FromArgb(248, 249, 250),
            };
            _ok = Theme.Nut(nutOk, Theme.Chinh, 110);
            var huy = Theme.Nut("Hủy", null, 90);
            huy.DialogResult = DialogResult.Cancel;
            _ok.Click += async (_, _) => await LuuAsync();
            day.Controls.Add(_ok);
            day.Controls.Add(huy);
            CancelButton = huy;

            Controls.Add(cuon);
            Controls.Add(_loi);
            Controls.Add(day);
            KeyDown += async (_, e) =>
            {
                if (e.KeyCode == Keys.Enter && ActiveControl is not TextBox { Multiline: true } && ActiveControl is not Button)
                {
                    e.SuppressKeyPress = true;
                    await LuuAsync();
                }
            };
        }

        public Button NutOk => _ok;

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            int cao = _bang.PreferredSize.Height + 58 + 40 + (Height - ClientSize.Height) + 12;
            var man = Screen.FromControl(this).WorkingArea;
            Height = Math.Min(cao, man.Height - 80);
            CenterToParent();
            _o.Values.FirstOrDefault(c => c.Enabled && c is not Label)?.Focus();
        }

        private void Them(string key, string nhan, Control c, bool batBuoc, int cao = 0)
        {
            var l = new Label
            {
                Text = nhan + (batBuoc ? " *" : ""), AutoSize = false, Dock = DockStyle.Fill, ForeColor = Theme.ChuPhu,
                TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0, 4, 8, 4),
            };
            c.Dock = DockStyle.Fill;
            c.Margin = new Padding(0, 4, 0, 4);
            if (cao > 0) c.Height = cao;
            int r = _bang.RowCount++;
            _bang.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _bang.Controls.Add(l, 0, r);
            _bang.Controls.Add(c, 1, r);
            if (cao > 0) l.TextAlign = ContentAlignment.TopLeft;
            if (key != null)
            {
                _o[key] = c;
                _nhanTruong[key] = nhan;
                if (batBuoc) _batBuoc.Add(key);
            }
        }

        // ============================ KHAI BÁO TRƯỜNG ============================
        public HopThoai Chu(string key, string nhan, string giaTri = "", bool batBuoc = false, int toiDa = 255, bool matKhau = false)
        {
            Them(key, nhan, new TextBox { Text = giaTri ?? "", MaxLength = toiDa, UseSystemPasswordChar = matKhau, BorderStyle = BorderStyle.FixedSingle }, batBuoc);
            return this;
        }

        public HopThoai NhieuDong(string key, string nhan, string giaTri = "", int cao = 120, int toiDa = 8000)
        {
            Them(key, nhan, new TextBox
            {
                Text = (giaTri ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n"), Multiline = true, ScrollBars = ScrollBars.Vertical,
                MaxLength = toiDa, AcceptsReturn = true, BorderStyle = BorderStyle.FixedSingle,
            }, false, cao);
            return this;
        }

        public HopThoai So(string key, string nhan, decimal? giaTri = null, bool batBuoc = false, decimal min = 0, decimal max = 10_000_000_000m, string donVi = null)
        {
            var n = new NumericUpDown
            {
                Minimum = min, Maximum = max, ThousandsSeparator = true, DecimalPlaces = 0, Increment = max > 100_000 ? 50_000 : 1,
                BorderStyle = BorderStyle.FixedSingle, TextAlign = HorizontalAlignment.Right,
            };
            if (giaTri is decimal v) n.Value = Math.Clamp(v, min, max);
            // Ô trống kể cả khi BẮT BUỘC: trước đây ô bắt buộc hiện sẵn giá trị tối thiểu (giá thuê 1đ) => quên nhập vẫn lưu được.
            // Để trống thì bước kiểm bắt buộc báo "Vui lòng nhập: …"
            else n.Text = "";
            n.Tag = donVi;
            Them(key, nhan + (donVi != null ? " (" + donVi + ")" : ""), n, batBuoc);
            return this;
        }

        public HopThoai Ngay(string key, string nhan, DateTime? giaTri, bool coTheTrong = false)
        {
            var d = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy", ShowCheckBox = coTheTrong };
            if (giaTri is DateTime v) d.Value = v;
            else if (coTheTrong) d.Checked = false;
            Them(key, nhan, d, !coTheTrong);
            return this;
        }

        public HopThoai Chon(string key, string nhan, IEnumerable<(string giaTri, string hienThi)> muc, string chon = null, bool batBuoc = true)
        {
            var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat };
            var ds = muc.ToList();
            foreach (var m in ds) c.Items.Add(new MucChon(m.giaTri, m.hienThi));
            int i = ds.FindIndex(m => m.giaTri == chon);
            if (i >= 0) c.SelectedIndex = i;
            else if (batBuoc && ds.Count > 0 && chon == null) c.SelectedIndex = -1;
            c.DropDownWidth = Math.Max(300, ds.Count == 0 ? 300 : ds.Max(m => TextRenderer.MeasureText(m.hienThi, Theme.F).Width) + 30);
            Them(key, nhan, c, batBuoc);
            return this;
        }

        public HopThoai Tick(string key, string nhan, bool giaTri, string moTa = null)
        {
            Them(key, nhan, new CheckBox { Checked = giaTri, Text = moTa ?? "", AutoSize = false }, false);
            return this;
        }

        public HopThoai GhiChu(string text, Color? mau = null)
        {
            var l = new Label { Text = text, AutoSize = true, MaximumSize = new Size(Width - 230, 0), ForeColor = mau ?? Theme.ChuPhu, Padding = new Padding(0, 2, 0, 6) };
            int r = _bang.RowCount++;
            _bang.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _bang.Controls.Add(new Label(), 0, r);
            _bang.Controls.Add(l, 1, r);
            return this;
        }

        public HopThoai Anh(string key, string nhan, bool batBuoc = false)
        {
            var p = new FlowLayoutPanel { AutoSize = true, Height = 40, WrapContents = false };
            var b = Theme.Nut("Chọn ảnh…");
            var l = new Label { AutoSize = true, ForeColor = Theme.ChuPhu, Text = "Chưa chọn", Margin = new Padding(4, 9, 0, 0) };
            var pic = new PictureBox { Width = 0, Height = 0, Visible = false };
            b.Click += (_, _) =>
            {
                using var ofd = new OpenFileDialog { Filter = "Ảnh|*.jpg;*.jpeg;*.png;*.bmp;*.webp", Title = nhan };
                if (ofd.ShowDialog(this) != DialogResult.OK) return;
                var fi = new FileInfo(ofd.FileName);
                if (fi.Length > 8 * 1024 * 1024) { BaoLoi("Ảnh quá lớn (tối đa 8 MB)"); return; }
                p.Tag = File.ReadAllBytes(ofd.FileName);
                l.Text = fi.Name + " · " + (fi.Length / 1024) + " KB";
                l.ForeColor = Theme.Chu;
            };
            p.Controls.Add(b);
            p.Controls.Add(l);
            Them(key, nhan, p, batBuoc);
            return this;
        }

        // ============================ ĐỌC GIÁ TRỊ ============================
        public string Str(string key) => _o[key] switch
        {
            TextBox t => t.Text.Trim(),
            ComboBox c => (c.SelectedItem as MucChon)?.GiaTri,
            _ => null
        };

        public decimal? Dec(string key) => _o[key] is NumericUpDown n && !string.IsNullOrWhiteSpace(n.Text) ? n.Value : null;
        public int? Int(string key) => Dec(key) is decimal d ? (int)d : null;
        public DateTime? Date(string key) => _o[key] is DateTimePicker d && (!d.ShowCheckBox || d.Checked) ? d.Value.Date : null;
        public string DateIso(string key) => Date(key) is DateTime d ? Fmt.Iso(d) : null;
        public bool Bool(string key) => _o[key] is CheckBox c && c.Checked;
        public byte[] Bytes(string key) => _o[key].Tag as byte[];
        public Control O(string key) => _o[key];

        public void BaoLoi(string msg)
        {
            _loi.Text = msg;
            _loi.Height = string.IsNullOrEmpty(msg) ? 0 : TextRenderer.MeasureText(msg, Theme.F, new Size(Width - 50, 0), TextFormatFlags.WordBreak).Height + 10;
        }

        private bool _dangLuu;

        private async Task LuuAsync()
        {
            if (_dangLuu) return;
            BaoLoi("");
            foreach (var k in _batBuoc)
            {
                bool trong = _o[k] switch
                {
                    TextBox t => string.IsNullOrWhiteSpace(t.Text),
                    ComboBox c => c.SelectedIndex < 0,
                    NumericUpDown n => string.IsNullOrWhiteSpace(n.Text),
                    FlowLayoutPanel p => p.Tag == null,
                    _ => false
                };
                if (trong) { BaoLoi("Vui lòng nhập: " + _nhanTruong[k]); _o[k].Focus(); return; }
            }
            var loi = KiemTra?.Invoke();
            if (loi != null) { BaoLoi(loi); return; }
            if (KhiLuu == null) { DialogResult = DialogResult.OK; return; }
            _dangLuu = true;
            var cu = _ok.Text;
            _ok.Enabled = false;
            _ok.Text = "Đang lưu…";
            UseWaitCursor = true;
            try
            {
                await KhiLuu();
                DialogResult = DialogResult.OK;
            }
            catch (ApiException ex)
            {
                BaoLoi(ex.Message);
                if (ex.Status == 401) DialogResult = DialogResult.Cancel;
            }
            catch (Exception ex)
            {
                BaoLoi(ex.Message);
            }
            finally
            {
                _dangLuu = false;
                UseWaitCursor = false;
                if (!IsDisposed) { _ok.Enabled = true; _ok.Text = cu; }
            }
        }

        // ============================ TIỆN ÍCH TĨNH ============================
        public static bool XacNhan(IWin32Window owner, string noiDung, string tieuDe = "Xác nhận", bool nguyHiem = false) =>
            MessageBox.Show(owner, noiDung, tieuDe, MessageBoxButtons.YesNo, nguyHiem ? MessageBoxIcon.Warning : MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2) == DialogResult.Yes;

        public static void Loi(IWin32Window owner, string noiDung) =>
            MessageBox.Show(owner, noiDung, "Không thực hiện được", MessageBoxButtons.OK, MessageBoxIcon.Error);

        public static void ThongBao(IWin32Window owner, string noiDung, string tieuDe = "Thông báo") =>
            MessageBox.Show(owner, noiDung, tieuDe, MessageBoxButtons.OK, MessageBoxIcon.Information);

        /// <summary>Hỏi 1 dòng chữ (lý do, mã…). Trả null nếu hủy.</summary>
        public static string Hoi(IWin32Window owner, string tieuDe, string nhan, string macDinh = "", bool batBuoc = true)
        {
            using var h = new HopThoai(tieuDe, 480, "Đồng ý").Chu("v", nhan, macDinh, batBuoc);
            return h.ShowDialog(owner) == DialogResult.OK ? h.Str("v") : null;
        }
    }

    public class MucChon
    {
        public string GiaTri { get; }
        public string HienThi { get; }
        public MucChon(string giaTri, string hienThi) { GiaTri = giaTri; HienThi = hienThi; }
        public override string ToString() => HienThi;
    }

    /// <summary>Cửa sổ xem chi tiết dạng "nhãn: giá trị" + các bảng phụ, chỉ đọc.</summary>
    public class CuaSoChiTiet : Form
    {
        private readonly FlowLayoutPanel _than;

        public CuaSoChiTiet(string tieuDe, int rong = 760, int cao = 640)
        {
            Text = tieuDe; Font = Theme.F; BackColor = Theme.Nen; StartPosition = FormStartPosition.CenterParent;
            Size = new Size(rong, cao); MinimizeBox = false; ShowInTaskbar = false; KeyPreview = true;
            _than = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(16) };
            _than.SizeChanged += (_, _) => { foreach (Control c in _than.Controls) c.Width = _than.ClientSize.Width - 36; };
            Controls.Add(_than);
            KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        }

        public CuaSoChiTiet Muc(string tieuDe, IEnumerable<(string nhan, string giaTri)> dong)
        {
            var k = new KhungNoiDung(tieuDe) { Width = Width - 60, Margin = new Padding(0, 0, 0, 12) };
            var t = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (var (nhan, gt) in dong)
            {
                int r = t.RowCount++;
                t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                t.Controls.Add(new Label { Text = nhan, AutoSize = true, ForeColor = Theme.ChuPhu, Margin = new Padding(0, 5, 8, 5) }, 0, r);
                t.Controls.Add(new TextBox
                {
                    Text = string.IsNullOrEmpty(gt) ? "—" : gt, ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = Theme.Khung,
                    Dock = DockStyle.Fill, Margin = new Padding(0, 5, 0, 5), Font = Theme.FDam,
                }, 1, r);
            }
            k.Than.Controls.Add(t);
            k.Height = t.PreferredSize.Height + 60;
            _than.Controls.Add(k);
            return this;
        }

        public CuaSoChiTiet VanBan(string tieuDe, string text, int cao = 200, bool mono = false)
        {
            var k = new KhungNoiDung(tieuDe) { Width = Width - 60, Height = cao, Margin = new Padding(0, 0, 0, 12) };
            k.Than.Controls.Add(new TextBox
            {
                Text = (text ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n"), Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = Theme.Khung, Font = mono ? Theme.FMono : Theme.F,
            });
            _than.Controls.Add(k);
            return this;
        }

        public CuaSoChiTiet Bang(string tieuDe, DataGridView g, int cao = 220)
        {
            var k = new KhungNoiDung(tieuDe) { Width = Width - 60, Height = cao, Margin = new Padding(0, 0, 0, 12) };
            k.Than.Controls.Add(g);
            _than.Controls.Add(k);
            return this;
        }
    }

    public static class ParseVi
    {
        public static bool TryDec(string s, out decimal d) =>
            decimal.TryParse(s, NumberStyles.Any, new CultureInfo("vi-VN"), out d) || decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out d);
    }
}

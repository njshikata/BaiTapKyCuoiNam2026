using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using QuanTriQLPT.Api;
using QuanTriQLPT.Ui;

namespace QuanTriQLPT.Pages
{
    /// <summary>
    /// BÁO CÁO &amp; THỐNG KÊ: doanh thu theo tháng / quý / năm, theo từng khoản (phòng, điện, nước, từng dịch vụ),
    /// điện nước tiêu thụ, theo khu / phòng, công nợ &amp; tuổi nợ, dòng tiền theo hình thức thanh toán, ví thẻ.
    /// Toàn bộ số liệu tính ở server (GET /api/landlord/reports), máy trạm chỉ hiển thị + xuất CSV.
    /// </summary>
    public class TrangBaoCao : Trang
    {
        public override string TieuDe => "Báo cáo & thống kê";

        // ----- Bộ lọc -----
        private readonly ComboBox _nhom = Theme.Chon(110, "Theo tháng", "Theo quý", "Theo năm");
        private readonly DateTimePicker _tu = ThangChon();
        private readonly DateTimePicker _den = ThangChon();
        private readonly ComboBox _khu = Theme.Chon(220, "Tất cả khu trọ");
        private readonly Label _moTa = NhanDem();
        private readonly TabControl _tab = new() { Dock = DockStyle.Fill, Font = Theme.F, Padding = new Point(14, 6) };
        private bool _dangDatLoc;
        private JsonNode _bc;

        // ----- Tổng hợp -----
        private readonly OSoLieu _oPhatSinh = new() { Nhan = "Tổng phát sinh" };
        private readonly OSoLieu _oDaThu = new() { Nhan = "Đã thu", Mau = Theme.Thanh };
        private readonly OSoLieu _oNoKy = new() { Nhan = "Còn nợ của kỳ đang xem", Mau = Theme.CanhBao };
        private readonly OSoLieu _oNoNay = new() { Nhan = "Tổng công nợ hiện tại", Mau = Theme.Loi };
        private readonly OSoLieu _oPhong = new() { Nhan = "Tiền phòng" };
        private readonly OSoLieu _oDien = new() { Nhan = "Tiền điện", Mau = Theme.CanhBao };
        private readonly OSoLieu _oNuoc = new() { Nhan = "Tiền nước", Mau = Theme.ThongTin };
        private readonly OSoLieu _oDichVu = new() { Nhan = "Dịch vụ khác", Mau = Color.FromArgb(109, 76, 150) };
        private readonly OSoLieu _oThucThu = new() { Nhan = "Thực thu (dòng tiền)", Mau = Theme.Thanh };
        private readonly OSoLieu _oTbThang = new() { Nhan = "Bình quân mỗi tháng" };
        private readonly OSoLieu _oTbPhong = new() { Nhan = "Bình quân mỗi phòng / tháng" };
        private readonly OSoLieu _oLapDay = new() { Nhan = "Tỷ lệ lấp đầy (hiện tại)", Mau = Theme.ThongTin };
        private readonly OSoLieu _oDuKien = new() { Nhan = "Tiền thuê dự kiến / tháng" };
        private readonly OSoLieu _oCoc = new() { Nhan = "Tiền cọc đang giữ", Mau = Theme.ThongTin };
        private readonly OSoLieu _oVi = new() { Nhan = "Ví thẻ thông minh", Mau = Theme.ChuPhu };
        private readonly OSoLieu _oHoaDon = new() { Nhan = "Hóa đơn trong kỳ", Mau = Theme.ChuPhu };
        private readonly BieuDoCot _bdKy = new() { Dock = DockStyle.Fill, TenA = "Phát sinh", TenB = "Đã thu" };
        private readonly BangDL _bKy = new();
        private readonly Label _ghiChu = new() { Dock = DockStyle.Top, Height = 26, ForeColor = Theme.ChuPhu, Font = Theme.FNho, UseMnemonic = false };

        // ----- Theo khoản thu -----
        private readonly BieuDoNgang _bdKhoan = new() { Dock = DockStyle.Fill, RongNhan = 190 };
        private readonly BangDL _bKhoan = new();
        private readonly BangDL _bMaTran = new();
        private string _cotMaTran = "";

        // ----- Điện nước -----
        private readonly BieuDoCot _bdDien = new() { Dock = DockStyle.Fill, MotChuoi = true, TenB = "Điện tiêu thụ (kWh)", MauB = Color.FromArgb(180, 105, 14), DinhDang = v => Fmt.So(v) };
        private readonly BieuDoCot _bdNuoc = new() { Dock = DockStyle.Fill, MotChuoi = true, TenB = "Nước tiêu thụ (m³)", MauB = Color.FromArgb(47, 93, 138), DinhDang = SoLe };
        private readonly BangDL _bDienNuoc = new();
        private readonly BangDL _bTieuThuPhong = new();

        // ----- Khu & phòng -----
        private readonly BangDL _bKhu = new();
        private readonly BangDL _bPhong = new();

        // ----- Công nợ -----
        private readonly BieuDoNgang _bdTuoiNo = new() { Dock = DockStyle.Fill, RongNhan = 165 };
        private readonly BangDL _bConNo = new();
        private readonly BangDL _bHdNo = new();

        // ----- Dòng tiền -----
        private readonly BieuDoNgang _bdHinhThuc = new() { Dock = DockStyle.Fill, RongNhan = 190 };
        private readonly BieuDoCot _bdDongTien = new() { Dock = DockStyle.Fill, MotChuoi = true, TenB = "Thực thu theo ngày nhận tiền", MauB = Theme.Thanh };
        private readonly BangDL _bThu = new();

        private static DateTimePicker ThangChon() => new()
        {
            Format = DateTimePickerFormat.Custom, CustomFormat = "MM/yyyy", ShowUpDown = true, Width = 96, Font = Theme.F, Margin = new Padding(0, 4, 8, 0),
        };

        public TrangBaoCao()
        {
            var nay = DateTime.Today;
            _den.Value = new DateTime(nay.Year, nay.Month, 1);
            _tu.Value = _den.Value.AddMonths(-11);
            _nhom.SelectedIndex = 0;
            _khu.SelectedIndex = 0;

            // ===== Thanh lọc =====
            var xem = Theme.Nut("Xem báo cáo", Theme.Chinh);
            xem.Click += async (_, _) => await LamMoiAsync();
            var xuat = Theme.Nut("Xuất toàn bộ báo cáo (CSV)");
            xuat.Click += (_, _) => XuatToanBo();
            var loc = Theme.ThanhCongCu(Theme.Nhan("Xem"), _nhom, Theme.Nhan("Từ"), _tu, Theme.Nhan("đến"), _den,
                Theme.Nhan("Khu"), _khu, xem, xuat);
            var nhanh = Theme.ThanhCongCu(Theme.Nhan("Chọn nhanh:", Theme.FNho, Theme.ChuPhu),
                NutNhanh("Tháng này", 0, 0, 0), NutNhanh("Quý này", 1, -1, 0), NutNhanh("6 tháng", 0, -5, 0),
                NutNhanh("12 tháng", 0, -11, 0), NutNhanh("Năm nay", 0, 99, 0), NutNhanh("Năm trước", 0, 98, 0),
                NutNhanh("3 năm theo quý", 1, -35, 0), NutNhanh("5 năm theo năm", 2, -59, 0), _moTa);
            _nhom.SelectedIndexChanged += async (_, _) => { if (!_dangDatLoc) await LamMoiAsync(); };
            _khu.SelectedIndexChanged += async (_, _) => { if (!_dangDatLoc) await LamMoiAsync(); };

            // ===== Bảng =====
            _bKy.Chu("period", "Kỳ", 70).So("invoices", "Số HĐ", 50).Tien("billed", "Phát sinh", 95).Tien("collected", "Đã thu", 95)
                .Tien("cashIn", "Thực thu", 90).Tien("debt", "Còn nợ", 85).Thuc("rate", "Tỷ lệ thu %", 65)
                .Tien("room", "Tiền phòng", 90).Tien("elec", "Tiền điện", 85).Tien("water", "Tiền nước", 80).Tien("svc", "Dịch vụ", 80)
                .Thuc("kwh", "Điện (kWh)", 70, "#,0").Thuc("m3", "Nước (m³)", 65, "#,0.#");

            _bKhoan.Chu("name", "Khoản thu", 130).Chu("cat", "Nhóm", 70).Tien("amount", "Số tiền", 95).Thuc("share", "Tỷ trọng %", 60)
                .Thuc("qty", "Số lượng", 65, "#,0.#").Chu("unit", "Đơn vị", 50).So("inv", "Số HĐ", 50).Tien("avg", "TB / hóa đơn", 80);

            _bDienNuoc.Chu("period", "Kỳ", 70).So("rooms", "Lượt ghi số", 60)
                .Thuc("kwh", "Điện (kWh)", 70, "#,0").Tien("ea", "Tiền điện", 85).Thuc("akwh", "TB kWh/phòng", 70, "#,0.#").Tien("ep", "Giá TB/kWh", 70)
                .Thuc("m3", "Nước (m³)", 65, "#,0.#").Tien("wa", "Tiền nước", 80).Thuc("am3", "TB m³/phòng", 65, "#,0.##").Tien("wp", "Giá TB/m³", 70);
            _bTieuThuPhong.Chu("prop", "Khu trọ", 110).Chu("room", "Phòng", 55).Chu("tenant", "Người thuê hiện tại", 120)
                .Thuc("kwh", "Điện (kWh)", 65, "#,0").Thuc("akwh", "TB kWh/kỳ", 65, "#,0.#").Tien("ea", "Tiền điện", 80)
                .Thuc("m3", "Nước (m³)", 60, "#,0.#").Thuc("am3", "TB m³/kỳ", 60, "#,0.##").Tien("wa", "Tiền nước", 75);

            _bKhu.Chu("name", "Khu trọ", 120).Chu("addr", "Địa chỉ", 150).So("rooms", "Phòng", 45).So("rented", "Đang thuê", 55)
                .Thuc("occ", "Lấp đầy %", 60).Tien("pot", "Tiềm năng/tháng", 90).Tien("billed", "Phát sinh", 90).Tien("col", "Đã thu", 90)
                .Thuc("rate", "Tỷ lệ thu %", 60).Tien("debt", "Nợ hiện tại", 85).Thuc("kwh", "kWh", 55, "#,0").Thuc("m3", "m³", 50, "#,0.#");
            _bPhong.Chu("prop", "Khu trọ", 110).Chu("room", "Phòng", 55).Chu("st", "Trạng thái", 70, true).Chu("tenant", "Người thuê", 120)
                .Tien("price", "Giá phòng", 80).So("inv", "Số HĐ", 45).Tien("billed", "Phát sinh", 85).Tien("col", "Đã thu", 85)
                .Tien("debt", "Nợ hiện tại", 80).Tien("rm", "Tiền phòng", 80).Tien("el", "Điện", 70).Tien("wt", "Nước", 70).Tien("sv", "Dịch vụ", 70);

            _bConNo.Chu("tenant", "Người thuê", 120).Chu("phone", "Điện thoại", 85).Chu("room", "Phòng", 55).Chu("prop", "Khu", 100)
                .Chu("code", "Số hợp đồng", 105).Chu("st", "Hợp đồng", 75, true).So("inv", "Số HĐ nợ", 55).Chu("cycles", "Các kỳ nợ", 110)
                .Tien("amount", "Tổng nợ", 90).Ngay("due", "Hạn sớm nhất", 80).So("days", "Trễ (ngày)", 55);
            _bHdNo.Chu("cycle", "Kỳ", 60).Chu("code", "Mã thanh toán", 85).Chu("tenant", "Người thuê", 120).Chu("room", "Phòng", 55).Chu("prop", "Khu", 100)
                .Tien("total", "Tổng HĐ", 85).Tien("paid", "Đã trả", 80).Tien("rem", "Còn lại", 85).Ngay("due", "Hạn", 75).So("days", "Trễ (ngày)", 55).Chu("bucket", "Nhóm tuổi nợ", 90, true);

            _bThu.Ngay("time", "Thời gian thu", 105, true).Chu("method", "Hình thức", 120, true).Tien("amount", "Số tiền", 90).Chu("cycle", "Kỳ HĐ", 60)
                .Chu("code", "Mã thanh toán", 85).Chu("tenant", "Người thuê", 120).Chu("room", "Phòng", 55).Chu("prop", "Khu", 100).Chu("tx", "Mã giao dịch", 140);

            _bConNo.NhapDup += x => ChuyenMuc("hopdong", "Q:" + x.S("contractCode"));
            _bHdNo.NhapDup += x => ChuyenMuc("hopdong", "Q:" + x.S("tenant"));
            _bPhong.NhapDup += x => ChuyenMuc("hoadon", "R:" + x.L("roomId"));

            // ===== Các tab =====
            _tab.TabPages.Add(TabTongHop());
            _tab.TabPages.Add(TabKhoan());
            _tab.TabPages.Add(TabDienNuoc());
            _tab.TabPages.Add(TabKhuPhong());
            _tab.TabPages.Add(TabCongNo());
            _tab.TabPages.Add(TabDongTien());

            var than = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 4, 16, 12) };
            than.Controls.Add(_tab);
            loc.Dock = DockStyle.Top; nhanh.Dock = DockStyle.Top;
            loc.Padding = new Padding(16, 8, 16, 0); nhanh.Padding = new Padding(16, 0, 16, 4);
            Controls.Add(than);
            Controls.Add(nhanh);
            Controls.Add(loc);
        }

        /// <summary>Nút chọn nhanh khoảng thời gian. lui: số tháng lùi (99 = năm nay, 98 = năm trước).</summary>
        private Button NutNhanh(string ten, int nhom, int lui, int _)
        {
            var b = Theme.Nut(ten);
            b.Font = Theme.FNho; b.Height = 28; b.Padding = new Padding(4, 0, 4, 0);
            b.Click += async (_, _) =>
            {
                var t = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
                DateTime tu, den;
                if (lui == 99) { tu = new DateTime(t.Year, 1, 1); den = new DateTime(t.Year, 12, 1); }
                else if (lui == 98) { tu = new DateTime(t.Year - 1, 1, 1); den = new DateTime(t.Year - 1, 12, 1); }
                else if (nhom == 1 && lui == -1) { int q = (t.Month - 1) / 3; tu = new DateTime(t.Year, q * 3 + 1, 1); den = tu.AddMonths(2); }
                else { den = t; tu = t.AddMonths(lui); if (nhom == 1) tu = new DateTime(tu.Year, ((tu.Month - 1) / 3) * 3 + 1, 1); if (nhom == 2) tu = new DateTime(tu.Year, 1, 1); }
                _dangDatLoc = true;
                _nhom.SelectedIndex = nhom; _tu.Value = tu; _den.Value = den;
                _dangDatLoc = false;
                await LamMoiAsync();
            };
            return b;
        }

        // ================= Dựng giao diện từng tab =================

        private static TabPage Tab(string ten, Control c)
        {
            var p = new TabPage(ten) { BackColor = Theme.Nen, Padding = new Padding(0, 10, 0, 0), UseVisualStyleBackColor = false };
            c.Dock = DockStyle.Fill;
            p.Controls.Add(c);
            return p;
        }

        /// <summary>Khung có tiêu đề + nút xuất CSV cho bảng.</summary>
        private KhungNoiDung Khung(string tieuDe, Control c, BangDL xuat = null, string tenFile = null)
        {
            var k = new KhungNoiDung(null) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 10, 10) };
            var dau = new Panel { Dock = DockStyle.Top, Height = 34, BackColor = Theme.Khung };
            dau.Controls.Add(new Label { Text = tieuDe, Dock = DockStyle.Fill, Font = Theme.FMuc, ForeColor = Theme.Chu, UseMnemonic = false, TextAlign = ContentAlignment.TopLeft });
            if (xuat != null)
            {
                var b = Theme.Nut("Xuất CSV");
                b.Dock = DockStyle.Right; b.Font = Theme.FNho; b.Height = 28;
                b.Click += (_, _) => xuat.XuatCsv(FindForm(), tenFile ?? "bao-cao");
                dau.Controls.Add(b);
            }
            c.Dock = DockStyle.Fill;
            k.Than.Controls.Add(c);
            k.Than.Controls.Add(dau);
            return k;
        }

        private static TableLayoutPanel Luoi(int cot, int hang, float[] rongCot, float[] caoHang)
        {
            var t = new TableLayoutPanel { ColumnCount = cot, RowCount = hang, Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = Padding.Empty };
            foreach (var w in rongCot) t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, w));
            foreach (var h in caoHang) t.RowStyles.Add(new RowStyle(SizeType.Percent, h));
            return t;
        }

        private TabPage TabTongHop()
        {
            var cuon = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(0, 0, 6, 0) };
            var luoi = new LuoiTuDong { Dock = DockStyle.Top, RongToiThieu = 250 };
            luoi.Controls.AddRange(new Control[] { _oPhatSinh, _oDaThu, _oNoKy, _oNoNay, _oPhong, _oDien, _oNuoc, _oDichVu,
                _oThucThu, _oTbThang, _oTbPhong, _oLapDay, _oDuKien, _oCoc, _oVi, _oHoaDon });
            _oNoKy.Click += (_, _) => _tab.SelectedIndex = 4;
            _oNoNay.Click += (_, _) => _tab.SelectedIndex = 4;
            _oDien.Click += (_, _) => _tab.SelectedIndex = 2;
            _oNuoc.Click += (_, _) => _tab.SelectedIndex = 2;
            _oPhong.Click += (_, _) => _tab.SelectedIndex = 1;
            _oDichVu.Click += (_, _) => _tab.SelectedIndex = 1;
            _oThucThu.Click += (_, _) => _tab.SelectedIndex = 5;
            _oVi.Click += (_, _) => _tab.SelectedIndex = 5;
            _oLapDay.Click += (_, _) => _tab.SelectedIndex = 3;
            _oTbPhong.Click += (_, _) => _tab.SelectedIndex = 3;

            var kBd = Khung("Phát sinh và đã thu theo kỳ", _bdKy);
            kBd.Dock = DockStyle.Top; kBd.Height = 300;
            var kBang = Khung("Chi tiết từng kỳ", _bKy.G, _bKy, "doanh-thu-theo-ky");
            kBang.Dock = DockStyle.Top; kBang.Height = 430;
            var cach1 = new Panel { Dock = DockStyle.Top, Height = 4 };
            var cach2 = new Panel { Dock = DockStyle.Top, Height = 12 };
            cuon.Controls.Add(_ghiChu);
            cuon.Controls.Add(kBang);
            cuon.Controls.Add(cach2);
            cuon.Controls.Add(kBd);
            cuon.Controls.Add(cach1);
            cuon.Controls.Add(luoi);
            return Tab("Tổng hợp", cuon);
        }

        private TabPage TabKhoan()
        {
            var t = Luoi(2, 2, new[] { 44f, 56f }, new[] { 46f, 54f });
            t.Controls.Add(Khung("Cơ cấu doanh thu theo khoản", _bdKhoan), 0, 0);
            t.Controls.Add(Khung("Doanh thu từng khoản / dịch vụ", _bKhoan.G, _bKhoan, "doanh-thu-theo-khoan"), 1, 0);
            var mt = Khung("Doanh thu từng dịch vụ theo kỳ", _bMaTran.G, _bMaTran, "dich-vu-theo-ky");
            t.Controls.Add(mt, 0, 1);
            t.SetColumnSpan(mt, 2);
            return Tab("Doanh thu theo khoản", t);
        }

        private TabPage TabDienNuoc()
        {
            var t = Luoi(2, 3, new[] { 50f, 50f }, new[] { 36f, 30f, 34f });
            t.Controls.Add(Khung("Điện tiêu thụ theo kỳ", _bdDien), 0, 0);
            t.Controls.Add(Khung("Nước tiêu thụ theo kỳ", _bdNuoc), 1, 0);
            var k1 = Khung("Điện nước theo kỳ", _bDienNuoc.G, _bDienNuoc, "dien-nuoc-theo-ky");
            var k2 = Khung("Tiêu thụ theo phòng (sắp xếp theo điện)", _bTieuThuPhong.G, _bTieuThuPhong, "dien-nuoc-theo-phong");
            t.Controls.Add(k1, 0, 1); t.SetColumnSpan(k1, 2);
            t.Controls.Add(k2, 0, 2); t.SetColumnSpan(k2, 2);
            return Tab("Điện nước", t);
        }

        private TabPage TabKhuPhong()
        {
            var t = Luoi(1, 2, new[] { 100f }, new[] { 34f, 66f });
            t.Controls.Add(Khung("Theo khu trọ", _bKhu.G, _bKhu, "bao-cao-khu-tro"), 0, 0);
            t.Controls.Add(Khung("Theo phòng (nhấp đúp: mở dịch vụ & hóa đơn của phòng)", _bPhong.G, _bPhong, "bao-cao-phong"), 0, 1);
            return Tab("Khu trọ & phòng", t);
        }

        private TabPage TabCongNo()
        {
            var t = Luoi(2, 2, new[] { 30f, 70f }, new[] { 46f, 54f });
            t.Controls.Add(Khung("Tuổi nợ (tại thời điểm hiện tại)", _bdTuoiNo), 0, 0);
            t.Controls.Add(Khung("Người thuê còn nợ (nhấp đúp: mở hợp đồng)", _bConNo.G, _bConNo, "cong-no-nguoi-thue"), 1, 0);
            var k = Khung("Hóa đơn chưa thu đủ", _bHdNo.G, _bHdNo, "hoa-don-chua-thu");
            t.Controls.Add(k, 0, 1); t.SetColumnSpan(k, 2);
            return Tab("Công nợ", t);
        }

        private TabPage TabDongTien()
        {
            var t = Luoi(2, 2, new[] { 42f, 58f }, new[] { 40f, 60f });
            t.Controls.Add(Khung("Theo hình thức thanh toán", _bdHinhThuc), 0, 0);
            t.Controls.Add(Khung("Thực thu theo kỳ", _bdDongTien), 1, 0);
            var k = Khung("Sổ thu tiền (theo ngày nhận tiền)", _bThu.G, _bThu, "so-thu-tien");
            t.Controls.Add(k, 0, 1); t.SetColumnSpan(k, 2);
            return Tab("Dòng tiền", t);
        }

        // ================= Nạp dữ liệu =================

        protected override async Task NapAsync(CancellationToken ct)
        {
            string g = _nhom.SelectedIndex switch { 1 => "QUARTER", 2 => "YEAR", _ => "MONTH" };
            var url = $"/api/landlord/reports?group={g}&from={_tu.Value:yyyy-MM}&to={_den.Value:yyyy-MM}";
            if (_khu.SelectedItem is MucKhu mk) url += "&propertyId=" + mk.Id;
            var d = await ApiClient.GetAsync(url, ct);
            ct.ThrowIfCancellationRequested();
            _bc = d;
            if (!(_khu.SelectedItem is MucKhu)) CapNhatDanhSachKhu(d.A("properties"));
            var s = d["summary"];
            string khoang = $"{TenKy(d.S("from"))} – {TenKy(d.S("to"))}";
            _moTa.Text = $"Đang xem: {khoang} · {s.L("months")} tháng · {(_khu.SelectedItem is MucKhu k ? k.Ten : "tất cả khu")}";

            NapTongHop(d, s);
            NapKhoan(d);
            NapDienNuoc(d);
            NapKhuPhong(d);
            NapCongNo(d);
            NapDongTien(d);
        }

        private void CapNhatDanhSachKhu(JsonArray ds)
        {
            var cu = _khu.Items.OfType<MucKhu>().Select(x => x.Id).ToList();
            var moi = ds.Items().Select(p => new MucKhu(p.L("id"), p.S("name"))).ToList();
            if (cu.SequenceEqual(moi.Select(x => x.Id))) return;
            _dangDatLoc = true;
            _khu.BeginUpdate();
            _khu.Items.Clear();
            _khu.Items.Add("Tất cả khu trọ");
            foreach (var m in moi) _khu.Items.Add(m);
            _khu.SelectedIndex = 0;
            _khu.EndUpdate();
            _dangDatLoc = false;
        }

        private void NapTongHop(JsonNode d, JsonNode s)
        {
            decimal billed = s.D("billed"), col = s.D("collected");
            _oPhatSinh.Dat(Fmt.Tien(billed), SoSanh(s, "billedGrowth", "prevBilled"));
            _oDaThu.Dat(Fmt.Tien(col), $"Tỷ lệ thu {s.D("collectionRate"):0.#}% · {SoSanh(s, "collectedGrowth", "prevCollected")}");
            decimal noKy = s.D("debt");
            _oNoKy.Dat(Fmt.Tien(noKy), $"{s.L("unpaidInvoices")} HĐ chưa thu đủ · {s.L("overdueInvoices")} quá hạn ({Fmt.Rut(s.D("overdueAmount"))})", noKy > 0 ? Theme.CanhBao : Theme.Thanh);
            decimal noNay = s.D("totalDebtNow");
            _oNoNay.Dat(Fmt.Tien(noNay), "Mọi hóa đơn còn mở, kể cả ngoài kỳ đang xem", noNay > 0 ? Theme.Loi : Theme.Thanh);
            _oPhong.Dat(Fmt.Tien(s.D("roomAmount")), TyTrong(s.D("roomAmount"), billed) + " tổng phát sinh");
            decimal kwh = s.D("kWh"), m3 = s.D("m3");
            _oDien.Dat(Fmt.Tien(s.D("electricAmount")), $"{Fmt.So(kwh)} kWh · TB {Fmt.So(Chia(s.D("electricAmount"), kwh))} đ/kWh · {TyTrong(s.D("electricAmount"), billed)}");
            _oNuoc.Dat(Fmt.Tien(s.D("waterAmount")), $"{SoLe(m3)} m³ · TB {Fmt.So(Chia(s.D("waterAmount"), m3))} đ/m³ · {TyTrong(s.D("waterAmount"), billed)}");
            string pt = s.D("surchargeAmount") > 0 || s.D("discountAmount") > 0 ? $" · phụ thu {Fmt.Rut(s.D("surchargeAmount"))} · giảm {Fmt.Rut(s.D("discountAmount"))}" : "";
            _oDichVu.Dat(Fmt.Tien(s.D("serviceAmount")), TyTrong(s.D("serviceAmount"), billed) + " tổng phát sinh" + pt);
            _oThucThu.Dat(Fmt.Tien(d.D("cashIn")), $"{d.A("payments").Count} lượt thu trong khoảng thời gian");
            _oTbThang.Dat(Fmt.Tien(s.D("avgBilledPerMonth")), $"Trên {s.L("months")} tháng");
            _oTbPhong.Dat(Fmt.Tien(s.D("avgPerRoomMonth")), $"{s.L("billedRooms")} phòng có hóa đơn trong kỳ");
            _oLapDay.Dat(s.D("occupancyRate").ToString("0.#", CultureInfo.InvariantCulture) + "%", $"{s.L("rentedRooms")}/{s.L("rooms")} phòng đang thuê · {s.L("activeContracts")} hợp đồng hiệu lực");
            _oDuKien.Dat(Fmt.Tien(s.D("expectedMonthlyRent")), "Nếu kín phòng: " + Fmt.Tien(s.D("potentialMonthlyRent")));
            _oCoc.Dat(Fmt.Tien(s.D("depositsHeld")), "Các hợp đồng đang hiệu lực đã nộp cọc");
            var w = d["wallet"];
            _oVi.Dat(Fmt.Tien(w.D("topUpAmount")) + " nạp", $"{w.L("topUpCount")} lần nạp · chi {Fmt.Tien(w.D("spendAmount"))} ({w.L("spendCount")} lần)");
            _oHoaDon.Dat(s.L("invoices").ToString(), $"{s.L("paidInvoices")} đã thu đủ · {s.L("unpaidInvoices")} còn nợ · {s.L("overdueInvoices")} quá hạn");
            foreach (var o in new[] { _oPhatSinh, _oDaThu, _oNoKy, _oNoNay, _oPhong, _oDien, _oNuoc, _oDichVu, _oThucThu, _oTbThang, _oTbPhong, _oLapDay, _oDuKien, _oCoc, _oVi, _oHoaDon }) o.Invalidate();

            var ky = d.A("periods").Items().ToList();
            _bdKy.DuLieu = ky.Select(p => (NhanNgan(p.S("period")), p.D("billed"), p.D("collected"))).ToList();
            _bdKy.Invalidate();
            _bKy.Nap(ky, p => new object[] { p.S("period"), p.L("invoices"), p.D("billed"), p.D("collected"), p.D("cashIn"), p.D("debt"), p.D("collectionRate"),
                p.D("roomAmount"), p.D("electricAmount"), p.D("waterAmount"), p.D("serviceAmount"), p.D("kWh"), p.D("m3") }, p => p.S("period"));

            long uoc = s.L("estimatedInvoices");
            _ghiChu.Text = (uoc > 0 ? $"* {uoc} hóa đơn cũ chưa có chi tiết từng khoản: điện nước được ước tính từ chỉ số công tơ và đơn giá hiện hành.  " : "")
                + $"Phát sinh/Đã thu tính theo kỳ hóa đơn; Thực thu tính theo ngày nhận tiền. Kỳ so sánh: {TenKy(s.S("prevFrom"))} – {TenKy(s.S("prevTo"))}. Lập lúc {Fmt.NgayGio(d.S("generatedAt"))}.";
        }

        private void NapKhoan(JsonNode d)
        {
            var ds = d.A("services").Items().ToList();
            int i = 0;
            _bdKhoan.DuLieu = ds.OrderByDescending(x => x.D("amount")).Select(x => (x.S("name"), x.D("amount"), (double)x.D("share"), BieuDoNgang.Bang[i++ % BieuDoNgang.Bang.Length])).ToList();
            _bdKhoan.Invalidate();
            _bKhoan.Nap(ds, x => new object[] { x.S("name"), TenNhom(x.S("category")), x.D("amount"), x.D("share"), x.D("quantity"), x.S("unit"), x.L("invoices"), x.D("avgPerInvoice") }, x => x.S("name"));

            // Ma trận kỳ × khoản: cột thay đổi theo dịch vụ đang có
            var cot = d.A("serviceColumns").Items().Select(c => c.ToString()).ToList();
            var khoa = string.Join("|", cot);
            if (khoa != _cotMaTran)
            {
                _bMaTran.XoaCot();
                _bMaTran.Chu("period", "Kỳ", 70);
                for (int k = 0; k < cot.Count; k++) _bMaTran.Tien("c" + k, cot[k], 85);
                _bMaTran.Tien("total", "Tổng cộng", 95);
                _cotMaTran = khoa;
            }
            _bMaTran.Nap(d.A("serviceByPeriod").Items(), p =>
            {
                var r = new object[cot.Count + 2];
                r[0] = p.S("period");
                for (int k = 0; k < cot.Count; k++) r[k + 1] = p.D(cot[k]);
                r[^1] = p.D("total");
                return r;
            }, p => p.S("period"));
        }

        private void NapDienNuoc(JsonNode d)
        {
            var ds = d.A("utilities").Items().ToList();
            _bdDien.DuLieu = ds.Select(x => (NhanNgan(x.S("period")), 0m, x.D("kWh"))).ToList();
            _bdNuoc.DuLieu = ds.Select(x => (NhanNgan(x.S("period")), 0m, x.D("m3"))).ToList();
            _bdDien.Invalidate(); _bdNuoc.Invalidate();
            _bDienNuoc.Nap(ds, x => new object[] { x.S("period"), x.L("roomReadings"), x.D("kWh"), x.D("electricAmount"), x.D("avgKWh"), x.D("avgElectricPrice"),
                x.D("m3"), x.D("waterAmount"), x.D("avgM3"), x.D("avgWaterPrice") }, x => x.S("period"));
            var ph = d.A("rooms").Items().Where(x => x.D("kWh") > 0 || x.D("m3") > 0).OrderByDescending(x => x.D("kWh")).ToList();
            _bTieuThuPhong.Nap(ph, x => new object[] { x.S("property"), x.S("room"), x.S("tenant"), x.D("kWh"), x.D("avgKWh"), x.D("electricAmount"),
                x.D("m3"), x.D("avgM3"), x.D("waterAmount") }, x => x.S("roomId"));
        }

        private void NapKhuPhong(JsonNode d)
        {
            _bKhu.Nap(d.A("properties").Items(), x => new object[] { x.S("name"), x.S("address"), x.L("rooms"), x.L("rented"), x.D("occupancyRate"),
                x.D("potentialRent"), x.D("billed"), x.D("collected"), x.D("collectionRate"), x.D("debtNow"), x.D("kWh"), x.D("m3") }, x => x.S("id"));
            _bPhong.Nap(d.A("rooms").Items(), x => new object[] { x.S("property"), x.S("room"), TenTrangThaiPhong(x.S("status")), x.S("tenant"),
                x.D("basePrice"), x.L("invoices"), x.D("billed"), x.D("collected"), x.D("debtNow"), x.D("roomAmount"), x.D("electricAmount"),
                x.D("waterAmount"), x.D("serviceAmount") }, x => x.S("roomId"));
        }

        private void NapCongNo(JsonNode d)
        {
            var mau = new[] { Theme.ThongTin, Color.FromArgb(202, 138, 4), Theme.CanhBao, Color.FromArgb(194, 65, 12), Theme.Loi };
            int i = 0;
            _bdTuoiNo.DuLieu = d.A("aging").Items().Select(x => (x.S("bucket") + $" ({x.L("count")})", x.D("amount"), (double)x.D("share"), mau[i++ % mau.Length])).ToList();
            _bdTuoiNo.Invalidate();
            _bConNo.Nap(d.A("debtors").Items(), x => new object[] { x.S("tenant") + (x.B("tenantLocked") ? " (đã khóa)" : ""), x.S("phone"), x.S("room"), x.S("property"),
                x.S("contractCode"), TrangHopDong.TenTrangThai(x.S("contractStatus")), x.L("invoices"), x.S("cycles"), x.D("amount"), x.S("oldestDue"), x.L("maxDaysOverdue") },
                x => x.S("contractId"));
            _bHdNo.Nap(d.A("openInvoices").Items(), x => new object[] { x.S("cycle"), x.S("paymentCode"), x.S("tenant"), x.S("room"), x.S("property"),
                x.D("total"), x.D("paid"), x.D("remaining"), x.S("dueDate"), x.L("daysOverdue"), x.S("bucket") }, x => x.S("invoiceId"));
        }

        private void NapDongTien(JsonNode d)
        {
            int i = 0;
            _bdHinhThuc.DuLieu = d.A("paymentMethods").Items().Select(x => (TenHinhThuc(x.S("method")) + $" ({x.L("count")})", x.D("amount"), (double)x.D("share"),
                BieuDoNgang.Bang[i++ % BieuDoNgang.Bang.Length])).ToList();
            _bdHinhThuc.Invalidate();
            _bdDongTien.DuLieu = d.A("periods").Items().Select(p => (NhanNgan(p.S("period")), 0m, p.D("cashIn"))).ToList();
            _bdDongTien.Invalidate();
            _bThu.Nap(d.A("payments").Items(), x => new object[] { x.S("time"), TenHinhThuc(x.S("method")), x.D("amount"), x.S("cycle"), x.S("paymentCode"),
                x.S("tenant"), x.S("room"), x.S("property"), x.S("transactionId") });
        }

        // ================= Xuất toàn bộ =================

        private void XuatToanBo()
        {
            if (_bc == null) { HopThoai.ThongBao(FindForm(), "Chưa có dữ liệu báo cáo."); return; }
            using var sfd = new SaveFileDialog { Filter = "CSV (Excel)|*.csv", FileName = "bao-cao-tong-hop-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".csv" };
            if (sfd.ShowDialog(FindForm()) != DialogResult.OK) return;
            var s = _bc["summary"];
            var sb = new StringBuilder();
            void Dong(string a, string b) => sb.AppendLine(BangDL.Csv(a) + "," + BangDL.Csv(b));
            sb.AppendLine("BÁO CÁO TỔNG HỢP NHÀ TRỌ");
            Dong("Khoảng thời gian", $"{TenKy(_bc.S("from"))} - {TenKy(_bc.S("to"))}");
            Dong("Khu trọ", _khu.SelectedItem is MucKhu k ? k.Ten : "Tất cả");
            Dong("Chủ trọ", ApiClient.FullName);
            Dong("Lập lúc", DateTime.Now.ToString("dd/MM/yyyy HH:mm"));
            sb.AppendLine();
            sb.AppendLine("## CHỈ SỐ TỔNG HỢP");
            Dong("Tổng phát sinh", Fmt.So(s.D("billed")));
            Dong("Đã thu", Fmt.So(s.D("collected")));
            Dong("Tỷ lệ thu (%)", s.D("collectionRate").ToString("0.#"));
            Dong("Còn nợ của kỳ", Fmt.So(s.D("debt")));
            Dong("Tổng công nợ hiện tại", Fmt.So(s.D("totalDebtNow")));
            Dong("Tiền phòng", Fmt.So(s.D("roomAmount")));
            Dong("Tiền điện", Fmt.So(s.D("electricAmount")));
            Dong("Điện tiêu thụ (kWh)", Fmt.So(s.D("kWh")));
            Dong("Tiền nước", Fmt.So(s.D("waterAmount")));
            Dong("Nước tiêu thụ (m3)", SoLe(s.D("m3")));
            Dong("Dịch vụ khác", Fmt.So(s.D("serviceAmount")));
            Dong("Thực thu theo ngày nhận tiền", Fmt.So(_bc.D("cashIn")));
            Dong("Bình quân mỗi tháng", Fmt.So(s.D("avgBilledPerMonth")));
            Dong("Bình quân mỗi phòng / tháng", Fmt.So(s.D("avgPerRoomMonth")));
            Dong("Tỷ lệ lấp đầy (%)", s.D("occupancyRate").ToString("0.#"));
            Dong("Tiền thuê dự kiến / tháng", Fmt.So(s.D("expectedMonthlyRent")));
            Dong("Tiền cọc đang giữ", Fmt.So(s.D("depositsHeld")));
            Dong("Số hóa đơn", s.L("invoices").ToString());
            foreach (var (ten, b) in new (string, BangDL)[] {
                ("DOANH THU THEO KỲ", _bKy), ("DOANH THU THEO KHOẢN", _bKhoan), ("DỊCH VỤ THEO KỲ", _bMaTran),
                ("ĐIỆN NƯỚC THEO KỲ", _bDienNuoc), ("ĐIỆN NƯỚC THEO PHÒNG", _bTieuThuPhong), ("THEO KHU TRỌ", _bKhu), ("THEO PHÒNG", _bPhong),
                ("NGƯỜI THUÊ CÒN NỢ", _bConNo), ("HÓA ĐƠN CHƯA THU ĐỦ", _bHdNo), ("SỔ THU TIỀN", _bThu) })
            {
                sb.AppendLine();
                sb.AppendLine("## " + ten);
                sb.Append(b.NoiDungCsv());
            }
            File.WriteAllText(sfd.FileName, sb.ToString(), new UTF8Encoding(true));
            HopThoai.ThongBao(FindForm(), "Đã xuất báo cáo tổng hợp:\n" + sfd.FileName);
        }

        public override bool XuLyPhim(Keys k)
        {
            if (k == (Keys.Control | Keys.E)) { XuatToanBo(); return true; }
            if (k >= (Keys.Alt | Keys.D1) && k <= (Keys.Alt | Keys.D6)) { _tab.SelectedIndex = (int)(k & ~Keys.Alt) - (int)Keys.D1; return true; }
            return false;
        }

        // ================= Tiện ích =================

        private sealed record MucKhu(long Id, string Ten)
        {
            public override string ToString() => Ten;
        }

        private static string TenKy(string ym) =>
            DateTime.TryParseExact(ym, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d.ToString("MM/yyyy") : ym;

        /// <summary>Nhãn trục ngắn: "01/2026" -> "T1/26"; "Q1/2026" -> "Q1/26".</summary>
        private static string NhanNgan(string p)
        {
            var a = p.Split('/');
            if (a.Length != 2 || a[1].Length != 4) return p;
            return (a[0].StartsWith("Q") ? a[0] : "T" + int.Parse(a[0])) + "/" + a[1][2..];
        }

        private static string SoSanh(JsonNode s, string tang, string truoc)
        {
            var g = s?[tang] as JsonValue;
            decimal t = s.D(truoc);
            if (g == null || !decimal.TryParse(g.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var x))
                return t > 0 ? "Kỳ trước: " + Fmt.Tien(t) : "Kỳ trước chưa có dữ liệu";
            return (x >= 0 ? "▲ +" : "▼ ") + x.ToString("0.#", CultureInfo.InvariantCulture) + "% so với kỳ trước (" + Fmt.Rut(t) + ")";
        }

        private static string TyTrong(decimal a, decimal tong) => tong == 0 ? "0%" : (a * 100 / tong).ToString("0.#", CultureInfo.InvariantCulture) + "%";
        private static decimal Chia(decimal a, decimal b) => b == 0 ? 0 : Math.Round(a / b, 0);
        private static string SoLe(decimal v) => v.ToString("#,0.##", new CultureInfo("vi-VN"));

        private static string TenNhom(string c) => c switch
        {
            "ROOM" => "Tiền phòng",
            "ELECTRIC" => "Điện",
            "WATER" => "Nước",
            "SURCHARGE" => "Phụ thu",
            "DISCOUNT" => "Giảm trừ",
            _ => "Dịch vụ",
        };

        internal static string TenHinhThuc(string m) => m switch
        {
            "CASH" => "Tiền mặt",
            "BANK_TRANSFER" => "Chuyển khoản",
            "SMART_CARD" => "Ví thẻ thông minh",
            "SMART_CARD_OFFLINE" => "Thẻ (ngoại tuyến)",
            "UNKNOWN" => "Không rõ (dữ liệu cũ)",
            _ => m,
        };

        private static string TenTrangThaiPhong(string s) => s switch
        {
            "RENTED" => "Đang thuê",
            "AVAILABLE" => "Trống",
            "MAINTENANCE" => "Bảo trì",
            _ => s,
        };
    }
}

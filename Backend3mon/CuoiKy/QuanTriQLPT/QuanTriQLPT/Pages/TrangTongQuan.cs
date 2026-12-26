using QuanTriQLPT.Api;
using QuanTriQLPT.Ui;

namespace QuanTriQLPT.Pages
{
    /// <summary>TỔNG QUAN: số liệu chính (bấm để đi tới mục xử lý), biểu đồ thu 6 tháng, việc cần làm, hoạt động gần đây.</summary>
    public class TrangTongQuan : Trang
    {
        public override string TieuDe => "Tổng quan";

        private readonly OSoLieu _lapDay = new() { Nhan = "Tỷ lệ lấp đầy" };
        private readonly OSoLieu _hopDong = new() { Nhan = "Hợp đồng hiệu lực" };
        private readonly OSoLieu _thu = new() { Nhan = "Đã thu tháng này", Mau = Theme.Thanh };
        private readonly OSoLieu _no = new() { Nhan = "Công nợ chưa thu" };
        private readonly OSoLieu _coc = new() { Nhan = "Tiền cọc đang giữ", Mau = Theme.ThongTin };
        private readonly OSoLieu _the = new() { Nhan = "Thẻ thông minh" };
        private readonly OSoLieu _khoa = new() { Nhan = "Tài khoản bị khóa", Mau = Theme.ChuPhu };
        private readonly OSoLieu _khu = new() { Nhan = "Khu trọ" };
        private readonly BieuDoCot _bieuDo = new() { Dock = DockStyle.Fill };
        private readonly ListBox _viec = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, IntegralHeight = false, ItemHeight = 26, DrawMode = DrawMode.OwnerDrawFixed };
        private readonly BangDL _hd = new();

        public TrangTongQuan()
        {
            var cuon = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(20, 16, 20, 16) };
            var luoi = new LuoiTuDong { Dock = DockStyle.Top, RongToiThieu = 240 };
            luoi.Controls.AddRange(new Control[] { _lapDay, _hopDong, _thu, _no, _coc, _the, _khoa, _khu });
            _lapDay.Click += (_, _) => ChuyenMuc("phong", null);
            _hopDong.Click += (_, _) => ChuyenMuc("hopdong", "EXPIRING");
            _thu.Click += (_, _) => ChuyenMuc("baocao", null);
            _no.Click += (_, _) => ChuyenMuc("hopdong", "DEBT");
            _coc.Click += (_, _) => ChuyenMuc("hopdong", "ACTIVE");
            _the.Click += (_, _) => ChuyenMuc("the", null);
            _khoa.Click += (_, _) => ChuyenMuc("nguoithue", null);
            _khu.Click += (_, _) => ChuyenMuc("phong", null);

            var hang2 = new TableLayoutPanel { Dock = DockStyle.Top, Height = 300, ColumnCount = 2, Margin = Padding.Empty, Padding = new Padding(0, 4, 0, 12) };
            hang2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
            hang2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
            var kBieuDo = Boc("Thu tiền 6 kỳ gần nhất", _bieuDo); kBieuDo.Margin = new Padding(0, 0, 12, 0);
            var kViec = Boc("Việc cần xử lý", _viec);
            hang2.Controls.Add(kBieuDo, 0, 0);
            hang2.Controls.Add(kViec, 1, 0);
            _viec.DrawItem += VeViec;
            _viec.DoubleClick += (_, _) => { if (_viec.SelectedItem is ViecCanLam v) ChuyenMuc(v.Muc, v.ThamSo); };

            _hd.Chu("at", "Thời gian", 22).Chu("action", "Thao tác", 30).Chu("table", "Đối tượng", 22).Chu("ip", "IP", 18);
            var kHd = Boc("Hoạt động gần đây của bạn", _hd.G);
            kHd.Dock = DockStyle.Top; kHd.Height = 320;

            var nhanh = Theme.ThanhCongCu(
                NutDi("Ký hợp đồng mới", "hopdong", "NEW", Theme.Chinh),
                NutDi("Chốt điện nước / lập hóa đơn", "hoadon", null),
                NutDi("Cấp thẻ thông minh", "the", "ISSUE"),
                NutDi("Thêm người thuê", "nguoithue", "NEW"),
                NutDi("Báo cáo doanh thu", "baocao", null),
                NutDi("Xem nhật ký", "lichsu", null));
            nhanh.Dock = DockStyle.Top;
            nhanh.Padding = new Padding(0, 0, 0, 12);
            nhanh.BackColor = Theme.Nen;

            // Dock Top xếp ngược: thêm cái dưới cùng trước
            cuon.Controls.Add(kHd);
            cuon.Controls.Add(hang2);
            cuon.Controls.Add(luoi);
            cuon.Controls.Add(nhanh);
            Controls.Add(cuon);
        }

        private static Button NutDi(string ten, string muc, string tham, Color? mau = null)
        {
            var b = Theme.Nut(ten, mau);
            b.Click += (_, _) => ChuyenMuc(muc, tham);
            return b;
        }

        private record ViecCanLam(string Text, string Muc, string ThamSo, Color Mau)
        {
            public override string ToString() => Text;
        }

        private void VeViec(object s, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            var v = (ViecCanLam)_viec.Items[e.Index];
            bool chon = (e.State & DrawItemState.Selected) != 0;
            using (var b = new SolidBrush(chon ? Theme.ChinhNhat : Theme.Khung)) e.Graphics.FillRectangle(b, e.Bounds);
            using (var b = new SolidBrush(v.Mau)) e.Graphics.FillEllipse(b, e.Bounds.X + 4, e.Bounds.Y + 9, 8, 8);
            TextRenderer.DrawText(e.Graphics, v.Text, Theme.F, new Rectangle(e.Bounds.X + 20, e.Bounds.Y, e.Bounds.Width - 20, e.Bounds.Height), Theme.Chu,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        protected override async Task NapAsync(CancellationToken ct)
        {
            var tStats = ApiClient.GetAsync("/api/landlord/stats", ct);
            var tAct = ApiClient.GetAsync("/api/landlord/activity", ct);
            var d = await tStats;
            ct.ThrowIfCancellationRequested();
            var rooms = d["rooms"]; var ct2 = d["contracts"]; var cards = d["cards"];
            _lapDay.Dat(rooms.S("occupancyRate") + "%", $"{rooms.L("rented")}/{rooms.L("total")} phòng đang thuê · {rooms.L("available")} trống");
            long quaHan = ct2.L("overdue"), sapHet = ct2.L("expiringIn30Days");
            _hopDong.Dat(ct2.L("active").ToString(), $"{sapHet} sắp hết hạn (30 ngày) · {quaHan} quá hạn", quaHan > 0 ? Theme.Loi : Theme.Chinh);
            _thu.Dat(Fmt.Tien(d.D("collectedThisMonth")), "Đã lập hóa đơn " + Fmt.Tien(d.D("billedThisMonth")));
            var no = d.D("outstandingDebt");
            _no.Dat(Fmt.Tien(no), $"{d.L("unpaidInvoices")} hóa đơn chưa thu · {d.L("overdueInvoices")} quá hạn", no > 0 ? Theme.CanhBao : Theme.Thanh);
            _coc.Dat(Fmt.Tien(d.D("depositsHeld")), "Doanh thu dự kiến " + Fmt.Tien(d.D("expectedMonthlyRent")) + "/tháng");
            _the.Dat(cards.L("ACTIVE") + " hoạt động", $"{cards.L("LOCKED")} khóa · {cards.L("REVOKED")} đã thu hồi");
            _khoa.Dat(ct2.L("lockedTenants").ToString(), ct2.L("endedThisMonth") + " hợp đồng kết thúc trong tháng");
            _khu.Dat(d.L("properties").ToString(), rooms.L("maintenance") + " phòng đang bảo trì");
            foreach (Control c in new Control[] { _lapDay, _hopDong, _thu, _no, _coc, _the, _khoa, _khu }) c.Invalidate();

            _bieuDo.DuLieu = d.A("revenue").Select(r => ("T" + r.S("cycle").Split('-')[0], r.D("billed"), r.D("collected"))).ToList();
            _bieuDo.Invalidate();

            _viec.BeginUpdate();
            _viec.Items.Clear();
            if (quaHan > 0) _viec.Items.Add(new ViecCanLam($"{quaHan} hợp đồng đã quá hạn – gia hạn hoặc trả phòng", "hopdong", "EXPIRING", Theme.Loi));
            if (sapHet > 0) _viec.Items.Add(new ViecCanLam($"{sapHet} hợp đồng hết hạn trong 30 ngày", "hopdong", "EXPIRING", Theme.CanhBao));
            if (d.L("overdueInvoices") > 0) _viec.Items.Add(new ViecCanLam($"{d.L("overdueInvoices")} hóa đơn quá hạn thanh toán", "hopdong", "DEBT", Theme.Loi));
            if (d.L("unpaidInvoices") > 0) _viec.Items.Add(new ViecCanLam($"{d.L("unpaidInvoices")} hóa đơn chưa thu ({Fmt.Tien(no)})", "hoadon", null, Theme.CanhBao));
            if (rooms.L("available") > 0) _viec.Items.Add(new ViecCanLam($"{rooms.L("available")} phòng trống có thể cho thuê", "phong", null, Theme.ThongTin));
            if (cards.L("LOCKED") > 0) _viec.Items.Add(new ViecCanLam($"{cards.L("LOCKED")} thẻ đang bị khóa", "the", null, Theme.CanhBao));
            if (_viec.Items.Count == 0) _viec.Items.Add(new ViecCanLam("Không có việc tồn đọng", "tongquan", null, Theme.Thanh));
            _viec.EndUpdate();

            var act = await tAct;
            _hd.Nap(act.Items(), a => new object[] { Fmt.NgayGio(a.S("at")), TenThaoTac(a.S("action")), a.S("table") + (a.L("recordId") > 0 ? " #" + a.L("recordId") : ""), a.S("ip") });
        }

        internal static string TenThaoTac(string a) => a switch
        {
            "LOGIN_SUCCESS" => "Đăng nhập",
            "LOGIN_FAILED" => "Đăng nhập sai",
            "LOGIN_BLOCKED" => "Đăng nhập bị chặn",
            "CONTRACT_CREATE" => "Ký hợp đồng",
            "CONTRACT_UPDATE" => "Sửa hợp đồng",
            "CONTRACT_RENEW" => "Gia hạn hợp đồng",
            "CONTRACT_DEPOSIT" => "Cập nhật tiền cọc",
            "CONTRACT_TERMINATE" => "Chấm dứt hợp đồng",
            "TENANT_LOCK" => "Khóa tài khoản",
            "TENANT_UNLOCK" => "Mở khóa tài khoản",
            "USER_CREATE" => "Tạo người thuê",
            "USER_UPDATE" => "Sửa người thuê",
            "CARD_REVOKE" => "Thu hồi thẻ",
            "CARD_LOCK" => "Khóa thẻ",
            "CARD_ACTIVE" => "Mở khóa thẻ",
            _ => a
        };
    }
}

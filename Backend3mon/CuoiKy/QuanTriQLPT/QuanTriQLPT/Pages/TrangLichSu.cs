using System.Text.Json.Nodes;
using QuanTriQLPT.Api;
using QuanTriQLPT.Ui;

namespace QuanTriQLPT.Pages
{
    /// <summary>
    /// NHẬT KÝ TỔNG HỢP: hợp đồng, quản trị, bảo mật (đăng nhập), ra vào bằng thẻ (kể cả bị từ chối), giao dịch ví.
    /// Lọc theo nhóm / mức độ / thời gian / từ khóa (tìm phía server), cuộn tới cuối tự tải thêm, xuất CSV đầy đủ từ server.
    /// </summary>
    public class TrangLichSu : Trang
    {
        public override string TieuDe => "Nhật ký hoạt động";

        private static readonly (string v, string t)[] Nhom = { ("ALL", "Tất cả nhóm"), ("CONTRACT", "Hợp đồng"), ("ACCOUNT", "Quản trị"), ("SECURITY", "Bảo mật"), ("CARD_ACCESS", "Ra vào"), ("WALLET", "Ví thẻ") };
        private static readonly (string v, string t)[] Muc = { ("ALL", "Mọi mức độ"), ("INFO", "Thông tin"), ("WARN", "Cảnh báo"), ("DANGER", "Nghiêm trọng") };
        private static readonly (int v, string t)[] Ngay = { (1, "Hôm nay"), (7, "7 ngày"), (30, "30 ngày"), (90, "90 ngày"), (365, "1 năm") };

        private readonly ComboBox _nhom = Theme.Chon(150, Nhom.Select(x => x.t).ToArray());
        private readonly ComboBox _muc = Theme.Chon(140, Muc.Select(x => x.t).ToArray());
        private readonly ComboBox _ngay = Theme.Chon(110, Ngay.Select(x => x.t).ToArray());
        private readonly TextBox _tim = Theme.OTim("Tìm nội dung, người thực hiện…  (Enter)", 260);
        private readonly Label _dem = NhanDem();
        private readonly BangDL _bang = new();
        private readonly List<JsonNode> _ds = new();
        private int _trang;
        private bool _con, _dangTai;

        public TrangLichSu()
        {
            _ngay.SelectedIndex = 2;
            var csv = Theme.Nut("Xuất CSV (server)");
            var them = Theme.Nut("Tải thêm");
            _bang.Ngay("at", "Thời gian", 60, true).Chu("cat", "Nhóm", 40).Chu("sev", "Mức độ", 45, true).Chu("title", "Sự kiện", 110)
                .Chu("detail", "Chi tiết", 150).Chu("actor", "Người thực hiện", 60).Chu("ip", "IP", 45);
            var than = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 12, 20, 16) };
            than.Controls.Add(Boc(null, _bang.G));
            Controls.Add(than);
            Controls.Add(Theme.ThanhCongCu(_nhom, _muc, _ngay, _tim, csv, them, _dem));

            foreach (var c in new[] { _nhom, _muc, _ngay }) c.SelectedIndexChanged += async (_, _) => await LamMoiAsync();
            _tim.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await LamMoiAsync(); } };
            them.Click += async (_, _) => await TaiTiepAsync();
            csv.Click += async (_, _) => await XuatAsync();
            _bang.G.Scroll += async (_, e) =>
            {
                if (_con && !_dangTai && e.ScrollOrientation == ScrollOrientation.VerticalScroll &&
                    _bang.G.FirstDisplayedScrollingRowIndex + _bang.G.DisplayedRowCount(false) >= _bang.G.RowCount - 5)
                    await TaiTiepAsync();
            };
            _bang.NhapDup += e =>
            {
                using var w = new CuaSoChiTiet(e.S("title"), 700, 460);
                w.Muc("Sự kiện", new[] { ("Thời gian", Fmt.NgayGio(e.S("at"))), ("Nhóm", e.S("category")), ("Mức độ", TenMuc(e.S("severity"))),
                    ("Hành động", e.S("action")), ("Người thực hiện", e.S("actor")), ("IP", e.S("ip")), ("Đối tượng", e.S("refType") + " #" + e.S("refId")) });
                w.VanBan("Chi tiết", e.S("detail"), 140);
                w.ShowDialog(FindForm());
            };
        }

        public override bool XuLyPhim(Keys k)
        {
            if (k == (Keys.Control | Keys.F)) { _tim.Focus(); return true; }
            return false;
        }

        private static string TenMuc(string s) => s switch { "DANGER" => "Nghiêm trọng", "WARN" => "Cảnh báo", _ => "Thông tin" };
        private static string TenNhom(string s) => Nhom.FirstOrDefault(x => x.v == s).t ?? s;

        private string Qs() =>
            $"category={Nhom[Math.Max(0, _nhom.SelectedIndex)].v}&severity={Muc[Math.Max(0, _muc.SelectedIndex)].v}&days={Ngay[Math.Max(0, _ngay.SelectedIndex)].v}&q={Uri.EscapeDataString(_tim.Text.Trim())}";

        protected override async Task NapAsync(CancellationToken ct)
        {
            _trang = 0;
            _ds.Clear();
            await TaiAsync(ct);
        }

        private async Task TaiTiepAsync()
        {
            if (!_con || _dangTai) return;
            try { await TaiAsync(default); } catch (Exception ex) { BaoTrangThai(ex.Message, true); }
        }

        private async Task TaiAsync(CancellationToken ct)
        {
            _dangTai = true;
            try
            {
                var r = await ApiClient.GetAsync($"/api/landlord/history?{Qs()}&page={_trang}&size=100", ct);
                ct.ThrowIfCancellationRequested();
                _ds.AddRange(r.A("items").Items().Select(x => x.DeepClone()));
                _con = r.B("hasMore");
                _trang++;
                _bang.Nap(_ds, e => new object[]
                {
                    e.S("at"), TenNhom(e.S("category")), TenMuc(e.S("severity")), e.S("title"), e.S("detail"), e.S("actor"), e.S("ip"),
                }, e => e.S("category") + e.S("at") + e.S("action") + e.S("refId"));
                var counts = r["counts"] as JsonObject;
                var ct2 = counts == null ? "" : " · " + string.Join(", ", counts.Select(kv => TenNhom(kv.Key) + " " + kv.Value));
                _dem.Text = $"{_ds.Count} / {r.L("total")} sự kiện{ct2}";
            }
            finally { _dangTai = false; }
        }

        private async Task XuatAsync()
        {
            using var sfd = new SaveFileDialog { Filter = "CSV (Excel)|*.csv", FileName = "nhat-ky-qlpt-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".csv" };
            if (sfd.ShowDialog(FindForm()) != DialogResult.OK) return;
            await ThucHienAsync(async () =>
            {
                var b = await ApiClient.GetBytesAsync("/api/landlord/history/export.csv?" + Qs());
                await File.WriteAllBytesAsync(sfd.FileName, b);
            }, "Đã xuất nhật ký: " + sfd.FileName, false);
        }
    }
}

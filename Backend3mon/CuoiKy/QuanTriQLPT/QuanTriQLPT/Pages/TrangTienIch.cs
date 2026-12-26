using System.Text.Json.Nodes;
using QuanTriQLPT.Api;
using QuanTriQLPT.Ui;

namespace QuanTriQLPT.Pages
{
    /// <summary>TIỆN ÍCH KHU TRỌ: tủ bưu kiện (giao / thu hồi), đồ dùng chung cho mượn qua thẻ, mã cửa chung (máy quẹt nhận bản băm PBKDF2).</summary>
    public class TrangTienIch : Trang
    {
        public override string TieuDe => "Tủ đồ · Đồ dùng chung · Mã cửa";

        private readonly BangDL _tu = new();
        private readonly BangDL _do = new();
        private readonly Label _maCua = new() { AutoSize = true, Font = new Font("Consolas", 22f, FontStyle.Bold), ForeColor = Theme.Chinh, Margin = new Padding(0, 8, 0, 8) };
        private readonly Label _maCuaTt = new() { AutoSize = true, ForeColor = Theme.ChuPhu };
        private readonly CheckBox _hienMa = new() { Text = "Hiện mã", AutoSize = true };
        private string _ma;

        public TrangTienIch()
        {
            var tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(16, 6), Font = Theme.F };

            // ---------- Tủ bưu kiện ----------
            _tu.Chu("prop", "Khu trọ", 80).Chu("no", "Số tủ", 40).Chu("tenant", "Người được giao", 90).Chu("st", "Trạng thái", 50, true).Ngay("at", "Giao lúc", 60, true);
            var tThem = Theme.Nut("+ Tủ mới", Theme.Chinh); var tGiao = Theme.Nut("Giao / đổi người"); var tThu = Theme.Nut("Thu hồi tủ"); var tXoa = Theme.Nut("Xóa tủ");
            var pTu = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Nen, Padding = new Padding(4, 4, 4, 4) };
            pTu.Controls.Add(Boc(null, _tu.G));
            pTu.Controls.Add(Theme.ThanhCongCu(tThem, tGiao, tThu, tXoa));
            tThem.Click += async (_, _) => await ThemTuAsync();
            tGiao.Click += async (_, _) => await GiaoTuAsync();
            _tu.NhapDup += x => _ = GiaoTuAsync();
            tThu.Click += async (_, _) =>
            {
                var t = _tu.Chon; if (t == null || t.S("tenantId") == "") return;
                if (!HopThoai.XacNhan(FindForm(), $"Thu hồi tủ {t.S("lockerNumber")} của {t.S("tenantName")}?")) return;
                await ThucHienAsync(() => ApiClient.PutAsync($"/api/landlady/lockers/{t.S("id")}/tenant", new { tenantId = (long?)null }), "Đã thu hồi tủ " + t.S("lockerNumber"));
            };
            tXoa.Click += async (_, _) =>
            {
                var t = _tu.Chon; if (t == null) return;
                if (!HopThoai.XacNhan(FindForm(), "Xóa tủ " + t.S("lockerNumber") + "?", "Xóa tủ", true)) return;
                await ThucHienAsync(() => ApiClient.DeleteAsync($"/api/landlady/lockers/{t.S("id")}"), "Đã xóa tủ " + t.S("lockerNumber"));
            };

            // ---------- Đồ dùng chung ----------
            _do.Chu("prop", "Khu trọ", 80).Chu("name", "Tên đồ", 90).So("qty", "Số lượng", 40).So("bor", "Đang mượn", 40).So("av", "Còn lại", 40).Chu("who", "Người đang mượn", 160);
            var dThem = Theme.Nut("+ Thêm đồ", Theme.Chinh); var dSua = Theme.Nut("Sửa"); var dXoa = Theme.Nut("Xóa");
            var pDo = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Nen, Padding = new Padding(4) };
            pDo.Controls.Add(Boc(null, _do.G));
            pDo.Controls.Add(Theme.ThanhCongCu(dThem, dSua, dXoa, Theme.Nhan("Người thuê mượn / trả bằng thẻ tại máy quẹt; mọi lượt mượn được ghi nhật ký.", Theme.FNho, Theme.ChuPhu)));
            dThem.Click += async (_, _) => await ThemDoAsync();
            dSua.Click += async (_, _) => await SuaDoAsync();
            _do.NhapDup += x => _ = SuaDoAsync();
            dXoa.Click += async (_, _) =>
            {
                var d = _do.Chon; if (d == null) return;
                if (d.L("borrowed") > 0) { HopThoai.ThongBao(FindForm(), "Đồ đang có người mượn, chưa xóa được."); return; }
                if (!HopThoai.XacNhan(FindForm(), "Xóa \"" + d.S("name") + "\" khỏi danh mục?", "Xóa", true)) return;
                await ThucHienAsync(() => ApiClient.DeleteAsync($"/api/landlady/shared-items/{d.S("id")}"), "Đã xóa " + d.S("name"));
            };

            // ---------- Mã cửa ----------
            var pMa = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Nen, Padding = new Padding(16) };
            var kMa = new KhungNoiDung("Mã cửa chung") { Dock = DockStyle.Top, Height = 270 };
            var fl = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
            var doiMa = Theme.Nut("Đổi mã cửa", Theme.Chinh);
            var ngauNhien = Theme.Nut("Tạo mã ngẫu nhiên");
            fl.Controls.Add(_maCua);
            fl.Controls.Add(_hienMa);
            fl.Controls.Add(_maCuaTt);
            var hang = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 12, 0, 0) };
            hang.Controls.Add(doiMa); hang.Controls.Add(ngauNhien);
            fl.Controls.Add(hang);
            fl.Controls.Add(new Label
            {
                AutoSize = true, MaximumSize = new Size(760, 0), ForeColor = Theme.ChuPhu, Margin = new Padding(0, 12, 0, 0),
                Text = "Mã lưu trên server dạng mã hóa AES-256-GCM (để chủ trọ xem lại) và bản băm PBKDF2-SHA256 có muối. " +
                       "Máy quẹt chỉ tải bản băm để kiểm tra khi mất mạng – không có mã gốc. Đổi mã => mọi máy quẹt tự cập nhật.",
            });
            kMa.Than.Controls.Add(fl);
            pMa.Controls.Add(kMa);
            _hienMa.CheckedChanged += (_, _) => HienMa();
            doiMa.Click += async (_, _) => await DoiMaAsync(null);
            ngauNhien.Click += async (_, _) => await DoiMaAsync(System.Security.Cryptography.RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6"));

            tabs.TabPages.Add(new TabPage("Tủ bưu kiện") { Controls = { pTu }, BackColor = Theme.Nen });
            tabs.TabPages.Add(new TabPage("Đồ dùng chung") { Controls = { pDo }, BackColor = Theme.Nen });
            tabs.TabPages.Add(new TabPage("Mã cửa") { Controls = { pMa }, BackColor = Theme.Nen });
            var bao = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 12, 20, 16) };
            bao.Controls.Add(tabs);
            Controls.Add(bao);
        }

        protected override async Task NapAsync(CancellationToken ct)
        {
            var tTu = ApiClient.GetAsync("/api/landlady/lockers", ct);
            var tDo = ApiClient.GetAsync("/api/landlady/shared-items", ct);
            var tMa = ApiClient.GetAsync("/api/landlady/door-code", ct);
            _tu.Nap((await tTu).Items(), t => new object[]
            {
                t.S("propertyName"), t.S("lockerNumber"), t.S("tenantName"), t.S("tenantId") == "" ? "Trống" : "Đang thuê", t.S("assignedAt"),
            }, t => t.S("id"));
            var dsDo = new List<JsonNode>();
            foreach (var g in (await tDo).Items())
                foreach (var it in g.A("items").Items())
                {
                    var o = it.DeepClone().AsObject();
                    o["propertyName"] = g.S("propertyName");
                    dsDo.Add(o);
                }
            _do.Nap(dsDo, d => new object[]
            {
                d.S("propertyName"), d.S("name"), d.L("quantity"), d.L("borrowed"), d.L("available"),
                string.Join("; ", d.A("borrowers").Items().Select(b => b.S("holderName") + " (P." + b.S("roomNumber") + ", " + b.S("borrowedAt") + ")")),
            }, d => d.S("id"));
            var m = await tMa;
            _ma = m["code"]?.ToString();
            _maCuaTt.Text = !m.B("set") ? "Chưa đặt mã cửa." : "Phiên bản " + m.S("version") + " · cập nhật " + Fmt.NgayGio(m.S("updatedAt"));
            HienMa();
        }

        private void HienMa() =>
            _maCua.Text = string.IsNullOrEmpty(_ma) ? "— — — —" : _hienMa.Checked ? string.Join(" ", _ma.ToCharArray()) : string.Join(" ", Enumerable.Repeat("•", _ma.Length));

        private async Task DoiMaAsync(string goiY)
        {
            using var h = new HopThoai("Đổi mã cửa chung", 460, "Đổi mã").Chu("ma", "Mã mới (4–8 chữ số)", goiY ?? "", true, 8)
                .GhiChu("Thông báo mã mới cho người thuê sau khi đổi.");
            h.KiemTra = () => System.Text.RegularExpressions.Regex.IsMatch(h.Str("ma"), @"^\d{4,8}$") ? null : "Mã gồm 4–8 chữ số";
            h.KhiLuu = () => ApiClient.PutAsync("/api/landlady/door-code", new { code = h.Str("ma") });
            if (await MoHopThoaiAsync(h, "Đã đổi mã cửa")) _hienMa.Checked = true;
        }

        private async Task<JsonNode> TuyChonTuAsync() => await ApiClient.GetAsync("/api/landlady/lockers/options");

        private async Task ThemTuAsync()
        {
            JsonNode o;
            try { o = await TuyChonTuAsync(); } catch (Exception ex) { HopThoai.Loi(FindForm(), ex.Message); return; }
            var khu = o.Items().ToList();
            if (khu.Count == 0) { HopThoai.ThongBao(FindForm(), "Chưa có khu trọ."); return; }
            var h = new HopThoai("Thêm tủ bưu kiện", 560)
                .Chon("khu", "Khu trọ", khu.Select(k => (k.S("propertyId"), k.S("propertyName"))), khu[0].S("propertyId"))
                .Chu("so", "Số tủ (VD A01)", "", true, 20)
                .Chon("nguoi", "Giao cho", new[] { ("", "(để trống, giao sau)") }.Concat(khu.SelectMany(k => k.A("tenants").Items()
                    .Select(t => (t.S("tenantId"), t.S("fullName") + " · P." + t.S("roomNumber") + " · " + k.S("propertyName"))))), "", false);
            h.KhiLuu = () => ApiClient.PostAsync("/api/landlady/lockers", new
            {
                propertyId = long.Parse(h.Str("khu")), lockerNumber = h.Str("so"), tenantId = long.TryParse(h.Str("nguoi"), out var t) ? t : (long?)null,
            });
            await MoHopThoaiAsync(h, "Đã thêm tủ");
        }

        private async Task GiaoTuAsync()
        {
            var tu = _tu.Chon;
            if (tu == null) return;
            JsonNode o;
            try { o = await TuyChonTuAsync(); } catch (Exception ex) { HopThoai.Loi(FindForm(), ex.Message); return; }
            var k = o.Items().FirstOrDefault(x => x.S("propertyId") == tu.S("propertyId"));
            var ds = k?.A("tenants").Items().Select(t => (t.S("tenantId"), t.S("fullName") + " · P." + t.S("roomNumber"))).ToList() ?? new();
            if (ds.Count == 0) { HopThoai.ThongBao(FindForm(), "Khu trọ này chưa có người thuê đang ở."); return; }
            var h = new HopThoai("Giao tủ " + tu.S("lockerNumber"), 520, "Giao tủ").Chon("nguoi", "Người thuê", ds, tu.S("tenantId"))
                .GhiChu("Số tủ được ghi vào chip thẻ của người thuê (mở tủ bằng thẻ tại máy quẹt).");
            h.KhiLuu = () => ApiClient.PutAsync($"/api/landlady/lockers/{tu.S("id")}/tenant", new { tenantId = long.Parse(h.Str("nguoi")) });
            await MoHopThoaiAsync(h, "Đã giao tủ " + tu.S("lockerNumber"));
        }

        private async Task ThemDoAsync()
        {
            JsonNode o;
            try { o = await TuyChonTuAsync(); } catch (Exception ex) { HopThoai.Loi(FindForm(), ex.Message); return; }
            var khu = o.Items().ToList();
            if (khu.Count == 0) { HopThoai.ThongBao(FindForm(), "Chưa có khu trọ."); return; }
            var h = new HopThoai("Thêm đồ dùng chung", 520)
                .Chon("khu", "Khu trọ", khu.Select(k => (k.S("propertyId"), k.S("propertyName"))), khu[0].S("propertyId"))
                .Chu("ten", "Tên đồ", "", true, 100)
                .So("sl", "Số lượng", 1, true, 1, 999);
            h.KhiLuu = () => ApiClient.PostAsync("/api/landlady/shared-items", new { propertyId = long.Parse(h.Str("khu")), name = h.Str("ten"), quantity = h.Int("sl") });
            await MoHopThoaiAsync(h, "Đã thêm đồ dùng chung");
        }

        private async Task SuaDoAsync()
        {
            var d = _do.Chon;
            if (d == null) return;
            var h = new HopThoai("Sửa – " + d.S("name"), 480).Chu("ten", "Tên đồ", d.S("name"), true, 100)
                .So("sl", "Số lượng", d.D("quantity"), true, Math.Max(1, d.D("borrowed")), 999);
            h.KhiLuu = () => ApiClient.PutAsync($"/api/landlady/shared-items/{d.S("id")}", new { name = h.Str("ten"), quantity = h.Int("sl") });
            await MoHopThoaiAsync(h, "Đã cập nhật " + h.Str("ten"));
        }
    }
}

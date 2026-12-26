using System.Data;
using System.Text;
using System.Text.Json.Nodes;
using QuanTriQLPT.Api;

namespace QuanTriQLPT.Ui
{
    /// <summary>
    /// BẢNG DỮ LIỆU: DataGridView + DataTable có kiểu (tiền / số sắp xếp đúng), lọc tức thì phía máy (không gọi lại server),
    /// giữ dòng đang chọn khi nạp lại, nhấp đúp = mở chi tiết, xuất CSV.
    /// </summary>
    public class BangDL
    {
        public DataGridView G { get; } = Theme.Bang();
        private readonly DataTable _t = new();
        private readonly List<JsonNode> _goc = new();
        private readonly List<string> _cotChu = new();

        public event Action<JsonNode> NhapDup;
        public event Action<JsonNode> DoiChon;

        public BangDL()
        {
            _t.Columns.Add("__i", typeof(int));
            _t.Columns.Add("__k", typeof(string));
            G.AutoGenerateColumns = false;
            G.DataSource = _t;
            G.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0 && Chon != null) NhapDup?.Invoke(Chon); };
            G.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter && Chon != null) { e.SuppressKeyPress = true; NhapDup?.Invoke(Chon); } };
            G.SelectionChanged += (_, _) => DoiChon?.Invoke(Chon);
        }

        public BangDL Chu(string ten, string tieuDe, int w = 100, bool nhan = false)
        {
            _t.Columns.Add(ten, typeof(string));
            _cotChu.Add(ten);
            G.Cot(ten, tieuDe, w, false, nhan);
            return this;
        }

        public BangDL Tien(string ten, string tieuDe, int w = 90)
        {
            _t.Columns.Add(ten, typeof(decimal));
            var c = G.Cot(ten, tieuDe, w, true);
            c.DefaultCellStyle.Format = "#,0";
            return this;
        }

        /// <summary>Cột số thực (tỷ lệ %, kWh trung bình…) – sắp xếp theo giá trị.</summary>
        public BangDL Thuc(string ten, string tieuDe, int w = 60, string dinhDang = "#,0.0")
        {
            _t.Columns.Add(ten, typeof(decimal));
            var c = G.Cot(ten, tieuDe, w, true);
            c.DefaultCellStyle.Format = dinhDang;
            return this;
        }

        /// <summary>Xóa toàn bộ cột (dùng cho bảng có cột động, VD ma trận kỳ × dịch vụ).</summary>
        public void XoaCot()
        {
            G.DataSource = null;
            G.Columns.Clear();
            _t.Rows.Clear();
            _goc.Clear();
            _cotChu.Clear();
            while (_t.Columns.Count > 2) _t.Columns.RemoveAt(2);
            G.DataSource = _t;
        }

        public BangDL So(string ten, string tieuDe, int w = 60)
        {
            _t.Columns.Add(ten, typeof(long));
            G.Cot(ten, tieuDe, w, true);
            return this;
        }

        public BangDL Ngay(string ten, string tieuDe, int w = 80, bool gio = false)
        {
            _t.Columns.Add(ten, typeof(DateTime));
            var c = G.Cot(ten, tieuDe, w);
            c.DefaultCellStyle.Format = gio ? "dd/MM/yyyy HH:mm" : "dd/MM/yyyy";
            return this;
        }

        /// <summary>Nạp dữ liệu; <paramref name="khoa"/> = định danh dòng (giữ dòng đang chọn sau khi nạp lại).</summary>
        public void Nap(IEnumerable<JsonNode> ds, Func<JsonNode, object[]> dong, Func<JsonNode, string> khoa = null)
        {
            var dangChon = Chon is JsonNode cu && khoa != null ? khoa(cu) : null;
            int cuon = G.FirstDisplayedScrollingRowIndex;
            G.SuspendLayout();
            _t.BeginLoadData();
            _t.Rows.Clear();
            _goc.Clear();
            foreach (var n in ds)
            {
                var gt = dong(n);
                var r = new object[gt.Length + 2];
                r[0] = _goc.Count;
                r[1] = khoa?.Invoke(n) ?? "";
                for (int i = 0; i < gt.Length; i++) r[i + 2] = ChuyenKieu(gt[i], _t.Columns[i + 2].DataType);
                _t.Rows.Add(r);
                _goc.Add(n);
            }
            _t.EndLoadData();
            G.ResumeLayout();
            if (dangChon != null)
            {
                foreach (DataGridViewRow row in G.Rows)
                    if ((row.DataBoundItem as DataRowView)?["__k"]?.ToString() == dangChon) { row.Selected = true; G.CurrentCell = row.Cells[G.Columns.GetFirstColumn(DataGridViewElementStates.Visible).Index]; break; }
            }
            if (cuon >= 0 && cuon < G.RowCount) try { G.FirstDisplayedScrollingRowIndex = cuon; } catch { /* bỏ qua */ }
        }

        private static object ChuyenKieu(object v, Type t)
        {
            if (v == null) return DBNull.Value;
            if (t == typeof(string)) return v.ToString();
            if (t == typeof(decimal)) return v is decimal d ? d : ParseVi.TryDec(v.ToString(), out var x) ? x : DBNull.Value;
            if (t == typeof(long)) return v is long l ? l : long.TryParse(v.ToString(), out var y) ? y : DBNull.Value;
            if (t == typeof(DateTime))
            {
                if (v is DateTime dt) return dt;
                var s = v.ToString();
                return string.IsNullOrWhiteSpace(s) ? DBNull.Value : DateTime.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var z) ? z : DBNull.Value;
            }
            return v;
        }

        /// <summary>Lọc tức thì theo mọi cột chữ (không phân biệt hoa thường).</summary>
        public void Loc(string q)
        {
            q = (q ?? "").Trim();
            if (q.Length == 0) { _t.DefaultView.RowFilter = ""; return; }
            var s = q.Replace("'", "''").Replace("[", "[[]").Replace("*", "[*]").Replace("%", "[%]");
            _t.DefaultView.RowFilter = string.Join(" OR ", _cotChu.Select(c => $"[{c}] LIKE '%{s}%'"));
        }

        public JsonNode Chon =>
            G.CurrentRow?.DataBoundItem is DataRowView v && v["__i"] is int i && i < _goc.Count ? _goc[i] : null;

        public int SoDong => _t.DefaultView.Count;
        public int Tong => _goc.Count;

        /// <summary>Xuất các dòng đang hiển thị ra CSV (UTF-8 BOM, mở thẳng bằng Excel).</summary>
        public void XuatCsv(IWin32Window owner, string tenGoiY)
        {
            using var sfd = new SaveFileDialog { Filter = "CSV (Excel)|*.csv", FileName = tenGoiY + "-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".csv" };
            if (sfd.ShowDialog(owner) != DialogResult.OK) return;
            File.WriteAllText(sfd.FileName, NoiDungCsv(), new UTF8Encoding(true));
            HopThoai.ThongBao(owner, "Đã xuất " + G.Rows.Count + " dòng:\n" + sfd.FileName);
        }

        /// <summary>Nội dung CSV của các dòng đang hiển thị (tiêu đề + dữ liệu đã định dạng).</summary>
        public string NoiDungCsv()
        {
            var sb = new StringBuilder();
            var cots = G.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).OrderBy(c => c.DisplayIndex).ToList();
            sb.AppendLine(string.Join(",", cots.Select(c => Csv(c.HeaderText))));
            foreach (DataGridViewRow r in G.Rows)
                sb.AppendLine(string.Join(",", cots.Select(c => Csv(r.Cells[c.Index].FormattedValue?.ToString()))));
            return sb.ToString();
        }

        public static string Csv(string s)
        {
            s ??= "";
            if (s.Length > 0 && "=+-@\t\r".Contains(s[0])) s = "'" + s; // chống chèn công thức Excel
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }
    }
}

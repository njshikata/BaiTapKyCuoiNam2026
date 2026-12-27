using MayQuetThe.Api;

namespace MayQuetThe.Forms
{
    /// <summary>
    /// QUÊN PIN – tự đặt lại nhiều lớp (thẻ phải đang cắm trong máy):
    ///   ① chính thẻ thật (chip kiểm chữ ký server)  ② PIN ban đầu lúc nhận thẻ (server chỉ giữ bản băm BCrypt)
    ///   ③ số CCCD  ④ ngày sinh.  Sai 5 lần => khóa tự đặt lại, phải nhờ chủ trọ (mã gửi về app).
    /// Máy không lưu gì: gửi 1 lần lên server rồi xóa ô nhập.
    /// </summary>
    public partial class FormQuenPin : Form
    {
        private readonly string _cardUid;

        public FormQuenPin(string cardUid, string hoTen)
        {
            InitializeComponent();
            GiaoDien.Ap(this);
            lblLoi.ForeColor = Mau.CanhBao; // GiaoDien.Ap tô mọi nhãn màu chữ thường => cảnh báo / lỗi trông như ghi chú
            Dung.HopThoai(this);
            _cardUid = cardUid;
            lblTieuDe.Text = "Quên PIN – " + hoTen;
            foreach (var t in new[] { txtPinBanDau, txtPinMoi, txtNhapLai, txtCccd })
                t.KeyPress += (s, e) => { if (!char.IsDigit(e.KeyChar) && !char.IsControl(e.KeyChar)) e.Handled = true; };
        }

        /// Giống server (DoorCodeService.maYeu): toàn 1 chữ số hoặc dãy liên tiếp tăng/giảm.
        internal static bool PinYeu(string p)
        {
            bool giong = true, tang = true, giam = true;
            for (int i = 1; i < p.Length; i++)
            {
                int d = p[i] - p[i - 1];
                if (d != 0) giong = false;
                if (d != 1 && d != -9) tang = false;
                if (d != -1 && d != 9) giam = false;
            }
            return giong || tang || giam;
        }

        private async void btnOk_Click(object sender, EventArgs e)
        {
            if (txtPinBanDau.Text.Length < 4) { lblLoi.Text = "Nhập PIN ban đầu (PIN nhận lúc cấp thẻ)"; return; }
            string cccd = txtCccd.Text.Trim();
            if (!System.Text.RegularExpressions.Regex.IsMatch(cccd, @"^(\d{9}|\d{12})$")) { lblLoi.Text = "Số CCCD/CMND gồm 9 hoặc 12 chữ số"; return; }
            if (dtpNgaySinh.Value.Date > DateTime.Today) { lblLoi.Text = "Ngày sinh không hợp lệ"; return; }
            if (!System.Text.RegularExpressions.Regex.IsMatch(txtPinMoi.Text, @"^\d{4,8}$")) { lblLoi.Text = "PIN mới phải gồm 4-8 chữ số"; return; }
            if (PinYeu(txtPinMoi.Text)) { lblLoi.Text = "PIN quá dễ đoán – chọn PIN khác"; return; }
            if (txtPinMoi.Text != txtNhapLai.Text) { lblLoi.Text = "PIN mới nhập lại không khớp"; return; }

            Enabled = false;
            UseWaitCursor = true;
            try
            {
                await Program.Api.QuenPinAsync(_cardUid, txtPinBanDau.Text, txtCccd.Text.Trim(),
                    dtpNgaySinh.Value.ToString("yyyy-MM-dd"), txtPinMoi.Text);
                FormThongBao.Hien(this, "Đã đặt lại PIN trên chip", true);
                DialogResult = DialogResult.OK;
            }
            catch (ApiException ex)
            {
                lblLoi.Text = "" + ex.ThongBao;
            }
            finally
            {
                foreach (var t in new[] { txtPinBanDau, txtPinMoi, txtNhapLai }) t.Clear();
                UseWaitCursor = false;
                Enabled = true;
            }
        }
    }
}

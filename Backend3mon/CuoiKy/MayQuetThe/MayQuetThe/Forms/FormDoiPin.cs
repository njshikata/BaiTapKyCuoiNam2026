namespace MayQuetThe.Forms
{
    /// <summary>Đổi PIN: chip kiểm PIN cũ (sai cũng bị trừ lượt), PIN mới 4-8 chữ số.</summary>
    public partial class FormDoiPin : Form
    {
        public string PinCu => txtPinCu.Text;
        public string PinMoi => txtPinMoi.Text;

        public FormDoiPin()
        {
            InitializeComponent();
            GiaoDien.Ap(this);
            lblLoi.ForeColor = Mau.Loi; // GiaoDien.Ap tô mọi nhãn màu chữ thường => lỗi trông như ghi chú
            Dung.HopThoai(this);
            foreach (var t in new[] { txtPinCu, txtPinMoi, txtNhapLai })
                t.KeyPress += (s, e) => { if (!char.IsDigit(e.KeyChar) && !char.IsControl(e.KeyChar)) e.Handled = true; };
        }

        private void btnOk_Click(object sender, EventArgs e)
        {
            if (PinCu.Length == 0) { lblLoi.Text = "Nhập PIN hiện tại"; return; }
            if (PinCu.Length < 4) { lblLoi.Text = "PIN hiện tại gồm 4-8 chữ số"; return; }
            if (PinMoi.Length < 4) { lblLoi.Text = "PIN mới phải gồm 4-8 chữ số"; return; }
            if (PinMoi != txtNhapLai.Text) { lblLoi.Text = "PIN mới nhập lại không khớp"; return; }
            if (PinMoi == PinCu) { lblLoi.Text = "PIN mới phải khác PIN cũ"; return; }
            if (FormQuenPin.PinYeu(PinMoi)) { lblLoi.Text = "PIN quá dễ đoán – chọn PIN khác"; return; }
            DialogResult = DialogResult.OK;
        }
    }
}

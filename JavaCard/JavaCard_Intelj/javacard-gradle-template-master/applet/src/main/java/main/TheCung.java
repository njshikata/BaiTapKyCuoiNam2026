package main;

import javax.swing.*;
import javax.swing.border.EmptyBorder;
import java.awt.*;
import java.awt.geom.RoundRectangle2D;
import java.io.ByteArrayOutputStream;
import java.io.InputStream;
import java.io.OutputStream;
import java.net.HttpURLConnection;
import java.net.URL;
import java.nio.charset.StandardCharsets;
import java.nio.file.Path;
import java.nio.file.Paths;

/**
 * THẺ CỨNG – 1 cửa sổ = 1 thẻ vật lý (file the_N.the). Chạy: the_1_<UID>.bat, the_2_<UID>.bat, the_3_<UID>.bat.
 *
 * Thẻ KHÔNG nói chuyện với server. Thẻ chỉ có 2 việc giống thẻ thật: CẮM vào khe đầu đọc của cây quẹt,
 * và RÚT ra. Mọi thứ còn lại (nhập PIN, cấp thẻ, mở cổng, nạp tiền…) đều do cây quẹt + server làm
 * qua đầu đọc. Dữ liệu chip nằm trong file của thẻ, đầu đọc ghi lại sau mỗi lệnh => tắt mở vẫn còn.
 */
public class TheCung extends JFrame {

    private static final String READER = System.getProperty("bridge.reader.url", "http://localhost:8088");

    private final Path file;
    private final String ten;
    private String uid = "";
    private String trangThai = "";      // BLANK / PERSONALIZED
    private boolean trongCay;           // thẻ này đang nằm trong khe đầu đọc
    private String khe = "";            // mô tả khe đầu đọc
    private boolean cayBat;
    private final JButton btnCam = nut("Cắm vào máy quẹt", GiaoDienThe.CHINH, false);
    private final JButton btnRut = nut("Rút thẻ ra", GiaoDienThe.LOI, true);
    private final JPanel ve;
    private final JPanel tt;

    public TheCung(Path file) {
        this.file = file;
        this.ten = KhoThe.ten(file);
        setTitle("Thẻ cứng " + ten.toUpperCase());
        setSize(460, 600);
        setResizable(false);
        setDefaultCloseOperation(JFrame.EXIT_ON_CLOSE);
        docFile();

        ve = new JPanel() {
            @Override
            protected void paintComponent(Graphics g) {
                super.paintComponent(g);
                veThe((Graphics2D) g.create(), getWidth(), getHeight());
            }
        };
        ve.setOpaque(false);
        ve.setPreferredSize(new Dimension(0, 236));

        // Khung trạng thái: khe đầu đọc + trạng thái chip
        tt = new JPanel() {
            @Override
            protected void paintComponent(Graphics g) {
                super.paintComponent(g);
                veTrangThai((Graphics2D) g.create(), getWidth());
            }
        };
        tt.setOpaque(false);
        tt.setPreferredSize(new Dimension(0, 112));
        JPanel khungTT = GiaoDienThe.khung(new BorderLayout(), 10);
        khungTT.add(tt);

        JPanel nuts = new JPanel(new GridLayout(1, 2, 10, 0));
        nuts.setOpaque(false);
        nuts.add(btnCam);
        nuts.add(btnRut);
        btnCam.addActionListener(e -> cam());
        btnRut.addActionListener(e -> rut());

        JPanel than = new JPanel(new BorderLayout(0, 12));
        than.setBackground(GiaoDienThe.NEN);
        than.setBorder(new EmptyBorder(14, 16, 14, 16));
        than.add(ve, BorderLayout.NORTH);
        than.add(khungTT, BorderLayout.CENTER);
        than.add(nuts, BorderLayout.SOUTH);

        JPanel root = new JPanel(new BorderLayout());
        root.add(GiaoDienThe.thanhDau("Thẻ cứng " + ten.toUpperCase().replace('_', ' '),
                "Thẻ chip mô phỏng · chỉ cắm / rút, mọi lệnh đi qua đầu đọc"), BorderLayout.NORTH);
        root.add(than, BorderLayout.CENTER);
        add(root);

        new Timer(1000, e -> capNhat()).start();
        capNhat();
    }

    private void docFile() {
        try {
            String[] t = KhoThe.docNhan(file);
            uid = t[0];
            trangThai = t[1];
        } catch (Exception e) {
            uid = "(file thẻ hỏng: " + e.getMessage() + ")";
        }
    }

    /** Hỏi đầu đọc của cây: khe đang có thẻ nào. */
    private void capNhat() {
        new SwingWorker<String, Void>() {
            @Override
            protected String doInBackground() throws Exception {
                return goi("/bridge/status", "{}");
            }

            @Override
            protected void done() {
                try {
                    String r = get();
                    cayBat = true;
                    boolean coThe = r.contains("\"cardPresent\":true");
                    String dangCam = CardBridgeServer.getStr(r, "cardUid");
                    trongCay = coThe && dangCam.equals(uid);
                    khe = !coThe ? "Khe đầu đọc đang trống – có thể cắm thẻ"
                            : trongCay ? "Thẻ đang nằm trong máy quẹt"
                            : "Khe đang có thẻ khác (" + CardBridgeServer.getStr(r, "cardName") + ")";
                    if (trongCay) docFile();   // đầu đọc vừa ghi lại chip => đọc trạng thái mới
                } catch (Exception ex) {
                    cayBat = false;
                    trongCay = false;
                    khe = "Máy quẹt chưa bật (đầu đọc :8088) – chạy chay_may_quet.bat";
                }
                btnCam.setEnabled(cayBat && !trongCay);
                btnRut.setEnabled(trongCay);
                ve.repaint();
                tt.repaint();
            }
        }.execute();
    }

    private void cam() {
        String body = "{\"file\":\"" + file.toAbsolutePath().toString().replace("\\", "\\\\").replace("\"", "\\\"") + "\"}";
        hanhDong(() -> goi("/bridge/reader/insert-file", body));
    }

    private void rut() {
        hanhDong(() -> goi("/bridge/reader/eject", "{}"));
    }

    private interface Goi { String chay() throws Exception; }

    private void hanhDong(Goi g) {
        btnCam.setEnabled(false);
        btnRut.setEnabled(false);
        new SwingWorker<String, Void>() {
            @Override
            protected String doInBackground() throws Exception { return g.chay(); }

            @Override
            protected void done() {
                try {
                    get();
                } catch (Exception ex) {
                    String m = ex.getCause() != null ? ex.getCause().getMessage() : ex.getMessage();
                    JOptionPane.showMessageDialog(TheCung.this, m, "Thẻ " + ten, JOptionPane.WARNING_MESSAGE);
                }
                capNhat();
            }
        }.execute();
    }

    /** POST tới đầu đọc của cây, ký HMAC như mọi lệnh tới đầu đọc. */
    private static String goi(String path, String json) throws Exception {
        byte[] body = json.getBytes(StandardCharsets.UTF_8);
        long ts = System.currentTimeMillis();
        HttpURLConnection c = (HttpURLConnection) new URL(READER + path).openConnection();
        c.setRequestMethod("POST");
        c.setConnectTimeout(1500);
        c.setReadTimeout(5000);
        c.setDoOutput(true);
        c.setRequestProperty("Content-Type", "application/json; charset=UTF-8");
        c.setRequestProperty("X-Gateway-Id", "THE-CUNG");
        c.setRequestProperty("X-Gateway-Timestamp", String.valueOf(ts));
        c.setRequestProperty("X-Gateway-Signature", CardService.signGateway(ts, "POST", path, body));
        try (OutputStream os = c.getOutputStream()) { os.write(body); }
        int code = c.getResponseCode();
        InputStream is = code < 400 ? c.getInputStream() : c.getErrorStream();
        ByteArrayOutputStream b = new ByteArrayOutputStream();
        byte[] buf = new byte[1024];
        int n;
        while (is != null && (n = is.read(buf)) > 0) b.write(buf, 0, n);
        String r = new String(b.toByteArray(), StandardCharsets.UTF_8);
        if (code >= 400) {
            String m = CardBridgeServer.getStr(r, "message");
            throw new IllegalStateException(m.isEmpty() ? r : m);
        }
        return r;
    }

    /** Thẻ theo tỉ lệ thẻ ngân hàng (85,6 × 54 mm), nền gradient, chip, UID nhóm 4 ký tự. */
    private void veThe(Graphics2D g2, int w, int h) {
        g2.setRenderingHint(RenderingHints.KEY_ANTIALIASING, RenderingHints.VALUE_ANTIALIAS_ON);
        g2.setRenderingHint(RenderingHints.KEY_TEXT_ANTIALIASING, RenderingHints.VALUE_TEXT_ANTIALIAS_LCD_HRGB);
        double cw = Math.min(w - 8, (h - 12) * 1.586), ch = cw / 1.586;
        double x = (w - cw) / 2, y = 4;
        boolean khoa = "LOCKED".equals(trangThai), trang = "BLANK".equals(trangThai);
        // bóng
        g2.setColor(new Color(15, 23, 42, 28));
        g2.fill(new RoundRectangle2D.Double(x + 2, y + 6, cw, ch, 22, 22));
        Color c1 = trang ? new Color(236, 239, 243) : khoa ? new Color(92, 38, 38) : new Color(26, 48, 82);
        Color c2 = trang ? new Color(214, 219, 227) : khoa ? new Color(140, 52, 48) : new Color(45, 84, 136);
        RoundRectangle2D the = new RoundRectangle2D.Double(x, y, cw, ch, 22, 22);
        g2.setPaint(new GradientPaint((float) x, (float) y, c1, (float) (x + cw), (float) (y + ch), c2));
        g2.fill(the);
        // hoa văn: 2 vòng tròn mờ
        Shape cu = g2.getClip();
        g2.clip(the);
        g2.setColor(new Color(255, 255, 255, trang ? 60 : 16));
        g2.fillOval((int) (x + cw * 0.55), (int) (y - ch * 0.35), (int) (cw * 0.8), (int) (cw * 0.8));
        g2.fillOval((int) (x + cw * 0.72), (int) (y + ch * 0.35), (int) (cw * 0.6), (int) (cw * 0.6));
        g2.setClip(cu);
        if (trongCay) {
            g2.setStroke(new BasicStroke(3f));
            g2.setColor(new Color(34, 197, 94));
            g2.draw(new RoundRectangle2D.Double(x - 1.5, y - 1.5, cw + 3, ch + 3, 24, 24));
        }
        Color chu = trang ? GiaoDienThe.CHU : Color.WHITE;
        Color chuPhu = trang ? GiaoDienThe.CHU_PHU : new Color(186, 200, 222);
        int px = (int) (x + cw * 0.07);
        g2.setColor(chu);
        g2.setFont(new Font(GiaoDienThe.FONT, Font.BOLD, 17));
        g2.drawString("QLPT", px, (int) (y + ch * 0.17));
        g2.setColor(chuPhu);
        g2.setFont(new Font(GiaoDienThe.FONT, Font.PLAIN, 10));
        g2.drawString("THẺ CƯ DÂN THÔNG MINH", px, (int) (y + ch * 0.26));
        // tên thẻ góc phải
        g2.setFont(new Font(GiaoDienThe.FONT, Font.BOLD, 13));
        String nhan = ten.toUpperCase().replace('_', ' ');
        g2.setColor(chuPhu);
        g2.drawString(nhan, (int) (x + cw * 0.93) - g2.getFontMetrics().stringWidth(nhan), (int) (y + ch * 0.17));
        // sóng không tiếp xúc
        g2.setStroke(new BasicStroke(1.6f));
        for (int k = 0; k < 3; k++) {
            int r = 6 + k * 5;
            g2.drawArc((int) (x + cw * 0.90) - r, (int) (y + ch * 0.30) - r, r * 2, r * 2, -45, 90);
        }
        // chip
        int chx = px, chy = (int) (y + ch * 0.36), chW = (int) (cw * 0.13), chH = (int) (ch * 0.19);
        g2.setPaint(new GradientPaint(chx, chy, new Color(232, 205, 140), chx + chW, chy + chH, new Color(190, 154, 84)));
        g2.fillRoundRect(chx, chy, chW, chH, 7, 7);
        g2.setColor(new Color(150, 118, 60));
        g2.setStroke(new BasicStroke(1f));
        g2.drawRoundRect(chx, chy, chW, chH, 7, 7);
        g2.drawLine(chx, chy + chH / 3, chx + chW, chy + chH / 3);
        g2.drawLine(chx, chy + chH * 2 / 3, chx + chW, chy + chH * 2 / 3);
        g2.drawLine(chx + chW / 2, chy, chx + chW / 2, chy + chH);
        // UID
        g2.setColor(chu);
        String u = nhomUid(uid);
        g2.setFont(new Font("Consolas", Font.BOLD, u.length() > 24 ? 13 : 19));
        g2.drawString(u, px, (int) (y + ch * 0.72));
        g2.setColor(chuPhu);
        g2.setFont(new Font(GiaoDienThe.FONT, Font.PLAIN, 10));
        g2.drawString("MÃ THẺ (UID)", px, (int) (y + ch * 0.82));
        String tt = trang ? "CHƯA CẤP" : khoa ? "BỊ KHÓA" : "ĐÃ CẤP";
        g2.setFont(new Font(GiaoDienThe.FONT, Font.BOLD, 10));
        int bw = g2.getFontMetrics().stringWidth(tt) + 18;
        int bx = (int) (x + cw * 0.93) - bw, by = (int) (y + ch * 0.80);
        g2.setColor(trang ? new Color(100, 116, 139) : khoa ? GiaoDienThe.LOI : new Color(22, 163, 74));
        g2.fillRoundRect(bx, by, bw, 20, 20, 20);
        g2.setColor(Color.WHITE);
        g2.drawString(tt, bx + 9, by + 14);
        g2.dispose();
    }

    private static String nhomUid(String s) {
        if (s == null || s.length() > 24 || s.contains(" ")) return s == null ? "" : s;
        StringBuilder b = new StringBuilder();
        for (int i = 0; i < s.length(); i++) {
            if (i > 0 && i % 4 == 0) b.append(' ');
            b.append(s.charAt(i));
        }
        return b.toString();
    }

    /** Khung trạng thái: đầu đọc + chip + gợi ý thao tác. */
    private void veTrangThai(Graphics2D g2, int w) {
        g2.setRenderingHint(RenderingHints.KEY_ANTIALIASING, RenderingHints.VALUE_ANTIALIAS_ON);
        g2.setRenderingHint(RenderingHints.KEY_TEXT_ANTIALIASING, RenderingHints.VALUE_TEXT_ANTIALIAS_LCD_HRGB);
        g2.setFont(new Font(GiaoDienThe.FONT, Font.PLAIN, 12));
        g2.setColor(GiaoDienThe.CHU_PHU);
        g2.drawString("Đầu đọc", 0, 20);
        g2.drawString("Chip", 0, 56);
        Color mDoc = trongCay ? GiaoDienThe.THANH : cayBat ? GiaoDienThe.CHINH : GiaoDienThe.LOI;
        GiaoDienThe.vien(g2, 70, 20, trongCay ? "Đang cắm" : cayBat ? "Sẵn sàng" : "Chưa bật", mDoc);
        String chip = "PERSONALIZED".equals(trangThai) ? "Đã cá nhân hóa"
                : "BLANK".equals(trangThai) ? "Thẻ trắng" : "LOCKED".equals(trangThai) ? "Bị khóa" : "Không đọc được";
        Color mChip = "PERSONALIZED".equals(trangThai) ? GiaoDienThe.THANH
                : "BLANK".equals(trangThai) ? GiaoDienThe.CHU_PHU : GiaoDienThe.LOI;
        GiaoDienThe.vien(g2, 70, 56, chip, mChip);
        g2.setColor(new Color(236, 239, 243));
        g2.drawLine(0, 72, w, 72);
        g2.setColor(GiaoDienThe.CHU);
        g2.setFont(new Font(GiaoDienThe.FONT, Font.BOLD, 12));
        g2.drawString(khe, 0, 94);
        g2.setColor(GiaoDienThe.CHU_PHU);
        g2.setFont(new Font(GiaoDienThe.FONT, Font.PLAIN, 11));
        String goiY = "PERSONALIZED".equals(trangThai) ? "Thông tin chủ thẻ mã hóa AES trong chip – nhập PIN ở máy quẹt."
                : "BLANK".equals(trangThai) ? "Cắm vào máy quẹt để chủ trọ cấp thẻ trên ứng dụng quản trị."
                : "LOCKED".equals(trangThai) ? "Khóa ghi trong chip – chỉ chủ trọ mở được." : "";
        g2.drawString(goiY, 0, 110);
        g2.dispose();
    }

    private static JButton nut(String text, Color bg, boolean vien) {
        JButton b = GiaoDienThe.nutBo(text, bg, vien);
        b.setPreferredSize(new Dimension(0, 46));
        return b;
    }

    public static void main(String[] args) throws Exception {
        GiaoDienThe.ap();
        String f = args.length > 0 ? args[0] : System.getProperty("bridge.card.file", "");
        if (f.isEmpty()) throw new IllegalArgumentException("Thiếu file thẻ: -Dbridge.card.file=...\\the_1.the");
        Path p = Paths.get(f).toAbsolutePath();
        if (!java.nio.file.Files.exists(p)) {
            System.out.println("Chưa có thẻ " + p + " – sản xuất thẻ trắng mới: UID " + CardService.sanXuatThe(p));
        }
        SwingUtilities.invokeLater(() -> new TheCung(p).setVisible(true));
    }
}

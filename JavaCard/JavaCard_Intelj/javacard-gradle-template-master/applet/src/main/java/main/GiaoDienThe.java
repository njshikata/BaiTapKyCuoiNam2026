package main;

import javax.swing.*;
import javax.swing.plaf.FontUIResource;
import java.awt.*;

/**
 * Giao diện chung của các cửa sổ thẻ (Swing): giao diện hệ điều hành, font Segoe UI, bảng màu trung tính.
 * Gọi {@link #ap()} đầu hàm main trước khi tạo cửa sổ.
 */
final class GiaoDienThe {
    static final Color NEN = new Color(243, 245, 247);
    static final Color CHINH = new Color(31, 58, 95);
    static final Color LOI = new Color(180, 35, 24);
    static final Color VIEN = new Color(209, 213, 219);
    static final Color CHU = new Color(29, 36, 51);
    static final Color CHU_PHU = new Color(107, 114, 128);
    static final String FONT = "Segoe UI";

    private GiaoDienThe() {}

    static void ap() {
        try {
            UIManager.setLookAndFeel(UIManager.getSystemLookAndFeelClassName());
        } catch (Exception ignored) {
            // giữ giao diện mặc định
        }
        FontUIResource f = new FontUIResource(FONT, Font.PLAIN, 13);
        for (Object k : UIManager.getLookAndFeelDefaults().keySet().toArray()) {
            if (UIManager.get(k) instanceof FontUIResource) UIManager.put(k, f);
        }
        UIManager.put("Panel.background", NEN);
    }

    static final Color KHUNG = Color.WHITE;
    static final Color THANH = new Color(21, 128, 61);
    static final Color CANH_BAO = new Color(180, 83, 9);
    static final Color DAU = new Color(22, 40, 68);

    /** Thanh đầu cửa sổ: nền xanh đậm, tiêu đề + dòng phụ. */
    static JComponent thanhDau(String tieuDe, String phu) {
        JPanel p = new JPanel() {
            @Override
            protected void paintComponent(Graphics g) {
                Graphics2D g2 = (Graphics2D) g.create();
                g2.setRenderingHint(RenderingHints.KEY_ANTIALIASING, RenderingHints.VALUE_ANTIALIAS_ON);
                g2.setRenderingHint(RenderingHints.KEY_TEXT_ANTIALIASING, RenderingHints.VALUE_TEXT_ANTIALIAS_LCD_HRGB);
                g2.setColor(DAU);
                g2.fillRect(0, 0, getWidth(), getHeight());
                // logo: thẻ nhỏ
                g2.setColor(new Color(255, 255, 255, 30));
                g2.fillRoundRect(16, 12, 40, 40, 10, 10);
                g2.setColor(Color.WHITE);
                g2.setStroke(new BasicStroke(1.6f));
                g2.drawRoundRect(25, 24, 22, 16, 4, 4);
                g2.drawLine(25, 29, 47, 29);
                g2.setFont(new Font(FONT, Font.BOLD, 16));
                g2.drawString(tieuDe, 68, 30);
                g2.setColor(new Color(170, 186, 210));
                g2.setFont(new Font(FONT, Font.PLAIN, 12));
                g2.drawString(phu, 68, 48);
                g2.dispose();
            }
        };
        p.setPreferredSize(new Dimension(0, 64));
        return p;
    }

    /** Khung trắng bo góc, viền mảnh (bọc nội dung). */
    static JPanel khung(LayoutManager lm, int pad) {
        JPanel p = new JPanel(lm) {
            @Override
            protected void paintComponent(Graphics g) {
                Graphics2D g2 = (Graphics2D) g.create();
                g2.setRenderingHint(RenderingHints.KEY_ANTIALIASING, RenderingHints.VALUE_ANTIALIAS_ON);
                g2.setColor(KHUNG);
                g2.fillRoundRect(0, 0, getWidth() - 1, getHeight() - 1, 14, 14);
                g2.setColor(VIEN);
                g2.drawRoundRect(0, 0, getWidth() - 1, getHeight() - 1, 14, 14);
                g2.dispose();
            }
        };
        p.setOpaque(false);
        p.setBorder(BorderFactory.createEmptyBorder(pad, pad + 4, pad, pad + 4));
        return p;
    }

    /** Vẽ 1 viên trạng thái (chấm màu + chữ) tại x,y (y = đường chân chữ). Trả về bề rộng. */
    static int vien(Graphics2D g2, int x, int y, String text, Color mau) {
        g2.setFont(new Font(FONT, Font.BOLD, 12));
        FontMetrics fm = g2.getFontMetrics();
        int w = fm.stringWidth(text) + 30, h = 24;
        g2.setColor(new Color(mau.getRed(), mau.getGreen(), mau.getBlue(), 28));
        g2.fillRoundRect(x, y - 16, w, h, h, h);
        g2.setColor(mau);
        g2.fillOval(x + 10, y - 8, 8, 8);
        g2.drawString(text, x + 23, y);
        return w;
    }

    /** Nút bo góc tự vẽ: chính (nền màu) / viền (nền trắng, chữ màu). Có hover, nhấn, vô hiệu. */
    static JButton nutBo(String text, Color mau, boolean vienOnly) {
        JButton b = new JButton(text) {
            @Override
            protected void paintComponent(Graphics g) {
                Graphics2D g2 = (Graphics2D) g.create();
                g2.setRenderingHint(RenderingHints.KEY_ANTIALIASING, RenderingHints.VALUE_ANTIALIAS_ON);
                g2.setRenderingHint(RenderingHints.KEY_TEXT_ANTIALIASING, RenderingHints.VALUE_TEXT_ANTIALIAS_LCD_HRGB);
                ButtonModel m = getModel();
                boolean on = isEnabled();
                Color nen, chu, vien;
                if (!on) { nen = new Color(241, 243, 246); chu = new Color(160, 166, 176); vien = new Color(226, 229, 234); }
                else if (vienOnly) {
                    nen = m.isPressed() ? new Color(mau.getRed(), mau.getGreen(), mau.getBlue(), 40)
                            : m.isRollover() ? new Color(mau.getRed(), mau.getGreen(), mau.getBlue(), 18) : Color.WHITE;
                    chu = mau; vien = new Color(mau.getRed(), mau.getGreen(), mau.getBlue(), 150);
                } else {
                    nen = m.isPressed() ? mau.darker() : m.isRollover() ? sang(mau) : mau;
                    chu = Color.WHITE; vien = nen;
                }
                g2.setColor(nen);
                g2.fillRoundRect(0, 0, getWidth() - 1, getHeight() - 1, 12, 12);
                g2.setColor(vien);
                g2.drawRoundRect(0, 0, getWidth() - 1, getHeight() - 1, 12, 12);
                g2.setFont(getFont());
                FontMetrics fm = g2.getFontMetrics();
                g2.setColor(chu);
                g2.drawString(getText(), (getWidth() - fm.stringWidth(getText())) / 2,
                        (getHeight() - fm.getHeight()) / 2 + fm.getAscent());
                g2.dispose();
            }
        };
        b.setFont(new Font(FONT, Font.BOLD, 13));
        b.setFocusPainted(false);
        b.setContentAreaFilled(false);
        b.setBorderPainted(false);
        b.setOpaque(false);
        b.setRolloverEnabled(true);
        b.setCursor(Cursor.getPredefinedCursor(Cursor.HAND_CURSOR));
        return b;
    }

    private static Color sang(Color c) {
        return new Color(Math.min(255, c.getRed() + 22), Math.min(255, c.getGreen() + 22), Math.min(255, c.getBlue() + 22));
    }

    /** Nút phẳng: nền màu, chữ trắng, viền mảnh cùng tông. */
    static JButton nut(String text, Color bg) {
        JButton b = new JButton(text);
        b.setFont(new Font(FONT, Font.BOLD, 13));
        b.setBackground(bg);
        b.setForeground(Color.WHITE);
        b.setFocusPainted(false);
        b.setContentAreaFilled(false);
        b.setOpaque(true);
        b.setBorder(BorderFactory.createCompoundBorder(
                BorderFactory.createLineBorder(bg.darker()), BorderFactory.createEmptyBorder(8, 16, 8, 16)));
        b.setCursor(Cursor.getPredefinedCursor(Cursor.HAND_CURSOR));
        return b;
    }
}

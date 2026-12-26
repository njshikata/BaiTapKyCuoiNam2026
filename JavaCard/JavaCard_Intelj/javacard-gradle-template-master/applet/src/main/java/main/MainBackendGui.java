package main;

import javax.swing.*;
import javax.swing.border.EmptyBorder;
import java.awt.*;
import java.awt.geom.RoundRectangle2D;

public class MainBackendGui extends JFrame {

    private final CardService cardService;
    private final CardPanel cardPanel;
    private final JButton btnTapCard;
    private final JComboBox<String> cboSlots = new JComboBox<>();

    private boolean isFlashing = false;
    private boolean isError = false;
    private String statusText = "SẴN SÀNG CHỜ QUÉT (BRIDGE :8088)";

    public MainBackendGui() {
        setTitle("Đầu đọc thẻ – máy quẹt (:8088 → :8080)");
        setSize(640, 500);
        setResizable(false);
        setDefaultCloseOperation(JFrame.EXIT_ON_CLOSE);
        setLocationRelativeTo(null);

        cardService = new CardService();
        try {
            CardBridgeServer.start(cardService);
        } catch (Exception ex) {
            isError = true;
            statusText = "LỖI MỞ CỔNG 8088: " + ex.getMessage();
        }

        cardService.setStatusListener(msg -> SwingUtilities.invokeLater(() -> {
            flashCard(msg, false);
            if (msg.startsWith("THẺ MỚI") || msg.startsWith("ĐÃ NẠP THẺ") || msg.startsWith("ĐÃ RÚT")) refreshSlots();
        }));

        JPanel root = new JPanel(new BorderLayout(15, 15));
        root.setBackground(GiaoDienThe.NEN);
        root.setBorder(new EmptyBorder(20, 25, 20, 25));

        cardPanel = new CardPanel();
        root.add(cardPanel, BorderLayout.CENTER);

        btnTapCard = GiaoDienThe.nutBo("Quét thẻ", GiaoDienThe.CHINH, false);
        btnTapCard.setFont(new Font(GiaoDienThe.FONT, Font.BOLD, 15));
        btnTapCard.setPreferredSize(new Dimension(0, 48));

        btnTapCard.addActionListener(e -> onTapCard());

        root.add(btnTapCard, BorderLayout.SOUTH);
        root.add(buildSlotBar(), BorderLayout.NORTH);
        root.setBorder(new EmptyBorder(16, 18, 16, 18));
        JPanel ngoai = new JPanel(new BorderLayout());
        ngoai.add(GiaoDienThe.thanhDau("Đầu đọc thẻ của máy quẹt", "Cổng :8088 → server :8080 · mọi lệnh ký HMAC"), BorderLayout.NORTH);
        ngoai.add(root, BorderLayout.CENTER);
        add(ngoai);
        refreshSlots();
    }

    /** NHIỀU THẺ: chọn thẻ ảo để "cắm" vào đầu đọc, hoặc tạo thẻ trắng mới để cấp cho phòng khác. */
    private JPanel buildSlotBar() {
        JPanel bar = new JPanel(new BorderLayout(8, 0));
        bar.setOpaque(false);
        cboSlots.setFont(new Font("Consolas", Font.PLAIN, 13));
        JButton btnInsert = smallButton("Cắm thẻ");
        JButton btnEject = smallButton("Rút thẻ");
        JButton btnNew = smallButton("+ Thẻ trắng");
        btnEject.addActionListener(e -> {
            cardService.ejectCard();
            flashCard("ĐÃ RÚT THẺ KHỎI ĐẦU ĐỌC", false);
            refreshSlots();
        });
        btnInsert.addActionListener(e -> {
            Object sel = cboSlots.getSelectedItem();
            if (sel == null) return;
            CardService.BridgeResult r = cardService.insertSlot(sel.toString().split(" ")[0]);
            flashCard(r.httpStatus == 200 ? "ĐÃ CẮM THẺ " + sel : "LỖI: " + r.jsonBody, r.httpStatus != 200);
            refreshSlots();
        });
        btnNew.addActionListener(e -> {
            cardService.createAndInsertNewCard();
            refreshSlots();
        });
        JPanel btns = new JPanel(new GridLayout(1, 3, 6, 0));
        btns.setOpaque(false);
        btns.add(btnInsert);
        btns.add(btnEject);
        btns.add(btnNew);
        bar.add(cboSlots, BorderLayout.CENTER);
        bar.add(btns, BorderLayout.EAST);
        return bar;
    }

    private static JButton smallButton(String text) {
        JButton b = GiaoDienThe.nutBo(text, GiaoDienThe.CHINH, true);
        b.setFont(new Font(GiaoDienThe.FONT, Font.BOLD, 12));
        b.setPreferredSize(new Dimension(104, 34));
        return b;
    }

    private void refreshSlots() {
        String active = cardService.getActiveCardUid();
        cboSlots.removeAllItems();
        for (String uid : cardService.slotUids()) {
            String ten = cardService.tenThe(uid);
            String nhan = ten.equals(uid) ? uid : uid + "  [" + ten + "]";
            cboSlots.addItem(uid.equals(active) ? nhan + "  (đang cắm)" : nhan);
            if (uid.equals(active)) cboSlots.setSelectedIndex(cboSlots.getItemCount() - 1);
        }
        cardPanel.repaint();
    }

    private void onTapCard() {
        btnTapCard.setEnabled(false);
        new SwingWorker<String, Void>() {
            @Override
            protected String doInBackground() throws Exception {
                return cardService.tapCardToSpringBoot();
            }

            @Override
            protected void done() {
                btnTapCard.setEnabled(true);
                try {
                    String uid = get();
                    flashCard("ĐÃ QUÉT THẺ (" + uid + ") -> CHỜ XÁC NHẬN!", false);
                } catch (Exception ex) {
                    String msg = ex.getCause() != null ? ex.getCause().getMessage() : ex.getMessage();
                    flashCard("LỖI GỬI SERVER: " + msg, true);
                }
            }
        }.execute();
    }

    private void flashCard(String text, boolean error) {
        statusText = text;
        isFlashing = true;
        isError = error;
        cardPanel.repaint();

        Timer timer = new Timer(2000, e -> {
            isFlashing = false;
            isError = false;
            statusText = "SẴN SÀNG CHỜ QUÉT (BRIDGE :8088)";
            cardPanel.repaint();
        });
        timer.setRepeats(false);
        timer.start();
    }

    private class CardPanel extends JPanel {
        public CardPanel() {
            setOpaque(false);
        }

        @Override
        protected void paintComponent(Graphics g) {
            super.paintComponent(g);
            Graphics2D g2 = (Graphics2D) g.create();
            g2.setRenderingHint(RenderingHints.KEY_ANTIALIASING, RenderingHints.VALUE_ANTIALIAS_ON);

            int w = getWidth();
            int h = getHeight();

            Paint gp = new Color(31, 58, 95);
            g2.setPaint(gp);
            g2.fill(new RoundRectangle2D.Double(4, 4, w - 8, h - 8, 28, 28));

            Color borderCol = isError
                    ? new Color(235, 120, 110)
                    : (isFlashing ? new Color(110, 200, 150) : new Color(255, 255, 255, 50));
            g2.setStroke(new BasicStroke(isFlashing ? 3.5f : 1.5f));
            g2.setColor(borderCol);
            g2.draw(new RoundRectangle2D.Double(4, 4, w - 8, h - 8, 28, 28));

            g2.setColor(Color.WHITE);
            g2.setFont(new Font(GiaoDienThe.FONT, Font.BOLD, 16));
            g2.drawString("SMART CARD KHU TRỌ", 24, 38);

            g2.setColor(isFlashing ? new Color(170, 220, 190) : new Color(203, 213, 225));
            g2.setStroke(new BasicStroke(2.2f));
            for (int i = 0; i < 3; i++) {
                int r = 12 + i * 9;
                g2.drawArc(w - 42 - r / 2, 30 - r / 2, r, r, -45, 90);
            }

            g2.setColor(new Color(200, 172, 110));
            g2.fillRoundRect(26, 70, 52, 38, 8, 8);
            g2.setColor(new Color(130, 108, 60));
            g2.setStroke(new BasicStroke(1.2f));
            g2.drawRoundRect(26, 70, 52, 38, 8, 8);
            g2.drawLine(26, 83, 78, 83);
            g2.drawLine(26, 95, 78, 95);
            g2.drawLine(44, 70, 44, 108);
            g2.drawLine(60, 70, 60, 108);

            g2.setColor(new Color(210, 225, 250));
            String uid = cardService.getActiveCardUid();
            g2.setFont(new Font("Consolas", Font.BOLD, uid.length() > 22 ? 13 : 16));
            g2.drawString(uid.isEmpty() ? "(chưa cắm thẻ)" : "ID: " + uid, 26, 148);


            g2.setColor(isError ? new Color(235, 120, 110) : (isFlashing ? new Color(110, 200, 150) : new Color(147, 197, 253)));
            g2.fillOval(26, h - 36, 11, 11);

            g2.setColor(Color.WHITE);
            g2.setFont(new Font(GiaoDienThe.FONT, Font.BOLD, 12));
            g2.drawString(statusText, 44, h - 26);

            g2.dispose();
        }
    }

    public static void main(String[] args) {
        GiaoDienThe.ap();
        SwingUtilities.invokeLater(() -> new MainBackendGui().setVisible(true));
    }
}
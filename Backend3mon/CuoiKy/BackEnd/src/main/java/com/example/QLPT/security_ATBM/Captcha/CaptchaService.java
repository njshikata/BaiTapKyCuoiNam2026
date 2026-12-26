package com.example.QLPT.security_ATBM.Captcha;

import org.springframework.beans.factory.annotation.Value;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Service;

import javax.imageio.ImageIO;
import java.awt.*;
import java.awt.geom.AffineTransform;
import java.awt.geom.QuadCurve2D;
import java.awt.image.BufferedImage;
import java.io.ByteArrayOutputStream;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.SecureRandom;
import java.util.Base64;
import java.util.HexFormat;
import java.util.Map;
import java.util.UUID;
import java.util.concurrent.ConcurrentHashMap;

/**
 * CAPTCHA SỐ DẠNG ẢNH cho app (client) ↔ server: đăng nhập, đăng ký. KHÔNG áp dụng cho thẻ / cây quẹt.
 *
 * - Server sinh 5 chữ số ngẫu nhiên (SecureRandom), vẽ thành ảnh PNG có nhiễu (chữ xoay, lệch, đường cong, chấm),
 *   trả về {captchaId, ảnh}. Đáp án KHÔNG bao giờ rời server.
 * - Server chỉ giữ SHA-256(captchaId ‖ ":" ‖ đáp án) trong RAM (không lưu mã gốc), hạn 2 phút.
 * - Dùng 1 lần: kiểm tra xong (đúng hay sai) là xóa => không đoán lại cùng 1 captcha, không phát lại.
 * - So sánh hằng thời gian (MessageDigest.isEqual) => không dò được qua thời gian phản hồi.
 * - Giới hạn số captcha đang chờ (chống làm đầy RAM); endpoint lấy captcha có rate limit riêng (AntiRequest).
 */
@Service
public class CaptchaService {

    public static final int LENGTH = 5;
    public static final long TTL_MS = 120_000;
    private static final int MAX_PENDING = 20_000;
    private static final int W = 170, H = 60;

    private final SecureRandom random = new SecureRandom();
    private final Map<String, Entry> pending = new ConcurrentHashMap<>();

    @Value("${app.captcha.enabled:true}")
    private boolean enabled;

    private record Entry(byte[] hash, long expiresAt) { }

    public record Challenge(String captchaId, String imageBase64, long expiresInSeconds, int length) { }

    public boolean isEnabled() {
        return enabled;
    }

    public Challenge create() {
        if (pending.size() >= MAX_PENDING) {
            cleanup();
            if (pending.size() >= MAX_PENDING) throw new IllegalStateException("Hệ thống đang bận, vui lòng thử lại sau");
        }
        StringBuilder code = new StringBuilder(LENGTH);
        for (int i = 0; i < LENGTH; i++) code.append(random.nextInt(10));
        String id = UUID.randomUUID().toString();
        pending.put(id, new Entry(hash(id, code.toString()), System.currentTimeMillis() + TTL_MS));
        return new Challenge(id, Base64.getEncoder().encodeToString(render(code.toString())), TTL_MS / 1000, LENGTH);
    }

    /** true nếu đúng và còn hạn. Gọi 1 lần là captcha bị hủy (kể cả khi sai). */
    public boolean verify(String captchaId, String code) {
        if (!enabled) return true;
        if (captchaId == null || code == null) return false;
        Entry e = pending.remove(captchaId.trim());
        if (e == null || e.expiresAt() < System.currentTimeMillis()) return false;
        String c = code.trim();
        if (!c.matches("\\d{" + LENGTH + "}")) return false;
        return MessageDigest.isEqual(e.hash(), hash(captchaId.trim(), c));
    }

    /** Ném lỗi 400 nếu captcha sai – dùng ở controller đăng nhập / đăng ký. */
    public void require(String captchaId, String code) {
        if (!verify(captchaId, code)) {
            throw new IllegalArgumentException("Mã captcha không đúng hoặc đã hết hạn. Vui lòng nhập lại mã mới.");
        }
    }

    @Scheduled(fixedDelay = 60_000)
    public void cleanup() {
        long now = System.currentTimeMillis();
        pending.entrySet().removeIf(en -> en.getValue().expiresAt() < now);
    }

    private static byte[] hash(String id, String code) {
        try {
            return MessageDigest.getInstance("SHA-256").digest((id + ":" + code).getBytes(StandardCharsets.UTF_8));
        } catch (Exception ex) {
            throw new IllegalStateException(ex);
        }
    }

    // ============================ VẼ ẢNH ============================
    private byte[] render(String code) {
        BufferedImage img = new BufferedImage(W, H, BufferedImage.TYPE_INT_RGB);
        Graphics2D g = img.createGraphics();
        try {
            g.setRenderingHint(RenderingHints.KEY_ANTIALIASING, RenderingHints.VALUE_ANTIALIAS_ON);
            g.setRenderingHint(RenderingHints.KEY_TEXT_ANTIALIASING, RenderingHints.VALUE_TEXT_ANTIALIAS_ON);
            g.setColor(new Color(244, 245, 247));
            g.fillRect(0, 0, W, H);

            // Chấm nhiễu nền
            for (int i = 0; i < 260; i++) {
                int v = 150 + random.nextInt(80);
                g.setColor(new Color(v, v, v));
                g.fillRect(random.nextInt(W), random.nextInt(H), 2, 2);
            }
            // Đường nhiễu mảnh phía sau chữ
            g.setStroke(new BasicStroke(1.2f));
            for (int i = 0; i < 5; i++) {
                g.setColor(randomInk(120));
                g.drawLine(random.nextInt(W), random.nextInt(H), random.nextInt(W), random.nextInt(H));
            }

            String[] fonts = {Font.SANS_SERIF, Font.SERIF, Font.MONOSPACED};
            int slot = (W - 20) / code.length();
            for (int i = 0; i < code.length(); i++) {
                Font f = new Font(fonts[random.nextInt(fonts.length)], Font.BOLD, 30 + random.nextInt(8));
                AffineTransform at = new AffineTransform();
                at.rotate(Math.toRadians(random.nextInt(50) - 25));
                at.shear((random.nextDouble() - 0.5) * 0.4, 0);
                g.setFont(f.deriveFont(at));
                g.setColor(randomInk(255));
                int x = 12 + i * slot + random.nextInt(6);
                int y = 40 + random.nextInt(12) - 6;
                g.drawString(String.valueOf(code.charAt(i)), x, y);
            }

            // Đường cong cắt ngang chữ
            g.setStroke(new BasicStroke(2.2f));
            for (int i = 0; i < 2; i++) {
                g.setColor(randomInk(200));
                g.draw(new QuadCurve2D.Float(0, 10 + random.nextInt(H - 20),
                        W / 2f, random.nextInt(H), W, 10 + random.nextInt(H - 20)));
            }
        } finally {
            g.dispose();
        }
        try (ByteArrayOutputStream out = new ByteArrayOutputStream()) {
            ImageIO.write(img, "png", out);
            return out.toByteArray();
        } catch (Exception e) {
            throw new IllegalStateException("Không tạo được ảnh captcha", e);
        }
    }

    private Color randomInk(int alpha) {
        int r = 20 + random.nextInt(90), gg = 20 + random.nextInt(90), b = 40 + random.nextInt(100);
        return new Color(r, gg, b, alpha);
    }

    /** Chỉ để test: băm như server lưu. */
    static String debugHash(String id, String code) {
        return HexFormat.of().formatHex(hash(id, code));
    }
}

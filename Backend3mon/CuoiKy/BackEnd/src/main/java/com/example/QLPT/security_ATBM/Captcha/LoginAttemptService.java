package com.example.QLPT.security_ATBM.Captcha;

import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Service;

import java.util.Locale;
import java.util.Map;
import java.util.concurrent.ConcurrentHashMap;

/**
 * CHỐNG DÒ MẬT KHẨU THEO TÀI KHOẢN (bổ sung cho rate limit theo IP + captcha).
 * Sai mật khẩu 5 lần liên tiếp với cùng 1 email => email đó bị tạm khóa đăng nhập 15 phút
 * (dù kẻ tấn công đổi IP, giải captcha bằng người thật…). Đăng nhập đúng => xóa bộ đếm.
 * Chỉ lưu SHA-256 của email (không giữ email chữ thường trong RAM).
 */
@Service
public class LoginAttemptService {

    public static final int MAX_FAILURES = 5;
    public static final long LOCK_MS = 15 * 60_000L;

    private record State(int failures, long lockedUntil, long lastFailure) { }

    private final Map<String, State> states = new ConcurrentHashMap<>();

    /** Số giây còn bị khóa (0 = không khóa). */
    public long lockedSeconds(String email) {
        State s = states.get(key(email));
        if (s == null) return 0;
        long left = s.lockedUntil() - System.currentTimeMillis();
        return left > 0 ? (left + 999) / 1000 : 0;
    }

    /** Ghi 1 lần sai; trả về số lần còn lại trước khi bị khóa (0 = vừa bị khóa). */
    public int fail(String email) {
        long now = System.currentTimeMillis();
        State s = states.compute(key(email), (k, old) -> {
            int f = (old == null || now - old.lastFailure() > LOCK_MS) ? 1 : old.failures() + 1;
            long until = f >= MAX_FAILURES ? now + LOCK_MS : 0;
            return new State(f >= MAX_FAILURES ? 0 : f, until, now);
        });
        return s.lockedUntil() > now ? 0 : MAX_FAILURES - s.failures();
    }

    public void success(String email) {
        states.remove(key(email));
    }

    @Scheduled(fixedDelay = 300_000)
    public void cleanup() {
        long now = System.currentTimeMillis();
        states.entrySet().removeIf(e -> e.getValue().lockedUntil() < now && now - e.getValue().lastFailure() > LOCK_MS);
    }

    private static String key(String email) {
        String e = email == null ? "" : email.trim().toLowerCase(Locale.ROOT);
        try {
            byte[] d = java.security.MessageDigest.getInstance("SHA-256").digest(e.getBytes(java.nio.charset.StandardCharsets.UTF_8));
            return java.util.HexFormat.of().formatHex(d);
        } catch (Exception ex) {
            return e;
        }
    }
}

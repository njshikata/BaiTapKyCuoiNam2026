package com.example.QLPT.security_ATBM.Captcha;

import org.junit.jupiter.api.Test;
import org.springframework.test.util.ReflectionTestUtils;

import java.lang.reflect.Field;
import java.util.Base64;
import java.util.Map;

import static org.junit.jupiter.api.Assertions.*;

class CaptchaServiceTest {

    private CaptchaService service() {
        CaptchaService s = new CaptchaService();
        ReflectionTestUtils.setField(s, "enabled", true);
        return s;
    }

    /** Đáp án chỉ có thể lấy bằng dò 10^5 (test): đúng thiết kế là server không lưu mã gốc. */
    private static String bruteForce(CaptchaService s, String id) throws Exception {
        Field f = CaptchaService.class.getDeclaredField("pending");
        f.setAccessible(true);
        Object entry = ((Map<?, ?>) f.get(s)).get(id);
        Field h = entry.getClass().getDeclaredField("hash");
        h.setAccessible(true);
        String target = java.util.HexFormat.of().formatHex((byte[]) h.get(entry));
        for (int i = 0; i < 100_000; i++) {
            String c = String.format("%05d", i);
            if (CaptchaService.debugHash(id, c).equals(target)) return c;
        }
        throw new AssertionError("không tìm thấy");
    }

    @Test
    void imageIsPngAndAnswerIsNotStoredInPlain() throws Exception {
        CaptchaService s = service();
        CaptchaService.Challenge c = s.create();
        byte[] png = Base64.getDecoder().decode(c.imageBase64());
        assertEquals((byte) 0x89, png[0]);
        assertEquals('P', png[1]);
        assertEquals(5, c.length());
        assertTrue(s.verify(c.captchaId(), bruteForce(s, c.captchaId())));
    }

    @Test
    void wrongCodeBurnsCaptcha() throws Exception {
        CaptchaService s = service();
        CaptchaService.Challenge c = s.create();
        String right = bruteForce(s, c.captchaId());
        String wrong = right.equals("00000") ? "11111" : "00000";
        assertFalse(s.verify(c.captchaId(), wrong));
        assertFalse(s.verify(c.captchaId(), right), "đã sai 1 lần => captcha bị hủy");
    }

    @Test
    void captchaIsSingleUse() throws Exception {
        CaptchaService s = service();
        CaptchaService.Challenge c = s.create();
        String right = bruteForce(s, c.captchaId());
        assertTrue(s.verify(c.captchaId(), right));
        assertFalse(s.verify(c.captchaId(), right), "dùng lại => từ chối");
        assertFalse(s.verify(null, right));
        assertFalse(s.verify("khong-ton-tai", right));
    }

    @Test
    void loginLockoutAfterFiveFailures() {
        LoginAttemptService a = new LoginAttemptService();
        for (int i = 0; i < 4; i++) assertTrue(a.fail("x@y.z") > 0);
        assertEquals(0, a.fail("X@Y.Z "), "email chuẩn hóa");
        assertTrue(a.lockedSeconds("x@y.z") > 0);
        a.success("x@y.z");
        assertEquals(0, a.lockedSeconds("x@y.z"));
    }
}

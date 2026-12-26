package com.example.QLPT.security_ATBM.Captcha;

import lombok.RequiredArgsConstructor;
import org.springframework.http.CacheControl;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

import java.util.Map;

/**
 * GET /api/auth/captcha  →  {captchaId, image (PNG Base64), expiresInSeconds, length}
 * Công khai (chưa đăng nhập) nhưng vẫn phải qua bắt tay RSA (HandshakeFilter) + rate limit (AntiRequest).
 */
@RestController
@RequestMapping("/api/auth")
@RequiredArgsConstructor
public class CaptchaController {

    private final CaptchaService captchaService;

    @GetMapping("/captcha")
    public ResponseEntity<?> captcha() {
        CaptchaService.Challenge c = captchaService.create();
        return ResponseEntity.ok()
                .cacheControl(CacheControl.noStore())
                .body(Map.of(
                        "captchaId", c.captchaId(),
                        "image", c.imageBase64(),
                        "expiresInSeconds", c.expiresInSeconds(),
                        "length", c.length(),
                        "enabled", captchaService.isEnabled()));
    }
}

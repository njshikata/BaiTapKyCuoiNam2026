package com.example.QLPT.Funsion.User.Pay;

import jakarta.validation.Valid;
import lombok.RequiredArgsConstructor;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.*;

import java.util.HashMap;
import java.util.Map;

@RestController
@RequestMapping("/api/pay")
@RequiredArgsConstructor
public class PayController {

    private final PayService payService;

    // 1. API cho Client gọi để lấy mã VietQR hiển thị cho khách quét
    @GetMapping("/vietqr/{invoiceId}")
    public ResponseEntity<?> getVietQR(@PathVariable Long invoiceId) {
        try {
            return ResponseEntity.ok(payService.generateVietQR(invoiceId));
        } catch (RuntimeException e) {
            return ResponseEntity.badRequest().body(com.example.QLPT.Config.ApiErrors.message(e));
        }
    }

    // 2. API Webhook - Cấu hình URL này lên hệ thống SePay (VD: https://domain-cua-ban.com/api/pay/sepay-webhook)
    /**
     * Khóa API cấu hình trên SePay (Webhook → Xác thực "API Key"): SePay gửi header {@code Authorization: Apikey <khóa>}.
     * Trước đây endpoint công khai không kiểm tra gì: ai cũng POST được {"amountIn":..,"content":"HDxxxxxx"} để gạch nợ hóa đơn.
     * Chưa cấu hình khóa thì từ chối mọi webhook (an toàn mặc định).
     */
    @org.springframework.beans.factory.annotation.Value("${app.sepay.webhook-key:}")
    private String sepayWebhookKey;

    @PostMapping("/sepay-webhook")
    public ResponseEntity<Map<String, Boolean>> handleSePayWebhook(
            @RequestHeader(value = "Authorization", required = false) String authorization,
            @Valid @RequestBody PayDTO.SePayWebhookRequest request) {
        if (!khoaWebhookHopLe(authorization)) {
            return ResponseEntity.status(401).body(Map.of("success", false));
        }

        // Gọi Service xử lý nghiệp vụ cộng tiền
        payService.processSePayWebhook(request);

        // SePay yêu cầu trả về HTTP Status 200 OK để xác nhận đã nhận được Webhook
        Map<String, Boolean> response = new HashMap<>();
        response.put("success", true);
        return ResponseEntity.ok(response);
    }

    private boolean khoaWebhookHopLe(String authorization) {
        if (sepayWebhookKey == null || sepayWebhookKey.isBlank()) {
            org.slf4j.LoggerFactory.getLogger(PayController.class)
                    .warn("Từ chối webhook SePay: chưa cấu hình app.sepay.webhook-key (biến môi trường SEPAY_WEBHOOK_KEY)");
            return false;
        }
        if (authorization == null) return false;
        String mong = "Apikey " + sepayWebhookKey.trim();
        return java.security.MessageDigest.isEqual(mong.getBytes(java.nio.charset.StandardCharsets.UTF_8),
                authorization.trim().getBytes(java.nio.charset.StandardCharsets.UTF_8));
    }
}

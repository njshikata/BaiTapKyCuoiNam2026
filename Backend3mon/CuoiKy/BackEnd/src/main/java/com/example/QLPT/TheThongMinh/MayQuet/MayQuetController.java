package com.example.QLPT.TheThongMinh.MayQuet;

import com.example.QLPT.Config.ApiErrors;
import com.example.QLPT.TheThongMinh.KetNoiThe.CardBridgeException;
import lombok.RequiredArgsConstructor;
import org.springframework.http.ResponseEntity;
import org.springframework.security.core.Authentication;
import org.springframework.web.bind.annotation.*;

import java.util.Map;
import java.util.function.Supplier;

/**
 * API cho MÁY QUẸT THẺ. Nằm dưới /api/card-gateway/** => bắt buộc chữ ký HMAC của thiết bị
 * (CardGatewayAuthFilter), app điện thoại / trình duyệt không gọi được.
 */
@RestController
@RequestMapping("/api/card-gateway/terminal")
@RequiredArgsConstructor
public class MayQuetController {

    private final MayQuetService service;
    private final com.example.QLPT.TheThongMinh.MaCua.DoorCodeService doorCode;
    private final com.example.QLPT.TheThongMinh.BaoMat.CardSecureChannel secure;

    @GetMapping("/cards")
    public ResponseEntity<?> cards() {
        return run(service::cardsInReader);
    }

    /** Trạng thái đầu đọc: máy quẹt dò để biết vừa cắm / rút thẻ. */
    @GetMapping("/reader")
    public ResponseEntity<?> reader() {
        // Cả giao dịch dò đầu đọc (đọc trạng thái thẻ + đồng bộ khóa server -> chip) nằm TRONG khóa đầu đọc, commit
        // xong mới nhả: không chen giữa lúc chủ trọ đang cấp lại thẻ (nhật ký kiểm thử #70). Khóa đầu đọc luôn lấy
        // trước khóa dòng DB – lấy ngược (FOR UPDATE rồi mới chờ đầu đọc) từng gây deadlock treo cả pool kết nối.
        return run(() -> secure.exclusive(service::reader));
    }

    @GetMapping("/lockers")
    public ResponseEntity<?> lockers() {
        return run(service::lockerLayout);
    }

    @PostMapping("/eject")
    public ResponseEntity<?> eject() {
        return run(service::eject);
    }

    @PostMapping("/insert")
    public ResponseEntity<?> insert(@RequestBody(required = false) MayQuetDTO.InsertRequest req) {
        return run(() -> service.insert(req == null ? null : req.getCardUid()));
    }

    @PostMapping("/login")
    public ResponseEntity<?> login(@RequestBody MayQuetDTO.PinRequest req) {
        return run(() -> service.login(req));
    }

    @PostMapping("/access")
    public ResponseEntity<?> access(@RequestBody MayQuetDTO.AccessRequest req, Authentication auth) {
        return run(() -> service.access(req, terminal(auth)));
    }

    @PostMapping("/wallet/otp")
    public ResponseEntity<?> walletOtp(@RequestBody MayQuetDTO.WalletOtpRequest req, Authentication auth) {
        return run(() -> service.walletOtp(req, terminal(auth)));
    }

    @PostMapping("/wallet/execute")
    public ResponseEntity<?> walletExecute(@RequestBody MayQuetDTO.WalletExecuteRequest req, Authentication auth) {
        return run(() -> secure.exclusive(() -> service.walletExecute(req, terminal(auth))));
    }

    // ---------- Hóa đơn điện nước (đã chốt) ----------
    @PostMapping("/invoices")
    public ResponseEntity<?> invoices(@RequestBody MayQuetDTO.InsertRequest req) {
        return run(() -> service.invoices(req == null ? null : req.getCardUid()));
    }

    @PostMapping("/invoices/otp")
    public ResponseEntity<?> invoiceOtp(@RequestBody MayQuetDTO.InvoicePayRequest req, Authentication auth) {
        return run(() -> service.invoiceOtp(req, terminal(auth)));
    }

    @PostMapping("/invoices/pay")
    public ResponseEntity<?> invoicePay(@RequestBody MayQuetDTO.InvoicePayRequest req, Authentication auth) {
        return run(() -> secure.exclusive(() -> service.invoicePay(req, terminal(auth))));
    }

    // ---------- Mượn / trả vật dụng chung ----------
    @PostMapping("/items")
    public ResponseEntity<?> items(@RequestBody MayQuetDTO.InsertRequest req) {
        return run(() -> service.items(req == null ? null : req.getCardUid()));
    }

    @PostMapping("/items/borrow")
    public ResponseEntity<?> borrow(@RequestBody MayQuetDTO.ItemRequest req, Authentication auth) {
        return run(() -> secure.exclusive(() -> service.borrow(req, terminal(auth))));
    }

    @PostMapping("/items/return")
    public ResponseEntity<?> giveBack(@RequestBody MayQuetDTO.ItemRequest req, Authentication auth) {
        return run(() -> secure.exclusive(() -> service.giveBack(req, terminal(auth))));
    }

    // ---------- Mã cửa offline ----------
    /** Bản băm mã cửa + thẻ bị khóa/thu hồi: máy quẹt lưu lại để mở cổng khi mất kết nối server. */
    @PostMapping("/door-code")
    public ResponseEntity<?> doorCodeSync() {
        return run(doorCode::forTerminal);
    }

    /** Có mạng lại: máy quẹt gửi các lượt mở cổng lúc OFFLINE. */
    @SuppressWarnings("unchecked")
    @PostMapping("/offline/sync")
    public ResponseEntity<?> offlineSync(@RequestBody Map<String, Object> body, Authentication auth) {
        // Trước đây ép kiểu thẳng: "items":"x" -> trả nguyên thông báo ClassCastException của Java cho máy quẹt
        Object ds = body == null ? null : body.get("items");
        if (ds != null && (!(ds instanceof java.util.List<?> l) || l.stream().anyMatch(x -> !(x instanceof Map)))) {
            return ResponseEntity.badRequest().body(Map.of("message", "Dữ liệu đồng bộ không hợp lệ: items phải là danh sách bản ghi"));
        }
        return run(() -> secure.exclusive(() -> service.syncOffline((java.util.List<Map<String, Object>>) ds, terminal(auth))));
    }

    @PostMapping("/pin/change")
    public ResponseEntity<?> changePin(@RequestBody MayQuetDTO.ChangePinRequest req) {
        return run(() -> secure.exclusive(() -> service.changePin(req)));
    }

    @PostMapping("/pin/forgot")
    public ResponseEntity<?> forgotPin(@RequestBody MayQuetDTO.ForgotPinRequest req) {
        return run(() -> secure.exclusive(() -> service.forgotPin(req)));
    }

    private static String terminal(Authentication auth) {
        String id = auth == null ? null : auth.getName();
        return id == null || id.isBlank() ? "MAY-QUET" : id.length() > 40 ? id.substring(0, 40) : id;
    }

    /*
     * Các thao tác GHI dữ liệu thẻ (ví, hóa đơn, mượn/trả, đồng bộ offline, đổi/quên PIN) chạy TRỌN giao dịch trong khóa
     * đầu đọc (commit xong mới nhả). Trước đây giao dịch nhả khóa đầu đọc rồi mới commit: lần dò /reader chen vào giữa,
     * nạp dòng thẻ cũ và ghi đè cả dòng (số dư cũ, trạng thái cũ); bộ đếm quên PIN đếm thiếu khi gửi song song; đồng bộ
     * offline gửi lại ghi trùng giao dịch (nhật ký kiểm thử #74). Khóa đầu đọc luôn lấy TRƯỚC khóa dòng DB.
     */
    private static ResponseEntity<?> run(Supplier<?> action) {
        try {
            return ResponseEntity.ok(action.get());
        } catch (CardBridgeException e) {
            throw e; // CardBridgeExceptionHandler: message + sw + pinTriesRemaining
        } catch (Exception e) {
            return ResponseEntity.badRequest().body(Map.of("message", String.valueOf(ApiErrors.message(e))));
        }
    }
}

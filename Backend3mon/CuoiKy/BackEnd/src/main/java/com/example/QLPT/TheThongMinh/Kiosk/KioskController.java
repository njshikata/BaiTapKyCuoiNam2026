package com.example.QLPT.TheThongMinh.Kiosk;

import com.example.QLPT.Config.ApiErrors;
import com.example.QLPT.TheThongMinh.KetNoiThe.CardBridgeException;
import lombok.RequiredArgsConstructor;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.*;

import java.util.Map;
import java.util.function.Supplier;

/** API cho Trạm Quẹt Thẻ (Kiosk / Terminal): /api/kiosk/** (đã mở trong PUBLIC_ENDPOINTS). */
@RestController
@RequestMapping("/api/kiosk")
@RequiredArgsConstructor
public class KioskController {

    private final KioskService service;
    private final com.example.QLPT.TheThongMinh.MayQuet.MayQuetService mayQuet;
    private final com.example.QLPT.TheThongMinh.BaoMat.CardSecureChannel secure;
    private static final String THIET_BI = "KIOSK-TERMINAL";

    @GetMapping("/poll")
    public ResponseEntity<?> poll(@RequestParam(defaultValue = "0") long afterTapId) {
        return run(() -> service.poll(afterTapId));
    }

    @GetMapping("/scan")
    public ResponseEntity<?> scan() {
        return run(service::scan);
    }

    @PostMapping("/read-chip")
    public ResponseEntity<?> readChip(@RequestBody KioskDTO.ReadChipRequest req) {
        return run(() -> service.readChip(req));
    }

    @PostMapping("/access")
    public ResponseEntity<?> access(@RequestBody KioskDTO.AccessRequest req) {
        // Mượn/trả phải chọn trong danh mục (/items/...). Trước đây gõ chữ tự do (kể cả để trống) vẫn báo
        // "Đã ghi nhận mượn vật dụng" mà không tạo lượt mượn, không kiểm tra còn đồ.
        if (req != null && req.getAction() != null && req.getAction().toUpperCase().startsWith("ITEM_")) {
            return ResponseEntity.badRequest().body(Map.of("message", "Hãy chọn vật dụng trong danh sách để mượn / trả"));
        }
        return run(() -> service.access(req));
    }

    /** Danh mục vật dụng của khu trọ + đồ thẻ đang mượn (thẻ phải đang nằm trên đầu đọc). */
    @PostMapping("/items")
    public ResponseEntity<?> items(@RequestBody KioskDTO.ReadChipRequest req) {
        return run(() -> {
            service.requireInReader(req == null ? null : req.getCardUid());
            return mayQuet.items(req.getCardUid());
        });
    }

    @PostMapping("/items/borrow")
    public ResponseEntity<?> borrow(@RequestBody com.example.QLPT.TheThongMinh.MayQuet.MayQuetDTO.ItemRequest req) {
        return run(() -> {
            service.requireInReader(req == null ? null : req.getCardUid());
            return secure.exclusive(() -> mayQuet.borrow(req, THIET_BI)); // trọn giao dịch trong khóa đầu đọc (#74)
        });
    }

    @PostMapping("/items/return")
    public ResponseEntity<?> giveBack(@RequestBody com.example.QLPT.TheThongMinh.MayQuet.MayQuetDTO.ItemRequest req) {
        return run(() -> {
            service.requireInReader(req == null ? null : req.getCardUid());
            return secure.exclusive(() -> mayQuet.giveBack(req, THIET_BI)); // trọn giao dịch trong khóa đầu đọc (#74)
        });
    }

    @PostMapping("/wallet/otp")
    public ResponseEntity<?> walletOtp(@RequestBody KioskDTO.WalletOtpRequest req) {
        return run(() -> service.requestWalletOtp(req));
    }

    @PostMapping("/wallet/execute")
    public ResponseEntity<?> walletExecute(@RequestBody KioskDTO.WalletExecuteRequest req) {
        return run(() -> secure.exclusive(() -> service.executeWallet(req)));
    }

    private static ResponseEntity<?> run(Supplier<?> action) {
        try {
            return ResponseEntity.ok(action.get());
        } catch (CardBridgeException e) {
            throw e;
        } catch (Exception e) {
            return ResponseEntity.badRequest().body(Map.of("message", String.valueOf(ApiErrors.message(e))));
        }
    }
}
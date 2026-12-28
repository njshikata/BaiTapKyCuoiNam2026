package com.example.QLPT.Funsion.landlady.Contract;

import jakarta.validation.Valid;
import lombok.RequiredArgsConstructor;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.*;

import java.util.List;
import java.util.Map;

/**
 * API HỢP ĐỒNG cho CHỦ TRỌ (ROLE_LANDLORD, mọi id đều kiểm quyền sở hữu trong ContractService).
 *
 *  GET  /api/landlord/contracts?filter=ALL|ACTIVE|EXPIRING|DEBT|ENDED&q=   danh sách
 *  GET  /api/landlord/contracts/options                                     phòng trống + người thuê để ký mới
 *  GET  /api/landlord/contracts/{id}                                        chi tiết (lịch sử, hóa đơn, thẻ, tủ…)
 *  POST /api/landlord/contracts                                             ký hợp đồng mới
 *  PUT  /api/landlord/contracts/{id}                                        sửa điều khoản
 *  POST /api/landlord/contracts/{id}/renew                                  gia hạn
 *  POST /api/landlord/contracts/{id}/deposit                                cập nhật tiền cọc
 *  GET  /api/landlord/contracts/{id}/checkout-preview                       xem trước trả phòng
 *  POST /api/landlord/contracts/{id}/terminate                              chấm dứt + trả phòng + khóa TK + thu hồi thẻ
 *  POST /api/landlord/tenants/{id}/lock | /unlock                           khóa / mở tài khoản người thuê
 */
@RestController
@RequestMapping("/api/landlord")
@RequiredArgsConstructor
public class ContractController {

    private final ContractService service;

    @GetMapping("/contracts")
    public List<ContractDTO.Item> list(@RequestParam(required = false) String filter, @RequestParam(required = false) String q) {
        return service.list(filter, q);
    }

    @GetMapping("/contracts/options")
    public ContractDTO.Options options() {
        return service.options();
    }

    @GetMapping("/contracts/{id}")
    public ContractDTO.Detail detail(@PathVariable Long id) {
        return service.detail(id);
    }

    @PostMapping("/contracts")
    public ContractDTO.Detail create(@Valid @RequestBody ContractDTO.CreateRequest req) {
        return service.create(req);
    }

    @PutMapping("/contracts/{id}")
    public ContractDTO.Detail update(@PathVariable Long id, @Valid @RequestBody ContractDTO.UpdateRequest req) {
        return service.update(id, req);
    }

    @PostMapping("/contracts/{id}/renew")
    public ContractDTO.Detail renew(@PathVariable Long id, @Valid @RequestBody ContractDTO.RenewRequest req) {
        return service.renew(id, req);
    }

    @PostMapping("/contracts/{id}/deposit")
    public ContractDTO.Detail deposit(@PathVariable Long id, @Valid @RequestBody ContractDTO.DepositRequest req) {
        return service.deposit(id, req);
    }

    @GetMapping("/contracts/{id}/checkout-preview")
    public ContractDTO.CheckoutPreview preview(@PathVariable Long id) {
        return service.preview(id);
    }

    @PostMapping("/contracts/{id}/terminate")
    public ContractDTO.TerminateResult terminate(@PathVariable Long id, @Valid @RequestBody ContractDTO.TerminateRequest req) {
        return service.terminate(id, req);
    }

    @PostMapping("/tenants/{id}/lock")
    public Map<String, Object> lock(@PathVariable Long id, @RequestBody(required = false) ContractDTO.LockRequest req) {
        return service.setTenantLocked(id, true, req == null ? null : req.getReason());
    }

    @PostMapping("/tenants/{id}/unlock")
    public Map<String, Object> unlock(@PathVariable Long id) {
        return service.setTenantLocked(id, false, null);
    }

    /** Lỗi nghiệp vụ / quyền sở hữu => 400 kèm thông báo tiếng Việt (không lộ stack trace). */
    @ExceptionHandler(RuntimeException.class)
    public ResponseEntity<String> error(RuntimeException e) {
        if (e instanceof org.springframework.http.converter.HttpMessageNotReadableException) {
            return ResponseEntity.badRequest().body("Dữ liệu gửi lên không đúng định dạng"); // không lộ lỗi parse JSON nội bộ
        }
        if (e instanceof org.springframework.dao.DataAccessException) {
            return ResponseEntity.status(409).body(com.example.QLPT.Config.ApiErrors.message(e));
        }
        return ResponseEntity.badRequest().body(e.getMessage() == null ? "Yêu cầu không hợp lệ" : e.getMessage());
    }
}

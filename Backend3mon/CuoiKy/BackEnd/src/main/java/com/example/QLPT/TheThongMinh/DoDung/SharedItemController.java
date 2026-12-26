package com.example.QLPT.TheThongMinh.DoDung;

import com.example.QLPT.Config.ApiErrors;
import lombok.RequiredArgsConstructor;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.*;

import java.util.Map;
import java.util.function.Supplier;

/** Chủ trọ quản lý vật dụng cho mượn (/api/landlady/** = chỉ LANDLORD). */
@RestController
@RequestMapping("/api/landlady/shared-items")
@RequiredArgsConstructor
public class SharedItemController {

    private final SharedItemService service;

    @GetMapping
    public ResponseEntity<?> list() {
        return run(service::list);
    }

    /** body: {propertyId, name, quantity} */
    @PostMapping
    public ResponseEntity<?> create(@RequestBody Map<String, Object> b) {
        return run(() -> service.create(lng(b.get("propertyId")), str(b.get("name")), num(b.get("quantity"))));
    }

    /** body: {name?, quantity?} */
    @PutMapping("/{id}")
    public ResponseEntity<?> update(@PathVariable Long id, @RequestBody Map<String, Object> b) {
        return run(() -> service.update(id, str(b.get("name")), num(b.get("quantity"))));
    }

    @DeleteMapping("/{id}")
    public ResponseEntity<?> delete(@PathVariable Long id) {
        return run(() -> {
            service.delete(id);
            return Map.of("ok", true);
        });
    }

    private static ResponseEntity<?> run(Supplier<Object> s) {
        try {
            return ResponseEntity.ok(s.get());
        } catch (Exception e) {
            return ResponseEntity.badRequest().body(Map.of("message", String.valueOf(ApiErrors.message(e))));
        }
    }

    private static String str(Object o) {
        return o == null ? null : String.valueOf(o);
    }

    private static Integer num(Object o) {
        if (o == null) return null;
        try {
            // Số thập phân (2.5) trước đây bị cắt thành 2 âm thầm; số quá lớn tràn int
            java.math.BigDecimal v = new java.math.BigDecimal(String.valueOf(o).trim());
            if (v.stripTrailingZeros().scale() > 0) throw new IllegalArgumentException("Số lượng phải là số nguyên");
            return v.intValueExact();
        } catch (NumberFormatException | ArithmeticException e) {
            throw new IllegalArgumentException("Số lượng không hợp lệ");
        }
    }

    private static Long lng(Object o) {
        Integer n = num(o);
        return n == null ? null : n.longValue();
    }
}

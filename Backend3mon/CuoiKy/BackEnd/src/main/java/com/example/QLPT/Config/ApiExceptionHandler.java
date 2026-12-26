package com.example.QLPT.Config;

import org.springframework.dao.DataAccessException;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.MethodArgumentNotValidException;
import org.springframework.web.bind.annotation.*;
import java.util.stream.Collectors;

@RestControllerAdvice
public class ApiExceptionHandler {
    @ExceptionHandler(MethodArgumentNotValidException.class)
    public ResponseEntity<String> validation(MethodArgumentNotValidException error) {
        return ResponseEntity.badRequest().body(error.getBindingResult().getFieldErrors().stream()
                .map(field -> nhan(field.getField()) + ": " + field.getDefaultMessage())
                .distinct().collect(Collectors.joining("; ")));
    }
    /** Body thiếu / JSON hỏng / sai kiểu (chữ vào ô số): trước đây trả nguyên thông báo nội bộ của Spring (lộ tên hàm). */
    @ExceptionHandler(org.springframework.http.converter.HttpMessageNotReadableException.class)
    public ResponseEntity<String> unreadable(org.springframework.http.converter.HttpMessageNotReadableException error) {
        return ResponseEntity.badRequest().body("Dữ liệu gửi lên không đúng định dạng");
    }

    @ExceptionHandler(DataAccessException.class)
    public ResponseEntity<String> database(DataAccessException error) {
        return ResponseEntity.status(409).body(ApiErrors.message(error));
    }
    @ExceptionHandler(IllegalArgumentException.class)
    public ResponseEntity<String> invalidArgument(IllegalArgumentException error) {
        return ResponseEntity.badRequest().body(error.getMessage());
    }

    /** Tên trường hiển thị cho người dùng (lỗi kiểm tra dữ liệu). Trường lạ giữ nguyên tên kỹ thuật. */
    private static final java.util.Map<String, String> NHAN = java.util.Map.ofEntries(
            java.util.Map.entry("name", "Tên"), java.util.Map.entry("address", "Địa chỉ"),
            java.util.Map.entry("description", "Mô tả"), java.util.Map.entry("rules", "Nội quy"),
            java.util.Map.entry("billingDay", "Ngày chốt hóa đơn"), java.util.Map.entry("paymentDeadlineDay", "Hạn thanh toán"),
            java.util.Map.entry("propertyId", "Khu trọ"), java.util.Map.entry("roomId", "Phòng"),
            java.util.Map.entry("roomNumber", "Số phòng"), java.util.Map.entry("area", "Diện tích"),
            java.util.Map.entry("maxCapacity", "Số người tối đa"), java.util.Map.entry("maxOccupants", "Số người tối đa"),
            java.util.Map.entry("basePrice", "Giá phòng"), java.util.Map.entry("monthlyRent", "Tiền thuê"),
            java.util.Map.entry("amenities", "Tiện nghi"), java.util.Map.entry("status", "Trạng thái"),
            java.util.Map.entry("numberOfFloors", "Số tầng"), java.util.Map.entry("roomsPerFloor", "Số phòng mỗi tầng"),
            java.util.Map.entry("email", "Email"), java.util.Map.entry("tenantEmail", "Email người thuê"),
            java.util.Map.entry("password", "Mật khẩu"), java.util.Map.entry("fullName", "Họ tên"),
            java.util.Map.entry("phoneNumber", "Số điện thoại"), java.util.Map.entry("identityNumber", "Số CCCD"),
            java.util.Map.entry("identityCard", "Số CCCD"), java.util.Map.entry("dateOfBirth", "Ngày sinh"),
            java.util.Map.entry("hometown", "Quê quán"), java.util.Map.entry("occupation", "Nghề nghiệp"),
            java.util.Map.entry("startDate", "Ngày bắt đầu"), java.util.Map.entry("endDate", "Ngày kết thúc"),
            java.util.Map.entry("deposit", "Tiền cọc"), java.util.Map.entry("depositAmount", "Tiền cọc"),
            java.util.Map.entry("amount", "Số tiền"), java.util.Map.entry("paymentDay", "Ngày đóng tiền"),
            java.util.Map.entry("noticeDays", "Số ngày báo trước"), java.util.Map.entry("terms", "Điều khoản"),
            java.util.Map.entry("note", "Ghi chú"), java.util.Map.entry("reason", "Lý do"),
            java.util.Map.entry("serviceName", "Tên dịch vụ"), java.util.Map.entry("unit", "Đơn vị"),
            java.util.Map.entry("defaultPrice", "Giá mặc định"), java.util.Map.entry("price", "Đơn giá"),
            java.util.Map.entry("electricUsage", "Số điện"), java.util.Map.entry("waterUsage", "Số nước"),
            java.util.Map.entry("captchaCode", "Mã xác nhận"), java.util.Map.entry("photoBase64", "Ảnh chân dung"));

    static String nhan(String field) {
        return NHAN.getOrDefault(field, field);
    }
}

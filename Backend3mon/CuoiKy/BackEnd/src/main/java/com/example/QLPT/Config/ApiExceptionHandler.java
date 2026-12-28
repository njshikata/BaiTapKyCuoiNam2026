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
                .map(field -> {
                    String nhan = nhan(field.getField()), loi = String.valueOf(field.getDefaultMessage());
                    // Thông báo đã nêu tên trường ("Họ tên chỉ được chứa…") thì không lặp nhãn
                    return loi.toLowerCase().startsWith(nhan.toLowerCase()) ? loi : nhan + ": " + loi;
                })
                .distinct().collect(Collectors.joining("; ")));
    }
    /** Body thiếu / JSON hỏng / sai kiểu (chữ vào ô số): trước đây trả nguyên thông báo nội bộ của Spring (lộ tên hàm). */
    @ExceptionHandler(org.springframework.http.converter.HttpMessageNotReadableException.class)
    public ResponseEntity<String> unreadable(org.springframework.http.converter.HttpMessageNotReadableException error) {
        return ResponseEntity.badRequest().body("Dữ liệu gửi lên không đúng định dạng");
    }

    /** Thiếu phần multipart / tham số bắt buộc: trước đây trả thông báo tiếng Anh của Spring ("Required part 'image' is not present."). */
    @ExceptionHandler(org.springframework.web.multipart.support.MissingServletRequestPartException.class)
    public ResponseEntity<String> missingPart(org.springframework.web.multipart.support.MissingServletRequestPartException error) {
        String ten = error.getRequestPartName();
        return ResponseEntity.badRequest().body("image".equals(ten) ? "Bắt buộc phải tải lên ảnh công tơ minh chứng!"
                : "Thiếu dữ liệu bắt buộc: " + nhan(ten));
    }
    @ExceptionHandler(org.springframework.web.bind.MissingServletRequestParameterException.class)
    public ResponseEntity<String> missingParam(org.springframework.web.bind.MissingServletRequestParameterException error) {
        return ResponseEntity.badRequest().body("Thiếu tham số bắt buộc: " + nhan(error.getParameterName()));
    }
    @ExceptionHandler(org.springframework.web.method.annotation.MethodArgumentTypeMismatchException.class)
    public ResponseEntity<String> typeMismatch(org.springframework.web.method.annotation.MethodArgumentTypeMismatchException error) {
        return ResponseEntity.badRequest().body("Giá trị không hợp lệ: " + nhan(error.getName()));
    }

    @ExceptionHandler(DataAccessException.class)
    public ResponseEntity<String> database(DataAccessException error) {
        return ResponseEntity.status(409).body(ApiErrors.message(error));
    }
    /**
     * Lỗi nghiệp vụ (service ném {@code new RuntimeException("thông báo")}) ở endpoint không tự bắt lỗi:
     * trước đây thành 500 Internal Server Error (VD tạo dịch vụ trùng tên). Lớp con (NPE, AccessDenied…) giữ xử lý mặc định.
     */
    @ExceptionHandler(RuntimeException.class)
    public ResponseEntity<String> business(RuntimeException error) {
        if (error.getClass() != RuntimeException.class) throw error;
        return ResponseEntity.badRequest().body(ApiErrors.message(error));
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
            java.util.Map.entry("customPrice", "Giá riêng"), java.util.Map.entry("serviceId", "Dịch vụ"),
            java.util.Map.entry("billingCycle", "Kỳ hóa đơn"), java.util.Map.entry("newRoomPrice", "Giá phòng mới"),
            java.util.Map.entry("newElecPrice", "Giá điện mới"), java.util.Map.entry("newWaterPrice", "Giá nước mới"),
            java.util.Map.entry("oldElectricity", "Số điện cũ"), java.util.Map.entry("newElectricity", "Số điện mới"),
            java.util.Map.entry("oldWater", "Số nước cũ"), java.util.Map.entry("newWater", "Số nước mới"),
            java.util.Map.entry("newMonthlyRent", "Tiền thuê mới"), java.util.Map.entry("depositDeduction", "Khấu trừ cọc"),
            java.util.Map.entry("captchaCode", "Mã xác nhận"), java.util.Map.entry("photoBase64", "Ảnh chân dung"),
            java.util.Map.entry("captchaId", "Mã captcha"),
            java.util.Map.entry("matKhauCu", "Mật khẩu hiện tại"), java.util.Map.entry("matKhauMoi", "Mật khẩu mới"));

    static String nhan(String field) {
        return NHAN.getOrDefault(field, field);
    }
}

# Nhật ký kiểm thử

Kiểm thử toàn hệ thống (hộp trắng + hộp đen, UI/UX, kiểm tra dữ liệu đầu vào), bắt đầu tối 27/12/2026.
Môi trường: Ubuntu, JDK 21 (backend), JDK 11 + Gradle 6.6 (JavaCard), PostgreSQL 17 (Docker), Flutter web + Chrome (Playwright).
Phần C# WinForms (MayQuetThe, QuanTriQLPT) chỉ chạy được trên Windows: rà code, gọi API thay thế giao diện.

Mỗi lỗi sửa trong một commit riêng; cột "Commit" ghi mã commit.

| # | Phần | Lỗi | Cách phát hiện | Sửa | Commit |
|---|---|---|---|---|---|
| 1 | Build | `mvnw`, `gradlew` thiếu quyền chạy (mode 644) – trên Linux/macOS báo `Permission denied` | Cài đặt | Đặt mode 755 trong git | 622c801 |
| 2 | Flutter | Không biên dịch được ngoài Windows: `UseScreen.dart` import `User/Pay/PayAPI.dart` nhưng file là `User/pay/PayApi.dart` (Windows không phân biệt hoa/thường) | `flutter analyze`: 4 lỗi `uri_does_not_exist` | Sửa đường dẫn import | (commit này) |
| 3 | Backend test | `CardWalletServiceTest.landlordCreditNeedsCorrectOtp` đỏ: test đòi PIN khi nạp tiền, nhưng chip và server đã đổi sang "nạp chỉ cần OTP" | `mvnw test`: 56 test, 1 lỗi | Test kiểm "trừ tiền thiếu PIN bị chặn" thay cho nạp | (commit này) |
| 4 | Backend API | Lỗi kiểm tra dữ liệu trả tiếng Anh, tên trường kỹ thuật (`billingDay: must be greater than or equal to 1`); body thiếu / JSON hỏng trả nguyên thông báo nội bộ của Spring (lộ chữ ký hàm) | Hộp đen: gửi giá trị sai vào API khu trọ | `ValidationMessages.properties` tiếng Việt, bảng tên trường, xử lý `HttpMessageNotReadableException` | (commit này) |

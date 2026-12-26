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
| 5 | Backend API khu trọ / phòng | Nhận giá phòng 10^20, giá lẻ 0,5đ, diện tích 1 tỷ m², phòng 10.000 người, mô tả 100.000 ký tự; khu trọ thiếu ngày chốt hóa đơn; tạo hàng loạt cho phép 100×99 = 9.900 phòng; "101 " và "101" thành 2 phòng | Hộp đen (`fuzz1.py`) – dữ liệu rác đã vào DB | Giới hạn dùng chung `GioiHan`: tiền đồng chẵn 1đ–1 tỷ, diện tích ≤ 1000 m², ≤ 20 người, tối đa 50 tầng × 50 phòng; bắt buộc ngày chốt / hạn; cắt khoảng trắng số phòng | (commit này) |
| 6 | Backend API hợp đồng | Nhận hợp đồng bắt đầu năm 2200 (phòng thành "đang thuê" từ hôm nay), thời hạn không giới hạn (gia hạn 20 năm); tiền thuê / cọc 10^20, lẻ 0,5đ, tiền thuê 0đ; số người ở vượt sức chứa phòng; ngày sai định dạng trả nguyên lỗi parse JSON nội bộ | Hộp đen (`fuzz2.py`) | Bắt đầu trong vòng 1 năm tới, thời hạn ≤ 10 năm (ký, sửa, gia hạn); tiền theo `GioiHan`; số người ≤ sức chứa; handler của `ContractController` trả "Dữ liệu gửi lên không đúng định dạng" | (commit này) |
| 7 | Backend hợp đồng | Hợp đồng ký trước (ngày bắt đầu ở tương lai) không chấm dứt được: ngày trả phòng mặc định hôm nay < ngày bắt đầu → "Ngày trả phòng không được trước ngày bắt đầu" (người thuê hủy trước khi dọn vào thì kẹt phòng) | Hộp đen: chấm dứt hợp đồng năm 2200 | Hợp đồng chưa bắt đầu: kết thúc đúng ngày bắt đầu, bỏ giới hạn 60 ngày | (commit này) |
| 8 | Flutter – thẻ cư dân | Số thẻ cắt 4 ký tự một nhóm, đè lên dấu gạch của UID dạng mới: "0055 5627 1220 26-Q LPT- 18E3 E356 -011 1E66 B" | Tablet, tab Thẻ | UID có dấu gạch thì tách theo dấu gạch: "00555627122026  QLPT  18E3E356  0111E66B" | (commit này) |
| 9 | Backend hóa đơn + Flutter | Hóa đơn tính tiền phòng theo **giá niêm yết của phòng**, không theo giá thuê trong hợp đồng (hợp đồng 2,5 triệu → hóa đơn thu theo giá phòng); app người thuê hiện "Giá phòng gốc" thay vì giá đang thuê; danh sách khách của chủ trọ cũng hiện giá phòng | Hộp đen: hợp đồng giá khác giá phòng rồi chốt số; đọc code `ServiceRoomService` | Tiền phòng = giá thuê hợp đồng (tạm tính, chốt số, chi tiết hóa đơn); "Đổi giá phòng" khi chốt số áp dụng cho hợp đồng đang ở; `my-room` trả `monthlyRent`, app hiện "Giá thuê / tháng" | (commit này) |

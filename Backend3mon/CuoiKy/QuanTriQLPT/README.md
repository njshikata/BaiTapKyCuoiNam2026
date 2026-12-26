# QuanTriQLPT – Ứng dụng quản trị nhà trọ (máy tính, dành cho chủ trọ)

Ứng dụng Flutter (web / điện thoại) chỉ còn phục vụ **người thuê**. Toàn bộ quản trị của chủ trọ nằm ở ứng dụng này.

## Chạy

1. Bật backend (Spring Boot, cổng 8080).
2. Build: `dotnet build -c Release` trong thư mục `QuanTriQLPT\` (cần .NET 8 SDK trở lên).
3. Chạy `QuanTriQLPT\bin\Release\net8.0-windows\QuanTriQLPT.exe` (hoặc `chay_quan_tri.bat`).

Cấu hình `quantri.json` (cạnh file .exe):

```json
{ "serverUrl": "http://localhost:8080", "idleLockMinutes": 15 }
```

## Các mục

| Phím | Mục | Nội dung chính |
|---|---|---|
| Ctrl+1 | Tổng quan | Ô số liệu, biểu đồ thu tiền 6 kỳ, việc cần xử lý, hoạt động gần đây |
| Ctrl+2 | Báo cáo & thống kê | Doanh thu theo tháng / quý / năm, theo khoản (phòng, điện, nước, từng dịch vụ), điện nước tiêu thụ, theo khu / phòng, công nợ & tuổi nợ, dòng tiền theo hình thức thanh toán, ví thẻ; so sánh với kỳ trước; xuất CSV từng bảng hoặc toàn bộ (Ctrl+E) |
| Ctrl+3 | Nhà trọ & phòng | Khu trọ, phòng, thêm nhiều phòng, ký hợp đồng, trả phòng |
| Ctrl+4 | Hợp đồng | Ký, gia hạn, sửa, tiền cọc, trả phòng một bước (tự khóa tài khoản), khóa / mở tài khoản |
| Ctrl+5 | Người thuê | Hồ sơ, đặt lại mật khẩu, lịch sử thuê, khóa / mở |
| Ctrl+6 | Dịch vụ & hóa đơn | Chốt điện nước (ảnh công tơ), lịch sử hóa đơn, thu tiền mặt, giá dịch vụ |
| Ctrl+7 | Thẻ thông minh | Cấp thẻ, khóa / thu hồi, nạp ví (OTP), đặt lại PIN, ghi / đối chiếu chip |
| Ctrl+8 | Tủ đồ & mã cửa | Tủ bưu kiện, đồ dùng chung, mã cửa |
| Ctrl+9 | Nhật ký | Toàn bộ lịch sử thao tác, lọc, xuất CSV |
| Ctrl+0 | Bảo mật & tài khoản | Phiên đăng nhập, kiểm tra toàn vẹn dữ liệu (chữ ký số), sự kiện bảo mật |

F5 làm mới · Ctrl+L đăng xuất · tự khóa phiên sau `idleLockMinutes` phút không thao tác.

## Cách tính số liệu báo cáo

- **Phát sinh / Đã thu / Còn nợ** tính theo *kỳ hóa đơn* (MM-yyyy).
- **Thực thu (dòng tiền)** tính theo *ngày nhận tiền* thực tế (phiếu thu tiền mặt, chuyển khoản SePay, ví thẻ).
- **Công nợ & tuổi nợ** luôn tính tại thời điểm hiện tại, trên mọi hóa đơn còn mở.
- Hóa đơn lập từ phiên bản này lưu **chi tiết từng khoản** (phòng, điện kWh × đơn giá, nước m³ × đơn giá, từng dịch vụ).
  Hóa đơn cũ chưa có chi tiết được *ước tính* từ chỉ số công tơ + đơn giá hiện hành và được ghi chú rõ trên báo cáo.

## Bảo mật

Đăng nhập có captcha số, chỉ tài khoản LANDLORD; mỗi request có header bắt tay RSA-2048; JWT chỉ giữ trong RAM;
dữ liệu nhạy cảm mã hóa AES-256-GCM ở server; mỗi dòng dữ liệu quan trọng có chữ ký số RSA.

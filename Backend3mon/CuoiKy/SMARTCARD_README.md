# Tích hợp Smart Card (Java Card) – Hướng dẫn chạy & đo hiệu năng

> **Phần BẢO MẬT THẺ (khóa RSA riêng từng thẻ, nonce chống phát lại, OOP trên chip): xem [BAO_MAT_SMARTCARD/README.md](BAO_MAT_SMARTCARD/README.md).**
> Bridge hiện chạy cổng **8088**: `gradlew :applet:runTerminal` (GUI nhiều thẻ) hoặc `gradlew :applet:runBridge`.

## Kiến trúc
```
Flutter app ──JWT+handshake──► Spring Boot (8080) ──HMAC-SHA256──► Card Bridge (8088) ──APDU──► Applet (jcardsim / đầu đọc thật)
                                     ▲                                   │
                                     └──── HMAC (bridge quẹt thẻ) ───────┘  /api/card-gateway/challenge, /verify
```
- Quẹt thẻ = challenge–response RSA (SHA256withRSA, chip chỉ ký khi đã nhập đúng PIN): server phát challenge 16B (30s, dùng 1 lần), chip ký, server kiểm bằng public key đã lưu lúc cấp thẻ + trạng thái ACTIVE + hạn + hợp đồng phòng đang hiệu lực. Mọi lần quẹt đều ghi `card_access_logs`.
- Nạp/thanh toán: lệnh do server ký bằng khóa RSA RIÊNG của thẻ theo nonce chip; biên lai do chip ký RSA, server kiểm (`macValid`).

## Quy tắc xác thực
| Thao tác | Cần gì | Ghi chú |
|---|---|---|
| Vào/ra cổng, mở tủ bưu kiện, mượn/trả vật dụng | **PIN thẻ** | Không cần điện thoại (dùng được khi máy hết pin). Sai PIN: từ chối + ghi nhật ký + báo số lần còn lại; sai 5 lần thì chip khóa. |
| Nạp tiền | **OTP** gửi về điện thoại người thuê | |
| Thanh toán | **OTP + PIN** | Sai PIN thì nhập lại với **cùng mã OTP** (không phải xin mã mới). |
| Đổi PIN, đọc thẻ | PIN | |

OTP: 6 số ngẫu nhiên (SecureRandom), hạn 5 phút, sai tối đa 5 lần, gắn với **thẻ + loại + số tiền** (đổi số tiền thì mã vô hiệu), dùng 1 lần, mỗi thẻ chỉ có 1 yêu cầu chờ, gửi lại sau 15 giây.
Mã được đẩy qua FCM; nếu người thuê chưa bật thông báo, mã vẫn hiện trong app ở mục **Thẻ của tôi → Mã xác nhận đang chờ** (app tự hỏi lại mỗi 5 giây). Nút **"Không phải tôi"** hủy yêu cầu.

API mới:
- Chủ trọ: `POST /api/landlady/cards/{id}/wallet/otp {type, amount}` → `POST .../credit|debit {amount, requestId, otp[, pin]}`.
- Người thuê: `GET /api/tenant/card/otp`, `DELETE /api/tenant/card/otp/{requestId}`.
- Máy đầu cuối (bridge → server, HMAC): `/api/card-gateway/wallet/otp`, `/wallet/authorize` (gửi kèm `cardNonceHex`, trả payload server ký RSA), `/wallet/receipt` (ghi biên nhận chip), `/pin-failed`.
- Bridge (cho GUI / máy POS): `POST /bridge/terminal/swipe {action, pin}`, `/bridge/terminal/wallet/otp {type, amount}`, `/bridge/terminal/wallet/confirm {requestId, otp[, pin]}`.

## Chạy
1. PostgreSQL như cũ (bảng `smart_cards`, `card_access_logs`, `card_transactions` tự tạo – `ddl-auto=update`).
2. Bridge: trong `JavaCard_Intelj/javacard-gradle-template-master`: `gradlew :applet:runBridge`
   (mặc định chế độ SIM, cổng 9090; secret phải trùng `app.card.gateway-secret` trong `application.properties`).
   **Giao diện test thẻ** (máy đầu cuối giả lập): `gradlew :applet:runTerminal` (chạy bridge kèm cửa sổ Swing). Có 3 tab:
   *Ra vào / Tủ đồ (PIN)*, *Nạp tiền / Thanh toán (OTP)* (gửi mã → người thuê đọc mã trong app → nhập mã, thêm PIN nếu thanh toán), *Thông tin thẻ* (đọc thẻ, ảnh, số dư, đổi PIN).
   Đóng cửa sổ = tắt bridge.
3. Backend: `mvnw spring-boot:run`.
4. Flutter: `flutter pub get` → `flutter run --profile` (đo hiệu năng luôn dùng **profile**, không dùng debug).

Chủ trọ: mục **Thẻ** ở thanh dưới → danh sách thẻ (lọc trạng thái, nút đầu đọc) → nút **Cấp thẻ** (nút “thẻ trắng mới” chỉ có ở chế độ giả lập).
Chi tiết thẻ là 1 trang cuộn (không còn tab nhỏ): hình thẻ cư dân → Ra vào & tủ đồ → Ví trên thẻ → Chip & PIN → Thông tin → Giao dịch / Quẹt thẻ gần đây (**Xem tất cả** mở danh sách phân trang).
Người thuê: tab **Thẻ của tôi** ở thanh dưới: mã OTP đang chờ, hình thẻ, đổi PIN, lịch sử gần đây.

## Tối ưu đã làm (Flutter)
| Yêu cầu | Chỗ cài đặt |
|---|---|
| ListView.builder + phân trang ScrollController | `scr/Common/PagedListView.dart` (tải trang kế khi còn 400px) |
| ValueNotifier từng item | `PagedListView` bọc mỗi item; `SmartCardScreen` khóa/mở thẻ chỉ rebuild 1 dòng |
| compute() khi jsonDecode | `api/JsonIsolate.dart` (≥16KB chạy isolate), đã thay ở 6 file API + Add_rental_roomScreen |
| cached_network_image + memCacheWidth/Height | `cache/AppNetworkImage.dart` (giải mã = kích thước hiển thị × devicePixelRatio) |
| Ảnh trên máy ≤ 3 tháng | `cache/AppCacheManager.dart` (stalePeriod 90 ngày) + `MediaCachePolicy` (tính từ lúc tải) |
| Server giữ 1–2 năm rồi trả rỗng | `MediaRetentionJob` (730 ngày, 3h sáng) → API ảnh trả 204 → app hiện ảnh mặc định |
| Versioning khi đổi thông tin/chủ phòng | cache key `card-photo:{id}:v{photoVersion}`, server tăng `photoVersion`/`infoVersion`, ETag `"vN"` + 304 |
| Xóa dữ liệu chủ cũ sau 1 tháng | `MediaCachePolicy.onRoomOwner` dùng `previousOwnerId`/`ownerChangedAt` |

## Đo bằng Flutter DevTools (cho báo cáo)
Mở: `flutter run --profile` → bấm link DevTools in ra ở terminal (hoặc VS Code: *Open DevTools*).

**Memory**
1. Tab *Memory* → bật theo dõi, mở danh sách thẻ, cuộn liên tục 2–3 trang.
2. Chụp *Snapshot* trước và sau khi cuộn; so sánh `Dart Heap` và `Raster cache / Images` – heap phải đi ngang (dòng ra khỏi màn hình được thu hồi), không tăng tuyến tính.
3. Kiểm chứng memCache: bật *Debug Paint → Highlight oversized images* (Inspector). Với `AppNetworkImage` không được có ảnh bị tô; với `Image.network` cũ sẽ thấy cảnh báo kích thước giải mã.
4. *Diff snapshots* tìm lớp `ValueNotifier`/`_CardTile` còn sống sau khi rời màn hình (phải = 0 → không rò rỉ).

**Performance**
1. Tab *Performance* → *Record*, cuộn nhanh danh sách & mở danh sách tỉnh/thành (Add_rental_room).
2. Xem biểu đồ khung hình: UI thread và Raster thread nên < 16ms (60fps). Trước khi dùng `compute()` sẽ thấy 1 khung đỏ dài lúc `jsonDecode`; sau đó phần decode nằm ở isolate khác.
3. *CPU Profiler* → *Bottom up*: `jsonDecode` không còn nằm trên main isolate với payload lớn.
4. Chụp màn hình trước/sau đưa vào báo cáo (có thể tạm đổi `AppNetworkImage` về `Image.network` để có số liệu “trước”).

## Đã kiểm thử
| Phần | Lệnh | Kết quả |
|---|---|---|
| Backend (OTP, ví, quẹt thẻ có PIN) | `mvnw test -Dtest='Card*Test'` | 29/29 |
| Applet + bridge (chip jcardsim thật, test đóng vai server) | `gradlew :applet:test` | 9/9 |
| Flutter (DTO, lỗi HTTP, dialog OTP/PIN, luồng nạp tiền sai mã → nhập lại, quẹt thẻ sai PIN, thẻ khóa, màn người thuê hiện OTP + "Không phải tôi") | `flutter test test/smart_card_test.dart` | 18/18 |
| E2E server + bridge + DB thật | (kịch bản Java, dữ liệu test tự dọn) | tất cả PASS |

E2E đã chạy: quẹt đúng/sai/thiếu PIN (qua API và tại đầu đọc); nạp không OTP bị chặn; sai OTP; đổi số tiền với mã cũ bị chặn; dùng lại mã đã dùng bị chặn; thanh toán sai PIN rồi nhập lại cùng OTP; số tiền > 30.000 bị chặn; "Không phải tôi"; nạp/thanh toán tại máy đầu cuối (biên nhận MAC hợp lệ); thẻ LOCKED không quẹt được, không gửi được OTP; phân quyền người thuê.
- `flutter analyze`: 0 lỗi (các warning còn lại có từ trước, ở file khác).

## Lưu ý / hạn chế
- Bridge: đã sửa `SW_WRONG_P1P2 = 0x6B00` (trước là 0x6A86 → đọc ảnh lỗi khi kích thước ảnh chia hết cho 192B).
- Applet: đã bỏ khóa AES-MAC dùng chung; nay mỗi thẻ 1 cặp khóa server riêng + nonce chống phát lại (xem BAO_MAT_SMARTCARD). Thẻ giả lập mất khi tắt bridge → thu hồi và cấp thẻ mới.
- Đã sửa: `LandladyScreen` có 4 màn hình nhưng `Footer` chỉ có 3 mục (không vào được Cài đặt). Footer giờ có 5 mục: Nhà trọ, Dịch vụ, Người dùng, Thẻ, Cài đặt.

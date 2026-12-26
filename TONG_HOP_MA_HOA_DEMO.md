# TỔNG HỢP CƠ CHẾ MÃ HÓA & BẢO MẬT HỆ THỐNG QUẢN LÝ PHÒNG TRỌ (QLPT)
> **Tài liệu phục vụ trình bày Demo** — Tổng hợp đầy đủ cơ chế mật mã tại 3 tầng: **Backend (Spring Boot)**, **Frontend (Flutter)** và **Java Card (Chip Applet + Bridge + Máy quét C#)**.

---

## 1. Tổng quan kiến trúc bảo mật toàn hệ thống

Hệ thống áp dụng mô hình **phòng thủ nhiều lớp (Defense in Depth)**: dữ liệu được mã hóa ở cả 3 trạng thái (**khi truyền trên mạng**, **khi lưu trên server/điện thoại**, và **khi lưu trong chip thẻ**), kết hợp chữ ký số 2 chiều để chống giả mạo và chống sửa đổi dữ liệu.

```mermaid
flowchart LR
    subgraph FE["1. FRONTEND (Flutter App)"]
        FE_RSA["RSA-2048 Handshake<br/>(X-App-RSA-Payload)"]
        FE_JWT["JWT Bearer Token<br/>(SharedPreferences + RAM)"]
        FE_CACHE["SQLite Cache<br/>AES-256-CTR (Key=SHA256(JWT))"]
    end

    subgraph BE["2. BACKEND (Spring Boot)"]
        BE_FILTER["Filter Chain:<br/>RateLimit -> HMAC -> RSA Handshake -> JWT"]
        BE_AUTH["BCrypt Password/PIN<br/>+ JWT HMAC-SHA"]
        BE_DBCRYPTO["DB Encryption:<br/>AES-256-GCM (Random & Deterministic)"]
        BE_SIGN["DB Integrity:<br/>RSA-2048 Signature (SHA256withRSA)"]
        BE_CARD["CardCrypto:<br/>RSA-1024 riêng từng thẻ + OTP 6 số + PBKDF2"]
    end

    subgraph DB["POSTGRESQL"]
        PG["Dữ liệu nhạy cảm mã hóa AES-256-GCM<br/>+ Cột chu_ky RSA-2048"]
    end

    subgraph BRIDGE["3. BRIDGE (:8088) & MÁY QUẸT (C#)"]
        BR_HMAC["HMAC-SHA256 2 chiều<br/>(Timestamp ±60s, Anti-Replay)<br/>Không giữ khóa thẻ"]
        BR_OFF["Mã cửa Offline:<br/>PBKDF2-SHA256 (120.000 vòng)"]
    end

    subgraph JC["4. JAVA CARD CHIP (Applet)"]
        JC_RSA["2 cặp RSA-1024:<br/>PrivKey Thẻ (không rời chip)<br/>PubKey Server (nạp 1 lần)"]
        JC_AES["AES-128-CBC (Key sinh trên chip)<br/>+ SHA-256 kiểm toàn vẹn"]
        JC_PIN["OwnerPIN (SHA-256)<br/>Sai 5 lần khóa, 1 PIN = 1 lệnh"]
        JC_WALLET["Ví EEPROM + txCounter<br/>Ký biên lai SHA256withRSA"]
    end

    FE -- "HTTP + RSA-2048 Timestamp + JWT" --> BE
    BE <--> PG
    BE <-- "HTTP + HMAC-SHA256" --> BRIDGE
    BRIDGE <-- "APDU + Nonce 16B + RSA-1024" --> JC
```

---

## 2. Bảng tóm tắt nhanh (Slide 30 giây trình bày cô)

| Tầng | Cơ chế bảo mật | Thuật toán / Thông số | Mục đích chính | File code minh chứng |
|---|---|---|---|---|
| **Backend** | Mã hóa dữ liệu nhạy cảm DB | **AES-256-GCM** (IV 12B random, Tag 128-bit) | Lộ DB không đọc được CCCD, SĐT, họ tên, TK ngân hàng, khóa thẻ | `AES_256_Data.java`, `AES_256_Date.java` |
| **Backend** | Mã hóa Email có thể tìm kiếm | **AES-256-GCM Deterministic** (IV = HMAC-SHA256) | Không lưu email rõ trong DB nhưng vẫn `findByEmail` & `UNIQUE` được | `AES_256_Email.java` |
| **Backend** | Chữ ký số chống sửa thẳng DB | **RSA-2048** (`SHA256withRSA`) | Sửa trực tiếp DB (đổi role, mật khẩu, public key thẻ...) bị phát hiện & chặn | `KyDuLieu.java`, `KyDuLieuListener.java` |
| **Backend** | Băm mật khẩu & PIN ban đầu | **BCrypt** (`BCryptPasswordEncoder`) | Không lưu mật khẩu và PIN ban đầu dạng rõ | `SecurityConfig.java`, `RegisterService.java`, `CardPinService.java` |
| **Backend** | Phiên đăng nhập Stateless | **JWT** ký `HMAC-SHA` (HSD 24h) | Xác thực người dùng & phân quyền (ADMIN / LANDLORD / TENANT) | `JwtUtils.java`, `JwtAuthFilter.java` |
| **Backend** | Xác thực Client (Handshake) | **RSA-2048** (`RSA/ECB/PKCS1Padding`) | Giải mã timestamp từ Flutter, chặn request giả & replay (> 60s) | `HandshakeFilter.java`, `RSAUtils.java` |
| **Backend** | Xác thực Bridge & Máy quét | **HMAC-SHA256** (2 chiều, ±60s, 1 lần) | Chống giả mạo Server/Bridge/Máy quét; tách khóa từng máy quét | `CardGatewaySigner.java`, `CardGatewayAuthFilter.java` |
| **Backend** | Ký lệnh & kiểm biên lai thẻ | **RSA-1024** riêng từng thẻ (`SHA256withRSA`) | Lệnh nạp/trừ/admin chỉ server ký được; kiểm biên lai ví & ra vào | `CardCrypto.java`, `CardKeyStore.java`, `CardSecureChannel.java` |
| **Backend** | Mã cửa Offline | **PBKDF2-HMAC-SHA256** (Salt 16B, 120.000 vòng) | Máy quét kiểm tra mã cửa khi mất mạng mà không lưu mã gốc | `DoorCodeService.java`, `MaCua.cs` |
| **Frontend** | Handshake mọi API request | **RSA-2048** Public Key (`RSA/ECB/PKCS1Padding`) | Bọc `timestamp` gửi qua header `X-App-RSA-Payload` chống spam/replay | `API_total.dart` |
| **Frontend** | Mã hóa SQLite Cache cục bộ | **AES-256-CTR** (IV 16B random, Key = `SHA-256(JWT)`) | Không lưu SĐT/email/CCCD rõ trên máy; đăng xuất mất khóa trong RAM | `SyncedApi.dart`, `LocalDb.dart` |
| **Frontend** | Ẩn danh chủ sở hữu Cache | **SHA-256** (`sub` trong JWT) | Không lưu email làm khóa bảng SQLite, cách ly dữ liệu theo tài khoản | `SyncedApi.dart` |
| **Java Card** | Định danh & Ký số trên chip | **RSA-1024** (`ALG_RSA_SHA_256_PKCS1`) | Private Key sinh trên chip không ra ngoài; ký challenge cửa & biên lai ví | `BaoMat.java`, `RaVaoRSA.java`, `ThanhToan.java` |
| **Java Card** | Kiểm lệnh Server & Chống Replay | **RSA-1024** + **Nonce 16B** (`ALG_SECURE_RANDOM`) | Chỉ nhận lệnh server đúng khóa thẻ; hủy nonce ngay sau 1 lần dùng | `BaoMat.java` |
| **Java Card** | Mã hóa thông tin & ảnh trên chip | **AES-128-CBC** (Key ngẫu nhiên trên chip, IV 16B) | Đọc trộm EEPROM chip không giải mã được thông tin & ảnh chân dung | `ThongTinThue.java` |
| **Java Card** | Kiểm tra toàn vẹn thông tin chip | **SHA-256** (`ALG_SHA_256`) | Phát hiện bộ nhớ bị chỉnh sửa trái phép → báo lỗi `0x6581` | `ThongTinThue.java` |
| **Java Card** | Xác thực & Chống dò PIN | **SHA-256** + `OwnerPIN` (tối đa 5 lần) | Trừ lượt trước khi so sánh; sai 5 lần khóa cứng (`0x6983`); 1 PIN = 1 lệnh | `MaPin.java` |

---

## 3. Chi tiết mã hóa ở Backend (Spring Boot / Java)

### 3.1. Chuỗi bộ lọc bảo mật đầu vào (`SecurityFilterChain`)
Mọi request đi vào Backend (`SecurityConfig.java`) đều phải đi qua 4 lớp bảo vệ theo thứ tự:
1. **`AntiRequest` (Rate Limiting theo IP):** Chống brute-force/spam (`POST /api/auth/login`: tối đa 5 lần / 60 giây; `POST /api/auth/register`: tối đa 3 lần / 300 giây; quá hạn trả HTTP `429 Too Many Requests`).
2. **`CardGatewayAuthFilter` (HMAC-SHA256):** Chỉ áp dụng cho `/api/card-gateway/**`. Xác thực chữ ký từ Card Bridge hoặc Cây quẹt thẻ và gán quyền `ROLE_CARD_GATEWAY`.
3. **`HandshakeFilter` (RSA-2048):** Giải mã header `X-App-RSA-Payload` từ App Flutter bằng Private Key của server (`app.security.rsa-private-key`, chuẩn PKCS#8, thuật toán `RSA/ECB/PKCS1Padding`). Kiểm tra độ lệch thời gian `|serverTime - clientTime| <= 60.000 ms` để chống **Replay Attack**.
4. **`JwtAuthFilter` (JWT Bearer):** Kiểm tra chữ ký `HMAC-SHA` của token (`jwt.secret`, thời hạn `86400000 ms` = 24 giờ), lấy `email` từ `subject`, tải thông tin user và gắn quyền vào `SecurityContext`.

### 3.2. Mã hóa dữ liệu lưu Database bằng AES-256-GCM (Data-at-Rest)
Sử dụng **JPA `AttributeConverter`** (`@Convert`) nên quá trình mã hóa (Java → DB) và giải mã (DB → Java) diễn ra hoàn toàn tự động và trong suốt với Controller/Service. Khóa 32 byte (256-bit) nạp từ `app.security.aes-256-key`.

- **Chế độ 1 — AES-256-GCM Ngẫu nhiên (`AES_256_Data.java`, `AES_256_Date.java`):**
  - Thuật toán: `AES/GCM/NoPadding`, **IV 12 byte ngẫu nhiên** (`SecureRandom`) mỗi lần ghi, **Authentication Tag 128-bit (16 byte)**.
  - Định dạng lưu DB: `Base64( IV(12B) || CipherText || Tag(16B) )` — không gắn tiền tố để tránh lộ thuật toán.
  - Cùng 1 dữ liệu lưu 2 lần ra 2 bản mã hoàn toàn khác nhau; GCM tự phát hiện nếu chuỗi bản mã bị sửa.
- **Chế độ 2 — AES-256-GCM Cố định cho Email (`AES_256_Email.java`):**
  - Chuẩn hóa email (`trim().toLowerCase()`).
  - Sinh IV cố định từ nội dung: `ivKey = SHA-256("QLPT-deterministic-iv" || aesKey)`, sau đó `IV = HMAC-SHA256(ivKey, email)[0..12]`.
  - **Lý do thiết kế:** Database không còn lưu email dạng chữ thường, nhưng Hibernate vẫn truy vấn chính xác được `findByEmail(...)` và giữ ràng buộc `UNIQUE` trên cột email.

**Danh sách các bảng và cột đang được mã hóa AES-256-GCM trong PostgreSQL:**

| Bảng / Entity | Các cột mã hóa AES-256-GCM | Ghi chú |
|---|---|---|
| `users` (`User`) | `email` (cố định), `phoneNumber`, `fullName`, `identityNumber` | `password` dùng **BCrypt** |
| `tenant_profiles` (`TenantProfile`) | `dateOfBirth`, `hometown`, `occupation` | Ngày sinh dùng `AES_256_Date` |
| `roommates` (`Roommate`) | `fullName`, `identityNumber`, `phoneNumber` | Người ở ghép |
| `landlord_bank_accounts` (`LandlordBankAccount`) | `accountNumber`, `accountHolderName` | Tài khoản ngân hàng chủ trọ |
| `smart_cards` (`SmartCard`) | `holderName`, `dateOfBirth`, `publicKeyModulus`, `publicKeyExponent` | `initialPinHash` dùng **BCrypt** |
| `smart_card_keys` (`SmartCardKey`) | `serverPublicModulus`, `serverPublicExponent`, `serverPrivateKey` | Private Key RSA của server riêng từng thẻ |
| `door_codes` (`DoorCode`) | `maMaHoa` | Chỉ để chủ trọ xem lại; máy quẹt chỉ nhận bản băm **PBKDF2** |

### 3.3. Chữ ký số chống sửa thẳng Database (RSA-2048)
- **Triển khai:** `KyDuLieu.java`, `KyDuLieuListener.java`, `KiemTraChuKy.java`, interface `CoChuKy.java`.
- **Quản lý khóa:** Server sinh riêng 1 cặp khóa **RSA-2048** lưu ở thư mục ngoài DB (`keys/`):
  - `keys/ky_du_lieu_private.enc`: Private Key PKCS#8 được **mã hóa thêm 1 lớp bằng AES-256-GCM** trước khi lưu xuống ổ đĩa.
  - `keys/ky_du_lieu_public.pem`: Public Key X.509 dùng để xác minh.
- **Cơ chế hoạt động tự động:**
  - Khi thêm/sửa qua Server (`@PrePersist`, `@PreUpdate`): ghép tên lớp + các trường trọng yếu (giá trị thật sau giải mã, ngăn cách bởi ký tự `\u001f`) rồi ký `SHA256withRSA`, lưu Base64 vào cột `chu_ky`.
  - Khi đọc từ DB (`@PostLoad`): tự động xác minh chữ ký. Nếu kẻ tấn công có quyền truy cập trực tiếp PostgreSQL (pgAdmin/SQL) và sửa cột `role`, `password`, `status`, `publicKeyModulus`... → chữ ký không khớp:
    - Với `SmartCard` và `SmartCardKey` (`chanKhiBiSua() = true`): **ném `DuLieuBiSuaException` chặn ngay lập tức**.
    - Với `User`: đánh dấu `biSua = true`, `CustomUserDetailsService` **khóa đăng nhập** (`LockedException`).
    - Với `TenantProfile`, `Roommate`, `LandlordBankAccount` và toàn hệ thống: tự động quét khi khởi động server và có API để chủ trọ quét kiểm tra (`KiemTraChuKyController`).

### 3.4. Mật mã cho hệ thống Thẻ Thông Minh (Phía Server)
- **Khóa RSA-1024 riêng từng thẻ (`CardKeyStore.java`, `CardCrypto.java`):**
  - Khi cá nhân hóa 1 thẻ trắng, server sinh 1 cặp **RSA-1024** dành riêng cho thẻ đó, lưu vào bảng `smart_card_keys` trong giao dịch độc lập (`REQUIRES_NEW`) **trước** khi nạp Public Key xuống chip → đảm bảo không bị "kẹt thẻ" nếu lỗi giữa chừng và lộ 1 thẻ không ảnh hưởng thẻ khác.
- **Ký lệnh Server → Chip (`CardSecureChannel.java`):**
  - Dùng `ReentrantLock(true)` xếp hàng tuần tự thao tác trên đầu đọc để tránh đụng độ nonce.
  - Quy trình 3 bước: (1) Xin `nonce` 16 byte từ chip → (2) Server ký `payload || SHA256withRSA(nonce || INS || payload)` → (3) Chuyển xuống chip kiểm tra.
- **Xác thực Thẻ → Server (`CardCrypto.java`):**
  - Ra vào / tủ đồ / mượn trả: xác minh `SHA256withRSA(cardUid_ASCII || challenge_16B)` bằng Public Key thẻ đã lưu trong DB lúc cấp thẻ.
  - Biên lai ví tiền: xác minh `SHA256withRSA(nonce || INS || amount(2B) || newBalance(2B) || txCounter(2B))` do chip ký trả về.
- **Kênh HMAC-SHA256 2 chiều Server ↔ Bridge / Cây quẹt (`CardGatewaySigner.java`):**
  - Chuỗi ký chuẩn hóa: `timestamp + "\n" + METHOD + "\n" + path + "\n" + SHA256_HEX(body)`.
  - Gửi kèm 3 header: `X-Gateway-Id`, `X-Gateway-Timestamp`, `X-Gateway-Signature` (Base64 HMAC-SHA256).
  - Bảo vệ: so sánh thời gian hằng (`MessageDigest.isEqual`), kiểm tra lệch giờ `<= 60s`, lưu bộ nhớ đệm `usedSignatures` chặn phát lại (replay), tách biệt khóa `app.card.gateway-secret` (Server ↔ Bridge) và `app.card.terminal-secrets` (khóa riêng từng Cây quẹt).
- **OTP 6 số & PIN ngẫu nhiên (`CardOtpService.java`, `CardPinService.java`):**
  - PIN ban đầu và OTP đều sinh bằng `SecureRandom`. PIN thật chỉ hiển thị 1 lần lúc cấp thẻ, DB chỉ lưu `BCrypt(initialPin)`.
  - OTP gắn chặt `(cardId, type, amount)`, hạn 5 phút, tối đa 5 lần sai, chống spam push 15 giây, so sánh thời gian hằng `MessageDigest.isEqual`.
- **Mã cửa Offline (`DoorCodeService.java`):**
  - Băm bằng `PBKDF2WithHmacSHA256` với **salt 16 byte ngẫu nhiên**, **120.000 vòng lặp**, đầu ra 256-bit. Chỉ gửi `(saltHex, hashHex, iterations)` xuống cây quẹt để đối chiếu khi mất server.

---

## 4. Chi tiết mã hóa ở Frontend (Flutter / Dart)

### 4.1. RSA-2048 Handshake trên mọi API Request (`lib/Source/api/API_total.dart`)
- **Thư viện:** `encrypt` (`^5.0.3`) + `pointycastle` (`^3.9.1`).
- **Cách hoạt động:**
  1. App nhúng sẵn **RSA-2048 Public Key** (định dạng X.509 PEM, khớp với Private Key trong `application.properties` của Backend) và cache đối tượng `Encrypter` để tái sử dụng.
  2. Mỗi khi gọi bất kỳ API nào (`publicHeaders` cho API công khai như Login/Register/Kiosk, hoặc `getAuthHeaders()` cho API cần đăng nhập), app lấy thời gian hiện tại `DateTime.now().millisecondsSinceEpoch`.
  3. Mã hóa chuỗi timestamp bằng `RSA/ECB/PKCS1Padding` → mã hóa Base64 → gắn vào header **`X-App-RSA-Payload`**.
- **Hiệu quả:** Request gửi từ công cụ ngoài (Postman/cURL/script) không có Public Key hoặc dùng lại header cũ quá 60 giây đều bị `HandshakeFilter` của Backend chặn trả `403 Forbidden`.

### 4.2. Mã hóa Cache SQLite cục bộ bằng AES-256-CTR (`lib/Source/api/SyncedApi.dart`, `LocalDb.dart`)
App sử dụng SQLite cục bộ (`qlpt_local.db`) kèm cơ chế HTTP `ETag / 304 Not Modified` để tăng tốc tải màn hình và hỗ trợ xem khi mất mạng, đồng thời **tuyệt đối không lưu dữ liệu nhạy cảm dạng rõ trên đĩa**:

1. **Bộ lọc trường nhạy cảm (`sensitiveKeys`):** Quét đệ quy JSON tìm các key như `phonenumber`, `phone`, `email`, `identitynumber`, `cccd`, `dateofbirth`, `password`, `token`, `fcmtoken`, `pin`, `otp`, `balance`, `accountnumber`, `carduid`...
2. **Mã hóa nguyên khối bằng AES-256-CTR (khi phát hiện có trường nhạy cảm):**
   - **Dẫn xuất khóa 256-bit (chỉ lưu trong RAM, KHÔNG lưu xuống đĩa):**
     ```text
     _encKey = SHA-256("qlpt-localdb-v1|" + JWT_token)   // 32 bytes
     ```
   - **Sinh IV ngẫu nhiên:** 16 byte từ `Random.secure()` cho mỗi lần ghi cache.
   - **Gắn Magic Header 4 byte:** ghép `"QLPT" || rawJsonBytes`.
   - **Mã hóa:** `CTRStreamCipher(AESEngine())` (`pointycastle`) → lưu vào SQLite dưới dạng chuỗi:
     ```text
     E1:<Base64( IV(16B) || CipherText )>
     ```
   - **Giải mã & Xác thực khóa:** Tách 16 byte IV đầu, giải mã AES-256-CTR, kiểm tra 4 byte đầu phải đúng là `"QLPT"`. Nếu người dùng đã đăng xuất hoặc đổi sang token khác → khóa khác → sai magic `"QLPT"` → bỏ qua cache cũ.
   - **Hiệu năng:** Với dữ liệu lớn, việc mã hóa/giải mã chạy trên background **Isolate (`compute`)** để không làm khựng giao diện.
3. **Ẩn danh chủ sở hữu Cache (`owner`):**
   - Cột `owner` trong bảng `api_cache` không lưu email/username rõ mà lưu 32 ký tự hex đầu của `SHA-256(jwt.payload.sub)` → đổi tài khoản không thể đọc nhầm dữ liệu của người trước.
4. **Miễn trừ cache đĩa cho luồng cực nhạy cảm:** Các API thẻ thông minh, OTP, ví thanh toán, ảnh CCCD đi thẳng trực tiếp tới server (không qua `SyncedApi`).

### 4.3. Quản lý Token phiên & An toàn phía Client (`lib/Source/security/Security.dart`)
- Lưu `JWT_TOKEN` và `USER_ROLE` trong `SharedPreferences` kết hợp cache biến tĩnh trong RAM, tự động chèn header `Authorization: Bearer <token>`.
- **Chống rò rỉ log:** Không bao giờ in JWT token ra `debugPrint` (tránh lộ token qua `adb logcat`).
- **Xóa sạch khi đăng xuất (`Security.logout()`):** Xóa token khỏi `SharedPreferences`, đặt `_encKey = null` trong RAM và gọi `LocalDb.clear()` xóa sạch toàn bộ cache SQLite.
- **Bảo vệ nhập liệu:** Mật khẩu và PIN thẻ luôn ẩn ký tự (`obscureText`), giao dịch thanh toán hỗ trợ xác thực 2 lớp (PIN trên chip + OTP gửi qua FCM/Tab Thẻ).

---

## 5. Chi tiết mã hóa ở Java Card (Chip Applet + Bridge + Máy Quẹt C#)

### 5.1. Kiến trúc 2 cặp khóa RSA-1024 độc lập cho từng thẻ (`applet/BaoMat.java`, `Config.java`)
Khác với thiết kế sơ khai dùng 1 khóa bí mật viết cứng chung cho mọi thẻ, applet hiện tại **không chứa bất kỳ khóa cố định (hardcoded key) nào**:

| Cặp khóa | Độ dài | Nơi sinh & lưu Private Key | Nơi lưu Public Key | Vai trò |
|---|---|---|---|---|
| **Khóa của Thẻ** | RSA-1024 | Sinh ngẫu nhiên **ngay trên chip** lúc cài applet; **không bao giờ rời chip** | Server (`smart_cards`) | Thẻ tự chứng minh danh tính (ký challenge ra vào, ký biên lai ví) |
| **Khóa Server riêng của Thẻ** | RSA-1024 | Server sinh riêng cho từng thẻ (`smart_card_keys`, bọc AES-256-GCM) | Nạp vào chip **đúng 1 lần** khi thẻ ở trạng thái `STATE_BLANK` (`INS_SET_SERVER_KEY`) | Chip xác minh lệnh quản trị / nạp / trừ tiền thật sự do server ban hành |

- **Vòng đời thẻ trên chip:** `STATE_BLANK (0x01)` → (nạp ID + Public Key server 1 lần duy nhất) → `STATE_PERSONALIZED (0x02)` ↔ `STATE_LOCKED (0x03)` (khóa cứng trên chip bằng lệnh có chữ ký server `INS_LOCK_CARD`, chặn cả khi máy quẹt mất mạng).

### 5.1b. Cơ chế tạo, lưu và bảo mật UID thẻ (`cardUid`)
UID thẻ **không phải chuỗi tự tăng hay số ngẫu nhiên rời rạc**, mà là **định danh gắn chặt mật mã với khóa RSA vật lý của chip** và bất biến trong EEPROM:

- **Cấu trúc chuẩn (37 ký tự ASCII):**
  ```text
  HHmmssddMMyyyy-QLPT-<FP8>-<SEQ2><RND6>
  VD: 13075515122026-QLPT-18621019-01A7F3C2
  ```
  1. `HHmmssddMMyyyy` (14 số): giờ phút giây ngày tháng năm tạo thẻ (múi giờ Việt Nam GMT+7, kiểm tra ngày giờ hợp lệ chuẩn `STRICT`).
  2. `QLPT`: mã ứng dụng Quản Lý Phòng Trọ.
  3. `<FP8>` (8 ký tự HEX): **4 byte đầu của `SHA-256(modulus || exponent)`** (khóa công khai RSA-1024 sinh trên chip) → ràng buộc chặt UID với đúng chip vật lý đó.
  4. `<SEQ2><RND6>` (8 ký tự HEX): 2 HEX bộ đếm nguyên tử (`AtomicInteger`) tăng dần + 6 HEX ngẫu nhiên (`SecureRandom`) → đảm bảo không bao giờ trùng kể cả tạo nhiều thẻ trong cùng 1 giây (Backend còn đối chiếu lại cả `smart_cards` và `smart_card_keys`).
- **Ghi 1 lần duy nhất (Write-Once) vào EEPROM chip (`BaoMat.setCardId` — `INS 0x62`):**
  - Chỉ cho phép ghi khi thẻ còn `STATE_BLANK` và `cardIdLen == 0`, chỉ nhận ký tự `[0-9A-Z-_]`, lưu trong transaction Java Card.
  - Sau khi đã có ID hoặc đã cá nhân hóa, mọi lệnh ghi đè ID đều bị chip từ chối (`SW_WRONG_STATE = 0x6A81`).
  - Đọc ra bằng `INS_GET_CARD_ID (0x63)` (không cần PIN để hệ thống nhận diện thẻ khi đặt lên đầu đọc).
- **Ràng buộc mật mã chống tráo / giả mạo UID ở cả 3 tầng:**
  - **Trong chip (`BaoMat.signWithCard`):** Khi xác thực ra vào / tủ đồ / mượn trả, chip **không chỉ ký `challenge`**, mà ký `SHA256withRSA(cardId_ASCII || challenge)` bằng Private Key thẻ → buộc UID trên chip phải gắn chặt với chữ ký xác thực.
  - **Ở Backend (`CardCrypto.matchesPublicKey`, `SmartCardService`, `CardGatewayService`):**
    - Khi cấp thẻ và mỗi lần quẹt thẻ đều đối chiếu lại: đúng regex chuẩn + ngày giờ hợp lệ + phần `<FP8>` khớp `SHA-256(publicKey)` của chip.
    - Trong DB (`smart_cards`, `smart_card_keys`), `cardUid` là khóa định danh `UNIQUE` (không mã hóa AES để còn tra cứu/khớp với chip) nhưng **nằm trong nội dung được ký số RSA-2048 (`noiDungKy()`)** → sửa thẳng `cardUid` trong DB sẽ sai chữ ký số và bị chặn ngay lập tức.
  - **Ở Frontend (`SyncedApi.dart`):** `carduid` nằm trong danh sách `sensitiveKeys` → bất kỳ API nào có chứa `cardUid` khi lưu SQLite cache đều bị bọc mã hóa **AES-256-CTR** (không lộ dạng rõ trên đĩa).

### 5.1c. Quy trình tạo & cấp thẻ hoàn chỉnh (2 giai đoạn tách biệt)
Hệ thống tách rõ **sản xuất phôi thẻ trắng** (không gọi server) và **cấp thẻ / cá nhân hóa** (chủ trọ thao tác khi thẻ cắm vào đầu đọc), giống hệt quy trình thẻ thông minh thực tế:

1. **Giai đoạn 1 — Sản xuất thẻ trắng (`TaoTheGui.java` / `the/tao_the.bat` → `CardService.sanXuatThe` → `KhoThe.luu`):**
   - Khởi tạo chip giả lập `CardSimulator` (jCardSim) và cài `MainApplet`:
     - Chip tự sinh cặp khóa **RSA-1024** riêng (Private Key không rời chip).
     - Chip tự sinh khóa **AES-128** ngẫu nhiên riêng.
     - Chip đặt PIN vận chuyển tạm thời (`2703`, lưu dạng SHA-256 trong `OwnerPIN`) và trạng thái `STATE_BLANK (0x01)`.
   - Đọc Public Key `(modulus, exponent)` từ chip → sinh UID chuẩn `HHmmssddMMyyyy-QLPT-<FP8>-<SEQ2><RND6>` → ghi 1 lần duy nhất xuống EEPROM chip (`INS_SET_CARD_ID = 0x62`).
   - Lưu bộ nhớ bền (EEPROM) của thẻ ra 1 file riêng `the/chip/<TEN>.the` (`KhoThe.java`, định dạng magic `QTH1`) + tạo file `the/<TEN>_<UID>.bat` để mở cửa sổ thẻ cứng (`TheCung.java` — chỉ có nút **Cắm vào cây** / **Rút thẻ ra**).
2. **Giai đoạn 2 — Cấp thẻ & Cá nhân hóa cho người thuê (`IssueCardScreen.dart` → `SmartCardService.doIssue`):**
   - Thẻ trắng phải đang cắm trong đầu đọc (`usableCardInReader()`). Server kiểm tra UID khớp vân tay Public Key RSA của chip và chưa bị gắn cho phòng khác.
   - **Cá nhân hóa (`CardSecureChannel.personalize`):** Server sinh cặp **RSA-1024 riêng cho thẻ này** → **lưu DB (`smart_card_keys`, mã hóa AES-256-GCM) trong giao dịch `REQUIRES_NEW` trước** → nạp Public Key server xuống chip qua `INS_SET_SERVER_KEY (0x60)` → chip chuyển sang `STATE_PERSONALIZED (0x02)`.
   - **Ghi thông tin & ảnh xuống chip:** Mở phiên Admin (ký lệnh bằng RSA server + nonce chip) → ghi chuỗi thông tin cư dân (`INS_UPDATE_INFO = 0x50`) và ảnh chân dung nén `< 3KB` (`INS_UPDATE_IMG = 0x52`) → chip tự mã hóa **AES-128-CBC** (IV ngẫu nhiên) + lưu `SHA-256` của thông tin; server lưu `chipPhotoHash` (`SHA-256` ảnh).
   - **Đổi sang PIN ngẫu nhiên (`CardPinService.assignRandomPin`):** Server sinh PIN **6 chữ số ngẫu nhiên** (`SecureRandom`) → gửi lệnh `INS_RESET_PIN (0x2A)` có chữ ký server xuống chip để xóa PIN vận chuyển `2703` → DB chỉ lưu **BCrypt** (`initial_pin_hash`), PIN gốc trả về app chủ trọ **hiển thị đúng 1 lần**.
   - **Lưu DB (`smart_cards`):** Tự động mã hóa các trường nhạy cảm bằng **AES-256-GCM** và tự động ký số **RSA-2048** vào cột `chu_ky`.

### 5.2. Kênh lệnh có chữ ký Server & Chống phát lại (`applet/BaoMat.java`)
Mọi lệnh nhạy cảm từ server (mở phiên Admin `0x10`, mở khóa PIN `0x26`, đặt lại PIN `0x2A`, khóa thẻ `0x2C`, ghi cờ offline `0x2E`, nạp tiền `0x30`, trừ tiền `0x32`) đều tuân theo giao thức Challenge-Response 1 lần:
1. Đầu đọc gửi `INS_GET_CHALLENGE (0x84)` → chip dùng `RandomData.ALG_SECURE_RANDOM` sinh **nonce 16 byte** lưu trong RAM tạm (`CLEAR_ON_DESELECT`, tự xóa khi rút thẻ).
2. Server ký bằng Private Key **riêng của thẻ đó**:
   ```text
   Signature(128B) = SHA256withRSA( nonce(16B) || INS(1B) || payload )
   ```
3. Gửi APDU với data = `payload || Signature(128B)`.
4. Chip dùng `Signature.ALG_RSA_SHA_256_PKCS1` xác minh bằng `serverKey`, sau đó **xóa trắng và vô hiệu hóa nonce ngay lập tức** (kể cả khi chữ ký sai).
   - **Chống Replay:** gửi lại APDU cũ → chip báo `0x6A88` (`SW_NO_CHALLENGE`).
   - **Chống tráo lệnh:** đổi `INS` từ nạp sang trừ → sai chữ ký `0x6982` (`SW_BAD_SIGNATURE`).
   - **Chống dùng chéo thẻ:** lấy lệnh của thẻ A chạy trên thẻ B → khác `serverKey` → báo `0x6982`.

### 5.3. Mã hóa thông tin cư dân & ảnh chân dung trên chip (`applet/ThongTinThue.java`)
- **Khóa AES-128 riêng từng chip:** Sinh ngẫu nhiên ngay trong constructor của applet bằng `ALG_SECURE_RANDOM`, nạp vào đối tượng `AESKey` (`LENGTH_AES_128`), xóa ngay buffer tạm trong RAM, và **không có lệnh APDU nào cho phép đọc khóa ra ngoài**.
- **Thuật toán mã hóa:** `Cipher.ALG_AES_BLOCK_128_CBC_NOPAD` với **IV 16 byte ngẫu nhiên** mới cho mỗi lần ghi:
  - **Thông tin cư dân** (`hoTen|ngaySinh|ngayDK|hanSD|phong`, tối đa 240 byte): ghi nguyên khối trong `JCSystem.beginTransaction() / commitTransaction()`.
  - **Ảnh chân dung** (≤ 3.072 byte): chia từng chunk bội số của 16 byte (tối đa 240B/gói APDU). Chunk tại `offset = 0` dùng `imgIv` ngẫu nhiên; chunk tại `offset > 0` lấy chính 16 byte bản mã ngay trước đó (`userImage[offset - 16 .. offset - 1]`) làm IV theo chuẩn CBC.
- **Bảo vệ toàn vẹn 2 lớp:**
  - Trên chip: lưu kèm `infoHash = SHA-256(plaintext)` khi ghi. Mỗi lần đọc (`INS_GET_INFO`), chip giải mã rồi băm `SHA-256` kiểm tra lại; nếu không khớp → xóa buffer và ném `0x6581` (`SW_DATA_CORRUPTED`).
  - Phía server: lưu `chip_photo_hash` (SHA-256 của ảnh nén đã ghi) để đối chiếu mỗi lần đọc ảnh từ chip.
- **Kiểm soát truy cập:** Ghi (`0x50`, `0x52`) bắt buộc có **phiên Admin** (đã qua chữ ký RSA của server); Đọc (`0x51`, `0x53`) bắt buộc **đã xác thực PIN**.

### 5.4. Bảo vệ mã PIN trên chip (`applet/MaPin.java`)
- **Lưu trữ:** PIN (4–8 chữ số) được băm **SHA-256** (`ALG_SHA_256`, 32 byte) trước khi lưu vào `OwnerPIN`. PIN vận chuyển mặc định (`2703`) bị thay ngay bằng PIN 6 số ngẫu nhiên khi server cấp thẻ (`INS_RESET_PIN`).
- **Chống brute-force & cắt nguồn:** `OwnerPIN` tích hợp sẵn bộ đếm thử tối đa **5 lần** (`PIN_MAX_TRIES = 5`) và **trừ lượt trước khi so sánh** nên rút thẻ đột ngột vẫn bị tính 1 lần sai. Sai đủ 5 lần → khóa cứng (`0x6983`), chỉ mở được bằng lệnh có chữ ký RSA của server.
- **Chống lạm dụng phiên PIN:** Trạng thái `pin.isValidated()` tự động xóa khi rút thẻ (`deselect()`) và bị xóa ngay sau mỗi thao tác nhạy cảm (`maPin.consume()`) như ký mở cửa hoặc trừ tiền → **1 lần nhập PIN chỉ thực hiện được đúng 1 giao dịch**.

### 5.5. Xác thực Ra vào & Ví điện tử có biên lai ký số (`applet/RaVaoRSA.java`, `ThanhToan.java`)
- **Ra vào cổng / Tủ bưu kiện / Mượn-trả đồ (`INS_AUTH_DOOR = 0x80`):**
  - Yêu cầu thẻ ở trạng thái `STATE_PERSONALIZED` + đã nhập PIN.
  - Chip ký `SHA256withRSA(cardId || challenge_16..64B)` bằng Private Key thẻ, sau đó gọi `maPin.consume()`.
- **Ví điện tử trên chip (`balance` & `txCounter` trong EEPROM):**
  - Cập nhật số dư và tăng `txCounter` bên trong **Java Card Transaction** (`beginTransaction / commitTransaction`) → bảo vệ tính nguyên tử nếu mất điện giữa chừng.
  - **Nạp tiền (`INS_CREDIT = 0x30`):** Cần chữ ký RSA server + nonce chip (server chỉ ký sau khi người thuê nhập OTP).
  - **Trừ tiền online (`INS_PAY_OFFLINE = 0x32`):** Cần PIN (chip kiểm) + chữ ký RSA server + nonce chip (server chỉ ký khi có OTP nếu người thuê bật).
  - **Trừ tiền offline (`INS_PAY_PIN = 0x36`):** Chỉ chạy khi thẻ không bị khóa và bit `OFFLINE_FLAG_PAY_PIN (0x08)` đã được server ký ghi vào vùng offline. Chip tự sinh `nonce` 16B và trừ tiền sau khi kiểm PIN.
  - **Biên lai ký số chống sửa số dư:** Sau mỗi giao dịch ví, chip ký và trả về:
    ```text
    ReceiptSig(128B) = SHA256withRSA_cardPriv( nonce(16B) || INS(1B) || amount(2B) || newBalance(2B) || txCounter(2B) )
    ```
    Server xác minh biên lai bằng Public Key thẻ để chắc chắn số dư không bị làm giả trên đường truyền và `txCounter` không bị bỏ sót/chèn giao dịch.

### 5.6. Card Bridge (`CardBridgeServer.java`) & Máy quét thẻ C# (`MayQuetClient.cs`, `MaCua.cs`)
- **Kiến trúc Zero-Trust với đầu đọc:** Cả Bridge (`:8088`) lẫn Máy quét C# đều **không giữ bất kỳ khóa mật mã nào của thẻ**; mọi lệnh nhạy cảm đều do Server ký RSA và Chip xác minh trực tiếp.
- **Kênh truyền HMAC-SHA256:** Bridge xác thực mọi HTTP request bằng `HMAC-SHA256` (±60s, so sánh thời gian hằng), đồng thời giới hạn cứng danh sách lệnh `KIOSK_PATHS` cho cây quẹt (cây quẹt không thể tự gọi lệnh cấp thẻ, nạp tiền, khóa/mở khóa).
- **Xác thực Offline tại máy quẹt (`MaCua.cs`):** Khi mất mạng tới Server, máy quẹt chỉ có tệp `macua.json` chứa bản băm `PBKDF2-SHA256` (120.000 vòng) của mã cửa và kiểm tra bằng `Rfc2898DeriveBytes.Pbkdf2` + `CryptographicOperations.FixedTimeEquals` (chống Timing Attack). Các sự kiện offline (kèm biên lai chip ký) được lưu hàng đợi và đồng bộ đối soát lại khi có mạng.

---

## 6. Kịch bản trình bày Demo (3–5 phút) & Câu hỏi cô hay hỏi

### 6.1. Luồng Demo thực tế theo trình tự ấn tượng nhất
1. **Demo tầng Frontend → Backend (Handshake + JWT + Cache):**
   - Mở Postman gọi thử API không có header `X-App-RSA-Payload` (hoặc copy lại header cũ sau 60s) → Server trả `403 Forbidden` do `HandshakeFilter` chặn.
   - Đăng nhập trên App Flutter → giải thích app mã hóa `timestamp` bằng RSA-2048 Public Key và lưu SQLite Cache mã hóa bằng AES-256-CTR (khóa dẫn xuất từ JWT trong RAM).
2. **Demo tầng Backend → Database (AES-256-GCM + Chữ ký số RSA-2048):**
   - Mở pgAdmin xem bảng `users`, `smart_cards`, `smart_card_keys` → cô thấy ngay `email`, `full_name`, `phone_number`, `identity_number`, `server_private_key` đều là chuỗi Base64 đã mã hóa AES-256-GCM, kèm cột `chu_ky` RSA-2048.
   - **Thử sửa trực tiếp** 1 cột trong pgAdmin (ví dụ đổi `role` từ `TENANT` thành `ADMIN` hoặc sửa `full_name`) → đăng nhập lại hoặc gọi API quét chữ ký → Server phát hiện sai chữ ký số và **chặn đăng nhập / báo cảnh báo ngay**.
3. **Demo tầng Java Card (RSA 2 chiều + AES-128 trên chip + PIN + Ví):**
   - Cắm thẻ trắng → Cấp thẻ: server sinh cặp RSA-1024 riêng, lưu DB (mã hóa AES-256-GCM), nạp Public Key + ID thẻ vào chip, sinh PIN ngẫu nhiên 6 số (chỉ hiện 1 lần, DB lưu BCrypt), ghi thông tin + ảnh mã hóa AES-128-CBC lên chip.
   - Nhập sai PIN 5 lần → chip khóa cứng (`0x6983`), dù rút thẻ hay tắt mở lại vẫn bị khóa.
   - Quẹt mở cổng/tủ đồ (Challenge-Response RSA) và Nạp/Thanh toán ví (OTP 6 số + PIN + lệnh server ký RSA + biên lai chip ký RSA trả về đối soát).

### 6.2. Bộ câu hỏi phản biện thường gặp (Q&A)

1. **Hỏi: Tại sao `email` dùng AES-256-GCM cố định (Deterministic) còn `phoneNumber`, `CCCD` dùng IV ngẫu nhiên?**
   - *Đáp:* Vì khi đăng nhập hệ thống cần truy vấn `WHERE email = ?` và kiểm tra trùng email (`UNIQUE`). Nếu dùng IV ngẫu nhiên thì mỗi lần mã hóa cùng 1 email sẽ ra chuỗi khác nhau, không thể tìm kiếm trong SQL. Bằng cách tính `IV = HMAC-SHA256(ivKey, email)[0..12]`, email trong DB vẫn bị mã hóa hoàn toàn mà Hibernate vẫn tìm kiếm chính xác được. Các cột không cần tìm trực tiếp thì dùng IV ngẫu nhiên 12 byte để bảo mật tối đa.

2. **Hỏi: Đã mã hóa AES-256-GCM (có Tag chống sửa) rồi, tại sao Backend còn cần thêm Chữ ký số RSA-2048 cho từng dòng DB?**
   - *Đáp:* Vì 2 lý do: (1) Một số cột không mã hóa AES để query/phân quyền nhanh như `role`, `status`, `password` (BCrypt), `expiry_date` — nếu không ký số, kẻ có quyền DB có thể tự nâng `role = 'ADMIN'` hoặc thay chuỗi BCrypt mật khẩu khác vào. (2) Khóa ký `ky_du_lieu_private.enc` nằm ngoài DB (và được mã hóa), đảm bảo ngay cả DBA cũng không thể tự sửa rồi tính lại chữ ký hợp lệ.

3. **Hỏi: Tại sao trên chip Java Card dùng RSA-1024 và AES-128-CBC, trong khi Backend dùng RSA-2048 và AES-256-GCM?**
   - *Đáp:* Vì giới hạn phần cứng và chuẩn API của chip Java Card (RAM/EEPROM cực nhỏ, tốc độ tính toán hạn chế, nhiều thẻ/SDK Java Card 3.0.x hỗ trợ chuẩn và nhanh ở mức `LENGTH_RSA_1024` và `ALG_AES_BLOCK_128_CBC_NOPAD`, không có sẵn AES-GCM). Bù lại, chip bổ sung thêm `SHA-256` để kiểm tra toàn vẹn dữ liệu thay cho GCM Tag, và mỗi thẻ có 1 khóa AES + 2 cặp RSA hoàn toàn độc lập.

4. **Hỏi: Nếu kẻ tấn công chiếm được máy tính chạy Card Bridge hoặc Máy quét thẻ thì có tự nạp tiền hay sửa thông tin trên thẻ được không?**
   - *Đáp:* **Không.** Bridge và Máy quét không giữ Private Key của server cũng như khóa AES của chip. Mọi lệnh nạp tiền, trừ tiền hay mở phiên Admin đều bắt buộc có chữ ký `SHA256withRSA` của server ký trên `nonce 16 byte` dùng 1 lần do chip vừa phát ra. Thậm chí nếu lấy lệnh đã ký hợp lệ gửi lại lần 2 thì chip đã hủy nonce nên từ chối (`0x6A88`).

5. **Hỏi: Nếu điện thoại bị đánh cắp hoặc bị trích xuất file `qlpt_local.db` (SQLite) thì có đọc được SĐT, CCCD, Email không?**
   - *Đáp:* **Không.** Mọi response có chứa trường nhạy cảm đều được mã hóa bằng **AES-256-CTR** với IV ngẫu nhiên trước khi ghi xuống SQLite, và khóa AES (`SHA-256("qlpt-localdb-v1|" + JWT)`) chỉ tồn tại trong RAM của phiên đăng nhập hiện tại. Ngoài ra cột `owner` cũng là mã băm `SHA-256`, còn các API cực nhạy cảm (thẻ, OTP, ví) không lưu xuống cache đĩa.

6. **Hỏi: Làm sao đảm bảo đầu đọc không bỏ qua bước nhập PIN khi mở cửa hoặc thanh toán?**
   - *Đáp:* Việc kiểm tra PIN diễn ra **ngay bên trong chip (`OwnerPIN`)**, không phải ở app hay máy quét. Nếu chưa gọi `INS_VERIFY_PIN` thành công thì chip từ chối thực hiện `INS_AUTH_DOOR` và `INS_PAY_OFFLINE` (`0x6986`). Hơn nữa sau mỗi lệnh thành công, chip gọi `maPin.consume()` xóa ngay trạng thái xác thực nên 1 lần nhập PIN chỉ dùng được 1 lần.

7. **Hỏi: Khi mất kết nối tới Server (Offline), làm sao máy quẹt kiểm tra mã cửa mà không bị lộ mã cửa gốc trên máy quẹt?**
   - *Đáp:* Server không bao giờ gửi mã cửa gốc cho máy quẹt mà chỉ gửi bản băm **PBKDF2-HMAC-SHA256** (salt 16 byte, 120.000 vòng lặp). Khi người thuê nhập mã cửa lúc offline, máy quẹt tự băm lại bằng `Rfc2898DeriveBytes` và so sánh thời gian hằng (`FixedTimeEquals`). Đồng thời thẻ đã bị khóa trước đó đã được ghi trạng thái `STATE_LOCKED` thẳng vào EEPROM chip nên vẫn không thể mở cửa ngay cả khi mất mạng.

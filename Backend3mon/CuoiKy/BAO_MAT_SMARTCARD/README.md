# BẢO MẬT THẺ THÔNG MINH (Java Card) – TÀI LIỆU TRÌNH BÀY

> Mở file này trong VS Code / IntelliJ (Ctrl+Shift+V để xem dạng preview) → **bấm vào link là nhảy thẳng tới dòng code**.
> Toàn bộ code bảo mật nằm ở 2 thư mục:
> - Chip: [`JavaCard/.../applet/`](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/applet/) – mỗi chức năng 1 file (OOP)
> - Server: **toàn bộ chức năng + bảo mật thẻ gom trong 1 thư mục** (Entity / Repository vẫn ở chỗ cũ `Enity/`, `Repository/`) [`BackEnd/.../TheThongMinh/`](../BackEnd/src/main/java/com/example/QLPT/TheThongMinh/) – xem bảng dưới
>
> | Thư mục con | Chứa gì |
> |---|---|
> | [`BaoMat/`](../BackEnd/src/main/java/com/example/QLPT/TheThongMinh/BaoMat/) | **Lõi bảo mật**: `CardCrypto` (ký lệnh RSA, kiểm biên lai), `CardKeyStore` (khóa riêng từng thẻ), `CardSecureChannel` (nonce → ký → gửi), `CardGatewaySigner` + `CardGatewayAuthFilter` (HMAC server ↔ bridge) |
> | [`KetNoiThe/`](../BackEnd/src/main/java/com/example/QLPT/TheThongMinh/KetNoiThe/) | `CardBridgeClient` – gọi xuống đầu đọc thẻ (bridge :8088) |
> | [`ChuTro/`](../BackEnd/src/main/java/com/example/QLPT/TheThongMinh/ChuTro/) | Chủ trọ: cấp thẻ, sửa thông tin/ảnh, đọc chip, khóa/mở PIN, thu hồi (`SmartCardService`) |
> | [`NguoiThue/`](../BackEnd/src/main/java/com/example/QLPT/TheThongMinh/NguoiThue/) | Người thuê: xem thẻ, đổi PIN, xem OTP, lịch sử (`MyCardService`) |
> | [`QuetThe_ViTien/`](../BackEnd/src/main/java/com/example/QLPT/TheThongMinh/QuetThe_ViTien/) | Quẹt thẻ ra vào/tủ/mượn trả (`CardGatewayService`), nạp/thanh toán (`CardWalletService`), OTP (`CardOtpService`) |
> | [`Kiosk/`](../BackEnd/src/main/java/com/example/QLPT/TheThongMinh/Kiosk/) | Trạm đầu đọc đặt ở cổng |

---

## 1. Tóm tắt 30 giây

**Mỗi thẻ hoàn toàn độc lập, dùng 2 cặp khóa RSA riêng:**

| Khóa | Ai giữ private key | Ai giữ public key | Dùng để |
|---|---|---|---|
| **Khóa THẺ** (sinh trên chip) | Chỉ chip, **không bao giờ ra ngoài** | Server (bảng `smart_cards`) | Thẻ chứng minh "tôi là thẻ thật": ký challenge ra vào, ký biên lai ví |
| **Khóa SERVER riêng của thẻ** (mỗi thẻ 1 cặp) | Server (bảng `smart_card_keys`, mã hóa AES-256-GCM) | Chip (nạp 1 lần lúc cấp thẻ) | Chip chỉ làm theo lệnh do server ký: ghi thông tin, nạp/trừ tiền, mở khóa PIN |

→ Lộ khóa của 1 thẻ **không ảnh hưởng thẻ khác**. Bản cũ dùng **1 khóa AES-MAC chung, viết cứng trong code** cho mọi thẻ (lộ 1 thẻ = lộ cả hệ thống). Bản mới đã bỏ hẳn khóa này.

**Chống phát lại:** mỗi lệnh server phải ký kèm **nonce 16 byte do chip sinh, dùng 1 lần**. Gửi lại lệnh cũ thì chip từ chối.

---

## 2. Sơ đồ

```
                     ┌──────────────── SERVER (Spring Boot) ────────────────┐
                     │  smart_card_keys : privKey_SERVER[thẻ]  (AES-256-GCM)  │
                     │  smart_cards     : pubKey_THẺ                          │
                     └───────▲─────────────────────────────┬────────────────┘
       chữ ký THẺ (biên lai,  │                             │  lệnh + chữ ký SERVER
       challenge ra vào)      │      HMAC-SHA256 2 chiều    │  trên (nonce || INS || dữ liệu)
                     ┌───────┴─────────────────────────────▼────────────────┐
                     │  Card Bridge / đầu đọc  – KHÔNG giữ khóa nào,          │
                     │  chỉ chuyển APDU => bị chiếm quyền cũng không giả lệnh │
                     └───────▲─────────────────────────────┬────────────────┘
                             │            APDU             │
                     ┌───────┴─────────────────────────────▼────────────────┐
                     │  CHIP:  privKey_THẺ   pubKey_SERVER[thẻ]   khóa AES dữ liệu (ngẫu nhiên) │
                     │         PIN (SHA-256, sai 5 lần khóa)   nonce 1 lần   txCounter          │
                     └──────────────────────────────────────────────────────┘
```

Lệnh có chữ ký server đi 3 bước ([`CardSecureChannel.sign`](../BackEnd/src/main/java/com/example/QLPT/TheThongMinh/BaoMat/CardSecureChannel.java#L88)):
1. Bridge xin nonce từ chip ([`BaoMat.getChallenge`](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/applet/BaoMat.java#L82))
2. Server ký `SHA256withRSA(nonce ‖ INS ‖ payload)` bằng private key **riêng của thẻ** ([`CardCrypto.signCommand`](../BackEnd/src/main/java/com/example/QLPT/TheThongMinh/BaoMat/CardCrypto.java#L79))
3. Chip kiểm chữ ký bằng public key server rồi **hủy nonce** ([`BaoMat.verifyServerCommand`](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/applet/BaoMat.java#L110))

---

## 3. Cấu trúc code trên chip (OOP)

[`ChucNang`](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/applet/ChucNang.java) là lớp cha trừu tượng. Mỗi chức năng là 1 lớp con, **tự nhận lệnh INS của mình và tự kiểm quyền**.
[`MainApplet.process`](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/applet/MainApplet.java#L39) chỉ chuyển APDU lần lượt cho từng chức năng.

```
ChucNang (abstract)
 ├── BaoMat        khóa RSA thẻ, public key server, nonce, phiên Admin
 ├── MaPin         xác thực PIN, sai 5 lần khóa, đổi PIN
 ├── ThongTinThue  họ tên, ngày sinh, ngày ĐK, hạn SD, phòng, ảnh (AES-CBC khóa riêng + SHA-256 chống sửa)
 ├── RaVaoRSA      ra vào cổng / tủ bưu kiện / mượn trả vật dụng
 └── ThanhToan     nạp tiền / thanh toán + biên lai thẻ ký
```

| Yêu cầu đề bài | Lớp trên chip | Cần gì | Phía server |
|---|---|---|---|
| **PIN** (ngẫu nhiên lúc cấp, đổi được, sai 5 lần khóa) | [`MaPin.verify`](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/applet/MaPin.java#L66), [`change`](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/applet/MaPin.java#L78) | PIN cũ | Mở khóa PIN chỉ bằng lệnh có chữ ký server |
| **Thông tin người thuê + ảnh** | [`ThongTinThue`](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/applet/ThongTinThue.java#L39) | Ghi: phiên Admin (chữ ký server). Đọc: PIN | [`SmartCardService.doIssue`](../BackEnd/src/main/java/com/example/QLPT/TheThongMinh/ChuTro/SmartCardService.java#L128) |
| **Ra vào / tủ đồ / mượn trả** | [`RaVaoRSA.authDoor`](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/applet/RaVaoRSA.java#L44) | PIN **kiểm trên chip**, 1 PIN = 1 lần ký | [`CardGatewayService.verify`](../BackEnd/src/main/java/com/example/QLPT/TheThongMinh/QuetThe_ViTien/CardGatewayService.java#L61) |
| **Nạp tiền** | [`ThanhToan.credit`](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/applet/ThanhToan.java#L59) | OTP (server, gửi về app người thuê) + chữ ký server + nonce (chip). **Không cần PIN**: nạp chỉ cộng tiền | [`CardWalletService.executeViaBridge`](../BackEnd/src/main/java/com/example/QLPT/TheThongMinh/QuetThe_ViTien/CardWalletService.java#L60) |
| **Thanh toán** | [`ThanhToan.debit`](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/applet/ThanhToan.java#L72) | OTP + PIN + chữ ký server | như trên |

---

### PIN thẻ: cấp, đổi, quên

| Việc | Cách làm | Code |
|---|---|---|
| **Cấp thẻ** | Server sinh PIN 6 số ngẫu nhiên (SecureRandom), gửi xuống chip trong lệnh `RESET_PIN` **có chữ ký server** (PIN mới nằm trong phần được ký). PIN mặc định lúc sản xuất (`2703`) hết tác dụng. App chủ trọ hiện PIN **1 lần**; DB chỉ lưu **BCrypt của PIN ban đầu** (`initial_pin_hash`) | [`CardPinService.assignRandomPin`](../BackEnd/src/main/java/com/example/QLPT/TheThongMinh/PinThe/CardPinService.java) · [`MaPin` INS_RESET_PIN](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/applet/MaPin.java) |
| **Đổi PIN** | Người thuê đổi ở máy quẹt / app: chip tự kiểm PIN cũ | `MaPin.change` |
| **Quên PIN – tự đặt lại** (nút "Quên PIN?" ở máy quẹt) | Đủ 4 lớp: thẻ thật trong máy + PIN ban đầu (so BCrypt) + số CCCD + ngày sinh → PIN mới. Không báo sai lớp nào. Sai 5 lần → khóa tự đặt lại (`pin_reset_failures`) | `CardPinService.selfReset` · `POST /api/card-gateway/terminal/pin/forgot` |
| **Nhờ chủ trọ đặt lại** | Chủ trọ bấm "Đặt lại PIN" → server gửi **mã 6 số về app người thuê** → người thuê đọc mã → chủ trọ nhập → PIN ngẫu nhiên mới ghi xuống chip, hiện 1 lần (BCrypt mới, mở lại tự đặt lại). Sai mã 5 lần / quá 5 phút → mã hủy. Người thuê bấm "Không phải tôi" để hủy | `POST /api/landlady/cards/{id}/pin/reset/request` → `/confirm` |
| **Thẻ bị khóa PIN** (sai 5 lần) | Chủ trọ **không** còn nút mở khóa tự do. Chỉ mở được qua "Đặt lại PIN" (cần mã từ app người thuê) hoặc người thuê tự đặt lại ở máy quẹt | — |

### Phân quyền: chủ trọ chỉ được "cấp mã", mọi việc khác do người thuê

| Việc | Chủ trọ (app Flutter) | Người thuê |
|---|---|---|
| Mở cổng, mở tủ bưu kiện, mượn/trả đồ | ✘ Không có API (`/swipe` đã bỏ) | ✔ Máy quẹt: thẻ + PIN |
| Thanh toán, xem số dư | ✘ Không có API (`/debit`, `/balance` đã bỏ; xin mã DEBIT bị chặn) | ✔ Máy quẹt: nhập lại PIN, có OTP nếu bật |
| Nạp tiền | ✔ Chỉ khi có **OTP server gửi về app người thuê** (không cần PIN) | ✔ Máy quẹt (luôn cần OTP) |
| Đặt lại PIN | ✔ Chỉ khi người thuê đọc **mã từ app** | ✔ Tự đặt lại 4 lớp ở máy quẹt |
| Khóa / mở khóa thẻ | ✔ Không cần PIN (chỉ xác nhận). "Mở khóa" chỉ bấm được khi thẻ đang khóa | — |
| Xem thông tin người thuê, sửa thông tin, đổi ảnh, ghi hồ sơ xuống thẻ | ✔ Chỉ khi **người thuê nhập PIN** (Đọc chip). Bình thường API chủ trọ **chỉ trả họ tên + UID** | — |
| Đặt / đổi **mã chung nhà trọ** | ✔ `PUT /api/landlady/door-code` (cây quẹt chỉ nhận bản băm PBKDF2; chủ trọ xem lại mã qua bản AES-256-GCM) | Khi cây quẹt MẤT server: nhập mã chung trước khi mở cổng / tủ / mượn trả (có server thì không cần) |
| Thu hồi thẻ | ✔ Không cần PIN (người thuê mất thẻ / chuyển đi) | — |
| Đăng ký tủ bưu kiện, giao tủ cho người thuê | ✔ `/api/landlady/lockers` | Xem tủ của mình trong app |

- Sửa hồ sơ người dùng (tên, ngày sinh, ảnh) **không** tự ghi chip nữa: thẻ chuyển sang "chờ ghi" (`chip_sync_pending`), chủ trọ bấm "Ghi lại xuống thẻ" khi người thuê có mặt nhập PIN.
- **Mở cổng**: "vào cổng / ra cổng" gộp thành 1 chức năng `GATE_OPEN`.
- **Tủ bưu kiện**: chủ trọ đăng ký tủ (số tủ duy nhất trong khu) và giao cho người thuê đang có hợp đồng. Bấm "Mở tủ" thì server tự tra tủ của chủ thẻ, chỉ mở **đúng tủ đó**. Chưa được giao tủ thì bị từ chối. Kiosk cũng áp dụng như vậy.
- **OTP khi thanh toán**: người thuê bật/tắt trong app (Thẻ của tôi → "Yêu cầu mã OTP khi thanh toán", `PUT /api/tenant/card/settings`). Bật: OTP + nhập lại PIN. Tắt: chỉ nhập lại PIN. Nạp tiền thì luôn cần OTP.

## 4. Các lớp bảo mật (đề phòng câu hỏi "chống được gì?")

| # | Tấn công | Biện pháp | Code |
|---|---|---|---|
| 1 | **Làm thẻ giả / sao chép thẻ** | Challenge–response RSA: thẻ phải ký challenge ngẫu nhiên bằng private key nằm trong chip. Server kiểm bằng public key **đã lưu lúc cấp**, không tin khóa thẻ tự khai | [`RaVaoRSA.authDoor`](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/applet/RaVaoRSA.java#L44) · [`CardCrypto.verifyRsa`](../BackEnd/src/main/java/com/example/QLPT/TheThongMinh/BaoMat/CardCrypto.java#L105) |
| 2 | **Tự nạp tiền vào thẻ** (đầu đọc giả, bridge bị chiếm) | Chip chỉ cộng tiền khi có **chữ ký server** (server chỉ ký sau khi người thuê xác nhận OTP) + nonce 1 lần. Bridge không có khóa. Số dư nằm trong chip, server không sửa được | [`ThanhToan.credit`](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/applet/ThanhToan.java#L59) |
| 3 | **Phát lại lệnh nạp cũ** (replay) | Nonce do chip sinh, dùng 1 lần, hủy ngay cả khi chữ ký sai | [`BaoMat.verifyServerCommand`](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/applet/BaoMat.java#L113) |
| 4 | **Dùng lệnh của thẻ A cho thẻ B** | Mỗi thẻ 1 cặp khóa server riêng nên chữ ký cho A không đúng với B | [`CardKeyStore.getOrCreate`](../BackEnd/src/main/java/com/example/QLPT/TheThongMinh/BaoMat/CardKeyStore.java#L32) |
| 5 | **Đổi lệnh NẠP thành TRỪ** (hoặc ngược lại) | Mã lệnh INS nằm trong dữ liệu được ký | [`CardCrypto.signCommand`](../BackEnd/src/main/java/com/example/QLPT/TheThongMinh/BaoMat/CardCrypto.java#L79) |
| 6 | **Sửa số dư trên đường về** | Biên lai do chip ký: `nonce ‖ INS ‖ số tiền ‖ số dư ‖ txCounter`. Sai chữ ký thì server không cập nhật số dư và hiện cảnh báo | [`ThanhToan.sendReceipt`](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/applet/ThanhToan.java#L81) · [`CardWalletService`](../BackEnd/src/main/java/com/example/QLPT/TheThongMinh/QuetThe_ViTien/CardWalletService.java#L123) |
| 7 | **Mất / chèn giao dịch** | `txCounter` trong chip chỉ tăng, lưu kèm mỗi giao dịch (`chip_tx_counter`) để đối soát | [`ThanhToan`](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/applet/ThanhToan.java#L72) |
| 8 | **Dò PIN** | OwnerPIN trừ lượt **trước** khi so sánh (rút thẻ giữa chừng không né được). Sai 5 lần thì khóa cứng, chỉ server mở được | [`MaPin.verify`](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/applet/MaPin.java#L66) |
| 9 | **Đầu đọc bỏ qua bước nhập PIN** | PIN kiểm **trên chip**: chưa nhập PIN thì chip không ký cửa / không trừ tiền. Mỗi lần nhập PIN chỉ dùng cho 1 thao tác | [`MaPin.consume`](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/applet/MaPin.java#L96) |
| 10 | **Đọc trộm bộ nhớ thẻ** | Họ tên, ngày sinh, ngày ĐK, hạn SD, phòng **và ảnh** đều mã hóa AES-128-CBC bằng khóa **sinh ngẫu nhiên trên từng chip**, không có lệnh nào xuất khóa. IV ngẫu nhiên mỗi lần ghi (cùng nội dung → bản mã khác). PIN lưu dạng SHA-256 | [`ThongTinThue`](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/applet/ThongTinThue.java#L39) |
| 10b | **Sửa thông tin / ảnh trên thẻ** | (1) Ghi chỉ trong phiên Admin mở bằng chữ ký RSA của server riêng thẻ đó – người thuê có PIN, đầu đọc, bridge, server thẻ khác đều **không ghi được**. (2) Chip lưu SHA-256 thông tin lúc ghi, mỗi lần đọc giải mã xong phải khớp; sửa trộm bộ nhớ → chip báo `6581`, không trả dữ liệu sai. (3) Server lưu SHA-256 ảnh đã ghi (`chip_photo_hash`), mỗi lần đọc chip so lại → `photoMatchesServer` | [`ThongTinThue.getInfo`](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/applet/ThongTinThue.java#L98) · [`SmartCardService.readCard`](../BackEnd/src/main/java/com/example/QLPT/TheThongMinh/ChuTro/SmartCardService.java#L258) |
| 11 | **Ghi đè khóa server của thẻ đã cấp** | Nạp khóa server chỉ được 1 lần khi thẻ còn TRẮNG. Thẻ đã cấp thì chip từ chối (`6A81`) | [`BaoMat.setServerKey`](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/applet/BaoMat.java#L92) |
| 12 | **Lộ database** | Private key server của thẻ lưu dạng mã hóa AES-256-GCM | [`SmartCardKey`](../BackEnd/src/main/java/com/example/QLPT/Enity/SmartCardKey.java#L35) |
| 13 | **Giả server gọi bridge / giả bridge gọi server** | HMAC-SHA256 2 chiều, timestamp ±60s, chữ ký dùng 1 lần | [`CardGatewaySigner`](../BackEnd/src/main/java/com/example/QLPT/TheThongMinh/BaoMat/CardGatewaySigner.java#L59) |
| 14 | **Nhân viên/chủ trọ tự trừ tiền người thuê** | OTP 6 số gửi về điện thoại người thuê, hạn 5 phút, sai 5 lần hủy, gắn với thẻ + loại + số tiền | [`CardOtpService.checkCode`](../BackEnd/src/main/java/com/example/QLPT/TheThongMinh/QuetThe_ViTien/CardOtpService.java#L270) |
| 15 | **Thẻ hết hạn / bị khóa / người đã trả phòng** | Mỗi lần quẹt, server kiểm trạng thái + hạn + hợp đồng còn hiệu lực, và ghi nhật ký mọi lần quẹt | [`CardGatewayService.checkCard`](../BackEnd/src/main/java/com/example/QLPT/TheThongMinh/QuetThe_ViTien/CardGatewayService.java#L135) |

---

## 5. Vòng đời thẻ & cấp nhiều thẻ

```
 [TRẮNG] ──(cấp thẻ: server sinh cặp khóa riêng → LƯU DB → nạp public key vào chip)──► [ĐÃ CÁ NHÂN HÓA]
                                                                                        │
                       thu hồi rồi cấp lại cùng thẻ: dùng lại đúng cặp khóa trong DB ◄──┘
```

- [`CardSecureChannel.personalize`](../BackEnd/src/main/java/com/example/QLPT/TheThongMinh/BaoMat/CardSecureChannel.java#L46): khóa được **lưu DB trong giao dịch riêng TRƯỚC khi nạp vào chip**. Nhờ vậy nếu cấp thẻ lỗi giữa chừng (mất ảnh, mất kết nối…) thì bấm cấp lại vẫn được, thẻ không bị "kẹt".
- **Thẻ là THẺ CỨNG, đầu đọc nằm trong CÂY QUẸT**: server không tự sinh thẻ, không tự "đặt" thẻ vào đầu đọc. Muốn cấp thẻ thì phải cắm 1 thẻ TRẮNG vào cây. Khe trống hoặc thẻ đã có chủ → báo lỗi rõ ([`usableCardInReader`](../BackEnd/src/main/java/com/example/QLPT/TheThongMinh/ChuTro/SmartCardService.java)). Chủ trọ không có API tạo thẻ / đặt thẻ vào đầu đọc.
- Mọi thao tác chip được xếp hàng qua 1 khóa ([`exclusive`](../BackEnd/src/main/java/com/example/QLPT/TheThongMinh/BaoMat/CardSecureChannel.java#L33)), nên 2 request song song không xin nonce chồng lên nhau.
- **Mỗi thẻ 1 file riêng** (`the/chip/TEN.the`, [`KhoThe`](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/main/KhoThe.java)): sau **mỗi lệnh** gửi xuống chip, đầu đọc ghi bộ nhớ bền của đúng thẻ đó ra file, giống EEPROM của chip thật. File gồm: khóa RSA của thẻ, public key server riêng của thẻ, SHA-256 của PIN + số lần thử còn lại, khóa AES + thông tin/ảnh đã mã hóa, số dư, bộ đếm giao dịch. Dữ liệu tạm trong RAM (nonce, phiên PIN) thì không lưu, giống thẻ thật mất điện. Tắt/mở đầu đọc hay cửa sổ thẻ thì thẻ vẫn còn nguyên, kể cả số lần nhập sai PIN.
- **Cửa sổ thẻ cứng** ([`TheCung`](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/main/TheCung.java)): chỉ có **Cắm vào cây** / **Rút thẻ ra**, không gọi server. Khe đang có thẻ khác thì phải rút thẻ đó ra trước.
- **Màn tạo thẻ** ([`TaoTheGui`](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/main/TaoTheGui.java), `the\tao_the.bat`): nhập tên → sinh thẻ trắng mới (chip tự sinh cặp khóa RSA riêng) + file `the\TEN_UID.bat` (vd `the_1_186210191C96CA27.bat`) để mở đúng thẻ đó.

---

## 6. Kịch bản demo (≈5 phút)

1. `chay_server.bat` → `chay_may_quet.bat` (tự bật đầu đọc của cây) → `chay_web.bat`.
2. **Cấp thẻ**: mở `the\the_1_186210191C96CA27.bat` → **Cắm vào cây** (máy quẹt báo "Thẻ TRẮNG") → chủ trọ bấm **Cấp thẻ** trên app → máy quẹt tự nhận và hỏi PIN. Rút the_1, mở `the\the_2_B92CECEDA52CE7B3.bat` cắm vào, cấp cho phòng B. Trong DB `smart_card_keys` có **2 khóa khác nhau**. Tắt hết rồi mở lại `the\the_1_186210191C96CA27.bat` → thẻ vẫn còn, cắm vào là dùng tiếp.
3. **Máy quẹt + màn giả lập** (`chay_may_quet.bat` mở cả 2 cửa sổ): cắm thẻ, nhập PIN, bấm **Mở cổng** → cổng trên màn giả lập trượt mở. Bấm **Mở tủ bưu kiện** → đúng tủ của người đó bật mở (chủ trọ đăng ký và giao tủ trước ở app → Thẻ thông minh → 📫). Mượn/trả đồ → cửa kho cuốn lên, ghi vào sổ kho.
4. **Nạp tiền** (app chủ trọ hoặc máy quẹt `chay_may_quet.bat`): gửi OTP → người thuê đọc mã trong app → nhập OTP + PIN thẻ → chip nạp. Giao dịch hiển thị "chữ ký chip hợp lệ".
5. **Thanh toán** (chỉ ở máy quẹt): OTP + nhập lại PIN. Người thuê tắt OTP trong app → chỉ cần nhập lại PIN.
6. Chủ trọ khóa thẻ / sửa thông tin → app hỏi **PIN người thuê**. Không có PIN thì không làm được.
7. **Quên PIN**: ở máy quẹt bấm "Quên PIN?" → nhập PIN ban đầu + CCCD + ngày sinh → PIN mới. Hoặc chủ trọ bấm **Đặt lại PIN** → người thuê đọc mã trong app → PIN ngẫu nhiên mới.
7. Chạy test bảo mật để chứng minh chống giả/phát lại (mục 8).

### Câu hỏi hay gặp
- **Sao không dùng 1 khóa chung cho dễ?** Vì lộ 1 thẻ là lộ tất cả. Mỗi thẻ 1 khóa thì thiệt hại chỉ giới hạn trong 1 thẻ.
- **Private key của thẻ nằm đâu?** Sinh trên chip (`genKeyPair`, [BaoMat dòng 42](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/applet/BaoMat.java#L42)), không có lệnh APDU nào đọc ra được.
- **Bridge bị hack thì sao?** Bridge chỉ chuyển APDU, không có khóa, nên không tạo được lệnh nạp tiền, không sửa được biên lai. Nhiều nhất là từ chối phục vụ.
- **Sao thanh toán vừa OTP vừa PIN?** OTP chứng minh người thuê đồng ý (điện thoại), PIN chứng minh đang cầm thẻ: 2 yếu tố. **Nạp tiền chỉ cần OTP** vì nạp chỉ cộng tiền, không gây thiệt hại cho chủ thẻ.
- **Ai cũng nạp được khóa server vào thẻ trắng?** Đúng, việc này làm 1 lần tại văn phòng lúc phát thẻ. Thẻ thật dùng GlobalPlatform Secure Channel + khóa vận chuyển của nhà sản xuất (xem mục 7).

---

## 7. Giới hạn (nói trước để chủ động)

| Điểm | Lý do chọn | Thực tế nên làm |
|---|---|---|
| RSA-1024 | Chữ ký 128B vừa 1 APDU ngắn (≤255B), chip ký nhanh | RSA-2048 / ECC P-256 + extended APDU |
| Thẻ cấp trước bản này vẫn dùng PIN `2703` | Thẻ cũ | Chủ trọ bấm "Đặt lại PIN" cho từng thẻ cũ |
| Nạp khóa server khi thẻ trắng (tin lần đầu) | Môi trường văn phòng phát thẻ | GlobalPlatform SCP03 |
| API `/api/kiosk/**` không cần đăng nhập (chỉ cần handshake) | Trạm kiosk đặt ở cổng, không có người đăng nhập; mọi thao tác nhạy cảm vẫn cần PIN, ví cần thêm OTP | Cấp cho kiosk tài khoản thiết bị riêng (JWT/HMAC thiết bị) |
| File thẻ `the/chip/*.the` không chống được người sao chép file | Thẻ giả lập lưu bộ nhớ chip ra file; chip thật có EEPROM chống đọc trộm | Dùng thẻ Java Card thật |
| Số dư tối đa 30.000 | Chip dùng kiểu `short` (Java Card không bắt buộc `int`) | Ghép 2 short / dùng `int` nếu chip hỗ trợ |

---

## 8. Kiểm thử

| Phần | Lệnh | Kết quả |
|---|---|---|
| **Toàn hệ thống** (app → backend → bridge → chip): cả 5 chức năng + bảo mật | `mvnw test -Dtest=CardSystemE2ETest -De2e=true` (cần chạy backend + bridge trước) | **231/231** – [CardSystemE2ETest](../BackEnd/src/test/java/com/example/QLPT/TheThongMinh/CardSystemE2ETest.java) |
| Applet + bridge (chip jCardSim, test đóng vai server) | `gradlew :applet:test` | 13/13 – [CardSecurityTest](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/test/java/main/CardSecurityTest.java) |
| Backend: toàn bộ test (thẻ + phòng, hóa đơn, thanh toán…) | `mvnw test` | 48/48 (+1 test toàn hệ thống chỉ chạy khi bật cờ `-De2e=true`) |

Test toàn hệ thống **tự tạo dữ liệu riêng** (1 chủ trọ, 3 phòng `E2E-10x`, 3 người thuê `*@e2e.test`) và **tự xóa sau khi chạy**, nên không đụng dữ liệu thật. Lệnh `mvnw test` bình thường sẽ bỏ qua test này. Lưu ý: đăng nhập bị giới hạn 5 lần/phút, nên hai lần chạy cần cách nhau 1 phút.

**Chạy bằng 3 file trong thư mục này** (bật PostgreSQL trước):

| Thứ tự | File | Làm gì |
|---|---|---|
| 1 | [`chay_server.bat`](chay_server.bat) | Server Spring Boot :8080 (JDK 21). Chờ dòng `Started QlptApplication` |
| 2 | [`the\the_1_186210191C96CA27.bat`](the/the_1_186210191C96CA27.bat), [`the_2_B92CECEDA52CE7B3.bat`](the/the_2_B92CECEDA52CE7B3.bat), [`the_3_F09BC1219068BBD7.bat`](the/the_3_F09BC1219068BBD7.bat) | **3 thẻ cứng làm sẵn** để test (thẻ trắng). Mở thẻ → **Cắm vào cây** / **Rút thẻ ra** |
| — | [`the\tao_the.bat`](the/tao_the.bat) | **Màn tạo thẻ**: nhập tên → tạo thẻ trắng mới + file `the\TEN_UID.bat` chạy thẻ đó. Danh sách thẻ, nháy đúp để mở |

**Thư mục [`the\`](the)** – mọi thứ về thẻ:
- `the_N_<UID>.bat` (tên thẻ + mã thẻ), `tao_the.bat`: mở thẻ / tạo thẻ.
- `chip\TEN.the`: bộ nhớ chip của từng thẻ (1 file = 1 thẻ). Xóa file = vứt thẻ.
- `he_thong\`: file dùng chung, không cần mở – `dau_doc.bat` (đầu đọc của cây :8088, `chay_may_quet.bat` tự bật), `mo_the.bat`, `moi_truong.bat` (đường dẫn JDK 8).
| 4 | [`chay_may_quet.bat`](chay_may_quet.bat) | **Cây quẹt thẻ** (C# WinForms, dự án riêng [`../MayQuetThe`](../MayQuetThe/README.md)) + đầu đọc. Cửa sổ thẻ bấm **Cắm vào cây** → máy quẹt tự hiện thẻ + bàn phím PIN → PIN đúng mới hiện chức năng (hoặc "Quên PIN?"). Thẻ trắng thì máy chờ chủ trọ cấp xong rồi tự mở phiên. Bấm **Rút thẻ ra** là phiên kết thúc ngay; rút trên máy thì máy đẩy thẻ ra. 1 thẻ / 1 phiên |
| 5 | [`chay_web.bat`](chay_web.bat) | **App Flutter trên trình duyệt** (Chrome, không có thì Edge) tại http://localhost:5000, gọi server http://localhost:8080 |
| 3 | [`chay_test.bat`](chay_test.bat) | Chạy toàn bộ test. Nếu chưa bật 1 + 2 thì chỉ chạy phần applet + backend, bỏ qua phần toàn hệ thống |

**Các nhóm kiểm thử toàn hệ thống (157 mục):**

| # | Nhóm | Kiểm gì |
|---|---|---|
| 0 | Cổng vào | Thiếu handshake RSA → 403 · không JWT → chặn · người thuê gọi API chủ trọ → 403 · card-gateway không/sai HMAC → 401 · gọi thẳng bridge không HMAC → 401 |
| 1 | Cấp nhiều thẻ | 3 phòng liên tiếp không cắm tay · 3 UID khác nhau · thiếu ảnh → từ chối |
| 1b | Khóa riêng | 3 dòng `smart_card_keys`, 3 khóa server khác nhau, 3 khóa thẻ khác nhau · private key trong DB **không dùng được** (đã mã hóa) · không còn khóa MAC chung |
| 1c | Ảnh + thông tin độc lập | Ảnh trên mỗi chip giải mã ra JPEG đúng của người đó, SHA-256 khớp server · họ tên + phòng đúng người · 3 ảnh khác nhau · đổi ảnh thẻ 1 không ảnh hưởng thẻ 2 · người thuê chỉ thấy thẻ mình |
| 2 | Thông tin + ảnh | Đọc chip bằng PIN: họ tên, ngày sinh, ngày ĐK, hạn SD, phòng, ảnh, khớp server · sai PIN → còn 4 lần · sai thẻ trong đầu đọc → 409 · sửa họ tên → đọc lại đúng |
| 3 | Ra vào / tủ / mượn trả | 5 hành động mở bằng PIN · sai PIN → không mở · không PIN → từ chối · nhật ký đủ |
| 3b | Thẻ giả | Chữ ký RSA giả → không mở · dùng lại challenge → từ chối · bỏ qua PIN → từ chối |
| 4 | Nạp tiền | Có OTP nhưng **không PIN / sai PIN → chip từ chối** · không OTP / sai OTP / đổi số tiền / dùng lại OTP → chặn · người thuê khác không thấy mã · biên lai chip ký hợp lệ · vượt 30.000 → chip từ chối · lưu txCounter |
| 5 | Thanh toán | Thiếu PIN → chặn · sai PIN rồi nhập lại với **cùng OTP** → OK · không đủ số dư → chip từ chối · "Không phải tôi" → hủy |
| 6 | PIN | PIN ngẫu nhiên khác nhau mỗi thẻ, `2703` hết tác dụng, DB không chứa PIN · đổi PIN (sai PIN cũ / PIN chữ → từ chối) · sai 5 lần → khóa · chủ trọ mở khóa · đặt lại bằng mã gửi app (sai mã → từ chối, mã dùng 1 lần, người thuê khác không thấy) |
| 7 | Trạng thái | Thẻ LOCKED → không mở cửa, không gửi OTP · hợp đồng kết thúc → không mở cửa |
| 8 | Nhiều thẻ độc lập | Chuyển thẻ trong đầu đọc · số dư, thông tin mỗi thẻ riêng |
| 9 | Kiosk | Quét, đọc chip bằng PIN, mở tủ, thanh toán OTP+PIN · khai UID thẻ khác → không mở |
| 10 | Thu hồi / cấp lại | Thẻ thu hồi không kích hoạt lại, không mở cửa · cấp lại chính thẻ đó dùng **đúng khóa cũ** · đổi thẻ phòng → thẻ cũ tự thu hồi |
| 11 | Hồ sơ ↔ thẻ | Danh sách cấp thẻ báo thiếu ảnh/ngày sinh · cấp 1 chạm khi thiếu ảnh → từ chối · **sửa người dùng (tên, ngày sinh, ảnh) → server tự ghi lại xuống chip**, đọc chip ra đúng, ảnh khớp · **cấp thẻ 1 chạm** (chỉ gửi roomId) |
| 12 | Máy quẹt thẻ | Không ký / sai khóa HMAC → 401 · **gửi lại request cũ → 401** · cho thẻ vào, sai PIN còn 4 lần, đúng PIN đọc chip · 5 chức năng ra/vào/tủ/mượn/trả + nhật ký ghi đúng máy · chức năng lạ → từ chối · nạp: đúng OTP sai PIN / đúng PIN sai OTP → chặn, đủ 2 lớp → chip nạp · thanh toán · đổi PIN · **quên PIN**: sai CCCD / PIN ban đầu / ngày sinh → từ chối, đủ 3 lớp → PIN mới, sai 5 lần → khóa, chủ trọ đặt lại → dùng lại được · app (JWT) không gọi được API máy quẹt |

**Lỗi tìm ra khi test toàn hệ thống (đã sửa):** bridge đọc JSON bằng regex đệ quy, gặp ảnh thật (~6KB hex) thì bị `StackOverflowError`, treo không trả lời, server chờ tới timeout. Đã thay bằng bộ đọc duyệt tay ([`CardBridgeServer.getStr`](../../../JavaCard/JavaCard_Intelj/javacard-gradle-template-master/applet/src/main/java/main/CardBridgeServer.java#L133)) và luôn trả lỗi thay vì treo.

### Mã lỗi chip (SW)
`9000` OK · `63Cx` sai PIN còn x lần · `6983` PIN bị khóa · `6986` chưa nhập PIN · `6982` chữ ký server sai · `6A88` chưa xin nonce / nonce đã dùng · `6A81` sai trạng thái (thẻ trắng / đã cấp) · `6A84` vượt số dư tối đa · `6985` không đủ số dư.

### Làm sạch dữ liệu thẻ
`psql -U postgres -d qlpt_db -f BackEnd/maintenance/reset_smartcard.sql`, rồi xóa thư mục `BackEnd/storage/cards`. Dữ liệu thẻ cũ (2.835 thẻ, 424.950 lượt quẹt, 141.650 giao dịch demo) đã được xóa ngày 04/12/2026.

---

## 9. ÔN PHẢN BIỆN: RSA, chữ ký số, các phương thức mã hóa

> Mọi chi tiết lấy từ code đang chạy: applet `BaoMat`, `MaPin`, `RaVaoRSA`, `ThanhToan`, `ThongTinThue` · server `CardCrypto`, `security_ATBM/*` · cây quẹt `MaCua.cs`.

### 9.1. Bản đồ mật mã: thuật toán nào, ở đâu, để làm gì

| # | Nằm ở | Thuật toán | Bảo vệ cái gì | Đảm bảo tính chất |
|:-:|---|---|---|---|
| 1 | Chip ↔ Server | **RSA-1024 + SHA-256** (`SHA256withRSA`, PKCS#1 v1.5) | Lệnh server gửi thẻ · ra vào cổng · biên lai ví | Xác thực · Toàn vẹn · Chống phát lại |
| 2 | Chip | **SHA-256** + `OwnerPIN` | Mã PIN | Bí mật PIN · Chống dò PIN |
| 3 | Chip | **AES-128-CBC** + **SHA-256** | Thông tin + ảnh người thuê trong chip | Bí mật · Toàn vẹn |
| 4 | Chip | `ALG_SECURE_RANDOM` | Nonce · IV · khóa AES | Không đoán trước được |
| 5 | Database | **AES-256-GCM** | Email, CCCD, SĐT, ngày sinh, quê quán, public key thẻ, private key server… | Bí mật · Toàn vẹn |
| 6 | Database | **RSA-2048 + SHA-256** | Từng dòng User, thẻ, khóa thẻ, hồ sơ… | Chống sửa thẳng trong DB |
| 7 | App → Server | **RSA PKCS#1 v1.5** bọc timestamp | Mọi request API | Chỉ app thật gọi được · Chống phát lại |
| 8 | Bridge / cây ↔ Server | **HMAC-SHA256** | Kênh đầu đọc thẻ, cây quẹt | Xác thực thiết bị |
| 9 | Server | **BCrypt** | Mật khẩu đăng nhập, PIN ban đầu | Băm chậm, có muối |
| 10 | Server | **JWT** (ký HMAC) | Phiên đăng nhập | Token không giả được |
| 11 | Server + cây | **PBKDF2-SHA256** (120.000 vòng, muối 16B) | Mã chung nhà trọ | Kiểm offline không cần mã gốc |

---

### 9.2. Lý thuyết RSA (phòng khi cô hỏi)

**Sinh khóa**

| Bước | Làm gì | Ghi chú |
|:-:|---|---|
| 1 | Chọn 2 số nguyên tố lớn `p`, `q` | Bí mật |
| 2 | `n = p · q` | **Modulus**. RSA-1024 ⇒ `n` dài 1024 bit = 128 byte |
| 3 | `φ(n) = (p−1)(q−1)` | Bí mật |
| 4 | Chọn `e` nguyên tố cùng nhau với `φ(n)` | Thường `65537` (`0x010001`) |
| 5 | `d = e⁻¹ mod φ(n)` | **Số mũ bí mật** |

| Khóa | Gồm | Lưu trong hệ thống |
|---|---|---|
| **Public key** | `(n, e)` | Cột `public_key_modulus`, `public_key_exponent` |
| **Private key** | `(n, d)` | Thẻ: nằm trong chip · Server: `smart_card_keys` (mã hóa AES-GCM) |

> An toàn dựa trên bài toán **phân tích `n` ra thừa số nguyên tố** là rất khó.

**Mã hóa ≠ Chữ ký số**

| | Mã hóa | Chữ ký số |
|---|---|---|
| Mục đích | Giữ **bí mật** | **Toàn vẹn · Xác thực · Chống chối bỏ** |
| Khóa dùng để làm | **Public** của người nhận | **Private** của người ký |
| Khóa dùng để mở / kiểm | **Private** của người nhận | **Public** của người ký (ai cũng kiểm được) |
| Trong hệ thống | Handshake app → server | Lệnh server ↔ thẻ, biên lai, dữ liệu DB |

**`SHA256withRSA` (PKCS#1 v1.5) hoạt động thế nào**

| | Bước | Công thức |
|---|---|---|
| **Ký** | 1. Băm | `h = SHA-256(thông điệp)` ⇒ 32 byte |
| | 2. Đóng gói | `m = 00 01 FF…FF 00 ‖ DigestInfo(SHA-256) ‖ h` (đủ 128 byte) |
| | 3. Lũy thừa | `s = mᵈ mod n` ⇒ **chữ ký 128 byte** (`Config.RSA_LEN`) |
| **Kiểm** | 1. Mở | `m' = sᵉ mod n` |
| | 2. So | `h` trong `m'` == `SHA-256(thông điệp)` tự tính? ⇒ đúng / sai |

| Câu hỏi | Trả lời |
|---|---|
| Vì sao ký trên **hash**? | RSA chỉ xử lý khối < `n`; hash rút thông điệp bất kỳ về 32 byte |
| Vì sao cần **padding**? | Chặn tấn công đại số (RSA thô có tính chất nhân: `s₁·s₂` = chữ ký của `m₁·m₂`) |
| Sửa 1 bit thông điệp? | `h` đổi hoàn toàn ⇒ chữ ký sai |
| Vì sao SHA-256, không MD5/SHA-1? | MD5, SHA-1 đã bị tìm ra va chạm ⇒ giả được chữ ký |

---

### 9.3. Mỗi thẻ có 2 cặp khóa RSA riêng

```
┌──────────── SERVER (database) ───────────────────┐          ┌──────── CHIP THẺ ─────────┐
│ smart_card_keys:                                 │          │                           │
│   private key SERVER của thẻ  (AES-256-GCM)      │───ký───▶│ public key SERVER         │
│   public  key SERVER của thẻ                     │          │   (nạp 1 lần lúc cấp)     │
│ smart_cards:                                     │          │                           │
│   public key THẺ (AES-256-GCM + chữ ký RSA-2048) │◀───ký───│ private key THẺ           │
└──────────────────────────────────────────────────┘          │   (sinh trên chip,        │
                                                              │    KHÔNG BAO GIỜ ra ngoài)│
                                                              └───────────────────────────┘
```

| | Cặp khóa **THẺ** | Cặp khóa **SERVER riêng của thẻ** |
|---|---|---|
| Sinh ở đâu | **Trên chip** lúc cài applet: `KeyPair(ALG_RSA, LENGTH_RSA_1024).genKeyPair()` | Server: `KeyPairGenerator("RSA").initialize(1024, SecureRandom)` |
| Private key nằm ở | **Chỉ trong chip**, không lệnh APDU nào đọc ra | `smart_card_keys.server_private_key` (PKCS#8, **AES-256-GCM**) |
| Public key nằm ở | `smart_cards.public_key_*` (**AES-256-GCM** + chữ ký) | Trong chip, nạp bằng `INS_SET_SERVER_KEY` |
| Dùng để | Thẻ **ký**: challenge ra vào, biên lai ví | Server **ký** lệnh: admin, nạp/trừ tiền, PIN, khóa thẻ |
| Ai kiểm chữ ký | Server (bằng public key thẻ đã lưu) | Chip (bằng public key server) |

| Thiết kế | Lý do |
|---|---|
| **Card UID** = 8 byte đầu `SHA-256(modulus ‖ exponent)` | UID gắn với khóa: đổi chip ⇒ đổi UID, không giả UID được |
| Public key server **chỉ nạp được 1 lần** khi thẻ trắng (`STATE_BLANK` → `PERSONALIZED`) | Kẻ gian không nạp đè khóa của họ được |
| **Mỗi thẻ 1 khóa server riêng**, không dùng chung | Lộ 1 thẻ chỉ ảnh hưởng thẻ đó · lệnh của thẻ A không chạy trên thẻ B · thu hồi thẻ không phải đổi khóa cả hệ thống |

**RSA-1024 trên chip, RSA-2048 trong DB, vì sao?**

| | Chip (RSA-1024) | DB (RSA-2048) |
|---|---|---|
| Lý do | JavaCard/jCardSim hỗ trợ ổn định · chip RAM/EEPROM nhỏ, ký 2048 chậm · chữ ký 128B vừa 1 APDU ngắn (≤255B) cùng payload | Server không bị giới hạn phần cứng |
| Thừa nhận | RSA-1024 nay bị coi là yếu (NIST khuyến nghị ≥ 2048) | Đạt chuẩn hiện nay |
| Nâng cấp | `LENGTH_RSA_2048` + `RSA_LEN = 256` + extended APDU, hoặc ECC P-256 | — |

---

### 9.4. Lệnh SERVER → THẺ: chữ ký + nonce

Áp dụng cho: mở phiên Admin · nạp tiền · trừ tiền · đặt lại / mở khóa PIN · khóa thẻ · ghi vùng offline.

| Bước | Ai làm | Nội dung |
|:-:|---|---|
| 1 | Đầu đọc → Chip | `INS_GET_CHALLENGE` |
| 2 | Chip | Sinh **nonce 16 byte ngẫu nhiên**, giữ trong **RAM** (rút thẻ là mất) |
| 3 | Server | `sig = SHA256withRSA_privServer( nonce ‖ INS ‖ payload )` |
| 4 | Đầu đọc → Chip | APDU `data = payload ‖ sig (128B)` |
| 5 | Chip | Kiểm `sig` bằng public key server ⇒ **hủy nonce ngay, kể cả khi sai** |

| Thành phần được ký | Chống tấn công | Ví dụ |
|---|---|---|
| **nonce** | Phát lại (replay) | Ghi trộm lệnh "nạp 50.000đ" rồi gửi lại ⇒ nonce đã chết ⇒ `SW_NO_CHALLENGE` |
| **INS** | Đổi loại lệnh | Lấy chữ ký lệnh "mở admin" gắn vào lệnh "nạp tiền" ⇒ sai chữ ký |
| **payload** | Sửa dữ liệu | Sửa số tiền / PIN mới trên đường truyền ⇒ sai chữ ký |
| **Khóa riêng của thẻ** | Dùng chéo thẻ | Lệnh ký cho thẻ A gửi vào thẻ B ⇒ B kiểm bằng khóa khác ⇒ sai |

> **Bridge, đầu đọc, cây quẹt KHÔNG có private key của server**: chỉ chuyển bytes. Bị chiếm quyền cũng **không tự nạp tiền / ghi dữ liệu được** (bảo mật end-to-end server ↔ chip).
>
> **Thẻ đang khóa** (`STATE_LOCKED`): chỉ nhận đúng 2 lệnh có ký `INS_UNBLOCK_PIN`, `INS_LOCK_CARD`; còn lại trả `SW_CARD_LOCKED`.

---

### 9.5. THẺ → SERVER: thẻ ký để chứng minh danh tính

#### 9.5.1. Ra vào cổng / tủ / mượn đồ: challenge–response

| Bước | Ai làm | Nội dung |
|:-:|---|---|
| 1 | Server | Sinh **challenge 16 byte ngẫu nhiên** |
| 2 | Chip | Kiểm: thẻ đã cấp + **PIN đã đúng** |
| 3 | Chip | `sig = SHA256withRSA_privThẻ(challenge)` ⇒ gọi `maPin.consume()` (**1 PIN = 1 lần ký**) |
| 4 | Server | Kiểm bằng **public key thẻ lưu trong DB**, không tin kết quả bridge báo |

| Tấn công | Vì sao thất bại |
|---|---|
| Phát lại chữ ký cũ | Challenge mới mỗi lần |
| **Clone thẻ** | Private key không rời chip ⇒ thẻ copy không ký được |
| Đầu đọc bỏ qua nhập PIN | PIN kiểm **trên chip**: chưa nhập PIN, chip không ký |

#### 9.5.2. Ví tiền: số dư nằm trong chip

```
Biên lai = SHA256withRSA_privThẻ( nonce ‖ INS ‖ amount(2) ‖ balance(2) ‖ txCounter(2) )
```

| Giao dịch | Lệnh | Cần | Vì sao |
|---|---|---|---|
| **Nạp** | `INS_CREDIT` | Chữ ký server + nonce · server chỉ ký sau **OTP** | Chỉ cộng tiền, không hại chủ thẻ ⇒ **không cần PIN** |
| **Trừ** | `INS_DEBIT` | **PIN (chip kiểm)** + chữ ký server (+ OTP nếu bật) | 2 yếu tố: thứ bạn biết + thứ server cấp |
| **Trả offline** | `INS_PAY_OFFLINE` | PIN · người thuê cho phép · đã tắt OTP | Chip **tự sinh nonce** để ký biên lai; có mạng lại cây gửi lên server kiểm |

| Cơ chế | Tác dụng |
|---|---|
| Số dư trong **EEPROM chip** | Chỉ chip cộng/trừ, server không sửa được |
| Chip ký **biên lai** | Server biết chắc số dư do đúng chip này báo (`mac_valid`) |
| **txCounter** chỉ tăng | Phát hiện giao dịch bị mất / bị chèn |
| `MAX_BALANCE = 30000` | Chip tự chặn vượt mức · chặn trừ khi không đủ tiền |

---

### 9.6. PIN trên chip (`MaPin`)

| Đặc điểm | Chi tiết |
|---|---|
| Lưu dạng | **`SHA-256(PIN)`** trong `OwnerPIN`, không lưu PIN gốc |
| Bộ đếm sai | `OwnerPIN` **trừ lượt TRƯỚC khi so** ⇒ rút thẻ giữa chừng không né được |
| Sai 5 lần | Khóa cứng (`SW_PIN_BLOCKED`), chỉ lệnh **có ký** của server mới mở |
| Báo còn lượt | Mã `63Cx` = còn `x` lần |
| PIN ban đầu | Ngẫu nhiên 6 số (`SecureRandom`), gửi bằng `INS_RESET_PIN` có ký. Server chỉ lưu **BCrypt** |
| "Đã nhập PIN" | Ở RAM: rút thẻ là mất; xóa sau mỗi thao tác nhạy cảm |
| Ai biết PIN? | **Chỉ chip kiểm**. Server, bridge không nhận PIN |

---

### 9.7. Thông tin người thuê trong chip (`ThongTinThue`)

Dữ liệu: `hoTen|ngaySinh|ngayDK|hanSD|phong|cccd|sdt|khuTro|queQuan|tuBuuKien` (≤ 240B) + ảnh (≤ 3KB).

| Khía cạnh | Cách làm | Lý do |
|---|---|---|
| Thuật toán | **AES-128-CBC** | Chip JavaCard hỗ trợ AES-128 phần cứng; 128 bit vẫn đủ an toàn |
| Khóa | **Sinh ngẫu nhiên trên chip**, mỗi thẻ 1 khóa, không lệnh nào xuất ra | Lộ thẻ này không lộ thẻ khác |
| IV | **Ngẫu nhiên mỗi lần ghi** | Cùng nội dung ⇒ bản mã khác nhau |
| Toàn vẹn | Chip lưu `SHA-256` lúc ghi, đọc xong so lại; sai ⇒ lỗi `6581` | Sửa trộm bộ nhớ bị phát hiện |
| Ảnh | Đọc từng đoạn (IV khối `i` = bản mã khối `i−1`) | Ảnh lớn hơn 1 APDU |

| Quyền | Điều kiện |
|---|---|
| **Ghi** | Phiên Admin, mở bằng lệnh **có chữ ký server** (`INS_ADMIN_AUTH`) |
| **Đọc** | **PIN** người thuê |
| Chủ trọ xem | API chỉ trả **họ tên + UID**; bấm "Đọc chip" + người thuê nhập PIN mới hiện đầy đủ |

---

### 9.8. Mã hóa database: AES-256-GCM

| Đặc điểm | Chi tiết |
|---|---|
| Cơ chế | `@Convert(AES_256_Data / AES_256_Date / AES_256_Email)`: Hibernate tự mã hóa khi ghi, giải khi đọc |
| Khóa | 256 bit, trong `application.properties` (`app.security.aes-256-key`), **không nằm trong DB** |
| IV | 12 byte ngẫu nhiên mỗi lần |
| Tag | 16 byte: sửa 1 byte bản mã ⇒ giải mã báo lỗi |
| Dữ liệu cũ | `MaHoaDuLieuCu` tự quét và mã hóa bản rõ lúc khởi động |

| So sánh | **GCM** (đang dùng) | **CBC** |
|---|---|---|
| Kiểu | Mã hóa **có xác thực** (AEAD) | Chỉ mã hóa |
| Phát hiện bị sửa | Có (tag) | Không (phải thêm MAC) |
| Padding oracle | Không bị | Có thể bị |

| Email: mã hóa **tất định** | |
|---|---|
| Cách làm | `IV = HMAC-SHA256(khóaIV, email)[0..12]` |
| Được gì | Cùng email ⇒ cùng bản mã ⇒ vẫn `findByEmail`, ràng buộc UNIQUE |
| Đánh đổi | Lộ được "2 dòng cùng email", không lộ nội dung |

---

### 9.9. Chữ ký số trên dữ liệu DB (RSA-2048)

**Mục tiêu:** chống ai đó mở pgAdmin sửa thẳng DB (đổi role thành ADMIN, đổi mật khẩu băm, đổi public key thẻ…).

| Thành phần | Chi tiết |
|---|---|
| Khóa ký | RSA-2048 riêng, trong `BackEnd/keys/` (không trong DB) |
| Private key | `ky_du_lieu_private.enc`, mã hóa AES-256-GCM |
| Public key | `ky_du_lieu_public.pem` |
| Bảng được ký | `User`, `SmartCard`, `SmartCardKey`, `TenantProfile`, `Roommate`, `LandlordBankAccount` |
| Cột | `chu_ky = SHA256withRSA(tên bảng ‖ các trường quan trọng sau giải mã)` |
| Tự động | `KyDuLieuListener`: ký khi lưu, kiểm khi đọc · `KiemTraChuKy`: quét toàn bộ khi khởi động |
| API kiểm | `GET /api/landlady/kiem-tra-du-lieu` |

| Dòng sai chữ ký | Server xử lý |
|---|---|
| `User` | **Chặn đăng nhập** (`LockedException`) |
| Thẻ / khóa thẻ | **`DuLieuBiSuaException`**, không cho dùng |

**Vì sao cần CẢ AES-GCM lẫn chữ ký số?**

| Tấn công | AES-GCM | Chữ ký số |
|---|:-:|:-:|
| Sửa bản mã | ✔ chặn (tag sai) | ✔ chặn |
| **Copy nguyên bản mã của dòng khác sang** | ✘ tag vẫn đúng | ✔ chặn (ký kèm id, user_id) |
| Sửa cột **không mã hóa** (role, status, mật khẩu băm) | ✘ | ✔ chặn |

---

### 9.10. Các lớp còn lại

| Lớp | Thuật toán | Cách làm | Chống |
|---|---|---|---|
| **Handshake** app → server | RSA PKCS#1 v1.5 | Header `X-App-RSA-Payload` = timestamp mã hóa bằng public key server; lệch > **60 giây** ⇒ từ chối | Gọi API bằng tool ngoài · phát lại request cũ |
| **Bridge / cây quẹt** | HMAC-SHA256 | `HMAC(secret, timestamp ‖ method ‖ path ‖ body)`; cây và bridge có secret riêng; sai ⇒ 401 | Giả thiết bị |
| **Mật khẩu** | BCrypt | Muối + cost factor; tối đa 72 ký tự (BCrypt chỉ băm 72 byte đầu) | Brute-force khi lộ DB |
| **Phiên đăng nhập** | JWT (HMAC) | Ký bằng `jwt.secret`, có hạn dùng | Giả token |
| **Mã chung nhà trọ** | PBKDF2-SHA256 | Server lưu băm (muối 16B, 120.000 vòng) + version; cây chỉ nhận **bản băm**, so **thời gian hằng** | Lộ mã gốc · timing attack · brute-force bản băm |

---

### 9.11. Luồng cấp thẻ (để vẽ sơ đồ)

| Bước | Lệnh / hành động | Kết quả |
|:-:|---|---|
| 1 | Cắm thẻ trắng · `INS_GET_PUB_MOD/EXP` | Server có **public key thẻ** + tính UID |
| 2 | Server sinh RSA-1024 | **Cặp khóa server riêng** của thẻ (private lưu AES-GCM, có ký) |
| 3 | `INS_SET_SERVER_KEY` | Chip nhận public key server (**1 lần duy nhất**) |
| 4 | `INS_GET_CHALLENGE` → `INS_ADMIN_AUTH` (có ký) | Mở **phiên Admin** |
| 5 | `INS_UPDATE_INFO` / `INS_UPDATE_IMG` | Chip mã hóa **AES-128** + lưu hash |
| 6 | `INS_RESET_PIN` (có ký) | PIN ngẫu nhiên 6 số; server không lưu PIN |
| 7 | `INS_SET_OFFLINE` (có ký) | Cờ ủy quyền offline + số tủ |
| 8 | Lưu `smart_cards` | Public key thẻ (AES-GCM) + chữ ký RSA-2048 |

---

### 9.12. Câu hỏi phản biện và gợi ý trả lời

| # | Câu hỏi | Trả lời ngắn |
|:-:|---|---|
| 1 | Private key của thẻ ở đâu? Server có không? | Chỉ trong chip, sinh trên chip, không lệnh nào đọc ra. Server chỉ có public key: **kiểm** được, **ký** không được |
| 2 | Clone thẻ được không? | Copy dữ liệu (đã mã hóa) vô ích: không có private key ⇒ không ký được challenge/biên lai; không có khóa AES ⇒ không đọc được thông tin |
| 3 | Bắt gói nạp tiền rồi gửi lại? | Chữ ký gắn nonce 16B do chip sinh, hủy sau 1 lần ⇒ `SW_NO_CHALLENGE` / `SW_BAD_SIGNATURE` |
| 4 | Sửa số tiền trên đường truyền? | Số tiền nằm trong phần được ký ⇒ sai chữ ký. Chiều về có biên lai thẻ ký |
| 5 | Sao lệnh chỉ **ký** mà không **mã hóa**? | Số tiền/lệnh không bí mật, cần **không bị giả/sửa** ⇒ chữ ký. Dữ liệu bí mật thì AES trong chip, đọc cần PIN |
| 6 | Mã hóa khác chữ ký số thế nào? | Xem bảng 9.2: mã hóa = bí mật (public người nhận); chữ ký = toàn vẹn + xác thực + chống chối bỏ (private người ký) |
| 7 | Sao dùng SHA-256? | MD5, SHA-1 đã có va chạm; SHA-256 chưa có va chạm thực tế |
| 8 | Hacker sửa DB, đổi public key thẻ thành key của hắn? | 2 lớp: cột mã hóa AES-GCM (không có khóa AES ⇒ không tạo bản mã hợp lệ) + chữ ký RSA-2048 của dòng (không có private key ⇒ sai chữ ký ⇒ chặn thẻ) |
| 9 | Bridge / cây quẹt bị hack? | Không có khóa nào ⇒ không tạo lệnh nạp tiền, không sửa biên lai. Nhiều nhất là từ chối phục vụ |
| 10 | Mất mạng thì mở cổng thế nào? | Thẻ + PIN (chip kiểm) + **mã chung** (cây so với bản băm PBKDF2 đã tải trước). Có mạng lại thì gửi nhật ký lên server |

**Hạn chế (tự nói trước sẽ được đánh giá cao)**

| Hạn chế | Hướng cải tiến |
|---|---|
| RSA-1024 trên chip | RSA-2048 / ECC P-256 + extended APDU |
| Chữ ký PKCS#1 v1.5 | RSA-PSS (có chứng minh an toàn tốt hơn) |
| Khóa AES, secret nằm trong file cấu hình | HSM / Vault / KMS |
| Thẻ chạy trên **jCardSim** (mô phỏng) | Chip thật có chứng nhận EAL, chống side-channel / đo công suất |
| Handshake chống phát lại theo cửa sổ 60s | Thêm nonce cho từng request |
| Nạp khóa server khi thẻ trắng (tin lần đầu) | GlobalPlatform SCP03 + khóa vận chuyển của nhà sản xuất |

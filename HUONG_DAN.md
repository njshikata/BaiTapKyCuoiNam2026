# Hướng dẫn cài đặt và làm việc nhóm

## 1. Phần mềm cần cài

| Phần mềm | Dùng cho |
|---|---|
| JDK 21 | BackEnd (dùng JDK 8 sẽ báo lỗi cú pháp) |
| JDK 8 | JavaCard, đầu đọc thẻ, thẻ ảo |
| .NET SDK 8 trở lên, Windows | MayQuetThe, QuanTriQLPT |
| Flutter có Dart 3.11.1 trở lên | App người thuê |
| PostgreSQL, cổng 5432 | Cơ sở dữ liệu |
| Android SDK, LDPlayer | Chỉ cần khi chạy app Android trên giả lập |

## 2. Tải code

```
git clone https://github.com/njshikata/BaiTapKyCuoiNam2026.git
```

Nếu Windows báo đường dẫn quá dài: `git config --global core.longpaths true` rồi clone lại.

## 3. Cấu hình theo máy của mình

1. Tạo database trống: `CREATE DATABASE qlpt_db;`
2. Sửa `spring.datasource.username` và `spring.datasource.password` trong
   `Backend3mon/CuoiKy/BackEnd/src/main/resources/application.properties`.
   Bảng được tự tạo khi server chạy.
3. Sửa đường dẫn trong các file sau (tính từ `Backend3mon/CuoiKy/`):

| File | Biến cần sửa |
|---|---|
| `run_backend.bat` | `JAVA_HOME` → JDK 21 |
| `BAO_MAT_SMARTCARD/chay_server.bat` | `JAVA_HOME` → JDK 21 |
| `BAO_MAT_SMARTCARD/chay_test.bat` | `JDK21`, `JDK8` |
| `BAO_MAT_SMARTCARD/the/he_thong/moi_truong.bat` | `JAVA_HOME` → JDK 8 |
| `run_frontend.bat` | `LDPLAYER` (nếu dùng LDPlayer) |

Đây là cấu hình riêng từng máy, **đừng commit** các thay đổi này.

4. (Chỉ khi dùng SePay để tự gạch nợ chuyển khoản) Trên SePay chọn xác thực webhook bằng
   **API Key**, rồi đặt cùng khóa đó vào biến môi trường `SEPAY_WEBHOOK_KEY` trước khi chạy backend.
   Không đặt thì backend từ chối mọi webhook (trả 401), chủ trọ vẫn xác nhận thu tiền thủ công được.

## 4. Chạy

Bật PostgreSQL trước, sau đó chạy theo thứ tự (tính từ `Backend3mon/CuoiKy/`):

| Bước | File | Kết quả |
|---|---|---|
| 1 | `BAO_MAT_SMARTCARD/chay_server.bat` | Server ở http://localhost:8080, chờ dòng `Started QlptApplication` |
| 2 | `QuanTriQLPT/chay_quan_tri.bat` | Phần mềm quản trị cho chủ trọ |
| 3 | `BAO_MAT_SMARTCARD/chay_web.bat` | App người thuê trên trình duyệt, http://localhost:5000 |
| 4 | `BAO_MAT_SMARTCARD/chay_may_quet.bat` | Máy quẹt thẻ + đầu đọc (cổng 8088) |
| 5 | `BAO_MAT_SMARTCARD/the/tao_the.bat` | Tạo thẻ ảo mới, rồi bấm "Cắm vào cây" |

Chạy app Android: `run_frontend.bat`.

Repo không kèm thẻ ảo làm sẵn, mỗi máy tự tạo bằng `tao_the.bat`.

## 5. Tạo tài khoản chủ trọ đầu tiên

Tài khoản đăng ký trên app luôn là người thuê (`TENANT`), nên database mới chưa có chủ trọ.
Bảng `users` có chữ ký số: chỉ đổi cột `role` thì server sẽ coi là dữ liệu bị sửa trái phép.
Trên database mới ở máy mình, làm như sau:

1. Đăng ký một tài khoản trên app, sau đó **tắt server**.
2. Tìm id của tài khoản (email trong database đã được mã hóa nên tìm theo id):
   ```sql
   SELECT id, role, created_at FROM users ORDER BY id;
   ```
3. Đổi quyền và xóa chữ ký cũ, thay `1` bằng id vừa tìm:
   ```sql
   UPDATE users SET role = 'LANDLORD', chu_ky = NULL WHERE id = 1;
   ```
4. Xóa file `Backend3mon/CuoiKy/BackEnd/keys/da_ky_du_lieu_cu.txt`.
5. Chạy lại server. Server ký lại dòng đó và tự tạo lại file đánh dấu.
6. Đăng nhập vào QuanTriQLPT bằng tài khoản này.

File `da_ky_du_lieu_cu.txt` sẽ hiện là đã thay đổi trong git, **đừng commit** nó.

## 6. Chạy test

`Backend3mon/CuoiKy/BAO_MAT_SMARTCARD/chay_test.bat`

Test chạy ở chế độ offline, nên cần chạy server và `tao_the.bat` ít nhất một lần khi có mạng để tải thư viện.
Phần test toàn hệ thống cần bật sẵn server và máy quẹt.

## 7. Quy trình làm việc nhóm

```
git checkout main
git pull
git checkout -b ten-chuc-nang

# sửa code, rồi chỉ add những file mình sửa
git add <file>
git commit -m "Mô tả thay đổi"
git push -u origin ten-chuc-nang
```

Sau đó tạo Pull Request trên GitHub để gộp vào `main`.

- Phải được thêm vào **Settings → Collaborators** mới push được.
- Kéo `main` mới nhất trước khi bắt đầu việc mới.
- Không commit ảnh người dùng, file backup database hay thư mục build.

## 8. Tài liệu thêm

- [Tổng quan thẻ thông minh](Backend3mon/CuoiKy/SMARTCARD_README.md)
- [Bảo mật thẻ](Backend3mon/CuoiKy/BAO_MAT_SMARTCARD/README.md)
- [Phần mềm quản trị](Backend3mon/CuoiKy/QuanTriQLPT/README.md)
- [Máy quẹt thẻ](Backend3mon/CuoiKy/MayQuetThe/README.md)

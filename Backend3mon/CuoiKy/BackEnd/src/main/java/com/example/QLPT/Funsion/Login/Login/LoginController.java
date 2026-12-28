package com.example.QLPT.Funsion.Login.Login;

import com.example.QLPT.Config.Audit.AuditService;
import com.example.QLPT.Repository.UserRepository;
import com.example.QLPT.security_ATBM.Captcha.CaptchaService;
import com.example.QLPT.security_ATBM.Captcha.LoginAttemptService;
import jakarta.servlet.http.HttpServletRequest;
import jakarta.validation.Valid;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.http.ResponseEntity;
import org.springframework.security.authentication.DisabledException;
import org.springframework.security.authentication.LockedException;
import org.springframework.web.bind.annotation.*;

import java.security.Principal;

@RestController
@RequestMapping("/api/auth") // Prefix API
public class LoginController {

    @Autowired
    private LoginService loginService;

    @Autowired
    private UserRepository userRepository;

    @Autowired
    private CaptchaService captchaService;

    @Autowired
    private LoginAttemptService loginAttempts;

    @Autowired
    private org.springframework.security.crypto.password.PasswordEncoder passwordEncoder;

    @Autowired
    private AuditService audit;

    /**
     * Thứ tự kiểm: (1) captcha số (dùng 1 lần) → (2) email có đang bị tạm khóa do sai nhiều lần không
     * → (3) mật khẩu + trạng thái tài khoản (BLOCKED = hợp đồng đã chấm dứt / chủ trọ khóa).
     * Thông báo sai chung "Sai email hoặc mật khẩu" để không lộ email nào có trong hệ thống.
     */
    @PostMapping("/login")
    public ResponseEntity<?> login(@Valid @RequestBody LoginDTO loginDTO, HttpServletRequest http) {
        if (!captchaService.verify(loginDTO.getCaptchaId(), loginDTO.getCaptchaCode())) {
            return ResponseEntity.badRequest().body("Mã captcha không đúng hoặc đã hết hạn. Vui lòng nhập lại mã mới.");
        }
        // Quy về đúng email đã lưu (email mới lưu chữ thường; tài khoản cũ có thể còn chữ hoa) – nhật ký kiểm thử #78
        String nhap = loginDTO.getEmail();
        loginDTO.setEmail(com.example.QLPT.Config.EmailChuan.tim(userRepository, nhap)
                .map(com.example.QLPT.Enity.User::getEmail).orElse(com.example.QLPT.Config.EmailChuan.chuan(nhap)));
        long locked = loginAttempts.lockedSeconds(loginDTO.getEmail());
        if (locked > 0) {
            return ResponseEntity.status(429).body("Tài khoản tạm khóa đăng nhập do nhập sai nhiều lần. Thử lại sau "
                    + ((locked + 59) / 60) + " phút.");
        }
        try {
            LoginResponse response = loginService.authenticateUser(loginDTO);
            loginAttempts.success(loginDTO.getEmail());
            audit.log(response.getEmail(), "LOGIN_SUCCESS", "users", null, null, http);
            return ResponseEntity.ok(response);
        } catch (LockedException | DisabledException e) {
            // Spring kiểm trạng thái khóa TRƯỚC mật khẩu: trước đây gõ sai mật khẩu vẫn nhận "Tài khoản đã bị khóa"
            // -> ai cũng dò được email nào tồn tại và đang bị khóa. Chỉ báo khóa khi mật khẩu đúng.
            boolean dungMatKhau = userRepository.findByEmail(loginDTO.getEmail())
                    .map(u -> u.getPassword() != null && passwordEncoder.matches(loginDTO.getPassword(), u.getPassword()))
                    .orElse(false);
            if (dungMatKhau) {
                audit.log(null, "LOGIN_BLOCKED", "users", null, null, http);
                return ResponseEntity.status(403).body("Tài khoản đã bị khóa (hợp đồng đã chấm dứt hoặc chủ trọ tạm khóa). Vui lòng liên hệ chủ trọ.");
            }
            return saiDangNhap(loginDTO, http);
        } catch (org.springframework.security.core.AuthenticationException e) {
            return saiDangNhap(loginDTO, http); // sai email / mật khẩu
        } catch (Exception e) {
            // Trước đây MỌI lỗi (mất kết nối DB, lỗi tạo token…) đều báo "Sai email hoặc mật khẩu" và trừ lượt thử
            // => máy chủ trục trặc 5 lần là người dùng đúng mật khẩu bị khóa 15 phút, còn lỗi thật thì bị giấu.
            org.slf4j.LoggerFactory.getLogger(LoginController.class).error("Lỗi máy chủ khi đăng nhập", e);
            return ResponseEntity.status(500).body("Máy chủ đang gặp sự cố, vui lòng thử lại sau ít phút.");
        }
    }

    private ResponseEntity<?> saiDangNhap(LoginDTO loginDTO, HttpServletRequest http) {
        {
            int left = loginAttempts.fail(loginDTO.getEmail());
            audit.log(null, "LOGIN_FAILED", "users", null, null, http);
            if (left <= 0) {
                return ResponseEntity.status(429).body("Sai mật khẩu quá " + LoginAttemptService.MAX_FAILURES
                        + " lần. Tài khoản tạm khóa đăng nhập 15 phút.");
            }
            return ResponseEntity.badRequest().body("Sai email hoặc mật khẩu! Còn " + left + " lần thử.");
        }
    }

    // THÊM MỚI: API xóa FCM Token khi người dùng ấn Đăng Xuất trên App
    @PostMapping("/logout-fcm")
    public ResponseEntity<?> logoutFcm(Principal principal) {
        if (principal != null) {
            userRepository.findByEmail(principal.getName()).ifPresent(user -> {
                user.setFcmToken(null); // Gỡ Token khỏi thiết bị
                userRepository.save(user);
            });
        }
        return ResponseEntity.ok("Đã gỡ FCM Token an toàn!");
    }
}

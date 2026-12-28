package com.example.QLPT.Funsion.User.MatKhau;

import com.example.QLPT.Config.Audit.AuditService;
import com.example.QLPT.Enity.User;
import com.example.QLPT.Repository.UserRepository;
import com.example.QLPT.Security.CustomUserDetailsService;
import com.example.QLPT.Security.jwt.JwtUtils;
import com.example.QLPT.security_ATBM.Captcha.LoginAttemptService;
import jakarta.servlet.http.HttpServletRequest;
import jakarta.validation.Valid;
import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.Size;
import lombok.RequiredArgsConstructor;
import org.springframework.http.ResponseEntity;
import org.springframework.security.core.context.SecurityContextHolder;
import org.springframework.security.crypto.password.PasswordEncoder;
import org.springframework.transaction.annotation.Transactional;
import org.springframework.web.bind.annotation.PutMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RestController;

import java.time.LocalDateTime;
import java.util.Map;

/**
 * Tự đổi mật khẩu (người thuê trên app, chủ trọ trên ứng dụng quản trị).
 * Trước đây người thuê KHÔNG có cách nào đổi mật khẩu chủ trọ đặt ban đầu => chủ trọ luôn biết mật khẩu của họ.
 * <ul>
 *   <li>Phải nhập đúng mật khẩu hiện tại; sai dùng chung bộ đếm với đăng nhập (5 lần => tạm khóa 15 phút)
 *       => token bị lộ cũng không dò được mật khẩu.</li>
 *   <li>Đổi xong mọi phiên cũ (máy khác) hết hiệu lực ngay (xem {@link JwtUtils#dauVanTay});
 *       máy đang dùng nhận token mới để không bị đăng xuất.</li>
 * </ul>
 */
@RestController
@RequiredArgsConstructor
public class DoiMatKhauController {

    public record DoiMatKhauDTO(
            @NotBlank(message = "Mật khẩu hiện tại không được để trống") @Size(max = 72, message = "Mật khẩu hiện tại không đúng") String matKhauCu,
            @NotBlank(message = "Mật khẩu mới không được để trống") @Size(min = 6, max = 72, message = "Mật khẩu mới phải từ 6 đến 72 ký tự") String matKhauMoi) { }

    private final UserRepository users;
    private final PasswordEncoder encoder;
    private final LoginAttemptService attempts;
    private final CustomUserDetailsService userDetails;
    private final JwtUtils jwt;
    private final AuditService audit;

    @PutMapping({"/api/profile/doi-mat-khau", "/api/landlady/doi-mat-khau"})
    @Transactional
    public ResponseEntity<?> doi(@Valid @RequestBody DoiMatKhauDTO dto, HttpServletRequest http) {
        String email = SecurityContextHolder.getContext().getAuthentication().getName();
        long khoa = attempts.lockedSeconds(email);
        if (khoa > 0) {
            return ResponseEntity.status(429).body("Nhập sai mật khẩu nhiều lần. Thử lại sau " + ((khoa + 59) / 60) + " phút.");
        }
        User u = users.findByEmail(email).orElseThrow(() -> new IllegalArgumentException("Không tìm thấy tài khoản"));
        if (!encoder.matches(dto.matKhauCu(), u.getPassword())) {
            int con = attempts.fail(email);
            audit.log(email, "PASSWORD_CHANGE_FAILED", "users", u.getId(), null, http);
            return con <= 0
                    ? ResponseEntity.status(429).body("Sai mật khẩu quá " + LoginAttemptService.MAX_FAILURES + " lần. Tạm khóa 15 phút.")
                    : ResponseEntity.badRequest().body("Mật khẩu hiện tại không đúng. Còn " + con + " lần thử.");
        }
        if (dto.matKhauMoi().isBlank() || !dto.matKhauMoi().equals(dto.matKhauMoi().strip())) {
            return ResponseEntity.badRequest().body("Mật khẩu mới không được bắt đầu hoặc kết thúc bằng khoảng trắng");
        }
        if (encoder.matches(dto.matKhauMoi(), u.getPassword())) {
            return ResponseEntity.badRequest().body("Mật khẩu mới phải khác mật khẩu hiện tại");
        }
        attempts.success(email);
        u.setPassword(encoder.encode(dto.matKhauMoi()));
        u.setUpdatedAt(LocalDateTime.now());
        users.saveAndFlush(u);
        audit.log(email, "PASSWORD_CHANGE", "users", u.getId(), null, http);
        return ResponseEntity.ok(Map.of(
                "message", "Đã đổi mật khẩu. Các thiết bị khác đã bị đăng xuất.",
                "token", jwt.generateJwtToken(userDetails.loadUserByUsername(email))));
    }
}

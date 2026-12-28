package com.example.QLPT.Config;

import com.example.QLPT.Enity.User;
import com.example.QLPT.Repository.UserRepository;

import java.util.Locale;
import java.util.Optional;

/**
 * Email lưu mã hóa AES TẤT ĐỊNH theo đúng chuỗi (AES_256_Email) nên "An@x.vn" và "an@x.vn" là 2 giá trị khác nhau:
 * trước đây đăng ký được 2 tài khoản cho cùng 1 email (nhật ký kiểm thử #78). Email mới luôn lưu dạng chuẩn
 * (bỏ khoảng trắng, chữ thường); tài khoản cũ còn chữ hoa vẫn đăng nhập được nhờ tìm đúng chuỗi trước.
 */
public final class EmailChuan {
    private EmailChuan() {}

    public static String chuan(String email) {
        return email == null ? null : email.trim().toLowerCase(Locale.ROOT);
    }

    public static Optional<User> tim(UserRepository repo, String email) {
        if (email == null) return Optional.empty();
        Optional<User> u = repo.findByEmail(email.trim());
        return u.isPresent() ? u : repo.findByEmail(chuan(email));
    }

    public static boolean daCo(UserRepository repo, String email) {
        return tim(repo, email).isPresent();
    }
}

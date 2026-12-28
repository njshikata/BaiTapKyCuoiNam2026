package com.example.QLPT.Config;

import jakarta.annotation.PostConstruct;
import jakarta.servlet.http.HttpServletRequest;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.stereotype.Component;

import java.util.Arrays;
import java.util.Set;
import java.util.stream.Collectors;

/**
 * IP THẬT của client cho giới hạn tần suất + nhật ký bảo mật.
 * Trước đây tin thẳng header X-Forwarded-For do client tự gửi: thêm "X-Forwarded-For: 9.9.9.x" ngẫu nhiên là
 * vượt giới hạn đăng ký / đăng nhập theo IP, và ghi IP giả vào nhật ký. Giờ chỉ đọc X-Forwarded-For khi request
 * đi qua proxy được khai báo tin cậy (app.trusted-proxies, mặc định KHÔNG có => luôn dùng địa chỉ kết nối thật).
 */
@Component
public class IpThat {

    @Value("${app.trusted-proxies:}")
    private String cauHinh;

    private static volatile Set<String> tinCay = Set.of();

    @PostConstruct
    void napCauHinh() {
        datProxyTinCay(cauHinh);
    }

    public static void datProxyTinCay(String csv) {
        tinCay = csv == null ? Set.of() : Arrays.stream(csv.split(",")).map(String::trim).filter(s -> !s.isEmpty())
                .collect(Collectors.toUnmodifiableSet());
    }

    public static String cua(HttpServletRequest request) {
        String ip = request.getRemoteAddr();
        if (!tinCay.contains(ip)) return ip;
        String xff = request.getHeader("X-Forwarded-For");
        if (xff == null || xff.isBlank()) return ip;
        // Duyệt từ phải sang: bỏ qua các proxy tin cậy, địa chỉ đầu tiên không tin cậy là client.
        String[] chuoi = xff.split(",");
        for (int i = chuoi.length - 1; i >= 0; i--) {
            String s = chuoi[i].trim();
            if (!s.isEmpty() && !tinCay.contains(s)) return s;
        }
        return ip;
    }
}

package com.example.QLPT.Security.jwt;

import io.jsonwebtoken.*;
import io.jsonwebtoken.io.Decoders;
import io.jsonwebtoken.security.Keys;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.security.core.Authentication;
import org.springframework.security.core.userdetails.UserDetails;
import org.springframework.stereotype.Component;

import javax.crypto.SecretKey;
import java.util.Date;

@Component
public class JwtUtils {

    @Value("${jwt.secret}")
    private String jwtSecret;

    @Value("${jwt.expiration}")
    private int jwtExpirationMs;

    // JWT 0.12.x yêu cầu dùng SecretKey thay vì Key chung chung
    private SecretKey key() {
        return Keys.hmacShaKeyFor(Decoders.BASE64.decode(jwtSecret));
    }

    // Tạo token từ thông tin User
    public String generateJwtToken(Authentication authentication) {
        return generateJwtToken((UserDetails) authentication.getPrincipal());
    }

    public String generateJwtToken(UserDetails userPrincipal) {
        return Jwts.builder()
                .subject(userPrincipal.getUsername()) // Đổi từ setSubject thành subject
                .claim(CLAIM_MAT_KHAU, dauVanTay(userPrincipal.getPassword()))
                .issuedAt(new Date())                 // Đổi từ setIssuedAt thành issuedAt
                .expiration(new Date((new Date()).getTime() + jwtExpirationMs)) // Đổi từ setExpiration
                .signWith(key())                      // Không cần truyền thêm thuật toán HS256 nữa
                .compact();
    }

    /** Claim "dấu vân tay" của mật khẩu lúc phát token. */
    public static final String CLAIM_MAT_KHAU = "pv";

    /**
     * HMAC(khóa JWT, hash BCrypt hiện tại) – 16 ký tự. Đổi mật khẩu (người thuê tự đổi / chủ trọ đặt lại) => hash đổi
     * => mọi token phát trước đó KHÔNG còn khớp => bị từ chối ngay, không chờ hết hạn 24h. Không cần thêm cột DB
     * (bảng users có chữ ký số), và không lộ gì về mật khẩu (HMAC của hash, có khóa bí mật).
     */
    public String dauVanTay(String passwordHash) {
        try {
            javax.crypto.Mac mac = javax.crypto.Mac.getInstance("HmacSHA256");
            mac.init(key());
            byte[] d = mac.doFinal((passwordHash == null ? "" : passwordHash).getBytes(java.nio.charset.StandardCharsets.UTF_8));
            return java.util.Base64.getUrlEncoder().withoutPadding().encodeToString(d).substring(0, 16);
        } catch (java.security.GeneralSecurityException e) {
            throw new IllegalStateException(e);
        }
    }

    /** Token còn ứng với mật khẩu hiện tại? (token cũ không có claim => coi như không khớp, phải đăng nhập lại). */
    public boolean khopMatKhau(String token, String passwordHash) {
        Object pv = Jwts.parser().verifyWith(key()).build().parseSignedClaims(token).getPayload().get(CLAIM_MAT_KHAU);
        return pv instanceof String s && java.security.MessageDigest.isEqual(
                s.getBytes(java.nio.charset.StandardCharsets.US_ASCII),
                dauVanTay(passwordHash).getBytes(java.nio.charset.StandardCharsets.US_ASCII));
    }

    // Lấy email từ token
    public String getUserNameFromJwtToken(String token) {
        return Jwts.parser()                          // Đổi từ parserBuilder() thành parser()
                .verifyWith(key())                    // Đổi từ setSigningKey() thành verifyWith()
                .build()
                .parseSignedClaims(token)             // Đổi từ parseClaimsJws()
                .getPayload()                         // Đổi từ getBody()
                .getSubject();
    }

    // Kiểm tra token có hợp lệ không
    public boolean validateJwtToken(String authToken) {
        try {
            Jwts.parser()
                    .verifyWith(key())
                    .build()
                    .parseSignedClaims(authToken);
            return true;
        } catch (JwtException | IllegalArgumentException e) {
            System.err.println("Lỗi JWT Token: " + e.getMessage());
        }
        return false;
    }
}
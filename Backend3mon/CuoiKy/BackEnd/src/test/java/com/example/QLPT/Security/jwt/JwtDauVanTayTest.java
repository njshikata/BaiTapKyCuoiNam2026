package com.example.QLPT.Security.jwt;

import io.jsonwebtoken.Jwts;
import io.jsonwebtoken.io.Decoders;
import io.jsonwebtoken.security.Keys;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.springframework.security.core.userdetails.User;
import org.springframework.test.util.ReflectionTestUtils;

import java.util.Base64;
import java.util.Date;

import static org.junit.jupiter.api.Assertions.*;

/** Đổi mật khẩu => mọi JWT cũ hết hiệu lực (dấu vân tay mật khẩu trong token). */
class JwtDauVanTayTest {

    private static final String KHOA = Base64.getEncoder().encodeToString("khoa-thu-nghiem-32-byte-tro-len-0123456789".getBytes());
    private JwtUtils jwt;

    @BeforeEach
    void setUp() {
        jwt = new JwtUtils();
        ReflectionTestUtils.setField(jwt, "jwtSecret", KHOA);
        ReflectionTestUtils.setField(jwt, "jwtExpirationMs", 60_000);
    }

    private String token(String hash) {
        return jwt.generateJwtToken(User.withUsername("a@qlpt.test").password(hash).roles("TENANT").build());
    }

    @Test
    void tokenKhopMatKhauLucPhat() {
        assertTrue(jwt.khopMatKhau(token("$2a$10$hashCu"), "$2a$10$hashCu"));
    }

    @Test
    void doiMatKhauThiTokenCuBiTuChoi() {
        String t = token("$2a$10$hashCu");
        assertFalse(jwt.khopMatKhau(t, "$2a$10$hashMoi"));
    }

    @Test
    void tokenCuKhongCoClaimBiTuChoi() {
        String t = Jwts.builder().subject("a@qlpt.test").issuedAt(new Date())
                .expiration(new Date(System.currentTimeMillis() + 60_000))
                .signWith(Keys.hmacShaKeyFor(Decoders.BASE64.decode(KHOA))).compact();
        assertTrue(jwt.validateJwtToken(t));
        assertFalse(jwt.khopMatKhau(t, "$2a$10$hashCu"));
    }

    @Test
    void dauVanTayKhongLoHashVaPhuThuocKhoa() {
        String d = jwt.dauVanTay("$2a$10$hashCu");
        assertEquals(16, d.length());
        assertFalse(d.contains("hashCu"));
        JwtUtils khac = new JwtUtils();
        ReflectionTestUtils.setField(khac, "jwtSecret", Base64.getEncoder().encodeToString("mot-khoa-khac-hoan-toan-32-byte-0123456789".getBytes()));
        assertNotEquals(d, khac.dauVanTay("$2a$10$hashCu"));
    }
}

package com.example.QLPT.Security.jwt;


import com.example.QLPT.Security.CustomUserDetailsService;
import jakarta.servlet.FilterChain;
import jakarta.servlet.ServletException;
import jakarta.servlet.http.HttpServletRequest;
import jakarta.servlet.http.HttpServletResponse;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.security.authentication.UsernamePasswordAuthenticationToken;
import org.springframework.security.core.context.SecurityContextHolder;
import org.springframework.security.core.userdetails.UserDetails;
import org.springframework.security.web.authentication.WebAuthenticationDetailsSource;
import org.springframework.stereotype.Component;
import org.springframework.util.StringUtils;
import org.springframework.web.filter.OncePerRequestFilter;

import java.io.IOException;

@Component
public class JwtAuthFilter extends OncePerRequestFilter {

    @Autowired
    private JwtUtils jwtUtils;

    @Autowired
    private CustomUserDetailsService userDetailsService;

    @Override
    protected void doFilterInternal(HttpServletRequest request, HttpServletResponse response, FilterChain filterChain)
            throws ServletException, IOException {
        try {
            String jwt = parseJwt(request);
            if (jwt != null && jwtUtils.validateJwtToken(jwt)) {
                // Lấy email từ token
                String email = jwtUtils.getUserNameFromJwtToken(jwt);

                // Lấy thông tin user từ database
                UserDetails userDetails = userDetailsService.loadUserByUsername(email);
                // Token còn hạn nhưng tài khoản đã bị khóa (trả phòng / chủ trọ khóa) => KHÔNG cho dùng tiếp,
                // có hiệu lực ngay lập tức, không phải chờ token hết hạn.
                if (!userDetails.isAccountNonLocked() || !userDetails.isEnabled()) {
                    response.setStatus(HttpServletResponse.SC_UNAUTHORIZED);
                    response.setContentType("text/plain; charset=UTF-8");
                    response.setHeader("X-Account-Locked", "1");
                    response.getWriter().write("Tài khoản đã bị khóa. Vui lòng liên hệ chủ trọ.");
                    return;
                }

                // Mật khẩu đã đổi sau khi phát token (tự đổi ở máy khác / chủ trọ đặt lại / nghi lộ mật khẩu)
                // => phiên cũ hết hiệu lực ngay.
                if (!jwtUtils.khopMatKhau(jwt, userDetails.getPassword())) {
                    response.setStatus(HttpServletResponse.SC_UNAUTHORIZED);
                    response.setContentType("text/plain; charset=UTF-8");
                    response.setHeader("X-Session-Revoked", "1");
                    response.getWriter().write("Mật khẩu tài khoản vừa được đổi. Vui lòng đăng nhập lại bằng mật khẩu mới.");
                    return;
                }

                // Set quyền vào Security Context
                UsernamePasswordAuthenticationToken authentication = new UsernamePasswordAuthenticationToken(
                        userDetails, null, userDetails.getAuthorities());
                authentication.setDetails(new WebAuthenticationDetailsSource().buildDetails(request));

                SecurityContextHolder.getContext().setAuthentication(authentication);
            }
        } catch (Exception e) {
            logger.error("Không thể set authentication: {}", e);
        }
        filterChain.doFilter(request, response);
    }

    // Tách từ "Bearer " ra để lấy nguyên token string
    private String parseJwt(HttpServletRequest request) {
        String headerAuth = request.getHeader("Authorization");
        if (StringUtils.hasText(headerAuth) && headerAuth.startsWith("Bearer ")) {
            return headerAuth.substring(7);
        }
        return null;
    }
}
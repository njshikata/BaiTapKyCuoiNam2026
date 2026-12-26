package com.example.QLPT.Config.Audit;

import com.example.QLPT.Enity.SystemAuditLog;
import com.example.QLPT.Enity.User;
import com.example.QLPT.Repository.SystemAuditLogRepository;
import com.example.QLPT.Repository.UserRepository;
import com.fasterxml.jackson.databind.ObjectMapper;
import jakarta.servlet.http.HttpServletRequest;
import lombok.RequiredArgsConstructor;
import lombok.extern.slf4j.Slf4j;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Propagation;
import org.springframework.transaction.annotation.Transactional;

import java.time.LocalDateTime;

/**
 * NHẬT KÝ HỆ THỐNG (system_audit_logs): ai – làm gì – trên bản ghi nào – từ IP nào – lúc nào.
 * Ghi trong giao dịch RIÊNG (REQUIRES_NEW) và không bao giờ làm hỏng nghiệp vụ chính nếu ghi lỗi.
 * Không ghi mật khẩu / PIN / OTP / captcha vào payload.
 */
@Slf4j
@Service
@RequiredArgsConstructor
public class AuditService {

    private final SystemAuditLogRepository repository;
    private final UserRepository users;
    private final ObjectMapper mapper = new ObjectMapper().findAndRegisterModules();

    @Transactional(propagation = Propagation.REQUIRES_NEW)
    public void log(String actorEmail, String action, String table, Long recordId, Object payload, HttpServletRequest http) {
        try {
            User actor = actorEmail == null ? null : users.findByEmail(actorEmail).orElse(null);
            log(actor, action, table, recordId, payload, http == null ? null : clientIp(http));
        } catch (Exception e) {
            log.warn("Không ghi được nhật ký {}: {}", action, e.getMessage());
        }
    }

    @Transactional(propagation = Propagation.REQUIRES_NEW)
    public void log(User actor, String action, String table, Long recordId, Object payload, String ip) {
        try {
            repository.save(SystemAuditLog.builder()
                    .user(actor).actionType(action).tableName(table).recordId(recordId)
                    .ipAddress(ip)
                    .payload(payload == null ? null : (payload instanceof String s ? s : mapper.writeValueAsString(payload)))
                    .createdAt(LocalDateTime.now()).build());
        } catch (Exception e) {
            log.warn("Không ghi được nhật ký {}: {}", action, e.getMessage());
        }
    }

    public static String clientIp(HttpServletRequest request) {
        String xf = request.getHeader("X-Forwarded-For");
        if (xf != null && !xf.isBlank()) return xf.split(",")[0].trim();
        return request.getRemoteAddr();
    }
}

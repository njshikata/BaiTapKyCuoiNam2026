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

import java.time.LocalDateTime;

/**
 * NHẬT KÝ HỆ THỐNG (system_audit_logs): ai – làm gì – trên bản ghi nào – từ IP nào – lúc nào.
 * Không bao giờ làm hỏng nghiệp vụ chính nếu ghi lỗi. Không ghi mật khẩu / PIN / OTP / captcha vào payload.
 *
 * Ghi BẤT ĐỒNG BỘ trên 1 luồng riêng. Trước đây ghi trong giao dịch REQUIRES_NEW ngay trong luồng yêu cầu: luồng đang
 * giữ 1 kết nối DB lại xin thêm kết nối thứ 2. Kho kết nối Hikari mặc định 10 => chỉ 10 yêu cầu ghi nhật ký cùng lúc
 * (VD 10 lần tạo hợp đồng / đăng nhập) là cả 10 giữ hết kết nối và chờ nhau => toàn bộ backend treo 30 giây rồi lỗi 500
 * (kiểm thử tranh chấp 27/12/2026). Nay luồng yêu cầu chỉ xếp hàng bản ghi rồi đi tiếp.
 */
@Slf4j
@Service
@RequiredArgsConstructor
public class AuditService {

    private final SystemAuditLogRepository repository;
    private final UserRepository users;
    private final org.springframework.transaction.PlatformTransactionManager tx;
    private final ObjectMapper mapper = new ObjectMapper().findAndRegisterModules();

    /** 1 luồng, hàng đợi có giới hạn: đầy thì bỏ bản ghi (kèm cảnh báo) chứ không chặn nghiệp vụ. */
    private final java.util.concurrent.ThreadPoolExecutor writer = new java.util.concurrent.ThreadPoolExecutor(
            1, 1, 0L, java.util.concurrent.TimeUnit.MILLISECONDS,
            new java.util.concurrent.LinkedBlockingQueue<>(10_000),
            r -> { Thread t = new Thread(r, "audit-writer"); t.setDaemon(true); return t; },
            (r, ex) -> log.warn("Hàng đợi nhật ký hệ thống đầy – bỏ qua 1 bản ghi"));

    public void log(String actorEmail, String action, String table, Long recordId, Object payload, HttpServletRequest http) {
        String ip = http == null ? null : clientIp(http); // đọc request NGAY (luồng ghi không được dùng request)
        enqueue(action, () -> {
            User actor = actorEmail == null ? null : users.findByEmail(actorEmail).orElse(null);
            return actor == null ? null : actor.getId();
        }, table, recordId, payload, ip);
    }

    public void log(User actor, String action, String table, Long recordId, Object payload, String ip) {
        Long actorId = actor == null ? null : actor.getId();
        enqueue(action, () -> actorId, table, recordId, payload, ip);
    }

    private void enqueue(String action, java.util.function.Supplier<Long> actorId, String table, Long recordId,
                         Object payload, String ip) {
        final String json;
        final LocalDateTime at = LocalDateTime.now();
        try {
            json = payload == null ? null : (payload instanceof String s ? s : mapper.writeValueAsString(payload));
        } catch (Exception e) {
            log.warn("Không ghi được nhật ký {}: {}", action, e.getMessage());
            return;
        }
        writer.execute(() -> {
            try {
                new org.springframework.transaction.support.TransactionTemplate(tx).executeWithoutResult(st -> {
                    Long id = actorId.get();
                    repository.save(SystemAuditLog.builder()
                            .user(id == null ? null : users.getReferenceById(id)).actionType(action).tableName(table)
                            .recordId(recordId).ipAddress(ip).payload(json).createdAt(at).build());
                });
            } catch (Exception e) {
                log.warn("Không ghi được nhật ký {}: {}", action, e.getMessage());
            }
        });
    }

    /** Chờ ghi xong các bản ghi đang xếp hàng (dùng khi tắt máy chủ). */
    @jakarta.annotation.PreDestroy
    void dong() throws InterruptedException {
        writer.shutdown();
        writer.awaitTermination(5, java.util.concurrent.TimeUnit.SECONDS);
    }

    public static String clientIp(HttpServletRequest request) {
        String xf = request.getHeader("X-Forwarded-For");
        if (xf != null && !xf.isBlank()) return xf.split(",")[0].trim();
        return request.getRemoteAddr();
    }
}

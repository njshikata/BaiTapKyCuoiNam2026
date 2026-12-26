package com.example.QLPT.Repository;

import com.example.QLPT.Enity.SystemAuditLog;
import org.springframework.data.domain.Pageable;
import org.springframework.data.domain.Slice;
import org.springframework.data.jpa.repository.JpaRepository;
import org.springframework.stereotype.Repository;

@Repository
public interface SystemAuditLogRepository extends JpaRepository<SystemAuditLog, Long> {
    Slice<SystemAuditLog> findByUserIdOrderByCreatedAtDesc(Long userId, Pageable pageable);

    java.util.List<SystemAuditLog> findByUserIdAndCreatedAtAfterOrderByCreatedAtDesc(Long userId, java.time.LocalDateTime since, Pageable pageable);
}

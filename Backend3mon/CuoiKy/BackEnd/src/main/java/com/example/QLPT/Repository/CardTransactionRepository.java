package com.example.QLPT.Repository;

import com.example.QLPT.Enity.CardTransaction;
import org.springframework.data.domain.Pageable;
import org.springframework.data.domain.Slice;
import org.springframework.data.jpa.repository.JpaRepository;
import org.springframework.stereotype.Repository;

@Repository
public interface CardTransactionRepository extends JpaRepository<CardTransaction, Long> {

    Slice<CardTransaction> findByCardIdOrderByCreatedAtDesc(Long cardId, Pageable pageable);

    Slice<CardTransaction> findByTenantIdOrderByCreatedAtDesc(Long tenantId, Pageable pageable);

    /** Biên lai chip đã ghi chưa (bộ đếm giao dịch của chip chỉ tăng) – chống gửi trùng giao dịch offline. */
    boolean existsByCardIdAndChipTxCounter(Long cardId, Integer chipTxCounter);

    /** Giao dịch ví thẻ ở các khu trọ của chủ trọ (lịch sử tổng hợp), mới nhất trước. */
    @org.springframework.data.jpa.repository.Query("select t from CardTransaction t join fetch t.card c join fetch c.room r where r.property.landlord.id = :landlordId and t.createdAt >= :since order by t.createdAt desc")
    java.util.List<CardTransaction> findForLandlordSince(@org.springframework.data.repository.query.Param("landlordId") Long landlordId,
                                                         @org.springframework.data.repository.query.Param("since") java.time.LocalDateTime since,
                                                         Pageable pageable);
}

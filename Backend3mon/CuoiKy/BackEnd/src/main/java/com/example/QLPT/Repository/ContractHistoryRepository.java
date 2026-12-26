package com.example.QLPT.Repository;

import com.example.QLPT.Enity.ContractHistory;
import org.springframework.data.jpa.repository.JpaRepository;
import org.springframework.stereotype.Repository;

import java.util.List;

@Repository
public interface ContractHistoryRepository extends JpaRepository<ContractHistory, Long> {
    List<ContractHistory> findByContractId(Long contractId);

    List<ContractHistory> findByContractIdOrderByCreatedAtDesc(Long contractId);

    /** Lịch sử mọi hợp đồng thuộc khu trọ của chủ trọ. */
    @org.springframework.data.jpa.repository.Query("select h from ContractHistory h join fetch h.contract c join fetch c.room r join fetch c.tenant left join fetch h.changedBy where r.property.landlord.id = :landlordId and h.createdAt >= :since order by h.createdAt desc")
    List<ContractHistory> findForLandlordSince(@org.springframework.data.repository.query.Param("landlordId") Long landlordId,
                                               @org.springframework.data.repository.query.Param("since") java.time.LocalDateTime since);
}

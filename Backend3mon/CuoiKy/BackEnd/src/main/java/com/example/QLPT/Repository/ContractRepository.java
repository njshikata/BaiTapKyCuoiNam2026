package com.example.QLPT.Repository;

import com.example.QLPT.Enity.Contract;
import com.example.QLPT.Enity.Enum.Enum;
import org.springframework.data.jpa.repository.JpaRepository;
import org.springframework.data.jpa.repository.Query;
import org.springframework.data.repository.query.Param;
import org.springframework.stereotype.Repository;

import java.time.LocalDate;
import java.util.Collection;
import java.util.List;
import java.util.Optional;

@Repository
public interface ContractRepository extends JpaRepository<Contract, Long> {
    List<Contract> findByTenantId(Long tenantId);
    Optional<Contract> findByRoomIdAndStatus(Long roomId, Enum.ContractStatus status);
    List<Contract> findByTenantIdAndStatus(Long tenantId, Enum.ContractStatus status);

    // ===== Truy vấn GỘP: 1 câu SQL thay vì 1 câu cho mỗi phòng / mỗi người =====
    @Query("select c from Contract c join fetch c.room r join fetch c.tenant where r.property.id in :propertyIds and c.status = :status")
    List<Contract> findByPropertyIdsAndStatus(@Param("propertyIds") Collection<Long> propertyIds, @Param("status") Enum.ContractStatus status);

    @Query("select c from Contract c join fetch c.room r left join fetch r.property where c.status = :status")
    List<Contract> findAllByStatusFetchRoom(@Param("status") Enum.ContractStatus status);

    // ===== QUẢN LÝ HỢP ĐỒNG (chủ trọ) =====
    /** Mọi hợp đồng thuộc các khu trọ của chủ trọ (kèm phòng, khu, người thuê) – mới nhất trước. */
    @Query("select c from Contract c join fetch c.room r join fetch r.property p join fetch c.tenant " +
            "where p.landlord.id = :landlordId and c.deletedAt is null order by c.createdAt desc nulls last, c.id desc")
    List<Contract> findAllOfLandlord(@Param("landlordId") Long landlordId);

    @Query("select c from Contract c join fetch c.room r join fetch r.property p join fetch c.tenant where c.id = :id")
    Optional<Contract> findDetail(@Param("id") Long id);

    @Query("select c from Contract c join fetch c.room r join fetch r.property p where c.tenant.id = :tenantId " +
            "and c.deletedAt is null order by c.createdAt desc nulls last, c.id desc")
    List<Contract> findAllOfTenant(@Param("tenantId") Long tenantId);

    /** Hợp đồng ACTIVE có ngày kết thúc trong [from, to] – nhắc sắp hết hạn. */
    @Query("select c from Contract c join fetch c.room r join fetch r.property p join fetch c.tenant " +
            "where c.status = :status and c.endDate is not null and c.endDate between :from and :to")
    List<Contract> findEndingBetween(@Param("status") Enum.ContractStatus status,
                                     @Param("from") LocalDate from, @Param("to") LocalDate to);

    boolean existsByContractCode(String contractCode);

    /** Người thuê còn hợp đồng ACTIVE nào khác (ngoài hợp đồng đang chấm dứt)? */
    @Query("select (count(c) > 0) from Contract c where c.tenant.id = :tenantId and c.status = :status and c.id <> :exceptId")
    boolean tenantHasOtherWithStatus(@Param("tenantId") Long tenantId, @Param("status") Enum.ContractStatus status,
                                     @Param("exceptId") Long exceptId);

    /** Người thuê từng có hợp đồng ở khu trọ của chủ trọ này (để chủ trọ được khóa / mở tài khoản). */
    @Query("select (count(c) > 0) from Contract c where c.tenant.id = :tenantId and c.room.property.landlord.id = :landlordId")
    boolean tenantBelongsToLandlord(@Param("tenantId") Long tenantId, @Param("landlordId") Long landlordId);
}

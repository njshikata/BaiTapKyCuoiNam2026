package com.example.QLPT.Repository;

import com.example.QLPT.Enity.Service;
import org.springframework.data.jpa.repository.JpaRepository;
import org.springframework.stereotype.Repository;

@Repository
public interface ServiceRepository extends JpaRepository<Service, Long> {
    boolean existsByNameIgnoreCase(String name);

    /** Danh mục của 1 chủ trọ = dịch vụ mặc định dùng chung + dịch vụ riêng của chủ trọ đó. */
    @org.springframework.data.jpa.repository.Query("select s from Service s where s.landlord is null or s.landlord.id = :landlordId order by s.id")
    java.util.List<Service> findVisibleTo(@org.springframework.data.repository.query.Param("landlordId") Long landlordId);
}

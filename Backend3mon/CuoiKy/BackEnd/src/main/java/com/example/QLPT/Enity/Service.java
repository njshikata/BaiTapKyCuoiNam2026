package com.example.QLPT.Enity;

import jakarta.persistence.*;
import lombok.*;
import java.math.BigDecimal;
import java.time.LocalDateTime;

@Entity
@Table(name = "services")
@Getter @Setter @NoArgsConstructor @AllArgsConstructor @Builder
public class Service {
    @Id @GeneratedValue(strategy = GenerationType.IDENTITY)
    private Long id;

    private String name;
    private String unit;
    private BigDecimal defaultPrice;

    /**
     * Chủ trọ sở hữu dịch vụ; NULL = dịch vụ mặc định dùng chung (Điện, Nước… và dịch vụ tạo trước khi có cột này).
     * Trước đây danh mục chung cho MỌI chủ trọ: dịch vụ chủ trọ A thêm bị tự gán và tính tiền vào phòng của chủ trọ B
     * (nhật ký kiểm thử #95).
     */
    @ManyToOne(fetch = FetchType.LAZY)
    @JoinColumn(name = "landlord_id")
    private User landlord;

    private LocalDateTime createdAt;
    private LocalDateTime updatedAt;
}

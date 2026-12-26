package com.example.QLPT.Enity;

import jakarta.persistence.*;
import lombok.*;
import java.math.BigDecimal;
import java.time.LocalDateTime;

@Entity
@Table(name = "invoice_details")
@Getter @Setter @NoArgsConstructor @AllArgsConstructor @Builder
public class InvoiceDetail {
    @Id @GeneratedValue(strategy = GenerationType.IDENTITY)
    private Long id;

    @ManyToOne
    @JoinColumn(name = "invoice_id", nullable = false)
    private Invoice invoice;

    private String description;
    private BigDecimal amount;

    /** ROOM | ELECTRIC | WATER | SERVICE | DISCOUNT | SURCHARGE – phục vụ báo cáo doanh thu theo khoản. */
    @Column(length = 20)
    private String category;
    /** Số lượng (kWh, m³, tháng, người...) và đơn giá tại thời điểm lập hóa đơn. */
    @Column(precision = 15, scale = 2)
    private BigDecimal quantity;
    @Column(precision = 15, scale = 2)
    private BigDecimal unitPrice;
    @Column(length = 30)
    private String unit;

    private LocalDateTime createdAt;
}

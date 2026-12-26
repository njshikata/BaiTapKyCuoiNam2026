package com.example.QLPT.Enity;


import com.example.QLPT.Enity.Enum.Enum;
import jakarta.persistence.*;
import lombok.*;

import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.LocalDateTime;

/**
 * HỢP ĐỒNG THUÊ PHÒNG.
 * - Điều khoản, lý do chấm dứt, ghi chú: MÃ HÓA AES-256-GCM trong DB.
 * - Chữ ký số RSA-2048 trên các trường quan trọng (phòng, người thuê, ngày, giá, cọc, trạng thái, điều khoản):
 *   ai sửa thẳng trong DB (đổi giá thuê, đổi ngày kết thúc…) => server phát hiện (biSua) và app hiện cảnh báo.
 * - contentHash = SHA-256 nội dung hợp đồng lúc ký/sửa: người thuê đối chiếu được bản mình đang xem đúng bản đã ký.
 */
@Entity
@EntityListeners(com.example.QLPT.security_ATBM.ChuKySo.KyDuLieuListener.class) // lưu => ký, đọc => kiểm chữ ký số
@Table(name = "contracts", indexes = {
        @Index(name = "idx_contracts_room_status", columnList = "room_id,status"),
        @Index(name = "idx_contracts_tenant", columnList = "tenant_id"),
        @Index(name = "idx_contracts_end_date", columnList = "endDate")
})
@Getter
@Setter
@NoArgsConstructor
@AllArgsConstructor
@Builder
public class Contract implements com.example.QLPT.security_ATBM.ChuKySo.CoChuKy {
    // ===== CHỮ KÝ SỐ RSA-2048 (chống sửa thẳng trong DB) =====
    @Column(name = "chu_ky", columnDefinition = "TEXT")
    private String chuKy;
    @Transient
    private boolean biSua; // đọc lên sai chữ ký

    @Id
    @GeneratedValue(strategy = GenerationType.IDENTITY)
    private Long id;

    /** Số hợp đồng hiển thị, VD HD-2026-000123. */
    @Column(length = 32, unique = true)
    private String contractCode;

    @ManyToOne
    @JoinColumn(name = "room_id", nullable = false)
    private Room room;

    @ManyToOne
    @JoinColumn(name = "tenant_id", nullable = false)
    private User tenant;

    private LocalDate startDate;
    private LocalDate endDate;
    private LocalDate actualEndDate;
    /** Ngày đóng tiền hằng tháng (1–28); null = theo khu trọ. */
    private Integer paymentDayOverride;

    /** Giá thuê theo hợp đồng (null = theo giá phòng). */
    private BigDecimal monthlyRent;

    private BigDecimal depositAmount;

    @Enumerated(EnumType.STRING)
    private Enum.DepositStatus depositStatus;

    /** Điều khoản hợp đồng (mã hóa AES-256-GCM). */
    @Convert(converter = com.example.QLPT.security_ATBM.AES_256_Data.AES_256_Data.class)
    @Column(columnDefinition = "TEXT")
    private String terms;

    /** Ghi chú nội bộ của chủ trọ (mã hóa). */
    @Convert(converter = com.example.QLPT.security_ATBM.AES_256_Data.AES_256_Data.class)
    @Column(columnDefinition = "TEXT")
    private String note;

    /** Số người ở tối đa theo hợp đồng. */
    private Integer maxOccupants;

    /** Báo trước bao nhiêu ngày khi muốn chấm dứt. */
    private Integer noticeDays;

    private String contractImageUrl;

    @Enumerated(EnumType.STRING)
    private Enum.ContractStatus status;

    // ===== Chấm dứt / trả phòng =====
    /** Lý do chấm dứt (mã hóa). */
    @Convert(converter = com.example.QLPT.security_ATBM.AES_256_Data.AES_256_Data.class)
    @Column(columnDefinition = "TEXT")
    private String terminationReason;
    /** LANDLORD / TENANT_REQUEST / EXPIRED / VIOLATION. */
    @Column(length = 20)
    private String terminationType;
    private BigDecimal depositDeduction;
    private BigDecimal depositRefund;
    private LocalDateTime terminatedAt;
    private Long terminatedBy;

    /** SHA-256 nội dung hợp đồng (xem ContractService.contentHash). */
    @Column(length = 64)
    private String contentHash;

    private LocalDateTime signedAt;
    /** Lần cuối đã gửi nhắc sắp hết hạn (tránh gửi lặp). */
    private LocalDate expiryRemindedAt;

    private LocalDateTime createdAt;
    private LocalDateTime updatedAt;
    private LocalDateTime deletedAt;

    /** Các trường được ký số. */
    @Override
    public String noiDungKy() {
        return com.example.QLPT.security_ATBM.ChuKySo.KyDuLieu.noi(
                room == null ? null : room.getId(), tenant == null ? null : tenant.getId(),
                startDate, endDate, actualEndDate, monthlyRent == null ? null : monthlyRent.stripTrailingZeros().toPlainString(),
                depositAmount == null ? null : depositAmount.stripTrailingZeros().toPlainString(), depositStatus,
                status, paymentDayOverride, terms, contentHash);
    }
}

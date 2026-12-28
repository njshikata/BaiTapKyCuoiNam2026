package com.example.QLPT.Funsion.landlady.ServiceRoom;

import jakarta.validation.constraints.*;
import lombok.*;
import com.example.QLPT.Config.GioiHan;
import java.math.BigDecimal;
import java.time.LocalDate;

public class ServiceRoomDTO {

    @Getter @Setter @NoArgsConstructor @AllArgsConstructor @Builder
    public static class CatalogResponse {
        private Long id;
        private String name;
        private String unit;
        private BigDecimal defaultPrice;
    }

    @Getter @Setter @NoArgsConstructor @AllArgsConstructor
    public static class CreateCatalogRequest {
        @NotBlank @Size(max = 255)
        private String name;
        @NotBlank @Size(max = 255)
        private String unit;
        @NotNull @PositiveOrZero @DecimalMax(GioiHan.TIEN_TOI_DA) @Digits(integer = GioiHan.TIEN_CHU_SO, fraction = 0, message = "phải là số đồng chẵn, tối đa 1 tỷ")
        private BigDecimal defaultPrice;
    }

    @Getter @Setter @NoArgsConstructor @AllArgsConstructor @Builder
    public static class RoomServiceResponse {
        private Long roomServiceId;
        private Long serviceId;
        private String serviceName;
        private String unit;
        private BigDecimal defaultPrice;
        private BigDecimal customPrice;
        private BigDecimal appliedPrice;
    }

    @Getter @Setter @NoArgsConstructor @AllArgsConstructor @Builder
    public static class RoomBillingSummary {
        private Long roomId;
        private String propertyName;
        private String roomNumber;
        private String tenantName;
        private String tenantPhone;
        private Boolean isPaidThisMonth;
        private String billingCycle;
        private BigDecimal totalAmount;

        // --- Dữ liệu chi tiết cho tháng hiện tại ---
        private Integer electricUsage;
        private BigDecimal electricTotal;
        private Integer waterUsage;
        private BigDecimal waterTotal;

        // --- MỚI: Trả về số cũ (tháng trước) để Frontend tự động điền ---
        private Integer lastElectricity;
        private Integer lastWater;

        private java.util.List<RoomServiceResponse> services;
    }

    @Getter @Setter @NoArgsConstructor @AllArgsConstructor
    public static class AssignRequest {
        @NotNull @Positive
        private Long serviceId;
        @PositiveOrZero @DecimalMax(GioiHan.TIEN_TOI_DA) @Digits(integer = GioiHan.TIEN_CHU_SO, fraction = 0, message = "phải là số đồng chẵn, tối đa 1 tỷ")
        private BigDecimal customPrice;
    }

    @Getter @Setter @NoArgsConstructor @AllArgsConstructor
    public static class RecordUtilityRequest {
        @NotBlank @Pattern(regexp = "(0[1-9]|1[0-2])-[0-9]{4}")
        private String billingCycle;
        private LocalDate readingDate;
        private LocalDate dueDate;
        @Positive @DecimalMax(GioiHan.TIEN_TOI_DA) @Digits(integer = GioiHan.TIEN_CHU_SO, fraction = 0, message = "phải là số đồng chẵn, tối đa 1 tỷ")
        private BigDecimal newRoomPrice;
        @PositiveOrZero @DecimalMax(GioiHan.GIA_DIEN_TOI_DA) @Digits(integer = 6, fraction = 0, message = "phải là số đồng chẵn")
        private BigDecimal newElecPrice;
        @PositiveOrZero @DecimalMax(GioiHan.GIA_NUOC_TOI_DA) @Digits(integer = 7, fraction = 0, message = "phải là số đồng chẵn")
        private BigDecimal newWaterPrice;
        @NotNull @PositiveOrZero @Max(GioiHan.CHI_SO_TOI_DA)
        private Integer oldElectricity;
        @NotNull @PositiveOrZero @Max(GioiHan.CHI_SO_TOI_DA)
        private Integer newElectricity;
        @NotNull @PositiveOrZero @Max(GioiHan.CHI_SO_TOI_DA)
        private Integer oldWater;
        @NotNull @PositiveOrZero @Max(GioiHan.CHI_SO_TOI_DA)
        private Integer newWater;
        private Boolean isMeterReset;
    }

    @Getter @Setter @NoArgsConstructor @AllArgsConstructor @Builder
    public static class UtilityReadingResponse {
        private String billingCycle;
        private Integer electricUsage;
        private BigDecimal electricTotal;
        private Integer waterUsage;
        private BigDecimal waterTotal;
        private BigDecimal grandTotal;
        private String meterImageUrl;
    }
    @Getter @Setter @NoArgsConstructor @AllArgsConstructor @Builder
    public static class InvoiceHistoryResponse {
        private Long invoiceId;
        private String billingCycle;
        private LocalDate readingDate;
        private LocalDate dueDate;
        private BigDecimal totalAmount;
        private String status; // UNPAID, PAID
        private String meterImageUrl; // Ảnh bằng chứng chốt số

        // Chi tiết để hiển thị thêm nếu cần
        private Integer electricUsage;
        private Integer waterUsage;
    }
}
package com.example.QLPT.Funsion.landlady.Contract;

import jakarta.validation.constraints.*;
import com.example.QLPT.Config.GioiHan;
import lombok.AllArgsConstructor;
import lombok.Builder;
import lombok.Data;
import lombok.NoArgsConstructor;

import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.LocalDateTime;
import java.util.List;

/** DTO cho module HỢP ĐỒNG (chủ trọ + người thuê). */
public class ContractDTO {

    // ============================ YÊU CẦU ============================
    @Data
    public static class CreateRequest {
        @NotNull(message = "Chưa chọn phòng") @Positive
        private Long roomId;
        @NotNull(message = "Chưa chọn người thuê") @Positive
        private Long tenantId;
        @NotNull(message = "Chưa nhập ngày bắt đầu")
        private LocalDate startDate;
        /** null = hợp đồng không thời hạn. */
        private LocalDate endDate;
        @Positive(message = "Giá thuê phải lớn hơn 0") @DecimalMax(GioiHan.TIEN_TOI_DA) @Digits(integer = GioiHan.TIEN_CHU_SO, fraction = 0, message = "phải là số đồng chẵn, tối đa 1 tỷ")
        private BigDecimal monthlyRent;
        @PositiveOrZero(message = "Tiền cọc không hợp lệ") @DecimalMax(GioiHan.TIEN_TOI_DA) @Digits(integer = GioiHan.TIEN_CHU_SO, fraction = 0, message = "phải là số đồng chẵn, tối đa 1 tỷ")
        private BigDecimal depositAmount;
        /** true = đã nhận cọc ngay lúc ký. */
        private Boolean depositPaid;
        @Min(value = 1, message = "Ngày đóng tiền từ 1 đến 28") @Max(value = 28, message = "Ngày đóng tiền từ 1 đến 28")
        private Integer paymentDay;
        @Min(1) @Max(20)
        private Integer maxOccupants;
        @Min(0) @Max(180)
        private Integer noticeDays;
        @Size(max = 8000, message = "Điều khoản tối đa 8000 ký tự")
        private String terms;
        @Size(max = 1000)
        private String note;
    }

    @Data
    public static class UpdateRequest {
        private LocalDate endDate;
        @Positive @DecimalMax(GioiHan.TIEN_TOI_DA) @Digits(integer = GioiHan.TIEN_CHU_SO, fraction = 0, message = "phải là số đồng chẵn, tối đa 1 tỷ") private BigDecimal monthlyRent;
        @PositiveOrZero @DecimalMax(GioiHan.TIEN_TOI_DA) @Digits(integer = GioiHan.TIEN_CHU_SO, fraction = 0, message = "phải là số đồng chẵn, tối đa 1 tỷ") private BigDecimal depositAmount;
        @Min(1) @Max(28) private Integer paymentDay;
        @Min(1) @Max(20) private Integer maxOccupants;
        @Min(0) @Max(180) private Integer noticeDays;
        @Size(max = 8000) private String terms;
        @Size(max = 1000) private String note;
        @Size(max = 300) private String reason;
    }

    @Data
    public static class RenewRequest {
        @NotNull(message = "Chưa nhập ngày kết thúc mới")
        private LocalDate newEndDate;
        @Positive @DecimalMax(GioiHan.TIEN_TOI_DA) @Digits(integer = GioiHan.TIEN_CHU_SO, fraction = 0, message = "phải là số đồng chẵn, tối đa 1 tỷ") private BigDecimal newMonthlyRent;
        @Size(max = 300) private String reason;
    }

    @Data
    public static class DepositRequest {
        /** PAID / REFUNDED / FORFEITED / UNPAID */
        @NotBlank private String status;
        @PositiveOrZero @DecimalMax(GioiHan.TIEN_TOI_DA) @Digits(integer = GioiHan.TIEN_CHU_SO, fraction = 0, message = "phải là số đồng chẵn, tối đa 1 tỷ") private BigDecimal amount;
        @Size(max = 300) private String note;
    }

    @Data
    public static class TerminateRequest {
        /** LANDLORD / TENANT_REQUEST / EXPIRED / VIOLATION */
        @NotBlank(message = "Chưa chọn hình thức chấm dứt")
        @Pattern(regexp = "LANDLORD|TENANT_REQUEST|EXPIRED|VIOLATION", message = "Hình thức chấm dứt không hợp lệ")
        private String type;
        @NotBlank(message = "Vui lòng nhập lý do chấm dứt")
        @Size(max = 500)
        private String reason;
        /** Ngày trả phòng thực tế (mặc định hôm nay, không được ở tương lai quá 60 ngày). */
        private LocalDate endDate;
        /** Khấu trừ từ tiền cọc (hư hỏng, nợ…). */
        @PositiveOrZero @DecimalMax(GioiHan.TIEN_TOI_DA) @Digits(integer = GioiHan.TIEN_CHU_SO, fraction = 0, message = "phải là số đồng chẵn, tối đa 1 tỷ") private BigDecimal depositDeduction;
        /** true = vẫn chấm dứt dù còn hóa đơn chưa thanh toán (nợ được trừ vào cọc / ghi nhận). */
        private Boolean allowDebt;
        /** true (mặc định) = khóa tài khoản người thuê nếu không còn hợp đồng nào khác. */
        private Boolean lockAccount;
        /** true (mặc định) = thu hồi thẻ thông minh của người thuê ở phòng này. */
        private Boolean revokeCards;
    }

    @Data
    public static class LockRequest {
        @Size(max = 300) private String reason;
    }

    // ============================ PHẢN HỒI ============================
    @Data @Builder @NoArgsConstructor @AllArgsConstructor
    public static class Item {
        private Long id;
        private String contractCode;
        private String status;          // ACTIVE / EXPIRED / TERMINATED
        private String displayStatus;   // ACTIVE / EXPIRING / OVERDUE / EXPIRED / TERMINATED
        private Long roomId;
        private String roomNumber;
        private Long propertyId;
        private String propertyName;
        private Long tenantId;
        private String tenantName;
        private String tenantPhone;
        private String tenantStatus;
        private LocalDate startDate;
        private LocalDate endDate;
        private LocalDate actualEndDate;
        private Long daysRemaining;     // null = không thời hạn
        private BigDecimal monthlyRent;
        private BigDecimal depositAmount;
        private String depositStatus;
        private BigDecimal outstandingDebt;
        private boolean tampered;       // sai chữ ký số
    }

    @Data @Builder @NoArgsConstructor @AllArgsConstructor
    public static class Detail {
        private Item summary;
        private Integer paymentDay;
        private Integer maxOccupants;
        private Integer noticeDays;
        private String terms;
        private String note;
        private String tenantEmail;
        private String tenantIdentity;  // đã che: ********1234
        private String terminationType;
        private String terminationReason;
        private BigDecimal depositDeduction;
        private BigDecimal depositRefund;
        private LocalDateTime terminatedAt;
        private LocalDateTime signedAt;
        private String contentHash;
        private boolean hashValid;      // contentHash khớp nội dung hiện tại
        private List<HistoryItem> history;
        private List<InvoiceItem> invoices;
        private List<CardItem> cards;
        private List<String> lockers;
        private List<RoommateItem> roommates;
    }

    @Data @Builder @NoArgsConstructor @AllArgsConstructor
    public static class HistoryItem {
        private String action;
        private String reason;
        private String changedBy;
        private LocalDateTime at;
    }

    @Data @Builder @NoArgsConstructor @AllArgsConstructor
    public static class InvoiceItem {
        private Long id;
        private String billingCycle;
        private BigDecimal totalAmount;
        private BigDecimal paidAmount;
        private String status;
        private LocalDate dueDate;
    }

    @Data @Builder @NoArgsConstructor @AllArgsConstructor
    public static class CardItem {
        private Long id;
        private String maskedUid;
        private String status;
        private Integer lastKnownBalance;
    }

    @Data @Builder @NoArgsConstructor @AllArgsConstructor
    public static class RoommateItem {
        private Long id;
        private String fullName;
        private String status;
    }

    /** Xem trước khi trả phòng: mọi việc cần xử lý, để chủ trọ bấm 1 lần là xong. */
    @Data @Builder @NoArgsConstructor @AllArgsConstructor
    public static class CheckoutPreview {
        private Long contractId;
        private String contractCode;
        private String roomNumber;
        private String tenantName;
        private BigDecimal depositAmount;
        private String depositStatus;
        private BigDecimal outstandingDebt;
        private int unpaidInvoices;
        private BigDecimal suggestedDeduction;  // = min(nợ, cọc)
        private BigDecimal suggestedRefund;     // = cọc - khấu trừ
        private int activeCards;
        private int cardBalanceTotal;           // tiền còn trong ví thẻ (cần hoàn cho người thuê)
        private List<String> lockers;
        private int borrowedItems;
        private int activeRoommates;
        private boolean tenantHasOtherContracts;
        private List<String> warnings;
        private List<String> actions;           // những việc hệ thống sẽ tự làm
    }

    @Data @Builder @NoArgsConstructor @AllArgsConstructor
    public static class TerminateResult {
        private Long contractId;
        private String status;
        private boolean accountLocked;
        private int cardsRevoked;
        private int lockersReleased;
        private int roommatesMovedOut;
        private BigDecimal depositRefund;
        private BigDecimal depositDeduction;
        private String message;
    }

    @Data @Builder @NoArgsConstructor @AllArgsConstructor
    public static class Option {
        private Long id;
        private String label;
        private String sub;
        private BigDecimal price;
    }

    @Data @Builder @NoArgsConstructor @AllArgsConstructor
    public static class Options {
        private List<Option> availableRooms;
        private List<Option> tenants;
        private String defaultTerms;
    }
}

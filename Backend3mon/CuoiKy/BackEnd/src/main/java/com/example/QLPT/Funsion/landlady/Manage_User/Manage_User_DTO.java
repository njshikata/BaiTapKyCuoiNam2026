package com.example.QLPT.Funsion.landlady.Manage_User;

import jakarta.validation.constraints.*;
import lombok.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.List;

@Getter
@Setter
@NoArgsConstructor
@AllArgsConstructor
@Builder
public class Manage_User_DTO {
    private Long id;
    // C# luôn gửi họ tên khi tạo/sửa. Trước đây sửa thiếu trường thì họ tên / SĐT / CCCD bị xóa thành null.
    @NotBlank(message = "Họ tên không được để trống")
    @Size(max = 100, message = "Họ tên không vượt quá 100 ký tự")
    @Pattern(regexp = com.example.QLPT.Config.GioiHan.MAU_HO_TEN, message = "Họ tên chỉ được chứa chữ cái và khoảng trắng")
    private String fullName;
    /** Mật khẩu ban đầu khi chủ trọ tạo tài khoản (chỉ nhận, không bao giờ trả về). Bỏ trống = 123456. */
    @com.fasterxml.jackson.annotation.JsonProperty(access = com.fasterxml.jackson.annotation.JsonProperty.Access.WRITE_ONLY)
    @Size(min = 6, max = 72, message = "Mật khẩu phải từ 6 đến 72 ký tự")
    private String password;
    // @Email trước đây đặt nhầm lên trường password (nên báo "Mật khẩu: không đúng định dạng email")
    @Email(message = "Định dạng email không hợp lệ") @Size(max = 255)
    private String email;
    @Pattern(regexp = com.example.QLPT.Config.GioiHan.MAU_SDT_HOAC_RONG, message = "Số điện thoại phải gồm 10 chữ số và bắt đầu bằng số 0")
    private String phoneNumber;
    @Pattern(regexp = com.example.QLPT.Config.GioiHan.MAU_CCCD_HOAC_RONG, message = "Số CCCD/CMND phải gồm 9 hoặc 12 chữ số")
    private String identityCard;
    private String role;
    @Pattern(regexp = "^(ACTIVE|INACTIVE|BLOCKED)$", message = "Trạng thái phải là ACTIVE, INACTIVE hoặc BLOCKED")
    private String status;

    // ===== Thông tin thẻ thông minh cần (sửa ở đây => tự ghi lại xuống thẻ đang dùng) =====
    @com.example.QLPT.Config.NgaySinh(message = "Ngày sinh không hợp lệ: người thuê phải từ 15 đến 100 tuổi")
    private LocalDate dateOfBirth;
    @jakarta.validation.constraints.Size(max = 100, message = "Quê quán tối đa 100 ký tự")
    private String hometown;        // quê quán (ghi lên thẻ)
    /** Chỉ gửi lên khi đổi ảnh (Base64 JPEG/PNG). Không bao giờ trả về. */
    @com.fasterxml.jackson.annotation.JsonProperty(access = com.fasterxml.jackson.annotation.JsonProperty.Access.WRITE_ONLY)
    private String photoBase64;
    private Boolean hasPhoto;
    /** Kết quả ghi lại xuống thẻ sau khi cập nhật (null nếu không có thẻ). */
    private String cardSyncMessage;

    private List<RentedRoomInfo> rentedRooms;

    @Getter @Setter @NoArgsConstructor @AllArgsConstructor @Builder
    public static class RentedRoomInfo {
        private Long roomId;
        private String propertyName;
        private String roomNumber;
        private BigDecimal price;
        private Boolean isPaidThisMonth;
    }

    // --- MỚI: Lớp chứa thông tin Lịch sử Khách Thuê ---
    @Getter @Setter @NoArgsConstructor @AllArgsConstructor @Builder
    public static class TenantHistory {
        private Long contractId;
        private String propertyName;
        private String roomNumber;
        private LocalDate startDate;
        private LocalDate endDate;
        private String contractStatus; // ACTIVE, EXPIRED, TERMINATED
        private BigDecimal depositAmount;

        // Tổng hợp hóa đơn trong hợp đồng này
        private int totalInvoices;
        private int unpaidInvoices;
        private BigDecimal totalPaidAmount;
        private BigDecimal totalUnpaidAmount;
    }
}
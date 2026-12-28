package com.example.QLPT.Funsion.landlady.AddBoardingHouse;

import jakarta.validation.constraints.*;
import com.example.QLPT.Config.GioiHan;
import lombok.Data;
import java.math.BigDecimal;
import java.time.LocalDate;

public class LandlordManageDTOs {

    // 1. DTO Thêm Khu trọ
    @Data
    public static class CreatePropertyDTO {
        // "[DEMO] …" dành cho dữ liệu demo: nút xóa demo xóa mọi khu có tiền tố này (kèm hợp đồng, hóa đơn, thẻ)
        @NotBlank @Size(max = 255)
        @Pattern(regexp = "^(?i)(?!\\s*\\[DEMO\\]).*$", message = "không được bắt đầu bằng [DEMO] (dành cho dữ liệu demo)")
        private String name;
        @NotBlank @Size(max = 255)
        private String address;
        @Size(max = GioiHan.MO_TA_DO_DAI)
        private String description;
        @Size(max = GioiHan.MO_TA_DO_DAI)
        private String rules;
        @NotNull @Min(1) @Max(31)
        private Integer billingDay;
        // Hợp đồng và cách tính hạn hóa đơn chỉ hỗ trợ ngày 1..28 (tháng nào cũng có): trước đây cho 29..31 thì hợp đồng
        // ghi "ngày 30 hằng tháng" còn hóa đơn lặng lẽ lấy hạn = ngày chốt + 10 (nhật ký kiểm thử #76)
        @NotNull @Min(1) @Max(value = 28, message = "Ngày đóng tiền hằng tháng chỉ từ 1 đến 28")
        private Integer paymentDeadlineDay;
    }

    // 2. DTO Thêm Phòng trọ
    @Data
    public static class CreateRoomDTO {
        @NotNull @Positive
        private Long propertyId; // Bắt buộc phải biết thêm vào khu trọ nào
        @NotBlank @Size(max = GioiHan.SO_PHONG_DO_DAI)
        private String roomNumber;
        @Positive @DecimalMax(GioiHan.DIEN_TICH_TOI_DA) @Digits(integer = 4, fraction = 2)
        private BigDecimal area;
        @Positive @Max(GioiHan.SO_NGUOI_TOI_DA)
        private Integer maxCapacity;
        @NotNull @Positive @DecimalMax(GioiHan.TIEN_TOI_DA) @Digits(integer = GioiHan.TIEN_CHU_SO, fraction = 0, message = "phải là số đồng chẵn, tối đa 1 tỷ")
        private BigDecimal basePrice;
        @Size(max = GioiHan.TIEN_NGHI_DO_DAI)
        private String amenities; // VD: "Điều hòa, Nóng lạnh"
    }

    // 3. DTO Thêm Người thuê (Tạo hợp đồng)
    @Data
    public static class AssignTenantDTO {
        @NotNull @Positive
        private Long roomId;          // ID của phòng trống
        @NotBlank @Email @Size(max = 255)
        private String tenantEmail;   // Email của người thuê (Họ phải đăng ký tài khoản trước)
        private LocalDate startDate;  // Ngày bắt đầu thuê
        private LocalDate endDate;    // Ngày hết hạn hợp đồng
        @PositiveOrZero @DecimalMax(GioiHan.TIEN_TOI_DA) @Digits(integer = GioiHan.TIEN_CHU_SO, fraction = 0, message = "phải là số đồng chẵn, tối đa 1 tỷ")
        private BigDecimal deposit;   // Tiền cọc
    }
    // 4. DTO Thêm Nhiều Phòng Cùng Lúc (Theo tầng)
    @Data
    public static class CreateMultipleRoomsDTO {
        @NotNull @Positive
        private Long propertyId;
        @NotNull @Min(1) @Max(GioiHan.SO_TANG_TOI_DA)
        private Integer numberOfFloors; // Số lượng tầng (VD: 2)
        @NotNull @Min(1) @Max(GioiHan.PHONG_MOI_TANG_TOI_DA)
        private Integer roomsPerFloor;  // Số phòng mỗi tầng (VD: 5)

        // Các thông tin chung áp dụng cho tất cả các phòng này
        @Positive @DecimalMax(GioiHan.DIEN_TICH_TOI_DA) @Digits(integer = 4, fraction = 2)
        private BigDecimal area;
        @Positive @Max(GioiHan.SO_NGUOI_TOI_DA)
        private Integer maxCapacity;
        @NotNull @Positive @DecimalMax(GioiHan.TIEN_TOI_DA) @Digits(integer = GioiHan.TIEN_CHU_SO, fraction = 0, message = "phải là số đồng chẵn, tối đa 1 tỷ")
        private BigDecimal basePrice;
        @Size(max = GioiHan.TIEN_NGHI_DO_DAI)
        private String amenities;
    }
    @Data
    public static class UpdateRoomDTO {
        @Size(max = GioiHan.SO_PHONG_DO_DAI)
        private String roomNumber;
        @Positive @DecimalMax(GioiHan.DIEN_TICH_TOI_DA) @Digits(integer = 4, fraction = 2)
        private BigDecimal area;
        @Positive @Max(GioiHan.SO_NGUOI_TOI_DA)
        private Integer maxCapacity;
        @Positive @DecimalMax(GioiHan.TIEN_TOI_DA) @Digits(integer = GioiHan.TIEN_CHU_SO, fraction = 0, message = "phải là số đồng chẵn, tối đa 1 tỷ")
        private BigDecimal basePrice;
        @Size(max = GioiHan.TIEN_NGHI_DO_DAI)
        private String amenities;
        private String status; // Cho phép chủ trọ tự chỉnh trạng thái (AVAILABLE, RENTED, MAINTENANCE)
    }
}

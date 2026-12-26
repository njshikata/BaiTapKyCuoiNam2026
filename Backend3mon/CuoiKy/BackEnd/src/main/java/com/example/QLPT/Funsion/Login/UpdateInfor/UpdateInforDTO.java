package com.example.QLPT.Funsion.Login.UpdateInfor;

import jakarta.validation.constraints.*;
import lombok.Data;
import java.time.LocalDate;

@Data
public class UpdateInforDTO {
    // Các trường cập nhật cho bảng User
    // Trước đây chỉ giới hạn độ dài: nhận tên "<script>", tên toàn khoảng trắng, SĐT "abc", CCCD 3 số, ngày sinh 1800/2030
    @Size(max = 100, message = "Họ tên không vượt quá 100 ký tự")
    @Pattern(regexp = com.example.QLPT.Config.GioiHan.MAU_HO_TEN, message = "Họ tên chỉ được chứa chữ cái và khoảng trắng")
    private String fullName;
    @Pattern(regexp = "^0\\d{9}$", message = "Số điện thoại phải gồm 10 chữ số và bắt đầu bằng số 0")
    private String phoneNumber;
    @Pattern(regexp = "^(\\d{9}|\\d{12})$", message = "Số CCCD/CMND phải gồm 9 hoặc 12 chữ số")
    private String identityNumber;
    @Size(max = 255)
    @Pattern(regexp = "^(https?://|/)\\S*$", message = "Đường dẫn ảnh đại diện không hợp lệ")
    private String avatarUrl;

    // Các trường cập nhật bổ sung cho bảng TenantProfile
    @com.example.QLPT.Config.NgaySinh(message = "Ngày sinh không hợp lệ: phải từ 15 đến 100 tuổi")
    private LocalDate dateOfBirth; // Định dạng gửi lên: "YYYY-MM-DD" (VD: "2004-10-11")
    @Size(max = 100, message = "Quê quán tối đa 100 ký tự")
    @Pattern(regexp = "^(?=.*\\S).*$", message = "Quê quán không được để trống")
    private String hometown;
    @Size(max = 100, message = "Nghề nghiệp tối đa 100 ký tự")
    private String occupation;
}
package com.example.QLPT.Config;

/**
 * Giới hạn giá trị dùng chung cho kiểm tra dữ liệu (annotation trong DTO cần hằng số lúc biên dịch).
 * Trước đây chỉ chặn số âm: API nhận giá phòng 10^20, giá lẻ 0,5đ, diện tích 1 tỷ m², phòng 10.000 người.
 */
public final class GioiHan {
    private GioiHan() { }

    /** Tiền (VNĐ): số đồng chẵn, tối đa 1 tỷ. */
    public static final String TIEN_TOI_DA = "1000000000";
    public static final int TIEN_CHU_SO = 10;

    /** Diện tích phòng (m²): tối đa 1000, 2 chữ số thập phân. */
    public static final String DIEN_TICH_TOI_DA = "1000";

    /** Số người tối đa trong 1 phòng. */
    public static final int SO_NGUOI_TOI_DA = 20;

    public static final int SO_PHONG_DO_DAI = 20;
    public static final int TEN_DO_DAI = 255;
    public static final int MO_TA_DO_DAI = 2000;
    public static final int TIEN_NGHI_DO_DAI = 500;

    /** Tạo phòng hàng loạt: tối đa số tầng, số phòng mỗi tầng (số phòng dạng tầng + 2 chữ số). */
    public static final int SO_TANG_TOI_DA = 50;
    public static final int PHONG_MOI_TANG_TOI_DA = 50;

    /** Đơn giá điện (đ/kWh) và nước (đ/m³) tối đa, khớp form QuanTriQLPT. */
    public static final String GIA_DIEN_TOI_DA = "100000";
    public static final String GIA_NUOC_TOI_DA = "1000000";

    /** Chỉ số công tơ tối đa (8 chữ số). */
    public static final int CHI_SO_TOI_DA = 99_999_999;

    /** Tuổi người thuê (ngày sinh). */
    public static final int TUOI_TOI_THIEU = 15;
    public static final int TUOI_TOI_DA = 100;

    /** Họ tên: chữ cái (có dấu) và khoảng trắng, phải có ít nhất 1 chữ. */
    public static final String MAU_HO_TEN = "^(?=.*\\p{L})[\\p{L}\\s]+$";
    /** SĐT Việt Nam 10 số bắt đầu bằng 0; CCCD 12 số hoặc CMND 9 số. Cho phép rỗng ở form sửa (= không có). */
    public static final String MAU_SDT_HOAC_RONG = "^(0\\d{9})?$";
    public static final String MAU_CCCD_HOAC_RONG = "^(\\d{9}|\\d{12})?$";
}

package com.example.QLPT.Config;

import jakarta.validation.Constraint;
import jakarta.validation.ConstraintValidator;
import jakarta.validation.ConstraintValidatorContext;
import jakarta.validation.Payload;

import java.lang.annotation.*;
import java.time.LocalDate;

/**
 * Ngày sinh người thuê: đủ {@link GioiHan#TUOI_TOI_THIEU} đến {@link GioiHan#TUOI_TOI_DA} tuổi.
 * Trước đây chỉ có @Past (hoặc không có gì): nhận ngày sinh năm 1800, 2030, trẻ 5 tuổi – rồi ghi lên chip.
 * null hợp lệ (dùng kèm @NotNull khi bắt buộc).
 */
@Documented
@Target({ElementType.FIELD, ElementType.PARAMETER})
@Retention(RetentionPolicy.RUNTIME)
@Constraint(validatedBy = NgaySinh.KiemTra.class)
public @interface NgaySinh {
    String message() default "phải từ " + GioiHan.TUOI_TOI_THIEU + " đến " + GioiHan.TUOI_TOI_DA + " tuổi";
    Class<?>[] groups() default {};
    Class<? extends Payload>[] payload() default {};

    class KiemTra implements ConstraintValidator<NgaySinh, LocalDate> {
        @Override
        public boolean isValid(LocalDate v, ConstraintValidatorContext ctx) {
            if (v == null) return true;
            LocalDate homNay = LocalDate.now();
            return !v.isAfter(homNay.minusYears(GioiHan.TUOI_TOI_THIEU)) && v.isAfter(homNay.minusYears(GioiHan.TUOI_TOI_DA + 1));
        }
    }
}

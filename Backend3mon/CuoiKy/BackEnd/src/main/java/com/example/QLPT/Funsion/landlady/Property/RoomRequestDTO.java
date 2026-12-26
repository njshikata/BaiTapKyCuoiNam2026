package com.example.QLPT.Funsion.landlady.Property;

import jakarta.validation.constraints.*;
import com.example.QLPT.Config.GioiHan;
import lombok.Data;
import java.math.BigDecimal;

@Data
public class RoomRequestDTO {
    @NotBlank @Size(max = GioiHan.SO_PHONG_DO_DAI)
    private String roomNumber;
    @NotNull @Positive @DecimalMax(GioiHan.TIEN_TOI_DA) @Digits(integer = GioiHan.TIEN_CHU_SO, fraction = 0, message = "phải là số đồng chẵn, tối đa 1 tỷ")
    private BigDecimal basePrice;
}
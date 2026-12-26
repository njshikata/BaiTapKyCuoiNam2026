package com.example.QLPT.Funsion.landlady.Contract;

import lombok.RequiredArgsConstructor;
import lombok.extern.slf4j.Slf4j;
import org.springframework.boot.ApplicationArguments;
import org.springframework.boot.ApplicationRunner;
import org.springframework.core.annotation.Order;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Component;

/**
 * - Khởi động: hợp đồng cũ (trước module hợp đồng) được cấp số HĐ, điều khoản mặc định, mã băm + chữ ký số.
 * - 8h sáng mỗi ngày: nhắc người thuê + chủ trọ các hợp đồng còn ≤ 7 ngày / đã quá hạn (mỗi hợp đồng tối đa 3 ngày/lần).
 */
@Slf4j
@Component
@Order(3) // sau MaHoaDuLieuCu (1) và KiemTraChuKy (2): tránh đổi kiểu cột khi đã có câu lệnh được cache
@RequiredArgsConstructor
public class ContractJobs implements ApplicationRunner {

    private final ContractService service;

    @Override
    public void run(ApplicationArguments args) {
        try {
            int n = service.upgradeLegacy();
            if (n > 0) log.info("[HỢP ĐỒNG] Đã cấp số / ký số {} hợp đồng cũ", n);
        } catch (Exception e) {
            log.warn("[HỢP ĐỒNG] Không nâng cấp được hợp đồng cũ: {}", e.getMessage());
        }
    }

    @Scheduled(cron = "0 0 8 * * *")
    public void remind() {
        try {
            int n = service.remindExpiring();
            if (n > 0) log.info("[HỢP ĐỒNG] Đã nhắc {} hợp đồng sắp / đã hết hạn", n);
        } catch (Exception e) {
            log.warn("[HỢP ĐỒNG] Lỗi nhắc hết hạn: {}", e.getMessage());
        }
    }
}

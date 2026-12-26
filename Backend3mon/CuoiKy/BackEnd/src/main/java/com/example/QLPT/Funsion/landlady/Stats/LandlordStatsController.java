package com.example.QLPT.Funsion.landlady.Stats;

import lombok.RequiredArgsConstructor;
import org.springframework.web.bind.annotation.*;

import java.util.List;
import java.util.Map;

/** GET /api/landlord/stats – tổng quan;  GET /api/landlord/activity – nhật ký thao tác của chính chủ trọ. */
@RestController
@RequestMapping("/api/landlord")
@RequiredArgsConstructor
public class LandlordStatsController {

    private final LandlordStatsService service;
    private final LandlordReportService reports;

    /**
     * Báo cáo chi tiết: doanh thu theo tháng/quý/năm, theo khoản (phòng, điện, nước, từng dịch vụ),
     * điện nước tiêu thụ, theo khu/phòng, công nợ & tuổi nợ, dòng tiền theo hình thức thanh toán, ví thẻ.
     * group = MONTH | QUARTER | YEAR; from/to = yyyy-MM; propertyId tùy chọn.
     */
    @GetMapping("/reports")
    public Map<String, Object> reports(@RequestParam(defaultValue = "MONTH") String group,
                                       @RequestParam(required = false) String from,
                                       @RequestParam(required = false) String to,
                                       @RequestParam(required = false) Long propertyId) {
        return reports.report(group, from, to, propertyId);
    }

    @GetMapping("/stats")
    public Map<String, Object> stats() {
        return service.overview();
    }

    @GetMapping("/activity")
    public List<Map<String, Object>> activity(@RequestParam(defaultValue = "0") int page, @RequestParam(defaultValue = "30") int size) {
        return service.activity(page, size);
    }
}

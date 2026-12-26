package com.example.QLPT.Funsion.landlady.Stats;

import com.example.QLPT.Enity.*;
import com.example.QLPT.Enity.Enum.Enum;
import com.example.QLPT.Repository.*;
import com.example.QLPT.Security.KiemQuyenSoHuu;
import lombok.RequiredArgsConstructor;
import org.springframework.data.domain.PageRequest;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.YearMonth;
import java.time.temporal.ChronoUnit;
import java.util.*;
import java.util.stream.Collectors;

/** TỔNG QUAN cho chủ trọ: phòng, hợp đồng, doanh thu, công nợ, cọc, thẻ, hoạt động gần đây. */
@Service
@RequiredArgsConstructor
public class LandlordStatsService {

    private final KiemQuyenSoHuu soHuu;
    private final PropertyRepository properties;
    private final RoomRepository rooms;
    private final ContractRepository contracts;
    private final InvoiceRepository invoices;
    private final SmartCardRepository cards;
    private final SystemAuditLogRepository auditLogs;

    @Transactional(readOnly = true)
    public Map<String, Object> overview() {
        User me = soHuu.nguoiDangNhap();
        LocalDate today = LocalDate.now();
        Map<String, Object> out = new LinkedHashMap<>();

        out.put("properties", properties.findByLandlordIdAndDeletedAtIsNull(me.getId()).size());
        List<Room> rs = rooms.findByLandlordEmail(me.getEmail());
        long rented = rs.stream().filter(r -> r.getStatus() == Enum.RoomStatus.RENTED).count();
        long available = rs.stream().filter(r -> r.getStatus() == Enum.RoomStatus.AVAILABLE).count();
        long maintenance = rs.stream().filter(r -> r.getStatus() == Enum.RoomStatus.MAINTENANCE).count();
        out.put("rooms", Map.of("total", rs.size(), "rented", rented, "available", available, "maintenance", maintenance,
                "occupancyRate", rs.isEmpty() ? 0 : Math.round(rented * 1000.0 / rs.size()) / 10.0));

        List<Contract> all = contracts.findAllOfLandlord(me.getId());
        List<Contract> active = all.stream().filter(c -> c.getStatus() == Enum.ContractStatus.ACTIVE).collect(Collectors.toList());
        long expiring = active.stream().filter(c -> c.getEndDate() != null
                && !c.getEndDate().isBefore(today) && ChronoUnit.DAYS.between(today, c.getEndDate()) <= 30).count();
        long overdue = active.stream().filter(c -> c.getEndDate() != null && c.getEndDate().isBefore(today)).count();
        BigDecimal depositsHeld = active.stream().filter(c -> c.getDepositStatus() == Enum.DepositStatus.PAID)
                .map(c -> nz(c.getDepositAmount())).reduce(BigDecimal.ZERO, BigDecimal::add);
        BigDecimal expectedRent = active.stream().map(c -> c.getMonthlyRent() != null ? c.getMonthlyRent() : nz(c.getRoom().getBasePrice()))
                .reduce(BigDecimal.ZERO, BigDecimal::add);
        long lockedTenants = all.stream().map(Contract::getTenant).distinct()
                .filter(u -> u.getStatus() == Enum.UserStatus.BLOCKED).count();
        long endedThisMonth = all.stream().filter(c -> c.getActualEndDate() != null
                && YearMonth.from(c.getActualEndDate()).equals(YearMonth.from(today))).count();
        out.put("contracts", Map.of("active", active.size(), "expiringIn30Days", expiring, "overdue", overdue,
                "total", all.size(), "endedThisMonth", endedThisMonth, "lockedTenants", lockedTenants));
        out.put("depositsHeld", depositsHeld);
        out.put("expectedMonthlyRent", expectedRent);

        // Hóa đơn / doanh thu
        List<Long> ids = all.stream().map(Contract::getId).collect(Collectors.toList());
        List<Invoice> invs = ids.isEmpty() ? List.of() : invoices.findByContractIdIn(ids).stream()
                .filter(i -> i.getDeletedAt() == null).collect(Collectors.toList());
        BigDecimal debt = BigDecimal.ZERO;
        long overdueInvoices = 0, unpaidInvoices = 0;
        for (Invoice i : invs) {
            if (i.getStatus() == Enum.InvoiceStatus.PAID) continue;
            BigDecimal d = nz(i.getTotalAmount()).subtract(nz(i.getPaidAmount()));
            if (d.signum() <= 0) continue;
            debt = debt.add(d);
            unpaidInvoices++;
            if (i.getDueDate() != null && i.getDueDate().isBefore(today)) overdueInvoices++;
        }
        out.put("outstandingDebt", debt);
        out.put("unpaidInvoices", unpaidInvoices);
        out.put("overdueInvoices", overdueInvoices);

        // Doanh thu 6 tháng gần nhất (theo kỳ hóa đơn MM-yyyy)
        Map<String, BigDecimal[]> byCycle = new HashMap<>();
        for (Invoice i : invs) {
            if (i.getBillingCycle() == null) continue;
            BigDecimal[] v = byCycle.computeIfAbsent(i.getBillingCycle(), k -> new BigDecimal[]{BigDecimal.ZERO, BigDecimal.ZERO});
            v[0] = v[0].add(nz(i.getTotalAmount()));
            v[1] = v[1].add(nz(i.getPaidAmount()));
        }
        List<Map<String, Object>> months = new ArrayList<>();
        for (int k = 5; k >= 0; k--) {
            YearMonth ym = YearMonth.from(today).minusMonths(k);
            String cycle = String.format("%02d-%d", ym.getMonthValue(), ym.getYear());
            BigDecimal[] v = byCycle.getOrDefault(cycle, new BigDecimal[]{BigDecimal.ZERO, BigDecimal.ZERO});
            months.add(Map.of("cycle", cycle, "billed", v[0], "collected", v[1]));
        }
        out.put("revenue", months);
        Map<String, Object> cur = months.get(months.size() - 1);
        out.put("collectedThisMonth", cur.get("collected"));
        out.put("billedThisMonth", cur.get("billed"));

        // Thẻ thông minh
        Map<String, Long> cardCount = new LinkedHashMap<>();
        for (Enum.CardStatus st : Enum.CardStatus.values()) cardCount.put(st.name(), 0L);
        for (Object[] row : cards.countByStatusForLandlord(me.getId())) cardCount.put(String.valueOf(row[0]), (Long) row[1]);
        out.put("cards", cardCount);
        return out;
    }

    @Transactional(readOnly = true)
    public List<Map<String, Object>> activity(int page, int size) {
        User me = soHuu.nguoiDangNhap();
        return auditLogs.findByUserIdOrderByCreatedAtDesc(me.getId(), PageRequest.of(Math.max(0, page), Math.min(Math.max(size, 1), 100)))
                .stream().map(a -> {
                    Map<String, Object> m = new LinkedHashMap<>();
                    m.put("id", a.getId());
                    m.put("action", a.getActionType());
                    m.put("table", a.getTableName());
                    m.put("recordId", a.getRecordId());
                    m.put("ip", a.getIpAddress());
                    m.put("at", a.getCreatedAt());
                    return m;
                }).collect(Collectors.toList());
    }

    private static BigDecimal nz(BigDecimal b) {
        return b == null ? BigDecimal.ZERO : b;
    }
}

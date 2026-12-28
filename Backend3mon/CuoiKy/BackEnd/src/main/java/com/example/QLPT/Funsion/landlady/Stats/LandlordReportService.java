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
import java.math.RoundingMode;
import java.time.LocalDate;
import java.time.LocalDateTime;
import java.time.YearMonth;
import java.time.temporal.ChronoUnit;
import java.util.*;
import java.util.stream.Collectors;

/**
 * BÁO CÁO TÀI CHÍNH & VẬN HÀNH cho chủ trọ.
 *
 * <p>Doanh thu tính theo <b>kỳ hóa đơn</b> (MM-yyyy) – gộp theo tháng / quý / năm – và tách theo khoản:
 * tiền phòng, điện, nước, từng dịch vụ. Hóa đơn mới có chi tiết từng dòng (invoice_details); hóa đơn cũ
 * chưa có chi tiết được <i>ước tính</i> từ chỉ số công tơ + đơn giá hiện hành (và được đánh dấu rõ).</p>
 *
 * <p>Công nợ & tuổi nợ luôn tính tại <b>thời điểm hiện tại</b> trên toàn bộ hóa đơn còn mở.
 * Dòng tiền (thanh toán) tính theo <b>ngày thu tiền thực tế</b>.</p>
 */
@Service
@RequiredArgsConstructor
public class LandlordReportService {

    private final KiemQuyenSoHuu soHuu;
    private final RoomRepository rooms;
    private final ContractRepository contracts;
    private final InvoiceRepository invoices;
    private final InvoiceDetailRepository details;
    private final PaymentRepository payments;
    private final UtilityReadingRepository readings;
    private final RoomServiceRepository roomServices;
    private final CardTransactionRepository cardTx;
    private final PropertyRepository khuTro;

    private static final BigDecimal ZERO = BigDecimal.ZERO;

    /** Một hóa đơn đã được phân tích thành các khoản. */
    private static final class Dong {
        Invoice inv; Contract c; YearMonth ky;
        BigDecimal tong = ZERO, daThu = ZERO, no = ZERO;
        BigDecimal phong = ZERO, dien = ZERO, nuoc = ZERO, dichVu = ZERO, giam = ZERO, phuThu = ZERO;
        BigDecimal kWh = ZERO, m3 = ZERO;
        boolean uocTinh;
        final Map<String, BigDecimal[]> dv = new LinkedHashMap<>(); // tên -> {tiền, số lượng}
        final Map<String, String> donVi = new HashMap<>();
    }

    @Transactional(readOnly = true)
    public Map<String, Object> report(String group, String from, String to, Long propertyId) {
        User me = soHuu.nguoiDangNhap();
        LocalDate today = LocalDate.now();
        // Trước đây giá trị sai bị bỏ qua lặng lẽ: group=XYZ vẫn trả "group":"XYZ" (tính theo tháng), from=abc dùng mặc định,
        // propertyId của người khác / không tồn tại vẫn trả báo cáo rỗng như thật.
        String g = group == null || group.isBlank() ? "MONTH" : group.trim().toUpperCase(Locale.ROOT);
        if (!Set.of("MONTH", "QUARTER", "YEAR").contains(g)) throw new IllegalArgumentException("Nhóm báo cáo phải là MONTH, QUARTER hoặc YEAR");
        if (from != null && !from.isBlank() && parseCycle(from) == null) throw new IllegalArgumentException("Từ kỳ không hợp lệ (dạng yyyy-MM)");
        if (to != null && !to.isBlank() && parseCycle(to) == null) throw new IllegalArgumentException("Đến kỳ không hợp lệ (dạng yyyy-MM)");
        if (propertyId != null && khuTro.findByLandlordIdAndDeletedAtIsNull(me.getId()).stream().noneMatch(p -> p.getId().equals(propertyId))) {
            throw new IllegalArgumentException("Không tìm thấy khu trọ của bạn");
        }
        YearMonth den0 = parseYm(to, YearMonth.from(today));
        YearMonth tu0 = parseYm(from, den0.minusMonths(11));
        if (tu0.isAfter(den0)) { YearMonth t = tu0; tu0 = den0; den0 = t; }
        if (ChronoUnit.MONTHS.between(tu0, den0) > 120) tu0 = den0.minusMonths(120); // tối đa 10 năm
        final YearMonth tu = tu0, den = den0;

        // ---------- Dữ liệu gốc ----------
        List<Contract> hd = contracts.findAllOfLandlord(me.getId()).stream()
                .filter(c -> propertyId == null || Objects.equals(c.getRoom().getProperty().getId(), propertyId))
                .collect(Collectors.toList());
        List<Room> phong = rooms.findByLandlordEmail(me.getEmail()).stream()
                .filter(r -> r.getDeletedAt() == null)
                .filter(r -> propertyId == null || (r.getProperty() != null && Objects.equals(r.getProperty().getId(), propertyId)))
                .collect(Collectors.toList());
        Map<Long, Contract> hdTheoId = hd.stream().collect(Collectors.toMap(Contract::getId, c -> c, (a, b) -> a));
        List<Invoice> hoaDon = hdTheoId.isEmpty() ? List.of() : invoices.findByContractIdIn(hdTheoId.keySet()).stream()
                .filter(i -> i.getDeletedAt() == null).collect(Collectors.toList());
        Set<Long> invIds = hoaDon.stream().map(Invoice::getId).collect(Collectors.toSet());
        Map<Long, List<InvoiceDetail>> ctTheoHd = invIds.isEmpty() ? Map.of() : details.findByInvoiceIdIn(invIds).stream()
                .collect(Collectors.groupingBy(d -> d.getInvoice().getId()));
        Map<Long, List<Payment>> ttTheoHd = invIds.isEmpty() ? Map.of() : payments.findByInvoiceIdIn(invIds).stream()
                .collect(Collectors.groupingBy(p -> p.getInvoice().getId()));
        Set<Long> roomIds = new HashSet<>();
        phong.forEach(r -> roomIds.add(r.getId()));
        hd.forEach(c -> roomIds.add(c.getRoom().getId()));
        Map<String, UtilityReading> chiSo = new HashMap<>();
        if (!roomIds.isEmpty()) for (UtilityReading u : readings.findByRoomIdIn(roomIds)) {
            String k = u.getRoom().getId() + "|" + norm(u.getBillingCycle());
            UtilityReading cu = chiSo.get(k);
            if (cu == null || u.getId() > cu.getId()) chiSo.put(k, u);
        }
        Map<Long, BigDecimal[]> giaDienNuoc = new HashMap<>(); // roomId -> {điện, nước}
        if (!roomIds.isEmpty()) for (RoomService rs : roomServices.findByRoomIds(roomIds)) {
            String n = rs.getService().getName().trim().toLowerCase(Locale.ROOT);
            BigDecimal gia = rs.getCustomPrice() != null ? rs.getCustomPrice() : nz(rs.getService().getDefaultPrice());
            BigDecimal[] v = giaDienNuoc.computeIfAbsent(rs.getRoom().getId(), k -> new BigDecimal[]{ZERO, ZERO});
            if (n.equals("điện")) v[0] = gia; else if (n.equals("nước")) v[1] = gia;
        }

        // ---------- Phân tích từng hóa đơn ----------
        List<Dong> tatCa = new ArrayList<>();
        for (Invoice i : hoaDon) {
            YearMonth ky = parseCycle(i.getBillingCycle());
            if (ky == null) continue;
            Dong d = new Dong();
            d.inv = i; d.c = hdTheoId.get(i.getContract().getId()); d.ky = ky;
            d.tong = nz(i.getTotalAmount());
            d.daThu = i.getPaidAmount() != null ? i.getPaidAmount()
                    : (i.getStatus() == Enum.InvoiceStatus.PAID ? d.tong : ZERO);
            if (d.daThu.compareTo(d.tong) > 0) d.daThu = d.tong;
            d.no = d.tong.subtract(d.daThu).max(ZERO);
            List<InvoiceDetail> ct = ctTheoHd.getOrDefault(i.getId(), List.of());
            if (!ct.isEmpty()) {
                for (InvoiceDetail x : ct) {
                    BigDecimal a = nz(x.getAmount());
                    String loai = x.getCategory() == null ? "SERVICE" : x.getCategory();
                    switch (loai) {
                        case "ROOM" -> d.phong = d.phong.add(a);
                        case "ELECTRIC" -> { d.dien = d.dien.add(a); d.kWh = d.kWh.add(nz(x.getQuantity())); }
                        case "WATER" -> { d.nuoc = d.nuoc.add(a); d.m3 = d.m3.add(nz(x.getQuantity())); }
                        case "DISCOUNT" -> d.giam = d.giam.add(a.abs());
                        case "SURCHARGE" -> d.phuThu = d.phuThu.add(a);
                        default -> {
                            d.dichVu = d.dichVu.add(a);
                            String ten = x.getDescription() == null ? "Dịch vụ khác" : x.getDescription().trim();
                            BigDecimal[] v = d.dv.computeIfAbsent(ten, k -> new BigDecimal[]{ZERO, ZERO});
                            v[0] = v[0].add(a); v[1] = v[1].add(nz(x.getQuantity()));
                            if (x.getUnit() != null) d.donVi.put(ten, x.getUnit());
                        }
                    }
                }
            } else {
                // Hóa đơn cũ: ước tính từ chỉ số công tơ + đơn giá hiện hành
                d.uocTinh = true;
                Long rid = i.getContract().getRoom().getId();
                UtilityReading u = chiSo.get(rid + "|" + norm(i.getBillingCycle()));
                BigDecimal[] gia = giaDienNuoc.getOrDefault(rid, new BigDecimal[]{ZERO, ZERO});
                if (u != null) {
                    d.kWh = BigDecimal.valueOf(suDung(u.getOldElectricity(), u.getNewElectricity(), u.getIsMeterReset()));
                    d.m3 = BigDecimal.valueOf(suDung(u.getOldWater(), u.getNewWater(), u.getIsMeterReset()));
                    d.dien = d.kWh.multiply(gia[0]);
                    d.nuoc = d.m3.multiply(gia[1]);
                }
                BigDecimal tienPhong = i.getRoomAmount() != null ? i.getRoomAmount()
                        : (d.c != null && d.c.getMonthlyRent() != null ? d.c.getMonthlyRent() : nz(i.getContract().getRoom().getBasePrice()));
                BigDecimal conLai = d.tong.subtract(d.dien).subtract(d.nuoc);
                if (conLai.signum() < 0) { // đơn giá đã đổi -> co giãn để khớp tổng
                    BigDecimal dn = d.dien.add(d.nuoc);
                    if (dn.signum() > 0) {
                        d.dien = d.tong.multiply(d.dien).divide(dn, 0, RoundingMode.HALF_UP);
                        d.nuoc = d.tong.subtract(d.dien);
                    }
                    conLai = ZERO;
                }
                d.phong = tienPhong.min(conLai).max(ZERO);
                BigDecimal khac = conLai.subtract(d.phong).max(ZERO);
                if (khac.signum() > 0) {
                    d.dichVu = khac;
                    d.dv.put("Dịch vụ khác (ước tính)", new BigDecimal[]{khac, ZERO});
                }
            }
            tatCa.add(d);
        }

        List<Dong> trongKy = tatCa.stream().filter(d -> !d.ky.isBefore(tu) && !d.ky.isAfter(den)).collect(Collectors.toList());
        Map<String, Object> out = new LinkedHashMap<>();
        out.put("group", g);
        out.put("from", tu.toString());
        out.put("to", den.toString());
        out.put("propertyId", propertyId);
        out.put("generatedAt", LocalDateTime.now());

        // ---------- Tổng hợp ----------
        Map<String, Object> tong = tongHop(trongKy);
        long thang = ChronoUnit.MONTHS.between(tu, den) + 1;
        YearMonth tuTruoc = tu.minusMonths(thang), denTruoc = tu.minusMonths(1);
        Map<String, Object> truoc = tongHop(tatCa.stream().filter(d -> !d.ky.isBefore(tuTruoc) && !d.ky.isAfter(denTruoc)).collect(Collectors.toList()));
        tong.put("prevFrom", tuTruoc.toString());
        tong.put("prevTo", denTruoc.toString());
        tong.put("prevBilled", truoc.get("billed"));
        tong.put("prevCollected", truoc.get("collected"));
        tong.put("prevKWh", truoc.get("kWh"));
        tong.put("prevM3", truoc.get("m3"));
        tong.put("billedGrowth", tangTruong((BigDecimal) tong.get("billed"), (BigDecimal) truoc.get("billed")));
        tong.put("collectedGrowth", tangTruong((BigDecimal) tong.get("collected"), (BigDecimal) truoc.get("collected")));
        tong.put("months", thang);
        tong.put("avgBilledPerMonth", div((BigDecimal) tong.get("billed"), BigDecimal.valueOf(thang)));
        long phongCoHd = trongKy.stream().map(d -> d.inv.getContract().getRoom().getId()).distinct().count();
        tong.put("billedRooms", phongCoHd);
        tong.put("avgPerRoomMonth", div((BigDecimal) tong.get("billed"),
                BigDecimal.valueOf(Math.max(1, trongKy.stream().map(d -> d.inv.getContract().getRoom().getId() + "|" + d.ky).distinct().count()))));
        // Tình trạng hiện tại
        List<Contract> dangThue = hd.stream().filter(c -> c.getStatus() == Enum.ContractStatus.ACTIVE).collect(Collectors.toList());
        long daThue = phong.stream().filter(r -> r.getStatus() == Enum.RoomStatus.RENTED).count();
        tong.put("rooms", phong.size());
        tong.put("rentedRooms", daThue);
        tong.put("occupancyRate", phong.isEmpty() ? 0 : Math.round(daThue * 1000.0 / phong.size()) / 10.0);
        tong.put("activeContracts", dangThue.size());
        tong.put("depositsHeld", dangThue.stream().filter(c -> c.getDepositStatus() == Enum.DepositStatus.PAID)
                .map(c -> nz(c.getDepositAmount())).reduce(ZERO, BigDecimal::add));
        tong.put("expectedMonthlyRent", dangThue.stream().map(c -> c.getMonthlyRent() != null ? c.getMonthlyRent() : nz(c.getRoom().getBasePrice()))
                .reduce(ZERO, BigDecimal::add));
        tong.put("potentialMonthlyRent", phong.stream().map(r -> nz(r.getBasePrice())).reduce(ZERO, BigDecimal::add));
        BigDecimal noHienTai = tatCa.stream().map(d -> d.no).reduce(ZERO, BigDecimal::add);
        tong.put("totalDebtNow", noHienTai);
        out.put("summary", tong);

        // ---------- Theo kỳ (tháng / quý / năm) ----------
        LinkedHashMap<String, List<Dong>> theoKy = new LinkedHashMap<>();
        for (YearMonth y = tu; !y.isAfter(den); y = y.plusMonths(1)) theoKy.computeIfAbsent(nhan(y, g), k -> new ArrayList<>());
        for (Dong d : trongKy) theoKy.get(nhan(d.ky, g)).add(d);
        List<Map<String, Object>> ky = new ArrayList<>();
        theoKy.forEach((k, ds) -> {
            Map<String, Object> m = tongHop(ds);
            m.put("period", k);
            m.put("readings", ds.stream().filter(d -> d.kWh.signum() > 0 || d.m3.signum() > 0).count());
            ky.add(m);
        });
        out.put("periods", ky);

        // ---------- Theo khoản thu / dịch vụ ----------
        BigDecimal tongThu = (BigDecimal) tong.get("billed");
        List<Map<String, Object>> khoan = new ArrayList<>();
        khoan.add(khoanThu("Tiền phòng", "ROOM", sum(trongKy, d -> d.phong), BigDecimal.valueOf(trongKy.stream().filter(d -> d.phong.signum() > 0).count()), "tháng", trongKy.stream().filter(d -> d.phong.signum() > 0).count(), tongThu));
        khoan.add(khoanThu("Điện", "ELECTRIC", sum(trongKy, d -> d.dien), sum(trongKy, d -> d.kWh), "kWh", trongKy.stream().filter(d -> d.dien.signum() > 0).count(), tongThu));
        khoan.add(khoanThu("Nước", "WATER", sum(trongKy, d -> d.nuoc), sum(trongKy, d -> d.m3), "m³", trongKy.stream().filter(d -> d.nuoc.signum() > 0).count(), tongThu));
        Map<String, BigDecimal[]> dvGop = new TreeMap<>();
        Map<String, String> dvDonVi = new HashMap<>();
        Map<String, Long> dvSoHd = new HashMap<>();
        for (Dong d : trongKy) d.dv.forEach((ten, v) -> {
            BigDecimal[] t = dvGop.computeIfAbsent(ten, k -> new BigDecimal[]{ZERO, ZERO});
            t[0] = t[0].add(v[0]); t[1] = t[1].add(v[1]);
            dvSoHd.merge(ten, 1L, Long::sum);
            if (d.donVi.containsKey(ten)) dvDonVi.put(ten, d.donVi.get(ten));
        });
        dvGop.forEach((ten, v) -> khoan.add(khoanThu(ten, "SERVICE", v[0], v[1], dvDonVi.getOrDefault(ten, ""), dvSoHd.getOrDefault(ten, 0L), tongThu)));
        BigDecimal giam = sum(trongKy, d -> d.giam), phuThu = sum(trongKy, d -> d.phuThu);
        if (phuThu.signum() > 0) khoan.add(khoanThu("Phụ thu", "SURCHARGE", phuThu, ZERO, "", trongKy.stream().filter(d -> d.phuThu.signum() > 0).count(), tongThu));
        if (giam.signum() > 0) khoan.add(khoanThu("Giảm trừ", "DISCOUNT", giam.negate(), ZERO, "", trongKy.stream().filter(d -> d.giam.signum() > 0).count(), tongThu));
        out.put("services", khoan);

        // Doanh thu từng dịch vụ theo kỳ (ma trận kỳ × khoản)
        List<String> tenCot = new ArrayList<>(List.of("Tiền phòng", "Điện", "Nước"));
        tenCot.addAll(dvGop.keySet());
        List<Map<String, Object>> maTran = new ArrayList<>();
        theoKy.forEach((k, ds) -> {
            Map<String, Object> m = new LinkedHashMap<>();
            m.put("period", k);
            m.put("Tiền phòng", sum(ds, d -> d.phong));
            m.put("Điện", sum(ds, d -> d.dien));
            m.put("Nước", sum(ds, d -> d.nuoc));
            for (String ten : dvGop.keySet()) m.put(ten, ds.stream().map(d -> d.dv.containsKey(ten) ? d.dv.get(ten)[0] : ZERO).reduce(ZERO, BigDecimal::add));
            m.put("total", sum(ds, d -> d.tong));
            maTran.add(m);
        });
        out.put("serviceColumns", tenCot);
        out.put("serviceByPeriod", maTran);

        // ---------- Điện nước ----------
        List<Map<String, Object>> dn = new ArrayList<>();
        theoKy.forEach((k, ds) -> {
            Map<String, Object> m = new LinkedHashMap<>();
            long soPhong = ds.stream().filter(d -> d.kWh.signum() > 0 || d.m3.signum() > 0).map(d -> d.inv.getContract().getRoom().getId() + "|" + d.ky).distinct().count();
            BigDecimal kwh = sum(ds, d -> d.kWh), m3 = sum(ds, d -> d.m3), td = sum(ds, d -> d.dien), tn = sum(ds, d -> d.nuoc);
            m.put("period", k);
            m.put("roomReadings", soPhong);
            m.put("kWh", kwh);
            m.put("electricAmount", td);
            m.put("avgKWh", div(kwh, BigDecimal.valueOf(Math.max(1, soPhong))));
            m.put("avgElectricPrice", div(td, kwh));
            m.put("m3", m3);
            m.put("waterAmount", tn);
            m.put("avgM3", div(m3, BigDecimal.valueOf(Math.max(1, soPhong))));
            m.put("avgWaterPrice", div(tn, m3));
            dn.add(m);
        });
        out.put("utilities", dn);

        // ---------- Theo khu trọ ----------
        Map<Long, Map<String, Object>> khu = new LinkedHashMap<>();
        for (Room r : phong) {
            if (r.getProperty() == null) continue;
            Map<String, Object> m = khu.computeIfAbsent(r.getProperty().getId(), k -> moKhu(r.getProperty()));
            m.put("rooms", (Integer) m.get("rooms") + 1);
            if (r.getStatus() == Enum.RoomStatus.RENTED) m.put("rented", (Integer) m.get("rented") + 1);
            m.put("potentialRent", ((BigDecimal) m.get("potentialRent")).add(nz(r.getBasePrice())));
        }
        Map<Long, List<Dong>> dongTheoKhu = trongKy.stream().collect(Collectors.groupingBy(d -> d.inv.getContract().getRoom().getProperty().getId()));
        dongTheoKhu.forEach((pid, ds) -> {
            Map<String, Object> m = khu.computeIfAbsent(pid, k -> moKhu(ds.get(0).inv.getContract().getRoom().getProperty()));
            m.putAll(tongHop(ds));
        });
        for (Map<String, Object> m : khu.values()) {
            int r = (Integer) m.get("rooms");
            m.put("occupancyRate", r == 0 ? 0 : Math.round((Integer) m.get("rented") * 1000.0 / r) / 10.0);
            m.putIfAbsent("billed", ZERO); m.putIfAbsent("collected", ZERO); m.putIfAbsent("debt", ZERO);
            m.putIfAbsent("kWh", ZERO); m.putIfAbsent("m3", ZERO); m.putIfAbsent("invoices", 0L);
            m.put("debtNow", tatCa.stream().filter(d -> Objects.equals(d.inv.getContract().getRoom().getProperty().getId(), m.get("id")))
                    .map(d -> d.no).reduce(ZERO, BigDecimal::add));
        }
        out.put("properties", new ArrayList<>(khu.values()));

        // ---------- Theo phòng ----------
        Map<Long, List<Dong>> dongTheoPhong = trongKy.stream().collect(Collectors.groupingBy(d -> d.inv.getContract().getRoom().getId()));
        Map<Long, Contract> hdHienTai = new HashMap<>();
        for (Contract c : dangThue) hdHienTai.put(c.getRoom().getId(), c);
        List<Map<String, Object>> dsPhong = new ArrayList<>();
        Map<Long, Room> phongTheoId = new LinkedHashMap<>();
        phong.forEach(r -> phongTheoId.put(r.getId(), r));
        dongTheoPhong.keySet().forEach(id -> phongTheoId.computeIfAbsent(id, k -> dongTheoPhong.get(k).get(0).inv.getContract().getRoom()));
        for (Room r : phongTheoId.values()) {
            List<Dong> ds = dongTheoPhong.getOrDefault(r.getId(), List.of());
            Map<String, Object> m = tongHop(ds);
            Contract c = hdHienTai.get(r.getId());
            m.put("roomId", r.getId());
            m.put("room", r.getRoomNumber());
            m.put("property", r.getProperty() != null ? r.getProperty().getName() : "");
            m.put("status", r.getStatus() != null ? r.getStatus().name() : "");
            m.put("basePrice", nz(r.getBasePrice()));
            m.put("tenant", c != null ? c.getTenant().getFullName() : "");
            long soKy = ds.stream().map(d -> d.ky).distinct().count();
            m.put("avgKWh", div((BigDecimal) m.get("kWh"), BigDecimal.valueOf(Math.max(1, soKy))));
            m.put("avgM3", div((BigDecimal) m.get("m3"), BigDecimal.valueOf(Math.max(1, soKy))));
            m.put("debtNow", tatCa.stream().filter(d -> Objects.equals(d.inv.getContract().getRoom().getId(), r.getId()))
                    .map(d -> d.no).reduce(ZERO, BigDecimal::add));
            dsPhong.add(m);
        }
        dsPhong.sort(Comparator.comparing((Map<String, Object> m) -> String.valueOf(m.get("property"))).thenComparing(m -> String.valueOf(m.get("room"))));
        out.put("rooms", dsPhong);

        // ---------- Công nợ hiện tại & tuổi nợ ----------
        String[] nhom = {"Chưa đến hạn", "1–30 ngày", "31–60 ngày", "61–90 ngày", "Trên 90 ngày"};
        BigDecimal[] tienNhom = {ZERO, ZERO, ZERO, ZERO, ZERO};
        long[] demNhom = new long[5];
        Map<Long, Map<String, Object>> noTheoHd = new LinkedHashMap<>();
        List<Map<String, Object>> hdNo = new ArrayList<>();
        for (Dong d : tatCa) {
            if (d.no.signum() <= 0) continue;
            LocalDate han = d.inv.getDueDate();
            long tre = han == null ? 0 : Math.max(0, ChronoUnit.DAYS.between(han, today));
            int b = han == null || !han.isBefore(today) ? 0 : tre <= 30 ? 1 : tre <= 60 ? 2 : tre <= 90 ? 3 : 4;
            tienNhom[b] = tienNhom[b].add(d.no); demNhom[b]++;
            Contract c = d.inv.getContract();
            Map<String, Object> m = noTheoHd.computeIfAbsent(c.getId(), k -> {
                Map<String, Object> x = new LinkedHashMap<>();
                x.put("contractId", c.getId());
                x.put("contractCode", c.getContractCode());
                x.put("contractStatus", c.getStatus() != null ? c.getStatus().name() : "");
                x.put("tenant", c.getTenant().getFullName());
                x.put("phone", c.getTenant().getPhoneNumber());
                x.put("tenantLocked", c.getTenant().getStatus() == Enum.UserStatus.BLOCKED);
                x.put("room", c.getRoom().getRoomNumber());
                x.put("property", c.getRoom().getProperty().getName());
                x.put("invoices", 0L);
                x.put("amount", ZERO);
                x.put("maxDaysOverdue", 0L);
                x.put("cycles", new ArrayList<String>());
                return x;
            });
            m.put("invoices", (Long) m.get("invoices") + 1);
            m.put("amount", ((BigDecimal) m.get("amount")).add(d.no));
            m.put("maxDaysOverdue", Math.max((Long) m.get("maxDaysOverdue"), tre));
            @SuppressWarnings("unchecked") List<String> cs = (List<String>) m.get("cycles");
            cs.add(d.inv.getBillingCycle());
            if (han != null && (m.get("oldestDue") == null || han.isBefore((LocalDate) m.get("oldestDue")))) m.put("oldestDue", han);

            Map<String, Object> x = new LinkedHashMap<>();
            x.put("invoiceId", d.inv.getId());
            x.put("cycle", d.inv.getBillingCycle());
            x.put("paymentCode", d.inv.getPaymentCode());
            x.put("tenant", c.getTenant().getFullName());
            x.put("room", c.getRoom().getRoomNumber());
            x.put("property", c.getRoom().getProperty().getName());
            x.put("total", d.tong);
            x.put("paid", d.daThu);
            x.put("remaining", d.no);
            x.put("dueDate", han);
            x.put("daysOverdue", tre);
            x.put("bucket", nhom[b]);
            hdNo.add(x);
        }
        List<Map<String, Object>> tuoiNo = new ArrayList<>();
        for (int i = 0; i < 5; i++) tuoiNo.add(Map.of("bucket", nhom[i], "count", demNhom[i], "amount", tienNhom[i],
                "share", pct(tienNhom[i], noHienTai)));
        out.put("aging", tuoiNo);
        List<Map<String, Object>> conNo = new ArrayList<>(noTheoHd.values());
        conNo.forEach(m -> { @SuppressWarnings("unchecked") List<String> cs = (List<String>) m.get("cycles"); m.put("cycles", String.join(", ", cs)); });
        conNo.sort((a, b) -> ((BigDecimal) b.get("amount")).compareTo((BigDecimal) a.get("amount")));
        out.put("debtors", conNo);
        hdNo.sort((a, b) -> Long.compare((Long) b.get("daysOverdue"), (Long) a.get("daysOverdue")));
        out.put("openInvoices", hdNo);

        // ---------- Dòng tiền: các khoản đã thu theo ngày thu thực tế ----------
        LocalDateTime batDau = tu.atDay(1).atStartOfDay(), ketThuc = den.plusMonths(1).atDay(1).atStartOfDay();
        List<Map<String, Object>> thu = new ArrayList<>();
        Map<String, BigDecimal[]> theoHinhThuc = new LinkedHashMap<>();
        for (Dong d : tatCa) {
            List<Payment> ps = ttTheoHd.getOrDefault(d.inv.getId(), List.of());
            if (ps.isEmpty() && d.daThu.signum() > 0) { // dữ liệu cũ: không có phiếu thu
                LocalDateTime t = d.inv.getUpdatedAt() != null ? d.inv.getUpdatedAt() : d.inv.getCreatedAt();
                if (t != null && !t.isBefore(batDau) && t.isBefore(ketThuc))
                    themThu(thu, theoHinhThuc, d, t, "UNKNOWN", d.daThu, null);
            }
            for (Payment p : ps) {
                LocalDateTime t = p.getPaymentTime() != null ? p.getPaymentTime() : p.getCreatedAt();
                if (t == null || t.isBefore(batDau) || !t.isBefore(ketThuc)) continue;
                themThu(thu, theoHinhThuc, d, t, p.getPaymentMethod() == null ? "UNKNOWN" : p.getPaymentMethod(), nz(p.getAmountPaid()), p.getTransactionId());
            }
        }
        thu.sort((a, b) -> ((LocalDateTime) b.get("time")).compareTo((LocalDateTime) a.get("time")));
        BigDecimal tongDongTien = thu.stream().map(m -> (BigDecimal) m.get("amount")).reduce(ZERO, BigDecimal::add);
        List<Map<String, Object>> hinhThuc = new ArrayList<>();
        theoHinhThuc.forEach((k, v) -> hinhThuc.add(Map.of("method", k, "count", v[1].longValue(), "amount", v[0], "share", pct(v[0], tongDongTien))));
        hinhThuc.sort((a, b) -> ((BigDecimal) b.get("amount")).compareTo((BigDecimal) a.get("amount")));
        out.put("paymentMethods", hinhThuc);
        out.put("payments", thu);
        out.put("cashIn", tongDongTien);

        // Dòng tiền theo kỳ (theo ngày thu)
        LinkedHashMap<String, BigDecimal> dongTienKy = new LinkedHashMap<>();
        theoKy.keySet().forEach(k -> dongTienKy.put(k, ZERO));
        for (Map<String, Object> m : thu) {
            String k = nhan(YearMonth.from((LocalDateTime) m.get("time")), g);
            dongTienKy.computeIfPresent(k, (kk, v) -> v.add((BigDecimal) m.get("amount")));
        }
        for (Map<String, Object> m : ky) m.put("cashIn", dongTienKy.getOrDefault((String) m.get("period"), ZERO));

        // ---------- Ví thẻ thông minh ----------
        long nap = 0, chi = 0, soNap = 0, soChi = 0;
        for (CardTransaction t : cardTx.findForLandlordSince(me.getId(), batDau, PageRequest.of(0, 50_000))) {
            if (t.getCreatedAt() == null || !t.getCreatedAt().isBefore(ketThuc)) continue;
            if (propertyId != null && (t.getCard().getRoom() == null || t.getCard().getRoom().getProperty() == null
                    || !Objects.equals(t.getCard().getRoom().getProperty().getId(), propertyId))) continue;
            int a = t.getAmount() == null ? 0 : Math.abs(t.getAmount());
            if (t.getType() == Enum.CardTransactionType.CREDIT) { nap += a; soNap++; } else { chi += a; soChi++; }
        }
        // Chip lưu theo đơn vị 1.000đ; báo cáo trả tiền ĐỒNG như mọi khoản khác (trước đây app hiện "30.000 đ" cho 30 triệu)
        long dv = com.example.QLPT.TheThongMinh.MayQuet.MayQuetService.DON_VI;
        out.put("wallet", Map.of("topUpAmount", nap * dv, "topUpCount", soNap, "spendAmount", chi * dv, "spendCount", soChi));
        return out;
    }

    // ================= Hàm phụ =================

    private Map<String, Object> tongHop(List<Dong> ds) {
        Map<String, Object> m = new LinkedHashMap<>();
        BigDecimal billed = sum(ds, d -> d.tong), collected = sum(ds, d -> d.daThu);
        LocalDate today = LocalDate.now();
        m.put("invoices", (long) ds.size());
        m.put("paidInvoices", ds.stream().filter(d -> d.no.signum() == 0 && d.tong.signum() > 0).count());
        m.put("unpaidInvoices", ds.stream().filter(d -> d.no.signum() > 0).count());
        m.put("overdueInvoices", ds.stream().filter(d -> d.no.signum() > 0 && d.inv.getDueDate() != null && d.inv.getDueDate().isBefore(today)).count());
        m.put("overdueAmount", ds.stream().filter(d -> d.no.signum() > 0 && d.inv.getDueDate() != null && d.inv.getDueDate().isBefore(today))
                .map(d -> d.no).reduce(ZERO, BigDecimal::add));
        m.put("billed", billed);
        m.put("collected", collected);
        m.put("debt", sum(ds, d -> d.no));
        m.put("collectionRate", pct(collected, billed));
        m.put("roomAmount", sum(ds, d -> d.phong));
        m.put("electricAmount", sum(ds, d -> d.dien));
        m.put("waterAmount", sum(ds, d -> d.nuoc));
        m.put("serviceAmount", sum(ds, d -> d.dichVu));
        m.put("discountAmount", sum(ds, d -> d.giam));
        m.put("surchargeAmount", sum(ds, d -> d.phuThu));
        m.put("kWh", sum(ds, d -> d.kWh));
        m.put("m3", sum(ds, d -> d.m3));
        m.put("estimatedInvoices", ds.stream().filter(d -> d.uocTinh).count());
        return m;
    }

    private static void themThu(List<Map<String, Object>> thu, Map<String, BigDecimal[]> theoHinhThuc, Dong d,
                                LocalDateTime t, String hinhThuc, BigDecimal tien, String maGd) {
        Map<String, Object> m = new LinkedHashMap<>();
        m.put("time", t);
        m.put("method", hinhThuc);
        m.put("amount", tien);
        m.put("transactionId", maGd);
        m.put("cycle", d.inv.getBillingCycle());
        m.put("paymentCode", d.inv.getPaymentCode());
        m.put("tenant", d.inv.getContract().getTenant().getFullName());
        m.put("room", d.inv.getContract().getRoom().getRoomNumber());
        m.put("property", d.inv.getContract().getRoom().getProperty().getName());
        thu.add(m);
        BigDecimal[] v = theoHinhThuc.computeIfAbsent(hinhThuc, k -> new BigDecimal[]{ZERO, ZERO});
        v[0] = v[0].add(tien); v[1] = v[1].add(BigDecimal.ONE);
    }

    private static Map<String, Object> moKhu(Property p) {
        Map<String, Object> m = new LinkedHashMap<>();
        m.put("id", p.getId());
        m.put("name", p.getName());
        m.put("address", p.getAddress());
        m.put("rooms", 0);
        m.put("rented", 0);
        m.put("potentialRent", ZERO);
        return m;
    }

    private static Map<String, Object> khoanThu(String ten, String loai, BigDecimal tien, BigDecimal soLuong, String donVi, long soHd, BigDecimal tong) {
        Map<String, Object> m = new LinkedHashMap<>();
        m.put("name", ten);
        m.put("category", loai);
        m.put("amount", tien);
        m.put("quantity", soLuong);
        m.put("unit", donVi == null ? "" : donVi);
        m.put("invoices", soHd);
        m.put("avgPerInvoice", div(tien, BigDecimal.valueOf(Math.max(1, soHd))));
        m.put("share", pct(tien, tong));
        return m;
    }

    private static int suDung(Integer cu, Integer moi, Boolean reset) {
        int a = cu == null ? 0 : cu, b = moi == null ? 0 : moi;
        int d = b - a;
        return d >= 0 ? d : (Boolean.TRUE.equals(reset) ? b : 0);
    }

    private static String nhan(YearMonth y, String g) {
        return switch (g) {
            case "YEAR" -> String.valueOf(y.getYear());
            case "QUARTER" -> "Q" + ((y.getMonthValue() - 1) / 3 + 1) + "/" + y.getYear();
            default -> String.format("%02d/%d", y.getMonthValue(), y.getYear());
        };
    }

    /** Kỳ hóa đơn lưu dạng MM-yyyy (chấp nhận cả yyyy-MM, M/yyyy). */
    static YearMonth parseCycle(String s) {
        if (s == null) return null;
        String t = s.trim().replace('/', '-');
        try {
            String[] p = t.split("-");
            if (p.length != 2) return null;
            YearMonth y = p[0].length() == 4 ? YearMonth.of(Integer.parseInt(p[0]), Integer.parseInt(p[1]))
                    : YearMonth.of(Integer.parseInt(p[1]), Integer.parseInt(p[0]));
            return y.getYear() < 2000 || y.getYear() > 2100 ? null : y;
        } catch (Exception e) {
            return null;
        }
    }

    private static String norm(String cycle) {
        YearMonth y = parseCycle(cycle);
        return y == null ? String.valueOf(cycle) : y.toString();
    }

    private static YearMonth parseYm(String s, YearMonth macDinh) {
        YearMonth y = parseCycle(s);
        return y == null ? macDinh : y;
    }

    private static BigDecimal sum(List<Dong> ds, java.util.function.Function<Dong, BigDecimal> f) {
        return ds.stream().map(f).reduce(ZERO, BigDecimal::add);
    }

    private static BigDecimal div(BigDecimal a, BigDecimal b) {
        if (b == null || b.signum() == 0) return ZERO;
        return a.divide(b, 2, RoundingMode.HALF_UP);
    }

    private static double pct(BigDecimal a, BigDecimal b) {
        if (b == null || b.signum() == 0) return 0;
        return a.multiply(BigDecimal.valueOf(1000)).divide(b, 0, RoundingMode.HALF_UP).doubleValue() / 10.0;
    }

    private static Double tangTruong(BigDecimal nay, BigDecimal truoc) {
        if (truoc == null || truoc.signum() == 0) return null;
        return nay.subtract(truoc).multiply(BigDecimal.valueOf(1000)).divide(truoc, 0, RoundingMode.HALF_UP).doubleValue() / 10.0;
    }

    private static BigDecimal nz(BigDecimal b) {
        return b == null ? ZERO : b;
    }
}

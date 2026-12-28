package com.example.QLPT.Funsion.landlady.History;

import com.example.QLPT.Enity.*;
import com.example.QLPT.Repository.*;
import com.example.QLPT.Security.KiemQuyenSoHuu;
import lombok.RequiredArgsConstructor;
import org.springframework.data.domain.PageRequest;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

import java.time.LocalDateTime;
import java.time.format.DateTimeFormatter;
import java.util.*;
import java.util.stream.Collectors;

/**
 * LỊCH SỬ TỔNG HỢP của chủ trọ – 1 dòng thời gian duy nhất gộp 4 nguồn:
 *  CONTRACT    : lịch sử hợp đồng (ký, sửa, gia hạn, cọc, chấm dứt) – contract_histories
 *  ACCOUNT     : thao tác quản trị của chủ trọ (khóa/mở tài khoản, thẻ, người dùng, đăng nhập) – system_audit_logs
 *  CARD_ACCESS : quẹt thẻ ra vào / tủ / mượn trả (kể cả bị TỪ CHỐI) – card_access_logs
 *  WALLET      : nạp / thanh toán ví thẻ, kèm kết quả kiểm chữ ký biên lai chip – card_transactions
 * Chỉ dữ liệu thuộc khu trọ của chính chủ trọ đang đăng nhập. Có lọc theo nhóm, mức độ, khoảng ngày, từ khóa; xuất CSV.
 */
@Service
@RequiredArgsConstructor
public class HistoryService {

    private static final int SOURCE_LIMIT = 1000;
    private static final DateTimeFormatter CSV_TIME = DateTimeFormatter.ofPattern("dd/MM/yyyy HH:mm:ss");

    private final KiemQuyenSoHuu soHuu;
    private final SystemAuditLogRepository audits;
    private final ContractHistoryRepository contractHistories;
    private final CardAccessLogRepository accessLogs;
    private final CardTransactionRepository transactions;

    public record Entry(LocalDateTime at, String category, String action, String severity, String title,
                        String detail, String actor, String ip, String refType, Long refId) { }

    public record Page(List<Entry> items, boolean hasMore, Map<String, Long> counts, int total) { }

    @Transactional(readOnly = true)
    public Page search(String category, String severity, Integer days, String q, int page, int size) {
        List<Entry> all = collect(days);
        Map<String, Long> counts = all.stream().collect(Collectors.groupingBy(Entry::category, TreeMap::new, Collectors.counting()));
        String cat = norm(category), sev = norm(severity), query = q == null ? "" : q.trim().toLowerCase();
        List<Entry> filtered = all.stream()
                .filter(e -> cat.isEmpty() || cat.equals("ALL") || e.category().equals(cat))
                .filter(e -> sev.isEmpty() || sev.equals("ALL") || e.severity().equals(sev))
                .filter(e -> query.isEmpty() || contains(e.title(), query) || contains(e.detail(), query)
                        || contains(e.actor(), query) || contains(e.action(), query))
                .collect(Collectors.toList());
        int sz = Math.min(Math.max(size, 1), 200);
        int from = Math.max(0, page) * sz;
        List<Entry> items = from >= filtered.size() ? List.of() : filtered.subList(from, Math.min(filtered.size(), from + sz));
        return new Page(items, from + sz < filtered.size(), counts, filtered.size());
    }

    @Transactional(readOnly = true)
    public String exportCsv(String category, String severity, Integer days, String q) {
        Page p = search(category, severity, days, q, 0, Integer.MAX_VALUE / 2);
        List<Entry> rows = new ArrayList<>(p.items());
        // search() giới hạn 200/trang => lấy hết bằng cách lặp trang
        int page = 1;
        boolean more = p.hasMore();
        while (more) {
            Page next = search(category, severity, days, q, page++, 200);
            rows.addAll(next.items());
            more = next.hasMore();
        }
        StringBuilder sb = new StringBuilder("\uFEFFThời gian,Nhóm,Mức độ,Hành động,Nội dung,Chi tiết,Người thực hiện,IP\n");
        for (Entry e : rows) {
            sb.append(csv(e.at() == null ? "" : e.at().format(CSV_TIME))).append(',')
                    .append(csv(categoryLabel(e.category()))).append(',').append(csv(e.severity())).append(',')
                    .append(csv(e.action())).append(',').append(csv(e.title())).append(',').append(csv(e.detail())).append(',')
                    .append(csv(e.actor())).append(',').append(csv(e.ip())).append('\n');
        }
        return sb.toString();
    }

    private List<Entry> collect(Integer days) {
        User me = soHuu.nguoiDangNhap();
        int d = days == null || days <= 0 ? 30 : Math.min(days, 730);
        LocalDateTime since = LocalDateTime.now().minusDays(d);
        PageRequest lim = PageRequest.of(0, SOURCE_LIMIT);
        List<Entry> out = new ArrayList<>();

        for (ContractHistory h : contractHistories.findForLandlordSince(me.getId(), since)) {
            Contract c = h.getContract();
            String act = h.getAction() == null ? "UPDATED" : h.getAction().name();
            out.add(new Entry(h.getCreatedAt(), "CONTRACT", act,
                    "TERMINATED".equals(act) ? "WARN" : "INFO",
                    contractActionLabel(act) + " · " + nz(c.getContractCode()) + " · Phòng " + c.getRoom().getRoomNumber(),
                    nz(c.getTenant().getFullName()) + (h.getReason() == null ? "" : " — " + h.getReason()),
                    h.getChangedBy() == null ? "Hệ thống" : h.getChangedBy().getFullName(), null, "CONTRACT", c.getId()));
        }
        for (SystemAuditLog a : audits.findByUserIdAndCreatedAtAfterOrderByCreatedAtDesc(me.getId(), since, lim)) {
            String act = nz(a.getActionType());
            out.add(new Entry(a.getCreatedAt(), act.startsWith("LOGIN") ? "SECURITY" : "ACCOUNT", act,
                    act.contains("LOCK") && !act.contains("UNLOCK") || act.contains("REVOKE") || act.contains("FAILED") ? "WARN" : "INFO",
                    auditLabel(act), summarizePayload(a.getPayload()), me.getFullName(), a.getIpAddress(),
                    a.getTableName(), a.getRecordId()));
        }
        for (CardAccessLog l : accessLogs.findForLandlordSince(me.getId(), since, lim)) {
            boolean ok = Boolean.TRUE.equals(l.getGranted());
            SmartCard c = l.getCard();
            out.add(new Entry(l.getCreatedAt(), "CARD_ACCESS", l.getAction() == null ? "" : l.getAction().name(),
                    ok ? "INFO" : "DANGER",
                    accessLabel(l.getAction() == null ? "" : l.getAction().name()) + (ok ? "" : " — BỊ TỪ CHỐI") + " · Phòng " + nz(c.getRoomNumber()),
                    nz(c.getHolderName()) + (l.getReason() == null || ok ? "" : " — " + l.getReason()) + (l.getDeviceId() == null ? "" : " · " + l.getDeviceId()),
                    c.getHolderName(), null, "CARD", c.getId()));
        }
        for (CardTransaction t : transactions.findForLandlordSince(me.getId(), since, lim)) {
            SmartCard c = t.getCard();
            boolean credit = t.getType() != null && t.getType().name().equals("CREDIT");
            boolean sigOk = !Boolean.FALSE.equals(t.getMacValid());
            out.add(new Entry(t.getCreatedAt(), "WALLET", t.getType() == null ? "" : t.getType().name(),
                    sigOk ? "INFO" : "DANGER",
                    (credit ? "Nạp " : "Thanh toán ") + String.format(Locale.forLanguageTag("vi-VN"), "%,d đ", t.getAmount() == null ? 0 : t.getAmount())
                            + " · Phòng " + nz(c.getRoomNumber()),
                    nz(c.getHolderName()) + " · số dư " + (t.getBalanceAfter() == null ? "?" : String.format(Locale.forLanguageTag("vi-VN"), "%,d đ", t.getBalanceAfter()))
                            + (sigOk ? "" : " · CHỮ KÝ BIÊN LAI CHIP KHÔNG HỢP LỆ"),
                    t.getPerformedBy(), null, "CARD", c.getId()));
        }
        out.sort(Comparator.comparing(Entry::at, Comparator.nullsLast(Comparator.reverseOrder())));
        return out;
    }

    // ============================ NHÃN ============================

    static String contractActionLabel(String a) {
        return switch (a) {
            case "CREATED" -> "Ký hợp đồng";
            case "RENEWED" -> "Gia hạn hợp đồng";
            case "TERMINATED" -> "Chấm dứt hợp đồng";
            default -> "Cập nhật hợp đồng";
        };
    }

    static String auditLabel(String a) {
        return switch (a) {
            case "LOGIN_SUCCESS" -> "Đăng nhập thành công";
            case "LOGIN_FAILED" -> "Đăng nhập thất bại";
            case "LOGIN_BLOCKED" -> "Đăng nhập bị chặn (tài khoản khóa)";
            case "CONTRACT_CREATE" -> "Tạo hợp đồng";
            case "CONTRACT_UPDATE" -> "Sửa điều khoản hợp đồng";
            case "CONTRACT_RENEW" -> "Gia hạn hợp đồng";
            case "CONTRACT_DEPOSIT" -> "Cập nhật tiền cọc";
            case "CONTRACT_TERMINATE" -> "Chấm dứt hợp đồng & trả phòng";
            case "TENANT_LOCK" -> "Khóa tài khoản người thuê";
            case "TENANT_UNLOCK" -> "Mở khóa tài khoản người thuê";
            case "CARD_LOCK" -> "Khóa thẻ";
            case "CARD_ACTIVE" -> "Mở khóa thẻ";
            case "CARD_REVOKE" -> "Thu hồi thẻ";
            case "CARD_ISSUE" -> "Cấp thẻ";
            case "USER_CREATE" -> "Tạo tài khoản người thuê";
            case "USER_UPDATE" -> "Sửa thông tin người thuê";
            default -> a;
        };
    }

    static String accessLabel(String a) {
        return switch (a) {
            case "GATE_OPEN" -> "Mở cổng";
            case "DOOR_IN" -> "Vào cổng";
            case "DOOR_OUT" -> "Ra cổng";
            case "LOCKER_OPEN" -> "Mở tủ bưu kiện";
            case "ITEM_BORROW" -> "Mượn vật dụng";
            case "ITEM_RETURN" -> "Trả vật dụng";
            default -> a;
        };
    }

    static String categoryLabel(String c) {
        return switch (c) {
            case "CONTRACT" -> "Hợp đồng";
            case "ACCOUNT" -> "Quản trị";
            case "SECURITY" -> "Bảo mật";
            case "CARD_ACCESS" -> "Ra vào";
            case "WALLET" -> "Ví thẻ";
            default -> c;
        };
    }

    /** Payload JSON gọn thành "khóa: giá trị · …" (không bao giờ chứa mật khẩu / PIN / OTP – AuditService không ghi). */
    private static String summarizePayload(String json) {
        if (json == null || json.isBlank()) return "";
        String s = json.trim();
        if (s.startsWith("{") && s.endsWith("}")) s = s.substring(1, s.length() - 1);
        return s.replace("\"", "").replace(",", " · ").replace(":", ": ");
    }

    private static String csv(String s) {
        if (s == null) return "";
        String v = s.replace("\"", "\"\"");
        // chống CSV injection khi mở bằng Excel
        if (!v.isEmpty() && "=+-@\t\r".indexOf(v.charAt(0)) >= 0) v = "'" + v;
        return "\"" + v + "\"";
    }

    private static String norm(String s) {
        return s == null ? "" : s.trim().toUpperCase();
    }

    private static String nz(String s) {
        return s == null ? "" : s;
    }

    private static boolean contains(String s, String q) {
        return s != null && s.toLowerCase().contains(q);
    }
}

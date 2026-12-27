package com.example.QLPT.Funsion.landlady.Contract;

import com.example.QLPT.Config.Audit.AuditService;
import com.example.QLPT.Config.Firebase.FcmNotificationService;
import com.example.QLPT.Enity.*;
import com.example.QLPT.Enity.Enum.Enum;
import com.example.QLPT.Repository.*;
import com.example.QLPT.Security.KiemQuyenSoHuu;
import com.example.QLPT.security_ATBM.ChuKySo.KyDuLieu;
import lombok.RequiredArgsConstructor;
import lombok.extern.slf4j.Slf4j;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

import java.math.BigDecimal;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.SecureRandom;
import java.time.LocalDate;
import java.time.LocalDateTime;
import java.time.temporal.ChronoUnit;
import java.util.*;
import java.util.stream.Collectors;

/**
 * QUẢN LÝ HỢP ĐỒNG – nghiệp vụ trung tâm của chủ trọ.
 *
 * Ký hợp đồng  : phòng → ĐÃ THUÊ, tài khoản người thuê được mở (ACTIVE), ghi lịch sử, báo người thuê.
 * Chấm dứt     : 1 thao tác, 1 giao dịch: hợp đồng TERMINATED → phòng TRỐNG → thu hồi thẻ thông minh của phòng
 *                → trả tủ bưu kiện → người ở ghép chuyển đi → quyết toán cọc → KHÓA tài khoản (nếu không còn hợp đồng
 *                khác) → token đăng nhập đang dùng bị chặn ngay (JwtAuthFilter kiểm trạng thái mỗi request).
 * Mọi thao tác ghi lịch sử hợp đồng (contract_histories) + nhật ký hệ thống (system_audit_logs).
 */
@Slf4j
@Service
@RequiredArgsConstructor
public class ContractService {

    private final ContractRepository contracts;
    private final ContractHistoryRepository histories;
    private final RoomRepository rooms;
    private final UserRepository users;
    private final InvoiceRepository invoices;
    private final SmartCardRepository cards;
    private final ParcelLockerRepository lockers;
    private final RoommateRepository roommates;
    private final ItemLoanRepository loans;
    private final NotificationRepository notifications;
    private final KiemQuyenSoHuu soHuu;
    private final FcmNotificationService fcm;
    private final AuditService audit;

    @jakarta.persistence.PersistenceContext
    private jakarta.persistence.EntityManager em;

    private static final SecureRandom RANDOM = new SecureRandom();
    public static final int EXPIRING_DAYS = 30;

    public static final String DEFAULT_TERMS = """
            1. Bên thuê thanh toán tiền phòng và dịch vụ đúng hạn hằng tháng theo hóa đơn trên ứng dụng.
            2. Tiền cọc được hoàn trả khi trả phòng, sau khi trừ công nợ và chi phí sửa chữa hư hỏng (nếu có).
            3. Bên thuê giữ gìn tài sản, không tự ý sửa chữa, cải tạo phòng khi chưa được bên cho thuê đồng ý.
            4. Bên thuê tuân thủ nội quy khu trọ, giữ trật tự, vệ sinh chung; khách ở qua đêm phải báo trước.
            5. Thẻ thông minh là tài sản của bên cho thuê; mất thẻ phải báo ngay để khóa thẻ. Thẻ tự thu hồi khi chấm dứt hợp đồng.
            6. Bên nào muốn chấm dứt hợp đồng trước hạn phải báo trước theo số ngày quy định trong hợp đồng.
            7. Khi chấm dứt hợp đồng, tài khoản ứng dụng của bên thuê sẽ bị khóa và quyền ra vào bị thu hồi.""";

    // ============================ ĐỌC ============================

    @Transactional(readOnly = true)
    public List<ContractDTO.Item> list(String filter, String q) {
        User me = soHuu.nguoiDangNhap();
        List<Contract> all = contracts.findAllOfLandlord(me.getId());
        Map<Long, BigDecimal> debt = debtByContract(all);
        String f = filter == null ? "ALL" : filter.trim().toUpperCase();
        String query = q == null ? "" : q.trim().toLowerCase();
        return all.stream()
                .map(c -> toItem(c, debt.getOrDefault(c.getId(), BigDecimal.ZERO)))
                .filter(i -> switch (f) {
                    case "ACTIVE" -> "ACTIVE".equals(i.getStatus());
                    case "EXPIRING" -> "EXPIRING".equals(i.getDisplayStatus()) || "OVERDUE".equals(i.getDisplayStatus());
                    case "DEBT" -> i.getOutstandingDebt().signum() > 0;
                    case "ENDED", "TERMINATED" -> !"ACTIVE".equals(i.getStatus());
                    default -> true;
                })
                .filter(i -> query.isEmpty()
                        || contains(i.getTenantName(), query) || contains(i.getRoomNumber(), query)
                        || contains(i.getContractCode(), query) || contains(i.getPropertyName(), query)
                        || contains(i.getTenantPhone(), query))
                .collect(Collectors.toList());
    }

    @Transactional(readOnly = true)
    public ContractDTO.Detail detail(Long id) {
        Contract c = owned(id);
        return toDetail(c, true);
    }

    @Transactional(readOnly = true)
    public ContractDTO.Options options() {
        User me = soHuu.nguoiDangNhap();
        List<ContractDTO.Option> rs = rooms.findByLandlordEmail(me.getEmail()).stream()
                .filter(r -> r.getStatus() == Enum.RoomStatus.AVAILABLE)
                .sorted(Comparator.comparing((Room r) -> r.getProperty().getName(), Comparator.nullsLast(String::compareTo))
                        .thenComparing(Room::getRoomNumber, Comparator.nullsLast(String::compareTo)))
                .map(r -> ContractDTO.Option.builder().id(r.getId()).label("Phòng " + r.getRoomNumber())
                        .sub(r.getProperty().getName()).price(r.getBasePrice()).build())
                .collect(Collectors.toList());
        Set<Long> busy = contracts.findAllByStatusFetchRoom(Enum.ContractStatus.ACTIVE).stream()
                .map(c -> c.getTenant().getId()).collect(Collectors.toSet());
        List<ContractDTO.Option> ts = users.findAll().stream()
                .filter(u -> u.getRole() == Enum.Role.TENANT && u.getDeletedAt() == null && !busy.contains(u.getId()))
                .sorted(Comparator.comparing(User::getFullName, Comparator.nullsLast(String::compareToIgnoreCase)))
                .map(u -> ContractDTO.Option.builder().id(u.getId()).label(u.getFullName())
                        .sub((u.getPhoneNumber() == null ? "" : u.getPhoneNumber())
                                + (u.getStatus() == Enum.UserStatus.BLOCKED ? " · đang khóa (sẽ mở khi ký)" : ""))
                        .build())
                .collect(Collectors.toList());
        return ContractDTO.Options.builder().availableRooms(rs).tenants(ts).defaultTerms(DEFAULT_TERMS).build();
    }

    // ============================ KÝ HỢP ĐỒNG ============================

    @Transactional
    public ContractDTO.Detail create(ContractDTO.CreateRequest req) {
        User me = soHuu.nguoiDangNhap();
        Room room = soHuu.phongCuaToi(req.getRoomId());
        // Khóa ghi dòng phòng (SELECT … FOR UPDATE) rồi đọc lại trạng thái: 2 yêu cầu ký cùng lúc phải xếp hàng.
        // Trước đây 10 yêu cầu đồng thời tạo được 10 hợp đồng ACTIVE cho cùng 1 phòng (kiểm thử tranh chấp 27/12/2026).
        com.example.QLPT.Config.KhoaDong.khoa(em, room, "rooms", room.getId());
        if (room.getStatus() != Enum.RoomStatus.AVAILABLE) {
            throw new IllegalArgumentException("Phòng " + room.getRoomNumber() + " hiện không trống!");
        }
        if (contracts.findByRoomIdAndStatus(room.getId(), Enum.ContractStatus.ACTIVE).isPresent()) {
            throw new IllegalArgumentException("Phòng " + room.getRoomNumber() + " đang có hợp đồng hiệu lực!");
        }
        User tenant = users.findById(req.getTenantId())
                .orElseThrow(() -> new IllegalArgumentException("Người thuê không tồn tại!"));
        if (tenant.getRole() != Enum.Role.TENANT) throw new IllegalArgumentException("Tài khoản phải là khách thuê!");
        if (tenant.getDeletedAt() != null) throw new IllegalArgumentException("Tài khoản người thuê đã bị xóa!");
        // Cùng lý do: 1 người thuê ký 2 phòng khác nhau cùng lúc
        com.example.QLPT.Config.KhoaDong.khoa(em, tenant, "users", tenant.getId());
        if (!contracts.findByTenantIdAndStatus(tenant.getId(), Enum.ContractStatus.ACTIVE).isEmpty()) {
            throw new IllegalArgumentException("Người này đang có hợp đồng hiệu lực ở phòng khác. Hãy chấm dứt hợp đồng cũ trước.");
        }
        LocalDate start = req.getStartDate();
        if (req.getEndDate() != null && !req.getEndDate().isAfter(start)) {
            throw new IllegalArgumentException("Ngày kết thúc phải sau ngày bắt đầu!");
        }
        if (start.isBefore(LocalDate.now().minusYears(1))) {
            throw new IllegalArgumentException("Ngày bắt đầu không hợp lệ (quá xa trong quá khứ)");
        }
        if (start.isAfter(LocalDate.now().plusYears(1))) {
            throw new IllegalArgumentException("Ngày bắt đầu không hợp lệ (quá xa trong tương lai, tối đa 1 năm tới)");
        }
        kiemThoiHan(start, req.getEndDate());
        if (req.getMaxOccupants() != null && room.getMaxCapacity() != null && req.getMaxOccupants() > room.getMaxCapacity()) {
            throw new IllegalArgumentException("Số người ở (" + req.getMaxOccupants() + ") vượt sức chứa phòng " + room.getRoomNumber()
                    + " (" + room.getMaxCapacity() + " người)");
        }

        Contract c = new Contract();
        c.setContractCode(newCode());
        c.setRoom(room);
        c.setTenant(tenant);
        c.setStartDate(start);
        c.setEndDate(req.getEndDate());
        c.setMonthlyRent(req.getMonthlyRent() != null ? req.getMonthlyRent() : room.getBasePrice());
        c.setDepositAmount(req.getDepositAmount() != null ? req.getDepositAmount() : BigDecimal.ZERO);
        c.setDepositStatus(Boolean.TRUE.equals(req.getDepositPaid()) ? Enum.DepositStatus.PAID : Enum.DepositStatus.UNPAID);
        c.setPaymentDayOverride(req.getPaymentDay());
        c.setMaxOccupants(req.getMaxOccupants() != null ? req.getMaxOccupants() : room.getMaxCapacity());
        c.setNoticeDays(req.getNoticeDays() != null ? req.getNoticeDays() : 30);
        c.setTerms(blankToNull(req.getTerms()) != null ? req.getTerms().trim() : DEFAULT_TERMS);
        c.setNote(blankToNull(req.getNote()));
        c.setStatus(Enum.ContractStatus.ACTIVE);
        c.setSignedAt(LocalDateTime.now());
        c.setCreatedAt(LocalDateTime.now());
        c.setUpdatedAt(LocalDateTime.now());
        c.setContentHash(contentHash(c));
        contracts.save(c);

        room.setStatus(Enum.RoomStatus.RENTED);
        rooms.save(room);

        // Ký hợp đồng mới => mở lại tài khoản nếu đã bị khóa do hợp đồng cũ
        if (tenant.getStatus() != Enum.UserStatus.ACTIVE) {
            tenant.setStatus(Enum.UserStatus.ACTIVE);
            tenant.setUpdatedAt(LocalDateTime.now());
            users.save(tenant);
        }
        history(c, me, Enum.HistoryAction.CREATED, "Ký hợp đồng " + c.getContractCode(), null, snapshot(c));
        notify(tenant, "Hợp đồng mới", "Bạn đã ký hợp đồng " + c.getContractCode() + " thuê phòng " + room.getRoomNumber()
                + " từ " + start + (c.getEndDate() != null ? " đến " + c.getEndDate() : "") + ".");
        audit.log(me, "CONTRACT_CREATE", "contracts", c.getId(), Map.of("room", room.getRoomNumber(), "tenantId", tenant.getId()), null);
        return toDetail(c, true);
    }

    // ============================ SỬA / GIA HẠN / CỌC ============================

    @Transactional
    public ContractDTO.Detail update(Long id, ContractDTO.UpdateRequest req) {
        User me = soHuu.nguoiDangNhap();
        Contract c = ownedActiveLocked(id);
        String before = snapshot(c);
        if (req.getEndDate() != null) {
            if (!req.getEndDate().isAfter(c.getStartDate())) throw new IllegalArgumentException("Ngày kết thúc phải sau ngày bắt đầu!");
            kiemThoiHan(c.getStartDate(), req.getEndDate());
            c.setEndDate(req.getEndDate());
            c.setExpiryRemindedAt(null);
        }
        if (req.getMonthlyRent() != null) c.setMonthlyRent(req.getMonthlyRent());
        if (req.getDepositAmount() != null) c.setDepositAmount(req.getDepositAmount());
        if (req.getPaymentDay() != null) c.setPaymentDayOverride(req.getPaymentDay());
        if (req.getMaxOccupants() != null) {
            Integer cap = c.getRoom().getMaxCapacity();
            if (cap != null && req.getMaxOccupants() > cap) {
                throw new IllegalArgumentException("Số người ở vượt sức chứa phòng (" + cap + " người)");
            }
            c.setMaxOccupants(req.getMaxOccupants());
        }
        if (req.getNoticeDays() != null) c.setNoticeDays(req.getNoticeDays());
        if (req.getTerms() != null) {
            // trước đây gửi điều khoản toàn khoảng trắng vẫn báo thành công (bị bỏ qua lặng lẽ)
            if (req.getTerms().isBlank()) throw new IllegalArgumentException("Điều khoản hợp đồng không được để trống");
            c.setTerms(req.getTerms().trim());
        }
        if (req.getNote() != null) c.setNote(blankToNull(req.getNote()));
        c.setContentHash(contentHash(c));
        c.setUpdatedAt(LocalDateTime.now());
        contracts.save(c);
        history(c, me, Enum.HistoryAction.UPDATED, reasonOr(req.getReason(), "Cập nhật điều khoản hợp đồng"), before, snapshot(c));
        notify(c.getTenant(), "Hợp đồng được cập nhật", "Hợp đồng " + c.getContractCode() + " vừa được chủ trọ cập nhật. Mở ứng dụng để xem chi tiết.");
        audit.log(me, "CONTRACT_UPDATE", "contracts", c.getId(), null, null);
        return toDetail(c, true);
    }

    @Transactional
    public ContractDTO.Detail renew(Long id, ContractDTO.RenewRequest req) {
        User me = soHuu.nguoiDangNhap();
        Contract c = ownedActiveLocked(id);
        LocalDate base = c.getEndDate() != null ? c.getEndDate() : c.getStartDate();
        if (!req.getNewEndDate().isAfter(base)) {
            throw new IllegalArgumentException("Ngày kết thúc mới phải sau ngày kết thúc hiện tại (" + base + ")");
        }
        kiemThoiHan(c.getStartDate(), req.getNewEndDate());
        String before = snapshot(c);
        c.setEndDate(req.getNewEndDate());
        if (req.getNewMonthlyRent() != null) c.setMonthlyRent(req.getNewMonthlyRent());
        c.setExpiryRemindedAt(null);
        c.setContentHash(contentHash(c));
        c.setUpdatedAt(LocalDateTime.now());
        contracts.save(c);
        // Gia hạn thẻ thông minh theo hợp đồng (thẻ hết hạn trước hợp đồng => kéo dài)
        for (SmartCard card : cards.findByTenantIdAndStatusIn(c.getTenant().getId(), List.of(Enum.CardStatus.ACTIVE))) {
            if (card.getRoom() != null && card.getRoom().getId().equals(c.getRoom().getId())
                    && card.getExpiryDate() != null && card.getExpiryDate().isBefore(req.getNewEndDate())) {
                card.setExpiryDate(req.getNewEndDate());
                card.setChipSyncPending(true); // hạn mới ghi xuống chip lần tới thẻ cắm vào cây
            }
        }
        history(c, me, Enum.HistoryAction.RENEWED, reasonOr(req.getReason(), "Gia hạn đến " + req.getNewEndDate()), before, snapshot(c));
        notify(c.getTenant(), "Hợp đồng đã được gia hạn", "Hợp đồng " + c.getContractCode() + " được gia hạn đến " + req.getNewEndDate()
                + (req.getNewMonthlyRent() != null ? ", giá thuê mới " + money(req.getNewMonthlyRent()) + "/tháng" : "") + ".");
        audit.log(me, "CONTRACT_RENEW", "contracts", c.getId(), Map.of("newEndDate", req.getNewEndDate().toString()), null);
        return toDetail(c, true);
    }

    @Transactional
    public ContractDTO.Detail deposit(Long id, ContractDTO.DepositRequest req) {
        User me = soHuu.nguoiDangNhap();
        Contract c = ownedLocked(id);
        Enum.DepositStatus st;
        try {
            st = Enum.DepositStatus.valueOf(req.getStatus().trim().toUpperCase());
        } catch (IllegalArgumentException e) {
            throw new IllegalArgumentException("Trạng thái cọc không hợp lệ");
        }
        // Trước đây đổi tự do: hợp đồng chưa nhận cọc (UNPAID, 0đ) vẫn ghi được "Đã hoàn cọc" / "Mất cọc"
        if ((st == Enum.DepositStatus.REFUNDED || st == Enum.DepositStatus.FORFEITED) && c.getDepositStatus() != Enum.DepositStatus.PAID) {
            throw new IllegalArgumentException("Chỉ hoàn cọc / giữ cọc khi đã nhận cọc");
        }
        java.math.BigDecimal tienCoc = req.getAmount() != null && c.getStatus() == Enum.ContractStatus.ACTIVE ? req.getAmount() : c.getDepositAmount();
        if (st == Enum.DepositStatus.PAID && (tienCoc == null || tienCoc.signum() <= 0)) {
            throw new IllegalArgumentException("Số tiền cọc phải lớn hơn 0 khi xác nhận đã nhận cọc");
        }
        String before = snapshot(c);
        c.setDepositStatus(st);
        if (req.getAmount() != null && c.getStatus() == Enum.ContractStatus.ACTIVE) c.setDepositAmount(req.getAmount());
        c.setContentHash(contentHash(c));
        c.setUpdatedAt(LocalDateTime.now());
        contracts.save(c);
        String label = switch (st) {
            case PAID -> "Đã nhận cọc";
            case REFUNDED -> "Đã hoàn cọc";
            case FORFEITED -> "Mất cọc";
            case UNPAID -> "Chưa nhận cọc";
        };
        history(c, me, Enum.HistoryAction.UPDATED, label + (req.getNote() != null && !req.getNote().isBlank() ? " – " + req.getNote().trim() : ""), before, snapshot(c));
        audit.log(me, "CONTRACT_DEPOSIT", "contracts", c.getId(), Map.of("status", st.name()), null);
        return toDetail(c, true);
    }

    // ============================ TRẢ PHÒNG / CHẤM DỨT ============================

    @Transactional(readOnly = true)
    public ContractDTO.CheckoutPreview preview(Long id) {
        Contract c = ownedActive(id);
        List<Invoice> open = invoices.findOpenByContractIds(List.of(c.getId()));
        BigDecimal debt = sumDebt(open);
        BigDecimal deposit = nz(c.getDepositAmount());
        boolean depositHeld = c.getDepositStatus() == Enum.DepositStatus.PAID;
        BigDecimal deduction = depositHeld ? debt.min(deposit) : BigDecimal.ZERO;
        List<SmartCard> roomCards = cardsOfContract(c);
        int balance = roomCards.stream().mapToInt(sc -> sc.getLastKnownBalance() == null ? 0 : sc.getLastKnownBalance()).sum();
        List<String> lockerNos = lockers.findForTenantInProperty(c.getTenant().getId(), c.getRoom().getProperty().getId())
                .stream().map(ParcelLocker::getLockerNumber).collect(Collectors.toList());
        int borrowed = roomCards.stream().mapToInt(sc -> loans.findOpenOfCard(sc.getId()).size()).sum();
        int mates = (int) roommates.findByContractId(c.getId()).stream().filter(r -> r.getStatus() == Enum.RoommateStatus.ACTIVE).count();
        boolean other = contracts.tenantHasOtherWithStatus(c.getTenant().getId(), Enum.ContractStatus.ACTIVE, c.getId());

        List<String> warnings = new ArrayList<>();
        if (debt.signum() > 0) warnings.add("Còn " + open.size() + " hóa đơn chưa thanh toán, tổng nợ " + money(debt)
                + (depositHeld ? " (có thể trừ vào cọc)" : ""));
        if (borrowed > 0) warnings.add("Người thuê còn " + borrowed + " vật dụng chung chưa trả");
        if (balance > 0) warnings.add("Ví trên thẻ còn " + money(BigDecimal.valueOf(balance)) + " – cần hoàn tiền mặt cho người thuê");
        if (c.getEndDate() != null && LocalDate.now().isBefore(c.getEndDate())) {
            warnings.add("Chấm dứt trước hạn (" + ChronoUnit.DAYS.between(LocalDate.now(), c.getEndDate()) + " ngày còn lại)");
        }
        if (c.getDepositStatus() == Enum.DepositStatus.UNPAID && deposit.signum() > 0) warnings.add("Tiền cọc chưa được ghi nhận đã thu");

        List<String> actions = new ArrayList<>();
        actions.add("Chấm dứt hợp đồng " + c.getContractCode() + " và lưu lịch sử");
        actions.add("Chuyển phòng " + c.getRoom().getRoomNumber() + " về trạng thái TRỐNG");
        if (!roomCards.isEmpty()) actions.add("Thu hồi " + roomCards.size() + " thẻ thông minh (mất quyền ra vào ngay)");
        if (!lockerNos.isEmpty()) actions.add("Trả tủ bưu kiện " + String.join(", ", lockerNos));
        if (mates > 0) actions.add("Ghi nhận " + mates + " người ở ghép chuyển đi");
        if (!other) actions.add("Khóa tài khoản người thuê (đăng xuất khỏi mọi thiết bị)");
        else actions.add("Giữ tài khoản (người thuê còn hợp đồng khác)");
        actions.add("Gửi thông báo cho người thuê");

        return ContractDTO.CheckoutPreview.builder()
                .contractId(c.getId()).contractCode(c.getContractCode())
                .roomNumber(c.getRoom().getRoomNumber()).tenantName(c.getTenant().getFullName())
                .depositAmount(deposit).depositStatus(name(c.getDepositStatus()))
                .outstandingDebt(debt).unpaidInvoices(open.size())
                .suggestedDeduction(deduction).suggestedRefund(depositHeld ? deposit.subtract(deduction) : BigDecimal.ZERO)
                .activeCards(roomCards.size()).cardBalanceTotal(balance)
                .lockers(lockerNos).borrowedItems(borrowed).activeRoommates(mates)
                .tenantHasOtherContracts(other).warnings(warnings).actions(actions).build();
    }

    @Transactional
    public ContractDTO.TerminateResult terminate(Long id, ContractDTO.TerminateRequest req) {
        User me = soHuu.nguoiDangNhap();
        Contract c = ownedActiveLocked(id);
        // Hợp đồng ký trước, chưa tới ngày dọn vào (người thuê hủy): kết thúc đúng ngày bắt đầu. Trước đây mặc định
        // "hôm nay" < ngày bắt đầu => báo lỗi, không có cách nào hủy hợp đồng chưa bắt đầu.
        boolean chuaBatDau = c.getStartDate().isAfter(LocalDate.now());
        LocalDate end = chuaBatDau ? c.getStartDate() : (req.getEndDate() != null ? req.getEndDate() : LocalDate.now());
        if (end.isBefore(c.getStartDate())) throw new IllegalArgumentException("Ngày trả phòng không được trước ngày bắt đầu hợp đồng");
        if (!chuaBatDau && end.isAfter(LocalDate.now().plusDays(60))) throw new IllegalArgumentException("Ngày trả phòng quá xa (tối đa 60 ngày tới)");

        List<Invoice> open = invoices.findOpenByContractIds(List.of(c.getId()));
        BigDecimal debt = sumDebt(open);
        if (debt.signum() > 0 && !Boolean.TRUE.equals(req.getAllowDebt())) {
            throw new IllegalArgumentException("Còn " + open.size() + " hóa đơn chưa thanh toán (" + money(debt)
                    + "). Thu nợ trước, hoặc chọn \"Trừ nợ vào cọc / vẫn chấm dứt\".");
        }
        String before = snapshot(c);

        // 1. Quyết toán cọc
        BigDecimal deposit = nz(c.getDepositAmount());
        boolean depositHeld = c.getDepositStatus() == Enum.DepositStatus.PAID;
        BigDecimal deduction = BigDecimal.ZERO, refund = BigDecimal.ZERO;
        if (depositHeld) {
            deduction = req.getDepositDeduction() != null ? req.getDepositDeduction() : debt.min(deposit);
            if (deduction.compareTo(deposit) > 0) throw new IllegalArgumentException("Khấu trừ không được lớn hơn tiền cọc (" + money(deposit) + ")");
            refund = deposit.subtract(deduction);
            c.setDepositStatus(refund.signum() > 0 ? Enum.DepositStatus.REFUNDED
                    : deposit.signum() > 0 ? Enum.DepositStatus.FORFEITED : Enum.DepositStatus.PAID);
        }
        c.setDepositDeduction(deduction);
        c.setDepositRefund(refund);

        // 2. Hợp đồng
        c.setStatus(Enum.ContractStatus.TERMINATED);
        c.setActualEndDate(end);
        c.setTerminationType(req.getType());
        c.setTerminationReason(req.getReason().trim());
        c.setTerminatedAt(LocalDateTime.now());
        c.setTerminatedBy(me.getId());
        c.setUpdatedAt(LocalDateTime.now());
        c.setContentHash(contentHash(c));
        contracts.save(c);

        // 3. Phòng trống
        Room room = c.getRoom();
        room.setStatus(Enum.RoomStatus.AVAILABLE);
        rooms.save(room);

        // 4. Thu hồi thẻ (lệnh khóa ghi xuống chip khi thẻ cắm vào cây; server từ chối mọi lần quẹt ngay từ bây giờ)
        int revoked = 0;
        if (!Boolean.FALSE.equals(req.getRevokeCards())) {
            for (SmartCard sc : cardsOfContract(c)) {
                sc.setStatus(Enum.CardStatus.REVOKED);
                revoked++;
            }
        }

        // 5. Trả tủ bưu kiện
        int released = 0;
        for (ParcelLocker l : lockers.findForTenantInProperty(c.getTenant().getId(), room.getProperty().getId())) {
            l.setTenant(null);
            l.setAssignedAt(null);
            released++;
        }

        // 6. Người ở ghép chuyển đi
        int moved = 0;
        for (Roommate r : roommates.findByContractId(c.getId())) {
            if (r.getStatus() == Enum.RoommateStatus.ACTIVE) {
                r.setStatus(Enum.RoommateStatus.MOVED_OUT);
                r.setMoveOutDate(end);
                moved++;
            }
        }

        // 7. Thông báo TRƯỚC khi khóa (khóa xong sẽ gỡ token thông báo)
        User tenant = c.getTenant();
        notify(tenant, "Hợp đồng đã chấm dứt", "Hợp đồng " + c.getContractCode() + " (phòng " + room.getRoomNumber()
                + ") đã chấm dứt ngày " + end + ". Lý do: " + req.getReason().trim()
                + (refund.signum() > 0 ? ". Tiền cọc hoàn lại: " + money(refund) : "") + ".");

        // 8. Khóa tài khoản nếu không còn hợp đồng nào khác
        boolean locked = false;
        if (!Boolean.FALSE.equals(req.getLockAccount())
                && !contracts.tenantHasOtherWithStatus(tenant.getId(), Enum.ContractStatus.ACTIVE, c.getId())) {
            tenant.setStatus(Enum.UserStatus.BLOCKED);
            tenant.setFcmToken(null);
            tenant.setUpdatedAt(LocalDateTime.now());
            users.save(tenant);
            locked = true;
        }

        history(c, me, Enum.HistoryAction.TERMINATED, "[" + req.getType() + "] " + req.getReason().trim(), before, snapshot(c));
        audit.log(me, "CONTRACT_TERMINATE", "contracts", c.getId(), Map.of(
                "room", room.getRoomNumber(), "cardsRevoked", revoked, "accountLocked", locked,
                "debt", debt.toPlainString(), "refund", refund.toPlainString()), null);

        String msg = "Đã chấm dứt hợp đồng, phòng " + room.getRoomNumber() + " đã trống"
                + (revoked > 0 ? ", thu hồi " + revoked + " thẻ" : "")
                + (locked ? ", tài khoản người thuê đã bị khóa" : "") + ".";
        return ContractDTO.TerminateResult.builder()
                .contractId(c.getId()).status(c.getStatus().name()).accountLocked(locked)
                .cardsRevoked(revoked).lockersReleased(released).roommatesMovedOut(moved)
                .depositRefund(refund).depositDeduction(deduction).message(msg).build();
    }

    // ============================ KHÓA / MỞ TÀI KHOẢN ============================

    @Transactional
    public Map<String, Object> setTenantLocked(Long tenantId, boolean lock, String reason) {
        User me = soHuu.nguoiDangNhap();
        User t = users.findById(tenantId).orElseThrow(() -> new IllegalArgumentException("Không tìm thấy người thuê"));
        if (t.getRole() != Enum.Role.TENANT) throw new IllegalArgumentException("Chỉ khóa được tài khoản khách thuê");
        if (!contracts.tenantBelongsToLandlord(tenantId, me.getId())) {
            throw new IllegalArgumentException("Người này chưa từng thuê phòng của bạn");
        }
        if (lock) {
            if (t.getStatus() == Enum.UserStatus.BLOCKED) throw new IllegalArgumentException("Tài khoản đã bị khóa rồi");
            notify(t, "Tài khoản bị tạm khóa", "Chủ trọ đã tạm khóa tài khoản của bạn" + (reason != null && !reason.isBlank() ? ": " + reason.trim() : "") + ".");
            t.setStatus(Enum.UserStatus.BLOCKED);
            t.setFcmToken(null);
        } else {
            if (t.getStatus() == Enum.UserStatus.ACTIVE) throw new IllegalArgumentException("Tài khoản đang hoạt động");
            t.setStatus(Enum.UserStatus.ACTIVE);
        }
        t.setUpdatedAt(LocalDateTime.now());
        users.save(t);
        audit.log(me, lock ? "TENANT_LOCK" : "TENANT_UNLOCK", "users", t.getId(), reason == null ? null : Map.of("reason", reason), null);
        return Map.of("tenantId", t.getId(), "status", t.getStatus().name(),
                "message", lock ? "Đã khóa tài khoản " + t.getFullName() : "Đã mở khóa tài khoản " + t.getFullName());
    }

    // ============================ NGƯỜI THUÊ ============================

    @Transactional(readOnly = true)
    public List<ContractDTO.Detail> myContracts() {
        User me = soHuu.nguoiDangNhap();
        return contracts.findAllOfTenant(me.getId()).stream().map(c -> {
            ContractDTO.Detail d = toDetail(c, false);
            d.setNote(null); // ghi chú nội bộ của chủ trọ
            return d;
        }).collect(Collectors.toList());
    }

    // ============================ NHẮC HẾT HẠN (job) ============================

    @Transactional
    public int remindExpiring() {
        LocalDate today = LocalDate.now();
        int n = 0;
        for (Contract c : contracts.findEndingBetween(Enum.ContractStatus.ACTIVE, today.minusDays(60), today.plusDays(7))) {
            if (c.getExpiryRemindedAt() != null && c.getExpiryRemindedAt().isAfter(today.minusDays(3))) continue;
            long days = ChronoUnit.DAYS.between(today, c.getEndDate());
            String when = days > 0 ? "còn " + days + " ngày nữa (" + c.getEndDate() + ")" : days == 0 ? "hết hạn hôm nay" : "đã quá hạn " + (-days) + " ngày";
            notify(c.getTenant(), "Hợp đồng sắp hết hạn", "Hợp đồng " + c.getContractCode() + " phòng " + c.getRoom().getRoomNumber() + " " + when + ". Vui lòng liên hệ chủ trọ để gia hạn.");
            User landlord = c.getRoom().getProperty().getLandlord();
            if (landlord != null) {
                notify(landlord, "Hợp đồng cần xử lý", "Hợp đồng " + c.getContractCode() + " (" + c.getTenant().getFullName()
                        + ", phòng " + c.getRoom().getRoomNumber() + ") " + when + ". Gia hạn hoặc làm thủ tục trả phòng.");
            }
            c.setExpiryRemindedAt(today);
            n++;
        }
        return n;
    }

    /** Ký số + mã số + mã băm cho hợp đồng cũ (tạo trước khi có module này). Gọi 1 lần lúc khởi động. */
    @Transactional
    public int upgradeLegacy() {
        int n = 0;
        for (Contract c : contracts.findAll()) {
            boolean changed = false;
            if (c.getContractCode() == null) {
                c.setContractCode(newCode());
                changed = true;
            }
            if (c.getMonthlyRent() == null && c.getRoom() != null) {
                c.setMonthlyRent(c.getRoom().getBasePrice());
                changed = true;
            }
            if (c.getTerms() == null) {
                c.setTerms(DEFAULT_TERMS);
                changed = true;
            }
            if (c.getContentHash() == null || c.getChuKy() == null || c.getChuKy().isBlank()) {
                c.setContentHash(contentHash(c));
                c.setChuKy(KyDuLieu.ky(c));
                changed = true;
            }
            if (changed) {
                if (c.getSignedAt() == null) c.setSignedAt(c.getCreatedAt() != null ? c.getCreatedAt() : LocalDateTime.now());
                contracts.save(c);
                n++;
            }
        }
        return n;
    }

    // ============================ HỖ TRỢ ============================

    private Contract owned(Long id) {
        Contract c = contracts.findDetail(id).orElseThrow(() -> new IllegalArgumentException("Không tìm thấy hợp đồng"));
        if (!KiemQuyenSoHuu.laChuCua(c.getRoom(), soHuu.nguoiDangNhap())) {
            throw new IllegalArgumentException("Không tìm thấy hợp đồng"); // không tiết lộ hợp đồng của chủ trọ khác
        }
        return c;
    }

    private Contract ownedActive(Long id) {
        Contract c = owned(id);
        if (c.getStatus() != Enum.ContractStatus.ACTIVE) throw new IllegalArgumentException("Hợp đồng không còn hiệu lực");
        return c;
    }

    /**
     * Dùng cho mọi thao tác GHI (sửa, gia hạn, cọc, chấm dứt): khóa dòng hợp đồng (SELECT … FOR UPDATE) rồi đọc lại,
     * để 2 yêu cầu cùng lúc phải xếp hàng. Trước đây 10 lệnh chấm dứt đồng thời đều thành công (10 dòng lịch sử,
     * 10 thông báo, hoàn/trừ cọc lặp lại) – kiểm thử tranh chấp 27/12/2026.
     */
    private Contract ownedLocked(Long id) {
        Contract c = owned(id);
        com.example.QLPT.Config.KhoaDong.khoa(em, c, "contracts", c.getId());
        return c;
    }

    private Contract ownedActiveLocked(Long id) {
        Contract c = ownedLocked(id);
        if (c.getStatus() != Enum.ContractStatus.ACTIVE) throw new IllegalArgumentException("Hợp đồng không còn hiệu lực");
        return c;
    }

    private List<SmartCard> cardsOfContract(Contract c) {
        return cards.findByTenantIdAndStatusIn(c.getTenant().getId(), List.of(Enum.CardStatus.ACTIVE, Enum.CardStatus.LOCKED))
                .stream().filter(sc -> sc.getRoom() != null && sc.getRoom().getId().equals(c.getRoom().getId()))
                .collect(Collectors.toList());
    }

    private Map<Long, BigDecimal> debtByContract(List<Contract> list) {
        Map<Long, BigDecimal> out = new HashMap<>();
        if (list.isEmpty()) return out;
        for (Invoice i : invoices.findOpenByContractIds(list.stream().map(Contract::getId).collect(Collectors.toList()))) {
            out.merge(i.getContract().getId(), debtOf(i), BigDecimal::add);
        }
        return out;
    }

    private static BigDecimal debtOf(Invoice i) {
        BigDecimal d = nz(i.getTotalAmount()).subtract(nz(i.getPaidAmount()));
        return d.signum() > 0 ? d : BigDecimal.ZERO;
    }

    private static BigDecimal sumDebt(List<Invoice> list) {
        return list.stream().map(ContractService::debtOf).reduce(BigDecimal.ZERO, BigDecimal::add);
    }

    ContractDTO.Item toItem(Contract c, BigDecimal debt) {
        Long days = c.getEndDate() == null ? null : ChronoUnit.DAYS.between(LocalDate.now(), c.getEndDate());
        String display;
        if (c.getStatus() == Enum.ContractStatus.TERMINATED) display = "TERMINATED";
        else if (c.getStatus() == Enum.ContractStatus.EXPIRED) display = "EXPIRED";
        else if (days != null && days < 0) display = "OVERDUE";
        else if (days != null && days <= EXPIRING_DAYS) display = "EXPIRING";
        else display = "ACTIVE";
        Room r = c.getRoom();
        User t = c.getTenant();
        return ContractDTO.Item.builder()
                .id(c.getId()).contractCode(c.getContractCode())
                .status(name(c.getStatus())).displayStatus(display)
                .roomId(r.getId()).roomNumber(r.getRoomNumber())
                .propertyId(r.getProperty() == null ? null : r.getProperty().getId())
                .propertyName(r.getProperty() == null ? null : r.getProperty().getName())
                .tenantId(t.getId()).tenantName(t.getFullName()).tenantPhone(t.getPhoneNumber()).tenantStatus(name(t.getStatus()))
                .startDate(c.getStartDate()).endDate(c.getEndDate()).actualEndDate(c.getActualEndDate())
                .daysRemaining(c.getStatus() == Enum.ContractStatus.ACTIVE ? days : null)
                .monthlyRent(c.getMonthlyRent() != null ? c.getMonthlyRent() : r.getBasePrice())
                .depositAmount(nz(c.getDepositAmount())).depositStatus(name(c.getDepositStatus()))
                .outstandingDebt(debt).tampered(c.isBiSua())
                .build();
    }

    private ContractDTO.Detail toDetail(Contract c, boolean forLandlord) {
        List<Invoice> invs = invoices.findByContractId(c.getId()).stream().filter(i -> i.getDeletedAt() == null)
                .sorted(Comparator.comparing(Invoice::getId).reversed()).collect(Collectors.toList());
        BigDecimal debt = invs.stream().filter(i -> i.getStatus() != Enum.InvoiceStatus.PAID).map(ContractService::debtOf)
                .reduce(BigDecimal.ZERO, BigDecimal::add);
        Map<Long, String> names = new HashMap<>();
        List<ContractDTO.HistoryItem> hist = histories.findByContractIdOrderByCreatedAtDesc(c.getId()).stream()
                .map(h -> ContractDTO.HistoryItem.builder().action(name(h.getAction())).reason(h.getReason())
                        .changedBy(h.getChangedBy() == null ? null : names.computeIfAbsent(h.getChangedBy().getId(), k -> h.getChangedBy().getFullName()))
                        .at(h.getCreatedAt()).build())
                .collect(Collectors.toList());
        List<ContractDTO.CardItem> cardItems = cards.findByTenantIdAndStatusIn(c.getTenant().getId(),
                        List.of(Enum.CardStatus.ACTIVE, Enum.CardStatus.LOCKED, Enum.CardStatus.REVOKED)).stream()
                .filter(sc -> sc.getRoom() != null && sc.getRoom().getId().equals(c.getRoom().getId()))
                .map(sc -> ContractDTO.CardItem.builder().id(sc.getId()).maskedUid(maskUid(sc.getCardUid()))
                        .status(name(sc.getStatus())).lastKnownBalance(sc.getLastKnownBalance()).build())
                .collect(Collectors.toList());
        List<String> lockerNos = c.getRoom().getProperty() == null ? List.of()
                : lockers.findForTenantInProperty(c.getTenant().getId(), c.getRoom().getProperty().getId()).stream()
                .map(ParcelLocker::getLockerNumber).collect(Collectors.toList());
        List<ContractDTO.RoommateItem> mates = roommates.findByContractId(c.getId()).stream()
                .map(r -> ContractDTO.RoommateItem.builder().id(r.getId()).fullName(r.getFullName()).status(name(r.getStatus())).build())
                .collect(Collectors.toList());
        String hash = contentHash(c);
        return ContractDTO.Detail.builder()
                .summary(toItem(c, debt))
                .paymentDay(c.getPaymentDayOverride() != null ? c.getPaymentDayOverride()
                        : c.getRoom().getProperty() == null ? null : c.getRoom().getProperty().getPaymentDeadlineDay())
                .maxOccupants(c.getMaxOccupants()).noticeDays(c.getNoticeDays())
                .terms(c.getTerms()).note(forLandlord ? c.getNote() : null)
                .tenantEmail(c.getTenant().getEmail()).tenantIdentity(mask(c.getTenant().getIdentityNumber()))
                .terminationType(c.getTerminationType()).terminationReason(c.getTerminationReason())
                .depositDeduction(c.getDepositDeduction()).depositRefund(c.getDepositRefund())
                .terminatedAt(c.getTerminatedAt()).signedAt(c.getSignedAt())
                .contentHash(c.getContentHash()).hashValid(c.getContentHash() == null || c.getContentHash().equals(hash))
                .history(hist)
                .invoices(invs.stream().limit(24).map(i -> ContractDTO.InvoiceItem.builder().id(i.getId())
                        .billingCycle(i.getBillingCycle()).totalAmount(i.getTotalAmount()).paidAmount(i.getPaidAmount())
                        .status(name(i.getStatus())).dueDate(i.getDueDate()).build()).collect(Collectors.toList()))
                .cards(cardItems).lockers(lockerNos).roommates(mates)
                .build();
    }

    /** SHA-256 trên nội dung pháp lý của hợp đồng (không gồm ghi chú nội bộ). */
    static String contentHash(Contract c) {
        try {
            String s = KyDuLieu.noi("QLPT-CONTRACT-v1", c.getContractCode(),
                    c.getRoom() == null ? null : c.getRoom().getId(), c.getTenant() == null ? null : c.getTenant().getId(),
                    c.getStartDate(), c.getEndDate(), plain(c.getMonthlyRent()), plain(c.getDepositAmount()),
                    c.getPaymentDayOverride(), c.getMaxOccupants(), c.getNoticeDays(), c.getTerms(),
                    c.getStatus(), c.getActualEndDate(), c.getTerminationType(), c.getTerminationReason());
            return HexFormat.of().formatHex(MessageDigest.getInstance("SHA-256").digest(s.getBytes(StandardCharsets.UTF_8)));
        } catch (Exception e) {
            throw new IllegalStateException(e);
        }
    }

    private static String plain(BigDecimal b) {
        return b == null ? null : b.stripTrailingZeros().toPlainString();
    }

    private String newCode() {
        String year = String.valueOf(LocalDate.now().getYear());
        for (int i = 0; i < 20; i++) {
            String code = "HD-" + year + "-" + String.format("%06d", RANDOM.nextInt(1_000_000));
            if (!contracts.existsByContractCode(code)) return code;
        }
        return "HD-" + year + "-" + System.currentTimeMillis();
    }

    private void history(Contract c, User by, Enum.HistoryAction action, String reason, String prev, String next) {
        histories.save(ContractHistory.builder().contract(c).changedBy(by).action(action)
                .reason(reason == null ? null : (reason.length() > 250 ? reason.substring(0, 250) : reason))
                .previousState(prev).newState(next).createdAt(LocalDateTime.now()).build());
    }

    private static String snapshot(Contract c) {
        return "{\"status\":\"" + c.getStatus() + "\",\"start\":\"" + c.getStartDate() + "\",\"end\":\"" + c.getEndDate()
                + "\",\"rent\":\"" + plain(c.getMonthlyRent()) + "\",\"deposit\":\"" + plain(c.getDepositAmount())
                + "\",\"depositStatus\":\"" + c.getDepositStatus() + "\",\"paymentDay\":\"" + c.getPaymentDayOverride() + "\"}";
    }

    private void notify(User u, String title, String content) {
        if (u == null) return;
        try {
            notifications.save(Notification.builder().user(u).type(Enum.NotificationType.CONTRACT)
                    .title(title).content(content).isRead(false).createdAt(LocalDateTime.now()).build());
            if (u.getFcmToken() != null && !u.getFcmToken().isBlank()) fcm.sendPushNotification(u.getFcmToken(), title, content);
        } catch (Exception e) {
            log.warn("Không gửi được thông báo hợp đồng: {}", e.getMessage());
        }
    }

    static String maskUid(String uid) {
        if (uid == null) return null;
        return uid.length() <= 10 ? "****" + uid.substring(Math.max(0, uid.length() - 4))
                : uid.substring(0, 6) + "…" + uid.substring(uid.length() - 4);
    }

    private static String mask(String s) {
        if (s == null || s.length() < 4) return s == null ? null : "****";
        return "*".repeat(s.length() - 4) + s.substring(s.length() - 4);
    }

    private static String money(BigDecimal b) {
        return String.format(Locale.forLanguageTag("vi-VN"), "%,.0f đ", nz(b));
    }

    private static BigDecimal nz(BigDecimal b) {
        return b == null ? BigDecimal.ZERO : b;
    }

    private static String name(java.lang.Enum<?> e) {
        return e == null ? null : e.name();
    }

    private static String blankToNull(String s) {
        return s == null || s.isBlank() ? null : s.trim();
    }

    private static String reasonOr(String r, String def) {
        return r == null || r.isBlank() ? def : r.trim();
    }

    private static boolean contains(String s, String q) {
        return s != null && s.toLowerCase().contains(q);
    }

    /** Thời hạn hợp đồng tối đa 10 năm (chặn nhập nhầm năm 2126...). */
    private static void kiemThoiHan(LocalDate start, LocalDate end) {
        if (end != null && end.isAfter(start.plusYears(10))) {
            throw new IllegalArgumentException("Thời hạn hợp đồng tối đa 10 năm");
        }
    }
}

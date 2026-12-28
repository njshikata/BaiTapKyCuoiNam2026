package com.example.QLPT.Funsion.landlady.ServiceRoom;

import com.example.QLPT.Config.Firebase.FcmNotificationService;
import com.example.QLPT.Enity.Contract;
import com.example.QLPT.Enity.Enum.Enum;
import com.example.QLPT.Enity.Invoice;
import com.example.QLPT.Enity.InvoiceDetail;
import com.example.QLPT.Enity.Payment;
import com.example.QLPT.Enity.Room;
import com.example.QLPT.Enity.RoomService;
import com.example.QLPT.Enity.Service;
import com.example.QLPT.Enity.User;
import com.example.QLPT.Enity.UtilityReading;
import com.example.QLPT.Repository.ContractRepository;
import com.example.QLPT.Repository.InvoiceRepository;
import com.example.QLPT.Repository.RoomRepository;
import com.example.QLPT.Repository.RoomServiceRepository;
import com.example.QLPT.Repository.ServiceRepository;
import com.example.QLPT.Repository.UtilityReadingRepository;
import jakarta.annotation.PostConstruct;
import lombok.RequiredArgsConstructor;
import org.springframework.transaction.annotation.Transactional;
import org.springframework.web.multipart.MultipartFile;

import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.LocalDateTime;
import java.util.ArrayList;
import java.util.List;
import java.util.Optional;
import java.util.stream.Collectors;

@org.springframework.stereotype.Service
@RequiredArgsConstructor
public class ServiceRoomService {

    /** Khóa ghi dòng hóa đơn (SELECT … FOR UPDATE) trước khi gạch nợ – xem Config/KhoaDong + nhật ký kiểm thử #45. */
    @jakarta.persistence.PersistenceContext
    private jakarta.persistence.EntityManager em;

    private final ServiceRepository serviceRepository;
    private final RoomServiceRepository roomServiceRepository;
    private final RoomRepository roomRepository;
    private final ContractRepository contractRepository;
    private final InvoiceRepository invoiceRepository;
    private final UtilityReadingRepository utilityReadingRepository;
    private final FcmNotificationService fcmNotificationService;
    private final com.example.QLPT.Repository.InvoiceDetailRepository invoiceDetailRepository;
    private final com.example.QLPT.Repository.PaymentRepository paymentRepository;
    private final com.example.QLPT.Security.KiemQuyenSoHuu soHuu; // phòng / dịch vụ / hóa đơn phải của mình

    @PostConstruct
    public void initDefaultServices() {
        if (serviceRepository.count() == 0) {
            serviceRepository.save(Service.builder().name("Điện").unit("kWh").defaultPrice(new BigDecimal("3500")).build());
            serviceRepository.save(Service.builder().name("Nước").unit("Khối").defaultPrice(new BigDecimal("25000")).build());
            serviceRepository.save(Service.builder().name("Wifi").unit("Tháng").defaultPrice(new BigDecimal("100000")).build());
            serviceRepository.save(Service.builder().name("Vệ sinh").unit("Tháng").defaultPrice(new BigDecimal("20000")).build());
            serviceRepository.save(Service.builder().name("Để xe").unit("Tháng").defaultPrice(new BigDecimal("50000")).build());
            System.out.println("Đã khởi tạo tự động 5 dịch vụ: Điện, Nước, Wifi, Vệ sinh, Để xe");
        }
    }

    public List<ServiceRoomDTO.CatalogResponse> getAllAvailableServices() {
        return serviceRepository.findVisibleTo(soHuu.nguoiDangNhap().getId()).stream().map(service ->
                ServiceRoomDTO.CatalogResponse.builder()
                        .id(service.getId())
                        .name(service.getName())
                        .unit(service.getUnit())
                        .defaultPrice(service.getDefaultPrice())
                        .build()
        ).collect(Collectors.toList());
    }

    public void createCatalogService(ServiceRoomDTO.CreateCatalogRequest request) {
        String ten = request.getName().trim().replaceAll("\\s+", " ");
        User toi = soHuu.nguoiDangNhap();
        if (serviceRepository.findVisibleTo(toi.getId()).stream().anyMatch(s -> ten.equalsIgnoreCase(s.getName()))) {
            throw new RuntimeException("Dịch vụ \"" + ten + "\" đã có trong danh mục!");
        }
        Service newService = Service.builder()
                .name(ten)
                .unit(request.getUnit().trim())
                .defaultPrice(request.getDefaultPrice())
                .landlord(toi)
                .createdAt(LocalDateTime.now())
                .build();
        serviceRepository.save(newService);
    }

    @Transactional
    public void ensureDefaultServicesAssigned(Long roomId) {
        Room room = roomRepository.findById(roomId)
                .orElseThrow(() -> new RuntimeException("Không tìm thấy phòng!"));

        List<Service> allCatalogServices = serviceRepository.findVisibleTo(room.getProperty().getLandlord().getId());
        List<RoomService> existingRoomServices = roomServiceRepository.findByRoomId(roomId);
        List<Long> existingServiceIds = existingRoomServices.stream()
                .map(rs -> rs.getService().getId())
                .collect(Collectors.toList());

        for (Service catalogService : allCatalogServices) {
            if (!existingServiceIds.contains(catalogService.getId())) {
                RoomService newRoomService = RoomService.builder()
                        .room(room)
                        .service(catalogService)
                        .customPrice(null)
                        .build();
                roomServiceRepository.save(newRoomService);
            }
        }
    }

    @Transactional(readOnly = false)
    public ServiceRoomDTO.RoomBillingSummary getRoomBillingSummary(Long roomId) {
        Room room = soHuu.phongCuaToi(roomId);
        ensureDefaultServicesAssigned(roomId);

        // Lấy danh sách dịch vụ của phòng
        List<ServiceRoomDTO.RoomServiceResponse> services = roomServiceRepository.findByRoomId(roomId).stream()
                .map(rs -> {
                    Service s = rs.getService();
                    BigDecimal appliedPrice = (rs.getCustomPrice() != null) ? rs.getCustomPrice() : s.getDefaultPrice();
                    return ServiceRoomDTO.RoomServiceResponse.builder()
                            .roomServiceId(rs.getId())
                            .serviceId(s.getId())
                            .serviceName(s.getName())
                            .unit(s.getUnit())
                            .defaultPrice(s.getDefaultPrice())
                            .customPrice(rs.getCustomPrice())
                            .appliedPrice(appliedPrice)
                            .build();
                }).collect(Collectors.toList());

        String tenantName = "Phòng trống";
        String tenantPhone = "";
        Boolean isPaidThisMonth = false;
        BigDecimal totalAmount = BigDecimal.ZERO;

        String activeBillingCycle = String.format("%02d-%d", LocalDateTime.now().getMonthValue(), LocalDateTime.now().getYear());

        Optional<Contract> activeContract = contractRepository.findByRoomIdAndStatus(roomId, Enum.ContractStatus.ACTIVE);

        if (activeContract.isPresent()) {
            Contract contract = activeContract.get();
            tenantName = contract.getTenant().getFullName();
            tenantPhone = contract.getTenant().getPhoneNumber();

            // TỐI ƯU: trước đây invoiceRepository.findAll() (tải TẤT CẢ hóa đơn) rồi lọc trong RAM
            Optional<Invoice> unpaidInvoice = invoiceRepository.findFirstByContractIdAndStatusOrderByIdAsc(contract.getId(), Enum.InvoiceStatus.UNPAID);

            if (unpaidInvoice.isPresent()) {
                activeBillingCycle = unpaidInvoice.get().getBillingCycle();
                totalAmount = unpaidInvoice.get().getTotalAmount();
                isPaidThisMonth = false;
            } else {
                Optional<Invoice> currentInvoice = invoiceRepository.findByContractIdAndBillingCycle(contract.getId(), activeBillingCycle);
                if (currentInvoice.isPresent()) {
                    totalAmount = currentInvoice.get().getTotalAmount();
                    isPaidThisMonth = (currentInvoice.get().getStatus() == Enum.InvoiceStatus.PAID);
                } else {
                    // SỬA LỖI TẠI ĐÂY: NẾU CHƯA CHỐT SỐ (Chưa có hóa đơn) THÌ PHẢI TÍNH TỔNG TIỀN TẠM TÍNH
                    // Tổng tiền = Tiền phòng + Tất cả các dịch vụ cố định (Wifi, Vệ sinh...) TRỪ Điện/Nước
                    totalAmount = contract.getMonthlyRent() != null ? contract.getMonthlyRent() : room.getBasePrice();
                    if(totalAmount == null) {
                        totalAmount = BigDecimal.ZERO;
                    }
                    for (ServiceRoomDTO.RoomServiceResponse srv : services) {
                        String name = srv.getServiceName().toLowerCase();
                        if (!name.contains("điện") && !name.contains("nước")) {
                            if(srv.getAppliedPrice() != null) {
                                totalAmount = totalAmount.add(srv.getAppliedPrice());
                            }
                        }
                    }
                }
            }
        }

        Integer eUsage = null; BigDecimal eTotal = null;
        Integer wUsage = null; BigDecimal wTotal = null;

        final String searchCycle = activeBillingCycle;
        Optional<UtilityReading> currentReading = utilityReadingRepository.findFirstByRoomIdAndBillingCycleOrderByIdDesc(roomId, searchCycle);

        if (currentReading.isPresent()) {
            UtilityReading r = currentReading.get();
            eUsage = r.getNewElectricity() - r.getOldElectricity();
            if (Boolean.TRUE.equals(r.getIsMeterReset())) eUsage = r.getNewElectricity();
            wUsage = r.getNewWater() - r.getOldWater();
            if (Boolean.TRUE.equals(r.getIsMeterReset())) wUsage = r.getNewWater();

            BigDecimal elecPrice = services.stream().filter(s -> s.getServiceName().equalsIgnoreCase("Điện")).findFirst().map(ServiceRoomDTO.RoomServiceResponse::getAppliedPrice).orElse(BigDecimal.ZERO);
            BigDecimal waterPrice = services.stream().filter(s -> s.getServiceName().equalsIgnoreCase("Nước")).findFirst().map(ServiceRoomDTO.RoomServiceResponse::getAppliedPrice).orElse(BigDecimal.ZERO);

            eTotal = elecPrice.multiply(BigDecimal.valueOf(Math.max(0, eUsage)));
            wTotal = waterPrice.multiply(BigDecimal.valueOf(Math.max(0, wUsage)));

            // Bổ sung eTotal và wTotal vào totalAmount nếu đây là trường hợp tạm tính (chưa có Invoice)
            // (Tuy nhiên, nếu đã có UtilityReading thì thường đã có Invoice. Nếu logic tạo rời rạc, cần cộng vào).
            // Do trong mã đã lấy totalAmount từ Invoice nếu có, ta chỉ cộng nếu totalAmount chưa phản ánh giá trị này
            // Ở đây, giả định logic của bạn: nếu có UtilityReading thì hóa đơn đã được tạo và có totalAmount chuẩn.
        }

        Integer lastElec = 0;
        Integer lastWater = 0;

        Optional<UtilityReading> lastReading = utilityReadingRepository.findFirstByRoomIdOrderByCreatedAtDesc(roomId);

        if (lastReading.isPresent()) {
            lastElec = lastReading.get().getNewElectricity();
            lastWater = lastReading.get().getNewWater();
        }

        return ServiceRoomDTO.RoomBillingSummary.builder()
                .roomId(room.getId())
                .propertyName(room.getProperty().getName())
                .roomNumber(room.getRoomNumber())
                .tenantName(tenantName)
                .tenantPhone(tenantPhone)
                .isPaidThisMonth(isPaidThisMonth)
                .billingCycle(activeBillingCycle)
                .totalAmount(totalAmount)
                .electricUsage(eUsage)
                .electricTotal(eTotal)
                .waterUsage(wUsage)
                .waterTotal(wTotal)
                .lastElectricity(lastElec)
                .lastWater(lastWater)
                .services(services)
                .build();
    }

    /**
     * TRẠNG THÁI HÓA ĐƠN CỦA TẤT CẢ PHÒNG ĐANG THUÊ (màn danh sách Dịch vụ phòng) – 1 request thay vì 1 request/phòng.
     * Cùng cách tính với getRoomBillingSummary (tổng tiền + đã đóng chưa) nhưng chỉ ~6 câu SQL cho mọi phòng
     * và KHÔNG ghi gì xuống DB. Trước đây app gọi /room/{id} lần lượt cho ~700 phòng (~4 phút).
     */
    @Transactional(readOnly = true)
    public List<ServiceRoomDTO.RoomBillingSummary> getBillingStatusForLandlord(String landlordEmail) {
        List<Room> rooms = roomRepository.findByLandlordEmail(landlordEmail);
        if (rooms.isEmpty()) return List.of();
        List<Long> roomIds = rooms.stream().map(Room::getId).collect(Collectors.toList());
        List<Long> propertyIds = rooms.stream().map(r -> r.getProperty().getId()).distinct().collect(Collectors.toList());

        java.util.Map<Long, Contract> contractByRoom = new java.util.HashMap<>();
        for (Contract c : contractRepository.findByPropertyIdsAndStatus(propertyIds, Enum.ContractStatus.ACTIVE)) {
            contractByRoom.putIfAbsent(c.getRoom().getId(), c);
        }
        List<Long> contractIds = contractByRoom.values().stream().map(Contract::getId).collect(Collectors.toList());
        String cycle = String.format("%02d-%d", LocalDateTime.now().getMonthValue(), LocalDateTime.now().getYear());

        java.util.Map<Long, Invoice> unpaidByContract = new java.util.HashMap<>();
        java.util.Map<Long, Invoice> currentByContract = new java.util.HashMap<>();
        if (!contractIds.isEmpty()) {
            invoiceRepository.findByContractIdsAndStatus(contractIds, Enum.InvoiceStatus.UNPAID).stream()
                    .sorted(java.util.Comparator.comparing(Invoice::getId))
                    .forEach(i -> unpaidByContract.putIfAbsent(i.getContract().getId(), i));
            invoiceRepository.findByContractIdsAndBillingCycle(contractIds, cycle)
                    .forEach(i -> currentByContract.putIfAbsent(i.getContract().getId(), i));
        }

        // Giá dịch vụ cố định (trừ điện/nước) của từng phòng; dịch vụ chưa gán thì dùng giá mặc định
        List<Service> catalog = serviceRepository.findVisibleTo(rooms.get(0).getProperty().getLandlord().getId());
        java.util.Map<Long, java.util.Map<Long, RoomService>> rsByRoom = roomServiceRepository.findByRoomIds(roomIds).stream()
                .collect(Collectors.groupingBy(rs -> rs.getRoom().getId(),
                        Collectors.toMap(rs -> rs.getService().getId(), rs -> rs, (a, b) -> a)));

        // Chỉ số điện nước của mọi phòng – 1 câu SQL: bản mới nhất theo (phòng, kỳ) và bản mới nhất của phòng
        java.util.Map<String, UtilityReading> docTheoKy = new java.util.HashMap<>();
        java.util.Map<Long, UtilityReading> docMoiNhat = new java.util.HashMap<>();
        for (UtilityReading r : utilityReadingRepository.findByRoomIdIn(roomIds)) {
            Long rid = r.getRoom().getId();
            docTheoKy.merge(rid + "|" + r.getBillingCycle(), r, (x, y) -> x.getId() > y.getId() ? x : y);
            docMoiNhat.merge(rid, r, (x, y) -> x.getId() > y.getId() ? x : y);
        }

        List<ServiceRoomDTO.RoomBillingSummary> result = new java.util.ArrayList<>();
        for (Room room : rooms) {
            Contract contract = contractByRoom.get(room.getId());
            if (contract == null) continue; // Phòng trống: app không cần trạng thái hóa đơn
            BigDecimal total;
            boolean paid = false;
            // null = kỳ này CHƯA CHỐT SỐ (tổng tiền là tạm tính). Trước đây luôn trả kỳ hiện tại => app quản trị
            // ghi "Chưa thanh toán" cho phòng chưa có hóa đơn và cộng tiền tạm tính vào "chưa thu"
            String billingCycle = null;
            Invoice unpaid = unpaidByContract.get(contract.getId());
            Invoice current = currentByContract.get(contract.getId());
            if (unpaid != null) {
                total = unpaid.getTotalAmount();
                billingCycle = unpaid.getBillingCycle();
            } else if (current != null) {
                total = current.getTotalAmount();
                paid = current.getStatus() == Enum.InvoiceStatus.PAID;
                billingCycle = cycle;
            } else {
                total = contract.getMonthlyRent() != null ? contract.getMonthlyRent()
                        : (room.getBasePrice() != null ? room.getBasePrice() : BigDecimal.ZERO);
                java.util.Map<Long, RoomService> assigned = rsByRoom.getOrDefault(room.getId(), java.util.Map.of());
                for (Service sv : catalog) {
                    String name = sv.getName() == null ? "" : sv.getName().toLowerCase();
                    if (name.contains("điện") || name.contains("nước")) continue;
                    RoomService rs = assigned.get(sv.getId());
                    BigDecimal price = (rs != null && rs.getCustomPrice() != null) ? rs.getCustomPrice() : sv.getDefaultPrice();
                    if (price != null) total = total.add(price);
                }
            }
            // Trước đây chỉ trả 5 trường => app quản trị hiện "Phòng trống", không có tên khu / người thuê / SĐT /
            // điện nước / dịch vụ cho mọi phòng đang thuê
            java.util.Map<Long, RoomService> gan = rsByRoom.getOrDefault(room.getId(), java.util.Map.of());
            List<ServiceRoomDTO.RoomServiceResponse> dv = gan.values().stream().map(rs -> {
                Service sv = rs.getService();
                return ServiceRoomDTO.RoomServiceResponse.builder()
                        .roomServiceId(rs.getId()).serviceId(sv.getId()).serviceName(sv.getName()).unit(sv.getUnit())
                        .defaultPrice(sv.getDefaultPrice()).customPrice(rs.getCustomPrice())
                        .appliedPrice(rs.getCustomPrice() != null ? rs.getCustomPrice() : sv.getDefaultPrice()).build();
            }).sorted(java.util.Comparator.comparing(ServiceRoomDTO.RoomServiceResponse::getServiceName,
                    java.util.Comparator.nullsLast(java.text.Collator.getInstance(java.util.Locale.forLanguageTag("vi"))))).collect(Collectors.toList());
            Integer eUsage = null, wUsage = null;
            BigDecimal eTotal = null, wTotal = null;
            UtilityReading doc = billingCycle == null ? null : docTheoKy.get(room.getId() + "|" + billingCycle);
            if (doc != null) {
                boolean reset = Boolean.TRUE.equals(doc.getIsMeterReset());
                eUsage = reset ? doc.getNewElectricity() : doc.getNewElectricity() - doc.getOldElectricity();
                wUsage = reset ? doc.getNewWater() : doc.getNewWater() - doc.getOldWater();
                BigDecimal giaDien = dv.stream().filter(x -> "Điện".equalsIgnoreCase(x.getServiceName())).findFirst()
                        .map(ServiceRoomDTO.RoomServiceResponse::getAppliedPrice).orElse(BigDecimal.ZERO);
                BigDecimal giaNuoc = dv.stream().filter(x -> "Nước".equalsIgnoreCase(x.getServiceName())).findFirst()
                        .map(ServiceRoomDTO.RoomServiceResponse::getAppliedPrice).orElse(BigDecimal.ZERO);
                eTotal = giaDien.multiply(BigDecimal.valueOf(Math.max(0, eUsage)));
                wTotal = giaNuoc.multiply(BigDecimal.valueOf(Math.max(0, wUsage)));
            }
            UtilityReading cuoi = docMoiNhat.get(room.getId());
            result.add(ServiceRoomDTO.RoomBillingSummary.builder()
                    .roomId(room.getId())
                    .propertyName(room.getProperty().getName())
                    .roomNumber(room.getRoomNumber())
                    .tenantName(contract.getTenant().getFullName())
                    .tenantPhone(contract.getTenant().getPhoneNumber())
                    .isPaidThisMonth(paid)
                    .billingCycle(billingCycle)
                    .totalAmount(total == null ? BigDecimal.ZERO : total)
                    .electricUsage(eUsage).electricTotal(eTotal).waterUsage(wUsage).waterTotal(wTotal)
                    .lastElectricity(cuoi == null ? 0 : cuoi.getNewElectricity())
                    .lastWater(cuoi == null ? 0 : cuoi.getNewWater())
                    .services(dv)
                    .build());
        }
        return result;
    }

    @Transactional
    public void assignServiceToRoom(Long roomId, ServiceRoomDTO.AssignRequest request) {
        soHuu.phongCuaToi(roomId);
        if (roomServiceRepository.existsByRoomIdAndServiceId(roomId, request.getServiceId())) {
            throw new RuntimeException("Phòng này đã được đăng ký dịch vụ này rồi!");
        }
        Room room = roomRepository.findById(roomId).orElseThrow(() -> new RuntimeException("Không tìm thấy phòng!"));
        Service service = serviceRepository.findById(request.getServiceId())
                .filter(s -> s.getLandlord() == null || s.getLandlord().getId().equals(room.getProperty().getLandlord().getId()))
                .orElseThrow(() -> new RuntimeException("Dịch vụ không tồn tại!"));

        RoomService roomService = RoomService.builder().room(room).service(service).customPrice(request.getCustomPrice()).build();
        roomServiceRepository.save(roomService);
    }

    @Transactional
    public void updateCustomPrice(Long roomServiceId, BigDecimal newCustomPrice) {
        RoomService rs = soHuu.dichVuPhongCuaToi(roomServiceId);
        // Tham số query không qua @Valid: trước đây nhận giá âm, giá lẻ, giá 10^20
        if (newCustomPrice != null && (newCustomPrice.signum() < 0 || newCustomPrice.stripTrailingZeros().scale() > 0
                || newCustomPrice.compareTo(new BigDecimal(com.example.QLPT.Config.GioiHan.TIEN_TOI_DA)) > 0)) {
            throw new RuntimeException("Giá dịch vụ phải là số đồng chẵn từ 0 đến 1 tỷ!");
        }
        rs.setCustomPrice(newCustomPrice);
        roomServiceRepository.save(rs);

        Optional<Contract> activeContract = contractRepository.findByRoomIdAndStatus(rs.getRoom().getId(), Enum.ContractStatus.ACTIVE);
        if (activeContract.isPresent() && activeContract.get().getTenant().getFcmToken() != null) {
            fcmNotificationService.sendPushNotification(
                    activeContract.get().getTenant().getFcmToken(),
                    "Cập nhật giá dịch vụ",
                    "Chủ trọ vừa cập nhật giá dịch vụ " + rs.getService().getName() + " cho phòng của bạn."
            );
        }
    }

    @Transactional
    public void removeServiceFromRoom(Long roomServiceId) {
        soHuu.dichVuPhongCuaToi(roomServiceId);
        roomServiceRepository.deleteById(roomServiceId);
    }

    @Transactional
    public ServiceRoomDTO.UtilityReadingResponse recordUtility(Long roomId, ServiceRoomDTO.RecordUtilityRequest request, MultipartFile meterImage) {
        Room room = soHuu.phongCuaToi(roomId);

        kiemTraChotSo(request, meterImage);
        // Khóa dòng phòng rồi mới kiểm tra trùng kỳ: bấm "Chốt" 2 lần / 2 máy gửi cùng lúc trước đây qua cả 2 bước
        // kiểm tra => 1 kỳ ra nhiều hóa đơn, người thuê bị thu tiền nhiều lần (nhật ký kiểm thử #67).
        com.example.QLPT.Config.KhoaDong.khoa(em, room, "rooms", room.getId());
        boolean isAlreadyBilled = utilityReadingRepository.existsByRoomIdAndBillingCycleIgnoreCase(roomId, request.getBillingCycle());

        if (isAlreadyBilled) {
            throw new RuntimeException("Kỳ hóa đơn [" + request.getBillingCycle() + "] của phòng này ĐÃ ĐƯỢC CHỐT SỐ! Vui lòng kiểm tra lại lịch sử hoặc đổi kỳ hóa đơn khác để tránh tạo bill trùng lặp.");
        }

        Optional<Contract> activeContract = contractRepository.findByRoomIdAndStatus(roomId, Enum.ContractStatus.ACTIVE);
        if (request.getNewRoomPrice() != null && request.getNewRoomPrice().compareTo(room.getBasePrice()) != 0) {
            room.setBasePrice(request.getNewRoomPrice());
            roomRepository.save(room);
        }
        // Tiền phòng tính theo GIÁ THUÊ TRONG HỢP ĐỒNG (trước đây lấy giá niêm yết của phòng: hợp đồng 2,5 triệu
        // nhưng hóa đơn thu theo giá phòng). Chủ trọ nhập "Đổi giá phòng" => áp dụng cho hợp đồng đang ở từ kỳ này.
        if (request.getNewRoomPrice() != null && activeContract.isPresent()) {
            activeContract.get().setMonthlyRent(request.getNewRoomPrice());
            contractRepository.save(activeContract.get());
        }
        BigDecimal tienPhong = activeContract.map(Contract::getMonthlyRent).orElse(null);
        if (tienPhong == null) tienPhong = room.getBasePrice() != null ? room.getBasePrice() : BigDecimal.ZERO;

        List<RoomService> roomServices = roomServiceRepository.findByRoomId(roomId);
        BigDecimal electricPrice = updateAndGetPrice(roomServices, "Điện", request.getNewElecPrice());
        BigDecimal waterPrice = updateAndGetPrice(roomServices, "Nước", request.getNewWaterPrice());

        int electricUsage = request.getNewElectricity() - request.getOldElectricity();
        int waterUsage = request.getNewWater() - request.getOldWater();

        boolean isReset = request.getIsMeterReset() != null && request.getIsMeterReset();
        if (electricUsage < 0) {
            if (isReset) electricUsage = request.getNewElectricity();
            else throw new RuntimeException("Lỗi: Chỉ số điện mới không thể nhỏ hơn số cũ!");
        }
        if (waterUsage < 0) {
            if (isReset) waterUsage = request.getNewWater();
            else throw new RuntimeException("Lỗi: Chỉ số nước mới không thể nhỏ hơn số cũ!");
        }

        BigDecimal electricTotal = electricPrice.multiply(BigDecimal.valueOf(electricUsage));
        BigDecimal waterTotal = waterPrice.multiply(BigDecimal.valueOf(waterUsage));

        BigDecimal otherServicesTotal = BigDecimal.ZERO;
        // Chi tiết từng khoản của hóa đơn (lưu lại để báo cáo doanh thu theo dịch vụ chính xác)
        List<InvoiceDetail> chiTiet = new ArrayList<>();
        chiTiet.add(dong("ROOM", "Tiền phòng " + room.getRoomNumber(), BigDecimal.ONE, tienPhong, "tháng"));
        chiTiet.add(dong("ELECTRIC", "Điện " + request.getOldElectricity() + " → " + request.getNewElectricity(),
                BigDecimal.valueOf(electricUsage), electricPrice, "kWh"));
        chiTiet.add(dong("WATER", "Nước " + request.getOldWater() + " → " + request.getNewWater(),
                BigDecimal.valueOf(waterUsage), waterPrice, "m³"));
        for (RoomService rs : roomServices) {
            String sName = rs.getService().getName().toLowerCase();
            if (!sName.contains("điện") && !sName.contains("nước") && !sName.contains("phòng")) {
                BigDecimal currentPrice = rs.getCustomPrice() != null ? rs.getCustomPrice() : rs.getService().getDefaultPrice();
                otherServicesTotal = otherServicesTotal.add(currentPrice);
                chiTiet.add(dong("SERVICE", rs.getService().getName(), BigDecimal.ONE, currentPrice, rs.getService().getUnit()));
            }
        }

        BigDecimal grandTotal = tienPhong.add(electricTotal).add(waterTotal).add(otherServicesTotal);

        String imageUrl = null;
        if (meterImage != null && !meterImage.isEmpty()) {
            try {
                String uploadDir = "uploads/meters/";
                java.io.File dir = new java.io.File(uploadDir);
                if (!dir.exists()) {
                    dir.mkdirs();
                }

                // /uploads không cần đăng nhập -> tên file phải không đoán được (trước đây room_<id>_<mili giây>.jpg dò được)
                String fileName = "cong-to-" + java.util.UUID.randomUUID() + ".jpg";
                java.io.File serverFile = new java.io.File(dir.getAbsolutePath() + java.io.File.separator + fileName);

                meterImage.transferTo(serverFile);

                // Đường dẫn tương đối: app tự ghép với địa chỉ server đang dùng (trước đây ghi cứng localhost:8080)
                imageUrl = "/uploads/meters/" + fileName;
            } catch (Exception e) {
                throw new RuntimeException("Lỗi khi lưu trữ ảnh công tơ: " + e.getMessage());
            }
        } else {
            throw new RuntimeException("Lỗi: Bắt buộc phải tải lên ảnh công tơ minh chứng!");
        }

        UtilityReading reading = new UtilityReading();
        reading.setRoom(room);
        reading.setBillingCycle(request.getBillingCycle());
        reading.setReadingDate(request.getReadingDate() != null ? request.getReadingDate() : LocalDate.now());
        reading.setOldElectricity(request.getOldElectricity());
        reading.setNewElectricity(request.getNewElectricity());
        reading.setOldWater(request.getOldWater());
        reading.setNewWater(request.getNewWater());
        reading.setIsMeterReset(isReset);
        reading.setMeterImageUrl(imageUrl);
        reading.setCreatedAt(LocalDateTime.now());
        utilityReadingRepository.save(reading);

        if (activeContract.isPresent()) {
            Contract contract = activeContract.get();

            Invoice invoice = invoiceRepository.findByContractIdAndBillingCycle(contract.getId(), request.getBillingCycle())
                    .orElse(new Invoice());

            invoice.setContract(contract);
            invoice.setBillingCycle(request.getBillingCycle());
            invoice.setTotalAmount(grandTotal);
            invoice.setRoomAmount(tienPhong);
            invoice.setServiceAmount(grandTotal.subtract(tienPhong));
            LocalDate dueDate = request.getDueDate() != null ? request.getDueDate() : hanTheoHopDong(contract, reading.getReadingDate());
            invoice.setDueDate(dueDate);

            if (invoice.getId() == null || invoice.getStatus() == null) {
                invoice.setStatus(Enum.InvoiceStatus.UNPAID);
                invoice.setCreatedAt(LocalDateTime.now());
                invoice.setPaymentCode(generateRandomPaymentCode());
            } else {
                invoice.setUpdatedAt(LocalDateTime.now());
            }
            invoiceRepository.save(invoice);
            invoiceDetailRepository.deleteByInvoiceId(invoice.getId());
            LocalDateTime luc = LocalDateTime.now();
            for (InvoiceDetail d : chiTiet) { d.setInvoice(invoice); d.setCreatedAt(luc); }
            invoiceDetailRepository.saveAll(chiTiet);
            if (contract.getTenant().getFcmToken() != null) {
                fcmNotificationService.sendPushNotification(
                        contract.getTenant().getFcmToken(),
                        "Hóa đơn mới",
                        "Phòng của bạn vừa có hóa đơn kỳ " + request.getBillingCycle() + ". Tổng tiền: " + grandTotal + " VNĐ."
                );
            }
        } else {
            throw new RuntimeException("Phòng chưa có người thuê (Không có hợp đồng Active) nên không thể xuất Hóa Đơn!");
        }

        return ServiceRoomDTO.UtilityReadingResponse.builder()
                .billingCycle(request.getBillingCycle())
                .electricUsage(electricUsage)
                .electricTotal(electricTotal)
                .waterUsage(waterUsage)
                .waterTotal(waterTotal)
                .grandTotal(grandTotal)
                .meterImageUrl(imageUrl)
                .build();
    }

    private static InvoiceDetail dong(String loai, String moTa, BigDecimal soLuong, BigDecimal donGia, String donVi) {
        BigDecimal dg = donGia == null ? BigDecimal.ZERO : donGia;
        return InvoiceDetail.builder().category(loai).description(moTa).quantity(soLuong).unitPrice(dg)
                .unit(donVi).amount(dg.multiply(soLuong)).build();
    }

    /**
     * Kiểm tra nghiệp vụ khi chốt số (annotation chỉ chặn định dạng). Trước đây nhận kỳ "01-0001", "01-9999",
     * ngày chốt năm 2030, hạn thanh toán trước ngày chốt, và file bất kỳ (HTML) làm "ảnh công tơ".
     */
    /**
     * Hạn thanh toán mặc định = "ngày đóng tiền" của hợp đồng (ghi đè riêng, hoặc của khu trọ) gần nhất kể từ ngày chốt.
     * VD chốt 28/12, ngày đóng tiền 5 => 05/01. Trước đây mặc định "hôm nay + 30 ngày" (kỳ 12-2026 hạn 26/01/2027)
     * trong khi hợp đồng người thuê thấy ghi "ngày 5 hằng tháng". Không cấu hình ngày => 10 ngày sau ngày chốt.
     */
    static LocalDate hanTheoHopDong(Contract c, LocalDate ngayChot) {
        Integer ngay = c.getPaymentDayOverride() != null ? c.getPaymentDayOverride()
                : c.getRoom() != null && c.getRoom().getProperty() != null ? c.getRoom().getProperty().getPaymentDeadlineDay() : null;
        if (ngay == null || ngay < 1 || ngay > 28) return ngayChot.plusDays(10);
        LocalDate han = ngayChot.withDayOfMonth(ngay);
        return han.isBefore(ngayChot) ? han.plusMonths(1) : han;
    }

    private void kiemTraChotSo(ServiceRoomDTO.RecordUtilityRequest r, MultipartFile anh) {
        java.time.YearMonth ky = java.time.YearMonth.parse(r.getBillingCycle(), java.time.format.DateTimeFormatter.ofPattern("MM-yyyy"));
        java.time.YearMonth nay = java.time.YearMonth.now();
        if (ky.isAfter(nay.plusMonths(1)) || ky.isBefore(nay.minusMonths(24))) {
            throw new RuntimeException("Kỳ hóa đơn chỉ được từ " + nay.minusMonths(24).format(java.time.format.DateTimeFormatter.ofPattern("MM-yyyy"))
                    + " đến " + nay.plusMonths(1).format(java.time.format.DateTimeFormatter.ofPattern("MM-yyyy")) + "!");
        }
        LocalDate ngayChot = r.getReadingDate() != null ? r.getReadingDate() : LocalDate.now();
        if (ngayChot.isAfter(LocalDate.now())) throw new RuntimeException("Ngày chốt số không được ở tương lai!");
        if (ngayChot.isBefore(LocalDate.now().minusYears(2))) throw new RuntimeException("Ngày chốt số quá xa trong quá khứ!");
        if (r.getDueDate() != null && (r.getDueDate().isBefore(ngayChot) || r.getDueDate().isAfter(ngayChot.plusDays(90)))) {
            throw new RuntimeException("Hạn thanh toán phải từ ngày chốt số đến tối đa 90 ngày sau!");
        }
        if (anh != null && !anh.isEmpty() && !laAnh(anh)) {
            throw new RuntimeException("Ảnh công tơ phải là file ảnh JPG, PNG hoặc WEBP!");
        }
    }

    /** Kiểm tra chữ ký đầu file (không tin Content-Type do client gửi). */
    private static boolean laAnh(MultipartFile f) {
        try (java.io.InputStream in = f.getInputStream()) {
            byte[] h = in.readNBytes(12);
            if (h.length >= 3 && (h[0] & 0xFF) == 0xFF && (h[1] & 0xFF) == 0xD8 && (h[2] & 0xFF) == 0xFF) return true; // JPEG
            if (h.length >= 8 && (h[0] & 0xFF) == 0x89 && h[1] == 'P' && h[2] == 'N' && h[3] == 'G') return true;       // PNG
            return h.length >= 12 && h[0] == 'R' && h[1] == 'I' && h[2] == 'F' && h[3] == 'F'
                    && h[8] == 'W' && h[9] == 'E' && h[10] == 'B' && h[11] == 'P';                                         // WEBP
        } catch (java.io.IOException e) {
            return false;
        }
    }

    private BigDecimal updateAndGetPrice(List<RoomService> services, String serviceName, BigDecimal newPrice) {
        RoomService rs = services.stream()
                .filter(s -> s.getService().getName().equalsIgnoreCase(serviceName))
                .findFirst()
                .orElseThrow(() -> new RuntimeException("Phòng chưa cài đặt dịch vụ: " + serviceName));

        if (newPrice != null && (rs.getCustomPrice() == null || newPrice.compareTo(rs.getCustomPrice()) != 0)) {
            rs.setCustomPrice(newPrice);
            roomServiceRepository.save(rs);
            return newPrice;
        }
        return rs.getCustomPrice() != null ? rs.getCustomPrice() : rs.getService().getDefaultPrice();
    }
    @Transactional(readOnly = true)
    public List<ServiceRoomDTO.InvoiceHistoryResponse> getInvoiceHistory(Long roomId) {
        soHuu.phongCuaToi(roomId);
        Optional<Contract> contract = contractRepository.findByRoomIdAndStatus(roomId, Enum.ContractStatus.ACTIVE);
        if (contract.isEmpty()) {
            return List.of();
        }

        List<Invoice> invoices = invoiceRepository.findByContractId(contract.get().getId());
        // TỐI ƯU: lấy số điện nước của phòng 1 lần (trước đây mỗi hóa đơn lại findAll() toàn bảng)
        java.util.Map<String, UtilityReading> readingByCycle = new java.util.HashMap<>();
        for (UtilityReading ur : utilityReadingRepository.findByRoomId(roomId)) readingByCycle.putIfAbsent(ur.getBillingCycle(), ur);

        return invoices.stream().map(invoice -> {
                    Optional<UtilityReading> reading = Optional.ofNullable(readingByCycle.get(invoice.getBillingCycle()));

                    Integer eUsage = 0;
                    Integer wUsage = 0;
                    String imgUrl = null;
                    LocalDate readingDate = null;

                    if (reading.isPresent()) {
                        UtilityReading r = reading.get();
                        eUsage = Boolean.TRUE.equals(r.getIsMeterReset()) ? r.getNewElectricity() : (r.getNewElectricity() - r.getOldElectricity());
                        wUsage = Boolean.TRUE.equals(r.getIsMeterReset()) ? r.getNewWater() : (r.getNewWater() - r.getOldWater());
                        imgUrl = r.getMeterImageUrl();
                        readingDate = r.getReadingDate();
                    }

                    return ServiceRoomDTO.InvoiceHistoryResponse.builder()
                            .invoiceId(invoice.getId())
                            .billingCycle(invoice.getBillingCycle())
                            .readingDate(readingDate)
                            .dueDate(invoice.getDueDate())
                            .totalAmount(invoice.getTotalAmount())
                            .status(invoice.getStatus().name())
                            .meterImageUrl(imgUrl)
                            .electricUsage(eUsage)
                            .waterUsage(wUsage)
                            .build();
                }).sorted((i1, i2) -> i2.getBillingCycle().compareTo(i1.getBillingCycle()))
                .collect(Collectors.toList());
    }

    @Transactional
    public void confirmCashPayment(Long invoiceId) {
        Invoice invoice = soHuu.hoaDonChuTro(invoiceId);
        // Trước đây 10 lần bấm "đã thu tiền mặt" cùng lúc => 10 phiếu thu cho 1 hóa đơn (báo cáo doanh thu x10)
        com.example.QLPT.Config.KhoaDong.khoa(em, invoice, "invoices", invoice.getId());

        if (invoice.getStatus() == Enum.InvoiceStatus.PAID) {
            throw new RuntimeException("Hóa đơn này đã được thanh toán rồi!");
        }

        BigDecimal conLai = invoice.getTotalAmount().subtract(invoice.getPaidAmount() == null ? BigDecimal.ZERO : invoice.getPaidAmount());
        LocalDateTime now = LocalDateTime.now();
        invoice.setPaidAmount(invoice.getTotalAmount());
        invoice.setStatus(Enum.InvoiceStatus.PAID);
        invoice.setUpdatedAt(now);
        invoiceRepository.save(invoice);
        // Ghi nhận phiếu thu tiền mặt (phục vụ báo cáo dòng tiền theo hình thức thanh toán)
        paymentRepository.save(Payment.builder().invoice(invoice).transactionId("CASH-" + invoice.getId() + "-" + System.currentTimeMillis())
                .amountPaid(conLai.signum() > 0 ? conLai : invoice.getTotalAmount()).paymentMethod("CASH")
                .paymentTime(now).transferContent("Chủ trọ xác nhận thu tiền mặt").createdAt(now).build());

        if (invoice.getContract().getTenant().getFcmToken() != null) {
            fcmNotificationService.sendPushNotification(
                    invoice.getContract().getTenant().getFcmToken(),
                    "Thanh toán thành công",
                    "Hóa đơn kỳ " + invoice.getBillingCycle() + " đã được chủ trọ xác nhận thanh toán tiền mặt thành công!"
            );
        }
    }

    private String generateRandomPaymentCode() {
        String chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        StringBuilder code = new StringBuilder("HD");
        java.util.Random rnd = new java.util.Random();
        for (int i = 0; i < 6; i++) {
            code.append(chars.charAt(rnd.nextInt(chars.length())));
        }
        return code.toString();
    }
}
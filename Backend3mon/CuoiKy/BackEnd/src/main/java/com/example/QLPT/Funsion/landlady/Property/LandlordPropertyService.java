package com.example.QLPT.Funsion.landlady.Property;

import com.example.QLPT.Enity.Contract;
import com.example.QLPT.Enity.Enum.Enum;
import com.example.QLPT.Enity.Property;
import com.example.QLPT.Enity.Room;
import com.example.QLPT.Enity.User;
import com.example.QLPT.Repository.ContractRepository;
import com.example.QLPT.Repository.InvoiceRepository;
import com.example.QLPT.Repository.PropertyRepository;
import com.example.QLPT.Repository.RoomRepository;
import com.example.QLPT.Repository.UserRepository;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.security.core.context.SecurityContextHolder;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

import java.time.LocalDate;
import java.time.LocalDateTime;
import java.util.List;
import java.util.Optional;
import java.util.stream.Collectors;

@Service
public class LandlordPropertyService {

    @Autowired
    private PropertyRepository propertyRepository;
    @Autowired
    private RoomRepository roomRepository;
    @Autowired
    private ContractRepository contractRepository;
    @Autowired
    private UserRepository userRepository;

    @Autowired private InvoiceRepository invoiceRepository;
    @Autowired private com.example.QLPT.Security.KiemQuyenSoHuu soHuu; // phòng phải thuộc khu trọ của mình

    // =========================================================
    // 1. LẤY DỮ LIỆU HIỂN THỊ (GIỮ NGUYÊN CODE CŨ CỦA BẠN)
    // =========================================================
    public List<LandlordPropertyDTO> getDashboardData() {
        String email = SecurityContextHolder.getContext().getAuthentication().getName();
        User landlord = userRepository.findByEmail(email)
                .orElseThrow(() -> new RuntimeException("Không xác định được danh tính chủ trọ!"));

        List<Property> properties = propertyRepository.findByLandlordIdAndDeletedAtIsNull(landlord.getId());
        if (properties.isEmpty()) return List.of();

        // TỐI ƯU (tránh N+1): trước đây mỗi khu 1 query phòng + mỗi phòng đang thuê 1 query hợp đồng
        // (1000 phòng ~ 700+ câu SQL). Giờ chỉ 2 câu: tất cả phòng + tất cả hợp đồng ACTIVE (join fetch người thuê).
        List<Long> propertyIds = properties.stream().map(Property::getId).collect(Collectors.toList());
        java.util.Map<Long, List<Room>> roomsByProperty = roomRepository.findByPropertyIds(propertyIds).stream()
                .collect(Collectors.groupingBy(r -> r.getProperty().getId(), java.util.LinkedHashMap::new, Collectors.toList()));
        java.util.Map<Long, Contract> activeByRoom = new java.util.HashMap<>();
        for (Contract c : contractRepository.findByPropertyIdsAndStatus(propertyIds, Enum.ContractStatus.ACTIVE)) {
            activeByRoom.putIfAbsent(c.getRoom().getId(), c);
        }

        return properties.stream().map(property -> {
            List<Room> rooms = roomsByProperty.getOrDefault(property.getId(), List.of());

            List<LandlordRoomDTO> roomDTOs = rooms.stream().map(room -> {
                LandlordTenantDTO tenantDTO = null;

                if (room.getStatus() == Enum.RoomStatus.RENTED) {
                    Contract activeContract = activeByRoom.get(room.getId());
                    if (activeContract != null) {
                        User tenant = activeContract.getTenant();
                        tenantDTO = LandlordTenantDTO.builder()
                                .id(tenant.getId())
                                .fullName(tenant.getFullName())
                                .phoneNumber(tenant.getPhoneNumber())
                                .email(tenant.getEmail())
                                .build();
                    }
                }
                return LandlordRoomDTO.builder()
                        .id(room.getId())
                        .roomNumber(room.getRoomNumber())
                        .basePrice(room.getBasePrice())
                        .status(room.getStatus() != null ? room.getStatus().name() : null)
                        .currentTenant(tenantDTO) // NẾU NULL -> PHÒNG TRỐNG, NẾU CÓ DATA -> PHÒNG CÓ NGƯỜI
                        .build();
            }).collect(Collectors.toList());

            return LandlordPropertyDTO.builder()
                    .id(property.getId())
                    .name(property.getName())
                    .address(property.getAddress())
                    .rooms(roomDTOs)
                    .build();
        }).collect(Collectors.toList());
    }

    // =========================================================
    // 2. NGHIỆP VỤ QUẢN LÝ PHÒNG VÀ NGƯỜI THUÊ
    // =========================================================

    // Sửa thông tin phòng
    @Transactional
    public LandlordRoomDTO updateRoom(Long roomId, RoomRequestDTO request) {
        Room room = soHuu.phongCuaToi(roomId);

        // Trước đây đổi được thành số phòng đã có trong cùng khu (2 phòng "101") và lưu nguyên khoảng trắng
        String so = request.getRoomNumber() == null ? "" : request.getRoomNumber().trim();
        if (so.isEmpty()) throw new IllegalArgumentException("Số phòng không được để trống");
        if (!so.equals(room.getRoomNumber())
                && roomRepository.existsByPropertyIdAndRoomNumberIgnoreCase(room.getProperty().getId(), so)) {
            throw new IllegalArgumentException("Phòng [" + so + "] đã tồn tại trong khu trọ này!");
        }
        room.setRoomNumber(so);
        room.setBasePrice(request.getBasePrice());
        room.setUpdatedAt(LocalDateTime.now());

        Room savedRoom = roomRepository.save(room);

        return LandlordRoomDTO.builder()
                .id(savedRoom.getId())
                .roomNumber(savedRoom.getRoomNumber())
                .basePrice(savedRoom.getBasePrice())
                .status(savedRoom.getStatus().name())
                .build();
    }

    // Xóa phòng
    @Transactional
    public void deleteRoom(Long roomId) {
        Room room = soHuu.phongCuaToi(roomId);

        if (room.getStatus() == Enum.RoomStatus.RENTED) {
            throw new RuntimeException("Phòng đang có người thuê, không thể xóa! Hãy cho khách trả phòng trước.");
        }
        roomRepository.delete(room);
    }

    @Autowired private com.example.QLPT.Funsion.landlady.Contract.ContractService contractService;

    // Thêm người thuê vào phòng trống = KÝ HỢP ĐỒNG (dùng chung nghiệp vụ của module Hợp đồng)
    @Transactional
    public void assignTenantToRoom(Long roomId, AssignTenantRequestDTO request) {
        var req = new com.example.QLPT.Funsion.landlady.Contract.ContractDTO.CreateRequest();
        req.setRoomId(roomId);
        req.setTenantId(request.getTenantId());
        req.setDepositAmount(request.getDepositAmount());
        req.setStartDate(request.getStartDate() != null ? request.getStartDate() : LocalDate.now());
        contractService.create(req);
    }

    // Trả phòng = CHẤM DỨT HỢP ĐỒNG: phòng trống + thu hồi thẻ + trả tủ + khóa tài khoản (module Hợp đồng)
    @Transactional
    public void removeTenantFromRoom(Long roomId) {
        Room room = soHuu.phongCuaToi(roomId);
        if (room.getStatus() != Enum.RoomStatus.RENTED) {
            throw new IllegalArgumentException("Phòng đang trống, không có người để xóa!");
        }
        Contract activeContract = contractRepository.findByRoomIdAndStatus(room.getId(), Enum.ContractStatus.ACTIVE)
                .orElseThrow(() -> new IllegalArgumentException("Lỗi dữ liệu: Phòng báo có người nhưng không tìm thấy hợp đồng ACTIVE!"));
        var req = new com.example.QLPT.Funsion.landlady.Contract.ContractDTO.TerminateRequest();
        req.setType("TENANT_REQUEST");
        req.setReason("Trả phòng");
        req.setAllowDebt(false);
        contractService.terminate(activeContract.getId(), req);
    }
}

package com.example.QLPT.Config;

import jakarta.persistence.EntityManager;

import java.util.Set;

/**
 * Khóa ghi 1 dòng (SELECT … FOR UPDATE) RỒI mới đọc lại entity – dùng trước khi kiểm tra trạng thái và ghi,
 * để các yêu cầu đồng thời phải xếp hàng (VD 2 lần thu tiền 1 hóa đơn, 2 hợp đồng cho 1 phòng).
 *
 * Không dùng {@code em.refresh(e, PESSIMISTIC_WRITE)}: với entity có join (VD hóa đơn → hợp đồng → phòng) Hibernate
 * đọc dữ liệu TRƯỚC rồi mới khóa bằng câu lệnh riêng ("follow-on locking") => vẫn đọc trạng thái cũ
 * (đã thấy qua log SQL của Postgres – nhật ký kiểm thử #45).
 */
public final class KhoaDong {
    private static final Set<String> BANG = Set.of("invoices", "contracts", "rooms", "users", "shared_items", "item_loans", "parcel_lockers");

    private KhoaDong() {}

    public static void khoa(EntityManager em, Object entity, String bang, Long id) {
        if (!BANG.contains(bang)) throw new IllegalArgumentException("Bảng không hỗ trợ khóa: " + bang);
        em.createNativeQuery("SELECT 1 FROM " + bang + " WHERE id = ?1 FOR UPDATE").setParameter(1, id).getResultList();
        em.refresh(entity);
    }
}

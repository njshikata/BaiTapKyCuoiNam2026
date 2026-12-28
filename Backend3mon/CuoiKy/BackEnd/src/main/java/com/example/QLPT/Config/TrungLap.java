package com.example.QLPT.Config;

import com.example.QLPT.Enity.User;
import com.example.QLPT.Repository.UserRepository;

/**
 * SĐT và CCCD mã hóa AES-GCM (IV ngẫu nhiên) nên CSDL không đặt UNIQUE được -> so sau khi giải mã.
 * Trước đây đăng ký / sửa được tài khoản với SĐT, CCCD của người khác.
 * (Không để trong repository: lỗi ném từ proxy repository bị Spring đổi thành DataAccessException -> mất câu báo lỗi.)
 */
public final class TrungLap {
    private TrungLap() {}

    /** Bỏ qua tài khoản [boQuaId] (chính người đang sửa) và tài khoản đã xóa. */
    public static void kiemSdtCccd(UserRepository repo, Long boQuaId, String sdt, String cccd) {
        String s = sdt == null ? "" : sdt.trim(), c = cccd == null ? "" : cccd.trim();
        if (s.isEmpty() && c.isEmpty()) return;
        for (User u : repo.findAll()) {
            if (u.getDeletedAt() != null || (boQuaId != null && boQuaId.equals(u.getId()))) continue;
            if (!s.isEmpty() && u.getPhoneNumber() != null && s.equals(u.getPhoneNumber().trim()))
                throw new IllegalArgumentException("Số điện thoại " + s + " đã được dùng cho tài khoản khác");
            if (!c.isEmpty() && u.getIdentityNumber() != null && c.equals(u.getIdentityNumber().trim()))
                throw new IllegalArgumentException("Số CCCD/CMND này đã được đăng ký cho tài khoản khác");
        }
    }
}

package com.example.QLPT.security_ATBM.AES_256_Data;

import jakarta.persistence.AttributeConverter;
import jakarta.persistence.Converter;

import java.util.Locale;

/**
 * MÃ HÓA UID THẺ THÔNG MINH bằng AES-256-GCM "cố định" (giống email): cùng UID => cùng bản mã.
 * - DB (smart_cards.card_uid, smart_card_keys.card_uid) không còn UID chữ thường: lộ DB không biết thẻ nào của ai,
 *   không dựng được thẻ giả mang đúng UID.
 * - findByCardUid / existsByCardUid / unique index vẫn chạy: Hibernate tự mã hóa tham số khi so sánh với cột này.
 * - UID được chuẩn hóa (bỏ khoảng trắng, CHỮ HOA) trước khi mã hóa => tra cứu không phân biệt hoa/thường.
 * - Toàn vẹn: GCM tag + chữ ký số RSA của cả dòng (KyDuLieuListener) => sửa/tráo UID trong DB bị phát hiện.
 * Dữ liệu cũ còn chữ thường: MaHoaDuLieuCu tự mã hóa khi khởi động.
 */
@Converter
public class AES_256_Uid implements AttributeConverter<String, String> {

    public static String chuanHoa(String uid) {
        return uid == null ? null : uid.trim().toUpperCase(Locale.ROOT);
    }

    @Override
    public String convertToDatabaseColumn(String uid) {
        if (uid == null || AES_256_Data.isEncrypted(uid)) return uid;
        return AES_256_Data.encryptDeterministic(chuanHoa(uid));
    }

    @Override
    public String convertToEntityAttribute(String db) {
        return db == null ? null : AES_256_Data.decrypt(db);
    }
}

package com.example.QLPT.TheThongMinh.BaoMat;

import org.springframework.stereotype.Component;

import java.math.BigInteger;
import java.nio.charset.StandardCharsets;
import java.security.*;
import java.security.interfaces.RSAPublicKey;
import java.security.spec.PKCS8EncodedKeySpec;
import java.security.spec.RSAPublicKeySpec;
import java.time.LocalDateTime;
import java.time.ZoneId;
import java.time.ZonedDateTime;
import java.time.format.DateTimeFormatter;
import java.time.format.ResolverStyle;
import java.util.Arrays;
import java.util.Base64;
import java.util.HexFormat;
import java.util.concurrent.atomic.AtomicInteger;
import java.util.regex.Matcher;
import java.util.regex.Pattern;

/**
 * MẬT MÃ PHÍA SERVER CHO THẺ JAVA CARD (thuần hàm, không giữ trạng thái).
 *
 * MỖI THẺ ĐỘC LẬP – 2 cặp khóa RSA-1024:
 *   ┌──────────── SERVER (DB: smart_card_keys) ────────────┐        ┌──────── CHIP ────────┐
 *   │ private key SERVER riêng của thẻ (mã hóa AES-256-GCM) │  ký →  │ public key SERVER     │
 *   │ public  key SERVER riêng của thẻ                      │        │                       │
 *   │ public  key THẺ (smart_cards.public_key_*)            │  ← ký  │ private key THẺ       │
 *   └───────────────────────────────────────────────────────┘        └───────────────────────┘
 *
 *  1. Lệnh server -> thẻ (admin, mở khóa PIN, nạp/trừ tiền):
 *       data = payload || SHA256withRSA_serverPriv( nonceThẻ(16) || INS || payload )
 *     Nonce do chip sinh và hủy sau 1 lần => không phát lại; khóa riêng từng thẻ => không dùng chéo thẻ.
 *  2. Thẻ -> server:
 *       - Ra vào: SHA256withRSA_cardPriv( challenge server )
 *       - Biên lai ví: SHA256withRSA_cardPriv( nonce || INS || amount(2) || balance(2) || txCounter(2) )
 */
@Component
public class CardCrypto {

    /** INS khớp applet.Config. */
    public static final byte INS_ADMIN_AUTH = 0x10;
    public static final byte INS_UNBLOCK_PIN = 0x26;
    public static final byte INS_RESET_PIN = 0x2A;
    public static final byte INS_LOCK_CARD = 0x2C; // khóa thẻ ngay trong chip (lệnh có chữ ký server)
    public static final byte INS_CREDIT = 0x30;
    public static final byte INS_DEBIT = 0x32;
    /** Trả bằng PIN lúc máy quẹt OFFLINE (chip tự ký biên lai bằng nonce chip sinh). */
    public static final byte INS_PAY_PIN = 0x36;
    /** Ghi vùng dữ liệu offline vào chip: cờ trả bằng PIN || số tủ || hóa đơn chờ trả. */
    public static final byte INS_SET_OFFLINE = 0x2E;
    public static final int OFFLINE_MAX = 128;
    // Cờ ủy quyền offline (byte đầu vùng offline trong chip – khớp applet Config.OFFLINE_FLAG_*)
    public static final int OFF_GATE = 0x01, OFF_LOCKER = 0x02, OFF_ITEMS = 0x04, OFF_PAY = 0x08, OFF_PIN = 0x10, OFF_INFO = 0x20;
    public static final int OFF_DEFAULT = OFF_GATE | OFF_LOCKER | OFF_ITEMS | OFF_PIN | OFF_INFO;

    /** Cờ thật ghi xuống chip: thanh toán offline chỉ khi người thuê cho phép VÀ đã tắt OTP (bật OTP => bắt buộc server). */
    public static int offlineFlagsForChip(Integer flags, Boolean paymentOtpRequired) {
        int f = flags == null ? OFF_DEFAULT : flags & 0x3F;
        if (!Boolean.FALSE.equals(paymentOtpRequired)) f &= ~OFF_PAY;
        return f;
    }

    public static final int MAX_AMOUNT = 30_000;
    /** Chuẩn ID thẻ: HHmmssddMMyyyy-QLPT-<FP8>-<SEQ2><RND6> (37 ký tự ASCII, không bao giờ trùng lặp). */
    public static final String APP_CODE = "QLPT";
    private static final ZoneId VN_ZONE = ZoneId.of("Asia/Ho_Chi_Minh");
    private static final DateTimeFormatter CARD_ID_TIME = DateTimeFormatter.ofPattern("HHmmssddMMyyyy");
    private static final DateTimeFormatter STRICT_TIME = DateTimeFormatter.ofPattern("HHmmssddMMuuuu")
            .withResolverStyle(ResolverStyle.STRICT);
    private static final Pattern STANDARD_UID_PATTERN = Pattern.compile("^(\\d{14})-" + APP_CODE + "-([0-9A-F]{8})-([0-9A-F]{8})$");
    private static final String SIG_ALG = "SHA256withRSA";
    private static final SecureRandom RANDOM = new SecureRandom();
    private static final AtomicInteger CARD_SEQ = new AtomicInteger(0);
    private static final HexFormat HEX = HexFormat.of().withUpperCase();

    // ============================ KHÓA SERVER RIÊNG TỪNG THẺ ============================
    public KeyPair newServerKeyPair() {
        try {
            KeyPairGenerator g = KeyPairGenerator.getInstance("RSA");
            g.initialize(1024, RANDOM); // Khớp KeyBuilder.LENGTH_RSA_1024 trên chip
            return g.generateKeyPair();
        } catch (Exception e) {
            throw new IllegalStateException("Không sinh được khóa RSA", e);
        }
    }

    public static String modulusHex(PublicKey pub) {
        return HEX.formatHex(strip(((RSAPublicKey) pub).getModulus().toByteArray()));
    }

    public static String exponentHex(PublicKey pub) {
        return HEX.formatHex(strip(((RSAPublicKey) pub).getPublicExponent().toByteArray()));
    }

    public static String encodePrivate(PrivateKey key) {
        return Base64.getEncoder().encodeToString(key.getEncoded());
    }

    public static PrivateKey decodePrivate(String pkcs8Base64) {
        try {
            return KeyFactory.getInstance("RSA").generatePrivate(new PKCS8EncodedKeySpec(Base64.getDecoder().decode(pkcs8Base64)));
        } catch (Exception e) {
            throw new IllegalStateException("Khóa server của thẻ bị hỏng", e);
        }
    }

    // ============================ LỆNH SERVER -> THẺ ============================
    /** payload || chữ ký(nonce || INS || payload), dạng hex để bridge chuyển xuống chip. */
    public String signCommand(PrivateKey serverKey, String nonceHex, byte ins, byte[] payload) {
        try {
            Signature s = Signature.getInstance(SIG_ALG);
            s.initSign(serverKey);
            s.update(HEX.parseHex(nonceHex));
            s.update(ins);
            s.update(payload);
            return HEX.formatHex(concat(payload, s.sign()));
        } catch (Exception e) {
            throw new IllegalStateException("Lỗi ký lệnh gửi thẻ", e);
        }
    }

    /** PIN ngẫu nhiên 6 chữ số (SecureRandom) cấp cho từng thẻ. Server KHÔNG lưu PIN này. */
    public static String randomPin() {
        return String.format("%06d", RANDOM.nextInt(1_000_000));
    }

    public static byte[] amountBytes(int amount) {
        if (amount <= 0 || amount > MAX_AMOUNT) throw new IllegalArgumentException("Số tiền phải từ 1.000đ đến 30.000.000đ (tính theo nghìn đồng: 1 – 30.000)");
        return new byte[]{(byte) (amount >> 8), (byte) amount};
    }

    // ============================ THẺ -> SERVER ============================
    public String newChallengeHex() {
        byte[] ch = new byte[16];
        RANDOM.nextBytes(ch);
        return HEX.formatHex(ch);
    }

    /** Ra vào (thẻ cũ chưa lưu ID trên chip): chữ ký của thẻ trên challenge. */
    public boolean verifyRsa(String modulusHex, String exponentHex, String challengeHex, String signatureHex) {
        return verify(modulusHex, exponentHex, HEX.parseHex(challengeHex), signatureHex);
    }

    /**
     * Ra vào / xác thực thẻ:
     * - Thẻ chuẩn mới (cardUid = HHmmssddMMyyyy-QLPT-FP8-ENT8 lưu trong EEPROM chip):
     *   chip ký SHA256withRSA(cardUid_ASCII || challenge) => ràng buộc chặt ID thẻ thật trên chip + private key + challenge.
     * - Thẻ đời cũ (chưa lưu cardId trên chip): chip ký SHA256withRSA(challenge).
     */
    public boolean verifyRsa(String modulusHex, String exponentHex, String cardUid, String challengeHex, String signatureHex) {
        if (cardUid != null && isStandardCardUidFormat(cardUid)) {
            byte[] payload = concat(cardUid.trim().toUpperCase().getBytes(StandardCharsets.US_ASCII), HEX.parseHex(challengeHex));
            return verify(modulusHex, exponentHex, payload, signatureHex);
        }
        return verifyRsa(modulusHex, exponentHex, challengeHex, signatureHex);
    }

    /** Biên lai ví do chip ký. */
    public boolean verifyReceipt(String modulusHex, String exponentHex, String nonceHex, byte ins,
                                 int amount, int newBalance, int txCounter, String signatureHex) {
        if (nonceHex == null || signatureHex == null) return false;
        try {
            byte[] msg = concat(HEX.parseHex(nonceHex), new byte[]{
                    ins, (byte) (amount >> 8), (byte) amount, (byte) (newBalance >> 8), (byte) newBalance,
                    (byte) (txCounter >> 8), (byte) txCounter});
            return verify(modulusHex, exponentHex, msg, signatureHex);
        } catch (RuntimeException e) {
            return false;
        }
    }

    private boolean verify(String modulusHex, String exponentHex, byte[] data, String signatureHex) {
        try {
            PublicKey pub = KeyFactory.getInstance("RSA").generatePublic(new RSAPublicKeySpec(
                    new BigInteger(1, HEX.parseHex(modulusHex)), new BigInteger(1, HEX.parseHex(exponentHex))));
            Signature v = Signature.getInstance(SIG_ALG);
            v.initVerify(pub);
            v.update(data);
            return v.verify(HEX.parseHex(signatureHex.trim()));
        } catch (Exception e) {
            return false;
        }
    }

    /**
     * Sinh ID thẻ chuẩn không bao giờ trùng lặp (khớp 100% CardService.generateCardId bên Java Card):
     *   HHmmssddMMyyyy-QLPT-<FP8>-<SEQ2><RND6>
     *  - HHmmssddMMyyyy : giờ phút giây ngày tháng năm tạo thẻ (giờ Việt Nam GMT+7)
     *  - QLPT           : mã ứng dụng Quản Lý Phòng Trọ
     *  - FP8            : 8 ký tự HEX (4 byte đầu SHA-256 của RSA public key chip) => gắn chặt với chip vật lý
     *  - SEQ2 + RND6    : 2 HEX số thứ tự nguyên tử tăng dần + 6 HEX SecureRandom => không bao giờ trùng dù tạo cùng 1 giây
     */
    public static String generateCardUid(String modulusHex, String exponentHex) {
        String timePart = ZonedDateTime.now(VN_ZONE).format(CARD_ID_TIME);
        String fp8 = fingerprintShort(modulusHex, exponentHex);
        int seq = CARD_SEQ.incrementAndGet() & 0xFF;
        byte[] rnd = new byte[3];
        RANDOM.nextBytes(rnd);
        return timePart + "-" + APP_CODE + "-" + fp8 + "-" + String.format("%02X", seq) + HEX.formatHex(rnd);
    }

    /** Kiểm tra định dạng chuẩn HHmmssddMMyyyy-QLPT-FP8-ENT8 và ngày giờ tạo thẻ hợp lệ. */
    public boolean isStandardCardUidFormat(String cardUid) {
        if (cardUid == null || cardUid.isBlank()) return false;
        Matcher m = STANDARD_UID_PATTERN.matcher(cardUid.trim().toUpperCase());
        if (!m.matches()) return false;
        try {
            LocalDateTime.parse(m.group(1), STRICT_TIME);
            return true;
        } catch (Exception e) {
            return false;
        }
    }

    /**
     * Đối chiếu ID thẻ với khóa công khai RSA của chip:
     * - ID chuẩn mới: phải đúng định dạng + ngày giờ hợp lệ + phần FP8 khớp 4 byte đầu SHA-256(mod || exp).
     * - ID đời cũ (16 hex): khớp 8 byte đầu SHA-256(mod || exp).
     */
    public boolean matchesPublicKey(String cardUid, String modulusHex, String exponentHex) {
        if (cardUid == null || cardUid.isBlank() || modulusHex == null || exponentHex == null) return false;
        String id = cardUid.trim().toUpperCase();
        Matcher m = STANDARD_UID_PATTERN.matcher(id);
        if (m.matches()) {
            try {
                LocalDateTime.parse(m.group(1), STRICT_TIME);
            } catch (Exception e) {
                return false;
            }
            return m.group(2).equals(fingerprintShort(modulusHex, exponentHex));
        }
        return id.equals(fingerprint(modulusHex, exponentHex));
    }

    /** 4 byte đầu SHA-256(modulus || exponent) => 8 ký tự HEX (PHẢI khớp CardService.fingerprintShort bên Java Card). */
    public static String fingerprintShort(String modulusHex, String exponentHex) {
        try {
            MessageDigest md = MessageDigest.getInstance("SHA-256");
            md.update(strip(HEX.parseHex(modulusHex)));
            md.update(strip(HEX.parseHex(exponentHex)));
            return HEX.formatHex(Arrays.copyOf(md.digest(), 4));
        } catch (Exception e) {
            throw new IllegalStateException(e);
        }
    }

    /** Vân tay legacy 8 byte đầu SHA-256(modulus || exponent) – dùng tương thích ngược với thẻ đời cũ. */
    public String fingerprint(String modulusHex, String exponentHex) {
        try {
            MessageDigest md = MessageDigest.getInstance("SHA-256");
            md.update(strip(HEX.parseHex(modulusHex)));
            md.update(strip(HEX.parseHex(exponentHex)));
            return HEX.formatHex(Arrays.copyOf(md.digest(), 8));
        } catch (Exception e) {
            throw new IllegalStateException(e);
        }
    }

    private static byte[] strip(byte[] b) {
        int i = 0;
        while (i < b.length - 1 && b[i] == 0) i++;
        return Arrays.copyOfRange(b, i, b.length);
    }

    private static byte[] concat(byte[] a, byte[] b) {
        byte[] out = Arrays.copyOf(a, a.length + b.length);
        System.arraycopy(b, 0, out, a.length, b.length);
        return out;
    }
}

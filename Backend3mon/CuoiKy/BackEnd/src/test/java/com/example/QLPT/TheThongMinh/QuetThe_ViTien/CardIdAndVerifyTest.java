package com.example.QLPT.TheThongMinh.QuetThe_ViTien;

import com.example.QLPT.Config.Media.MediaStorageService;
import com.example.QLPT.Enity.CardAccessLog;
import com.example.QLPT.Enity.Contract;
import com.example.QLPT.Enity.Enum.Enum;
import com.example.QLPT.Enity.Property;
import com.example.QLPT.Enity.Room;
import com.example.QLPT.Enity.SmartCard;
import com.example.QLPT.Enity.SmartCardKey;
import com.example.QLPT.Enity.TenantProfile;
import com.example.QLPT.Enity.User;
import com.example.QLPT.Repository.*;
import com.example.QLPT.TheThongMinh.BaoMat.CardCrypto;
import com.example.QLPT.TheThongMinh.BaoMat.CardKeyStore;
import com.example.QLPT.TheThongMinh.BaoMat.CardSecureChannel;
import com.example.QLPT.TheThongMinh.ChuTro.SmartCardDTO;
import com.example.QLPT.TheThongMinh.ChuTro.SmartCardService;
import com.example.QLPT.TheThongMinh.KetNoiThe.CardBridgeClient;
import com.example.QLPT.TheThongMinh.PinThe.CardPinService;
import com.fasterxml.jackson.databind.ObjectMapper;
import org.junit.jupiter.api.AfterEach;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.mockito.ArgumentCaptor;
import org.springframework.security.authentication.UsernamePasswordAuthenticationToken;
import org.springframework.security.core.context.SecurityContextHolder;

import java.awt.image.BufferedImage;
import java.nio.charset.StandardCharsets;
import java.security.KeyPair;
import java.security.Signature;
import java.time.LocalDate;
import java.util.HashSet;
import java.util.HexFormat;
import java.util.List;
import java.util.Optional;
import java.util.Set;

import static org.junit.jupiter.api.Assertions.*;
import static org.mockito.ArgumentMatchers.any;
import static org.mockito.Mockito.*;

/**
 * Kiểm thử tạo ID thẻ chuẩn (HHmmssddMMyyyy-QLPT-FP8-SEQ2RND6) không trùng lặp
 * và xác thực thẻ gắn chặt ID thẻ + khóa công khai RSA của chip.
 */
class CardIdAndVerifyTest {

    private static final HexFormat HEX = HexFormat.of().withUpperCase();
    private static final ObjectMapper OM = new ObjectMapper();

    private CardCrypto crypto;
    private SmartCardRepository cards;
    private CardAccessLogRepository logs;
    private ContractRepository contracts;
    private CardGatewayService gateway;
    private KeyPair chipKeys;
    private String modHex;
    private String expHex;

    @BeforeEach
    void setUp() {
        crypto = new CardCrypto();
        cards = mock(SmartCardRepository.class);
        logs = mock(CardAccessLogRepository.class);
        contracts = mock(ContractRepository.class);
        CardBridgeClient bridge = mock(CardBridgeClient.class);
        gateway = new CardGatewayService(cards, logs, contracts, crypto, bridge,
                new CardSecureChannel(bridge, mock(CardKeyStore.class), crypto));
        chipKeys = crypto.newServerKeyPair();
        modHex = CardCrypto.modulusHex(chipKeys.getPublic());
        expHex = CardCrypto.exponentHex(chipKeys.getPublic());
        when(logs.save(any())).thenAnswer(inv -> {
            CardAccessLog l = inv.getArgument(0);
            l.setId(1L);
            return l;
        });
    }

    @Test
    void generateCardUidFormatValidAndNeverCollides() {
        Set<String> seen = new HashSet<>();
        for (int i = 0; i < 1000; i++) {
            String uid = CardCrypto.generateCardUid(modHex, expHex);
            assertEquals(37, uid.length());
            assertTrue(crypto.isStandardCardUidFormat(uid), "Định dạng phải hợp lệ: " + uid);
            assertTrue(crypto.matchesPublicKey(uid, modHex, expHex), "Phải khớp khóa công khai chip: " + uid);
            assertTrue(seen.add(uid), "Không bao giờ được trùng ID: " + uid);
        }
        assertEquals(1000, seen.size());
    }

    @Test
    void rejectsInvalidFormatOrTamperedFingerprint() {
        String valid = CardCrypto.generateCardUid(modHex, expHex);
        assertFalse(crypto.isStandardCardUidFormat("186210191C96CA27")); // ID legacy không phải chuẩn mới
        assertFalse(crypto.isStandardCardUidFormat("13075515122026-APPX-12345678-AABBCCDD")); // sai tên app
        assertFalse(crypto.isStandardCardUidFormat("25999931022026-QLPT-12345678-AABBCCDD")); // giờ/ngày vô lý

        // Đổi sang khóa công khai của chip khác => không khớp vân tay FP8
        KeyPair otherChip = crypto.newServerKeyPair();
        assertFalse(crypto.matchesPublicKey(valid,
                CardCrypto.modulusHex(otherChip.getPublic()),
                CardCrypto.exponentHex(otherChip.getPublic())));
    }

    @Test
    void verifyAcceptsCardIdBoundSignatureAndRejectsUnboundOrTampered() throws Exception {
        String uid = CardCrypto.generateCardUid(modHex, expHex);
        User tenant = User.builder().id(7L).build();
        Room room = Room.builder().id(3L).roomNumber("101").build();
        Contract active = Contract.builder().id(9L).room(room).tenant(tenant).status(Enum.ContractStatus.ACTIVE).build();
        SmartCard card = SmartCard.builder().id(1L).cardUid(uid).tenant(tenant).room(room)
                .roomNumber("101").holderName("Nguyen Van A").status(Enum.CardStatus.ACTIVE)
                .publicKeyModulus(modHex).publicKeyExponent(expHex).build();

        when(cards.findByCardUid(uid)).thenReturn(Optional.of(card));
        when(contracts.findByRoomIdAndStatus(3L, Enum.ContractStatus.ACTIVE)).thenReturn(Optional.of(active));

        // 1. Chip ký đúng SHA256withRSA(cardUid || challenge) => GRANTED
        var ch1 = gateway.issueChallenge(CardGatewayDTO.ChallengeRequest.builder()
                .cardUid(uid).action("GATE_OPEN").pinVerified(true).build());
        String sigOk = sign(chipKeys, uid.getBytes(StandardCharsets.US_ASCII), HEX.parseHex(ch1.getChallengeHex()));
        var r1 = gateway.verify(new CardGatewayDTO.VerifyRequest(ch1.getChallengeId(), sigOk));
        assertTrue(r1.getGranted(), r1.getMessage());

        // 2. Ký chỉ trên challenge (không kèm cardUid) => DENIED
        var ch2 = gateway.issueChallenge(CardGatewayDTO.ChallengeRequest.builder()
                .cardUid(uid).action("GATE_OPEN").pinVerified(true).build());
        String sigPlain = sign(chipKeys, new byte[0], HEX.parseHex(ch2.getChallengeHex()));
        var r2 = gateway.verify(new CardGatewayDTO.VerifyRequest(ch2.getChallengeId(), sigPlain));
        assertFalse(r2.getGranted());

        // 3. Nếu ID thẻ không khớp vân tay khóa công khai (VD bị tráo khóa) => DENIED ngay
        KeyPair other = crypto.newServerKeyPair();
        card.setPublicKeyModulus(CardCrypto.modulusHex(other.getPublic()));
        card.setPublicKeyExponent(CardCrypto.exponentHex(other.getPublic()));
        var ch3 = gateway.issueChallenge(CardGatewayDTO.ChallengeRequest.builder()
                .cardUid(uid).action("GATE_OPEN").pinVerified(true).build());
        String sigOther = sign(other, uid.getBytes(StandardCharsets.US_ASCII), HEX.parseHex(ch3.getChallengeHex()));
        var r3 = gateway.verify(new CardGatewayDTO.VerifyRequest(ch3.getChallengeId(), sigOther));
        assertFalse(r3.getGranted());
        assertTrue(r3.getMessage().contains("vân tay"));
    }

    @AfterEach
    void tearDown() {
        SecurityContextHolder.clearContext();
    }

    @Test
    void issueAcceptsStandardChipIdAndUpgradesLegacyBlankCardAndRejectsTamperedId() {
        SecurityContextHolder.getContext().setAuthentication(
                new UsernamePasswordAuthenticationToken("landlord@test.com", "pw"));

        User landlord = User.builder().id(1L).email("landlord@test.com").build();
        Property prop = Property.builder().id(2L).name("Khu Tro A").landlord(landlord).build();
        Room room = Room.builder().id(3L).roomNumber("P101").property(prop).build();
        User tenant = User.builder().id(4L).fullName("Nguyen Van A").email("a@test.com").build();
        Contract active = Contract.builder().id(5L).room(room).tenant(tenant)
                .endDate(LocalDate.now().plusYears(1)).status(Enum.ContractStatus.ACTIVE).build();
        TenantProfile profile = TenantProfile.builder().user(tenant).dateOfBirth(LocalDate.of(2000, 1, 1)).build();

        RoomRepository roomRepo = mock(RoomRepository.class);
        TenantProfileRepository profileRepo = mock(TenantProfileRepository.class);
        ParcelLockerRepository lockerRepo = mock(ParcelLockerRepository.class);
        CardBridgeClient bridge = mock(CardBridgeClient.class);
        MediaStorageService storage = mock(MediaStorageService.class);
        CardKeyStore keyStore = mock(CardKeyStore.class);
        CardPinService pinService = mock(CardPinService.class);
        CardSecureChannel secure = new CardSecureChannel(bridge, keyStore, crypto);

        SmartCardService svc = new SmartCardService(
                cards, logs, mock(CardTransactionRepository.class), roomRepo, contracts, profileRepo,
                lockerRepo, bridge, crypto, storage, gateway, mock(CardWalletService.class),
                secure, keyStore, pinService, mock(com.example.QLPT.Config.Audit.AuditService.class));

        when(roomRepo.findById(3L)).thenReturn(Optional.of(room));
        when(contracts.findByRoomIdAndStatus(3L, Enum.ContractStatus.ACTIVE)).thenReturn(Optional.of(active));
        when(profileRepo.findByUserId(4L)).thenReturn(Optional.of(profile));
        when(lockerRepo.findForTenantInProperty(4L, 2L)).thenReturn(List.of());
        when(storage.loadUserPortrait(4L)).thenReturn(new BufferedImage(10, 10, BufferedImage.TYPE_INT_RGB));
        when(storage.compressForCard(any())).thenReturn(new byte[32]);
        when(storage.saveCardPhoto(any(), anyInt(), any())).thenReturn("cards/1.jpg");
        when(cards.findByRoomIdAndStatusIn(eq(3L), any())).thenReturn(List.of());
        when(cards.save(any())).thenAnswer(inv -> {
            SmartCard c = inv.getArgument(0);
            if (c.getId() == null) c.setId(10L);
            return c;
        });
        when(pinService.assignRandomPin(any())).thenReturn("123456");

        KeyPair serverKp = crypto.newServerKeyPair();
        when(keyStore.find(anyString())).thenReturn(Optional.empty());
        when(keyStore.getOrCreate(anyString())).thenAnswer(inv -> SmartCardKey.builder()
                .cardUid(inv.getArgument(0))
                .serverPublicModulus(CardCrypto.modulusHex(serverKp.getPublic()))
                .serverPublicExponent(CardCrypto.exponentHex(serverKp.getPublic()))
                .serverPrivateKey(CardCrypto.encodePrivate(serverKp.getPrivate()))
                .installed(false).build());
        when(keyStore.privateKey(anyString())).thenReturn(serverKp.getPrivate());
        when(bridge.status()).thenReturn(OM.createObjectNode().put("cardPresent", true));
        when(bridge.challenge(anyString())).thenReturn(OM.createObjectNode().put("nonceHex", "00112233445566778899AABBCCDDEEFF"));
        when(bridge.cardStatus(anyString())).thenReturn(OM.createObjectNode().put("state", "BLANK"));

        SmartCardDTO.IssueRequest req = new SmartCardDTO.IssueRequest();
        req.setRoomId(3L);

        // Case 1: Thẻ mới đã có ID chuẩn trong chip => server chấp nhận và lưu đúng ID đó
        String chipUid = CardCrypto.generateCardUid(modHex, expHex);
        when(bridge.publicKey()).thenReturn(OM.createObjectNode()
                .put("cardUid", chipUid).put("hasChipCardId", true)
                .put("modulusHex", modHex).put("exponentHex", expHex));
        var d1 = svc.issue(req, null);
        assertEquals(chipUid, d1.getCard().getCardUid());
        verify(bridge, never()).setCardId(anyString(), anyString());

        // Case 2: Thẻ trắng đời cũ chưa có ID chuẩn => server sinh ID chuẩn mới và ghi xuống chip
        String legacyUid = crypto.fingerprint(modHex, expHex);
        when(bridge.publicKey()).thenReturn(OM.createObjectNode()
                .put("cardUid", legacyUid).put("hasChipCardId", false)
                .put("modulusHex", modHex).put("exponentHex", expHex));
        var d2 = svc.issue(req, null);
        ArgumentCaptor<String> assigned = ArgumentCaptor.forClass(String.class);
        verify(bridge).setCardId(eq(legacyUid), assigned.capture());
        assertTrue(crypto.isStandardCardUidFormat(assigned.getValue()));
        assertTrue(crypto.matchesPublicKey(assigned.getValue(), modHex, expHex));
        assertEquals(assigned.getValue(), d2.getCard().getCardUid());

        // Case 3: Thẻ khai báo ID giả (sai vân tay khóa công khai) => bị từ chối ngay
        String forgedUid = "13075515122026-QLPT-DEADBEEF-01A2B3C4";
        when(bridge.publicKey()).thenReturn(OM.createObjectNode()
                .put("cardUid", forgedUid).put("hasChipCardId", true)
                .put("modulusHex", modHex).put("exponentHex", expHex));
        assertThrows(IllegalArgumentException.class, () -> svc.issue(req, null));
    }

    private static String sign(KeyPair kp, byte[] prefix, byte[] challenge) throws Exception {
        Signature s = Signature.getInstance("SHA256withRSA");
        s.initSign(kp.getPrivate());
        if (prefix.length > 0) s.update(prefix);
        s.update(challenge);
        return HEX.formatHex(s.sign());
    }
}

package com.example.QLPT.Funsion.landlady.ServiceRoom;

import com.example.QLPT.Enity.Contract;
import com.example.QLPT.Enity.Property;
import com.example.QLPT.Enity.Room;
import org.junit.jupiter.api.Test;

import java.time.LocalDate;

import static org.junit.jupiter.api.Assertions.assertEquals;

/** Hạn thanh toán mặc định theo "ngày đóng tiền" của hợp đồng / khu trọ. */
class HanThanhToanTest {

    private static Contract hd(Integer ghiDe, Integer ngayKhuTro) {
        Room r = new Room();
        Property p = new Property();
        p.setPaymentDeadlineDay(ngayKhuTro);
        r.setProperty(p);
        Contract c = new Contract();
        c.setRoom(r);
        c.setPaymentDayOverride(ghiDe);
        return c;
    }

    @Test
    void chotCuoiThangThiHanSangThangSau() {
        assertEquals(LocalDate.of(2027, 1, 5), ServiceRoomService.hanTheoHopDong(hd(5, 10), LocalDate.of(2026, 12, 28)));
    }

    @Test
    void chotTruocNgayDongTienThiHanTrongThang() {
        assertEquals(LocalDate.of(2026, 12, 10), ServiceRoomService.hanTheoHopDong(hd(null, 10), LocalDate.of(2026, 12, 2)));
    }

    @Test
    void chotDungNgayDongTienThiHanChinhNgayDo() {
        assertEquals(LocalDate.of(2026, 12, 5), ServiceRoomService.hanTheoHopDong(hd(5, null), LocalDate.of(2026, 12, 5)));
    }

    @Test
    void khongCauHinhThi10Ngay() {
        assertEquals(LocalDate.of(2027, 1, 7), ServiceRoomService.hanTheoHopDong(hd(null, null), LocalDate.of(2026, 12, 28)));
    }

    @Test
    void thang2VaNamNhuan() {
        assertEquals(LocalDate.of(2028, 2, 28), ServiceRoomService.hanTheoHopDong(hd(28, null), LocalDate.of(2028, 2, 1)));
        assertEquals(LocalDate.of(2027, 3, 28), ServiceRoomService.hanTheoHopDong(hd(28, null), LocalDate.of(2027, 2, 28).plusDays(1)));
    }
}

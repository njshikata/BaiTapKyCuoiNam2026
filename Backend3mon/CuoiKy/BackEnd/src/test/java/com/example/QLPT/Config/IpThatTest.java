package com.example.QLPT.Config;

import org.junit.jupiter.api.AfterEach;
import org.junit.jupiter.api.Test;
import org.springframework.mock.web.MockHttpServletRequest;

import static org.junit.jupiter.api.Assertions.assertEquals;

/** Không cho client tự khai IP qua X-Forwarded-For để vượt giới hạn tần suất / làm giả nhật ký. */
class IpThatTest {

    private static MockHttpServletRequest req(String remote, String xff) {
        MockHttpServletRequest r = new MockHttpServletRequest();
        r.setRemoteAddr(remote);
        if (xff != null) r.addHeader("X-Forwarded-For", xff);
        return r;
    }

    @AfterEach
    void datLai() {
        IpThat.datProxyTinCay("");
    }

    @Test
    void macDinhBoQuaXffGia() {
        assertEquals("203.0.113.7", IpThat.cua(req("203.0.113.7", "9.9.9.9")));
    }

    @Test
    void quaProxyTinCayThiLayClient() {
        IpThat.datProxyTinCay("10.0.0.1");
        assertEquals("198.51.100.4", IpThat.cua(req("10.0.0.1", "198.51.100.4")));
    }

    @Test
    void clientChenXffGiaPhiaTruocVanLayDungIpThat() {
        // client gửi "X-Forwarded-For: 9.9.9.9", proxy nối thêm IP thật của client
        IpThat.datProxyTinCay("10.0.0.1");
        assertEquals("198.51.100.4", IpThat.cua(req("10.0.0.1", "9.9.9.9, 198.51.100.4")));
    }

    @Test
    void proxyKhongTinCayThiKhongDocXff() {
        IpThat.datProxyTinCay("10.0.0.1");
        assertEquals("10.0.0.2", IpThat.cua(req("10.0.0.2", "198.51.100.4")));
    }
}

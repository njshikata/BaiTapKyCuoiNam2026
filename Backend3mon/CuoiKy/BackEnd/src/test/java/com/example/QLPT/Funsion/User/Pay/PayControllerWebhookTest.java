package com.example.QLPT.Funsion.User.Pay;

import org.junit.jupiter.api.Test;
import org.springframework.test.util.ReflectionTestUtils;

import java.math.BigDecimal;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.mockito.ArgumentMatchers.any;
import static org.mockito.Mockito.*;

/** Webhook SePay phải có đúng khóa API, nếu không ai cũng gạch nợ được hóa đơn. */
class PayControllerWebhookTest {

    private PayDTO.SePayWebhookRequest yeuCau() {
        PayDTO.SePayWebhookRequest r = new PayDTO.SePayWebhookRequest();
        r.setAmountIn(new BigDecimal("3554500"));
        r.setTransactionContent("HD4NK424");
        return r;
    }

    private PayController controller(PayService service, String khoa) {
        PayController c = new PayController(service);
        ReflectionTestUtils.setField(c, "sepayWebhookKey", khoa);
        return c;
    }

    @Test
    void chuaCauHinhKhoaThiTuChoi() {
        PayService service = mock(PayService.class);
        assertEquals(401, controller(service, "").handleSePayWebhook("Apikey bat-ky", yeuCau()).getStatusCode().value());
        verify(service, never()).processSePayWebhook(any());
    }

    @Test
    void thieuHoacSaiKhoaThiTuChoi() {
        PayService service = mock(PayService.class);
        PayController c = controller(service, "khoa-that");
        assertEquals(401, c.handleSePayWebhook(null, yeuCau()).getStatusCode().value());
        assertEquals(401, c.handleSePayWebhook("Apikey khoa-sai", yeuCau()).getStatusCode().value());
        assertEquals(401, c.handleSePayWebhook("khoa-that", yeuCau()).getStatusCode().value());
        verify(service, never()).processSePayWebhook(any());
    }

    @Test
    void dungKhoaThiXuLy() {
        PayService service = mock(PayService.class);
        assertEquals(200, controller(service, "khoa-that").handleSePayWebhook("Apikey khoa-that", yeuCau()).getStatusCode().value());
        verify(service).processSePayWebhook(any());
    }
}

package com.example.QLPT.Funsion.User.contract;

import com.example.QLPT.Funsion.landlady.Contract.ContractDTO;
import com.example.QLPT.Funsion.landlady.Contract.ContractService;
import lombok.RequiredArgsConstructor;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

import java.util.List;

/** Người thuê xem hợp đồng của mình (điều khoản, cọc, lịch sử, mã băm đối chiếu). */
@RestController
@RequestMapping("/api/tenant/contracts")
@RequiredArgsConstructor
public class TenantContractController {

    private final ContractService service;

    @GetMapping
    public List<ContractDTO.Detail> mine() {
        return service.myContracts();
    }
}

package com.example.QLPT.Funsion.landlady.History;

import lombok.RequiredArgsConstructor;
import org.springframework.http.HttpHeaders;
import org.springframework.http.MediaType;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.*;

import java.nio.charset.StandardCharsets;

/**
 * GET /api/landlord/history?category=ALL|CONTRACT|ACCOUNT|SECURITY|CARD_ACCESS|WALLET&severity=ALL|INFO|WARN|DANGER&days=30&q=&page=0&size=30
 * GET /api/landlord/history/export.csv?... – cùng bộ lọc, file CSV (UTF-8 BOM, mở được bằng Excel)
 */
@RestController
@RequestMapping("/api/landlord/history")
@RequiredArgsConstructor
public class HistoryController {

    private final HistoryService service;

    @GetMapping
    public HistoryService.Page search(@RequestParam(required = false) String category,
                                      @RequestParam(required = false) String severity,
                                      @RequestParam(required = false) Integer days,
                                      @RequestParam(required = false) String q,
                                      @RequestParam(defaultValue = "0") int page,
                                      @RequestParam(defaultValue = "30") int size) {
        return service.search(category, severity, days, q, page, size);
    }

    @GetMapping("/export.csv")
    public ResponseEntity<byte[]> export(@RequestParam(required = false) String category,
                                         @RequestParam(required = false) String severity,
                                         @RequestParam(required = false) Integer days,
                                         @RequestParam(required = false) String q) {
        byte[] body = service.exportCsv(category, severity, days, q).getBytes(StandardCharsets.UTF_8);
        return ResponseEntity.ok()
                .header(HttpHeaders.CONTENT_DISPOSITION, "attachment; filename=\"lich-su-qlpt.csv\"")
                .contentType(new MediaType("text", "csv", StandardCharsets.UTF_8))
                .body(body);
    }
}

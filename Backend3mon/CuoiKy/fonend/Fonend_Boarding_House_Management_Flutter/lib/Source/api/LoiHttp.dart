// Đường dẫn: lib/Source/api/LoiHttp.dart
//
// Đổi phản hồi lỗi / lỗi mạng của các API công khai (đăng nhập, đăng ký) thành câu tiếng Việt.
// Trước đây màn đăng nhập hiện nguyên body `{"error": "Request quá hạn. Bị từ chối."}` hoặc "Lỗi kết nối: ClientException…".

import 'dart:async';
import 'dart:convert';

class LoiHttp {
  static const Duration hanCho = Duration(seconds: 30);

  static String tuPhanHoi(int status, List<int> bytes) {
    var msg = utf8.decode(bytes, allowMalformed: true).trim();
    try {
      final j = jsonDecode(msg);
      if (j is Map) msg = (j['message'] ?? j['error'] ?? msg).toString();
    } catch (_) {}
    if (msg.contains('Request quá hạn')) {
      // HandshakeFilter từ chối khi giờ máy lệch quá 60 giây so với máy chủ
      return 'Giờ trên máy đang lệch so với máy chủ. Bật "Ngày và giờ tự động" trong Cài đặt rồi thử lại.';
    }
    if (msg.isNotEmpty) return msg;
    return status >= 500 ? 'Máy chủ đang gặp sự cố, vui lòng thử lại sau' : 'Yêu cầu bị từ chối ($status)';
  }

  static String mang(Object e) => e is TimeoutException
      ? 'Máy chủ không phản hồi (quá ${hanCho.inSeconds} giây). Vui lòng thử lại.'
      : 'Không kết nối được máy chủ. Kiểm tra mạng / server.';
}

// Đường dẫn: lib/Source/api/Login/Register_API.dart

import 'dart:convert';
import 'package:http/http.dart' as http;
import '../API_total.dart'; // Chỉnh lại đường dẫn này nếu thư mục của bạn khác
import '../LoiHttp.dart';
import 'Register_DTO.dart';

class RegisterAPI {
  // Hàm gọi API Đăng ký tài khoản
  static Future<String> registerUser(RegisterRequest request) async {
    final url = Uri.parse('${ApiTotal.baseUrl}/api/auth/register');

    final http.Response response;
    try {
      response = await http.post(
        url,
        // DÙNG publicHeaders ĐỂ ĐÍNH KÈM CHỮ KÝ RSA CHỐNG SPAM (API công khai không cần Token)
        headers: ApiTotal.publicHeaders,
        body: jsonEncode(request.toJson()),
      ).timeout(LoiHttp.hanCho);
    } catch (e) {
      throw Exception(LoiHttp.mang(e));
    }

    // Nếu HTTP 200 OK -> Trả về câu thông báo thành công (giải mã UTF-8 để giữ chuẩn Tiếng Việt)
    if (response.statusCode == 200) return utf8.decode(response.bodyBytes);
    // Nếu HTTP 400 (Lỗi validate, trùng email...) -> Ném lỗi ra màn hình (chỉ câu thông báo, không nguyên JSON)
    throw Exception(LoiHttp.tuPhanHoi(response.statusCode, response.bodyBytes));
  }
}
// Đường dẫn: lib/Source/api/AppApi.dart
//
// HTTP dùng chung cho các module mới (hợp đồng, tổng quan, lịch sử, captcha):
//  - Tự gắn bắt tay RSA + JWT (ApiTotal.getAuthHeaders)
//  - Lỗi trả về thành AppApiException với thông báo tiếng Việt của server
//  - Tài khoản bị khóa giữa chừng (server trả 401 + X-Account-Locked) => tự đăng xuất, về màn đăng nhập

import 'dart:async';
import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:http/http.dart' as http;
import 'package:qlpt_frontend/Source/api/API_total.dart';
import 'package:qlpt_frontend/Source/api/JsonIsolate.dart';
import 'package:qlpt_frontend/Source/perf/PerfMonitor.dart';
import 'package:qlpt_frontend/Source/security/Security.dart';

class AppApiException implements Exception {
  final int status;
  final String message;
  AppApiException(this.status, this.message);
  @override
  String toString() => message;
}

class AppApi {
  static const _timeout = Duration(seconds: 30);

  /// Gọi khi tài khoản bị khóa: được gán ở main (điều hướng về đăng nhập).
  static bool _handlingLock = false;

  /// Lý do bị đăng xuất giữa chừng (tài khoản bị khóa / hết phiên) – màn đăng nhập hiện cố định đến lần đăng nhập sau.
  /// Trước đây chỉ có SnackBar, bị màn đăng nhập mới che mất sau chưa tới 1,5 giây nên người dùng không biết vì sao bị đẩy ra.
  static String? lyDoDangXuat;

  static Future<dynamic> get(String path, {bool auth = true}) => _send('GET', path, auth: auth);
  static Future<dynamic> post(String path, [Object? body]) => _send('POST', path, body: body ?? const {});
  static Future<dynamic> put(String path, Object body) => _send('PUT', path, body: body);
  static Future<dynamic> delete(String path) => _send('DELETE', path);

  /// Tải dữ liệu thô (VD file CSV).
  static Future<String> getText(String path) async {
    final res = await _raw('GET', path, auth: true);
    _check(res);
    return utf8.decode(res.bodyBytes);
  }

  static Future<dynamic> _send(String method, String path, {Object? body, bool auth = true}) async {
    final res = await _raw(method, path, body: body, auth: auth);
    _check(res);
    if (res.bodyBytes.isEmpty) return null;
    final ct = res.headers['content-type'] ?? '';
    if (!ct.contains('json')) return utf8.decode(res.bodyBytes);
    return JsonIsolate.decode(res.bodyBytes);
  }

  static Future<http.Response> _raw(String method, String path, {Object? body, bool auth = true}) async {
    final headers = auth
        ? Map<String, String>.from(await ApiTotal.getAuthHeaders() as Map)
        : Map<String, String>.from(ApiTotal.publicHeaders);
    final uri = Uri.parse('${ApiTotal.baseUrl}$path');
    final encoded = body == null ? null : jsonEncode(body);
    try {
      switch (method) {
        case 'GET':
          return await http.get(uri, headers: headers).timeout(_timeout);
        case 'PUT':
          return await http.put(uri, headers: headers, body: encoded).timeout(_timeout);
        case 'DELETE':
          return await http.delete(uri, headers: headers).timeout(_timeout);
        default:
          return await http.post(uri, headers: headers, body: encoded).timeout(_timeout);
      }
    } on TimeoutException {
      throw AppApiException(0, 'Máy chủ không phản hồi. Vui lòng thử lại.');
    } catch (e) {
      if (e is AppApiException) rethrow;
      throw AppApiException(0, 'Không kết nối được máy chủ. Kiểm tra mạng / server.');
    }
  }

  /// Cho lớp gọi HTTP riêng (SyncedApi – GET có ETag/cache): 401 => đăng xuất + về màn đăng nhập như mọi request khác.
  static void check(http.Response res) => _check(res);

  static void _check(http.Response res) {
    if (res.statusCode >= 200 && res.statusCode < 300) return;
    String msg = utf8.decode(res.bodyBytes).trim();
    try {
      final j = jsonDecode(msg);
      if (j is Map) msg = (j['message'] ?? j['error'] ?? msg).toString();
    } catch (_) {}
    if (msg.isEmpty) {
      msg = switch (res.statusCode) {
        401 => 'Phiên đăng nhập đã hết hạn',
        403 => 'Bạn không có quyền thực hiện thao tác này',
        404 => 'Không tìm thấy dữ liệu',
        _ => 'Lỗi máy chủ (${res.statusCode})',
      };
    }
    // Khóa tài khoản / mật khẩu vừa đổi ở máy khác: hiện đúng lý do của server thay vì "phiên hết hạn"
    if (res.statusCode == 401) {
      _onUnauthorized(locked: res.headers['x-account-locked'] == '1' || res.headers['x-session-revoked'] == '1', message: msg);
    }
    throw AppApiException(res.statusCode, msg);
  }

  static Future<void> _onUnauthorized({required bool locked, required String message}) async {
    if (_handlingLock) return;
    _handlingLock = true;
    try {
      await Security.logout();
      lyDoDangXuat = locked ? message : 'Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại';
      final nav = PerfMonitor.navigatorKey.currentState;
      final ctx = PerfMonitor.navigatorKey.currentContext;
      if (nav != null) {
        nav.pushNamedAndRemoveUntil('/login', (_) => false);
        if (ctx != null && ctx.mounted) {
          ScaffoldMessenger.maybeOf(ctx)?.showSnackBar(SnackBar(content: Text(locked ? message : 'Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại')));
        }
      }
    } finally {
      _handlingLock = false;
    }
  }
}

/// Captcha số dạng ảnh cho đăng nhập / đăng ký.
class CaptchaAPI {
  static Future<({String id, String imageBase64, int length})> fetch() async {
    final j = await AppApi.get('/api/auth/captcha', auth: false) as Map<String, dynamic>;
    return (id: j['captchaId'] as String, imageBase64: j['image'] as String, length: (j['length'] as num?)?.toInt() ?? 5);
  }
}

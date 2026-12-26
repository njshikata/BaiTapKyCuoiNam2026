// Đường dẫn: lib/Source/api/Contract/ContractAPI.dart
//
// Hợp đồng (chủ trọ + người thuê), tổng quan, lịch sử tổng hợp. Dữ liệu trả về dạng Map (JSON của server).

import 'package:qlpt_frontend/Source/api/AppApi.dart';

typedef Json = Map<String, dynamic>;

class ContractAPI {
  static Future<List<Json>> list({String filter = 'ALL', String q = ''}) async {
    final r = await AppApi.get('/api/landlord/contracts?filter=$filter&q=${Uri.encodeQueryComponent(q)}');
    return (r as List).cast<Json>();
  }

  static Future<Json> options() async => await AppApi.get('/api/landlord/contracts/options') as Json;
  static Future<Json> detail(int id) async => await AppApi.get('/api/landlord/contracts/$id') as Json;
  static Future<Json> create(Json body) async => await AppApi.post('/api/landlord/contracts', body) as Json;
  static Future<Json> update(int id, Json body) async => await AppApi.put('/api/landlord/contracts/$id', body) as Json;
  static Future<Json> renew(int id, Json body) async => await AppApi.post('/api/landlord/contracts/$id/renew', body) as Json;
  static Future<Json> deposit(int id, Json body) async => await AppApi.post('/api/landlord/contracts/$id/deposit', body) as Json;
  static Future<Json> checkoutPreview(int id) async => await AppApi.get('/api/landlord/contracts/$id/checkout-preview') as Json;
  static Future<Json> terminate(int id, Json body) async => await AppApi.post('/api/landlord/contracts/$id/terminate', body) as Json;

  static Future<Json> lockTenant(int tenantId, String reason) async =>
      await AppApi.post('/api/landlord/tenants/$tenantId/lock', {'reason': reason}) as Json;
  static Future<Json> unlockTenant(int tenantId) async => await AppApi.post('/api/landlord/tenants/$tenantId/unlock') as Json;

  /// Người thuê: hợp đồng của tôi.
  static Future<List<Json>> mine() async => ((await AppApi.get('/api/tenant/contracts')) as List).cast<Json>();
}

class StatsAPI {
  static Future<Json> overview() async => await AppApi.get('/api/landlord/stats') as Json;
}

class HistoryAPI {
  static String _qs(String category, String severity, int days, String q) =>
      'category=$category&severity=$severity&days=$days&q=${Uri.encodeQueryComponent(q)}';

  static Future<Json> search({String category = 'ALL', String severity = 'ALL', int days = 30, String q = '',
      int page = 0, int size = 40}) async =>
      await AppApi.get('/api/landlord/history?${_qs(category, severity, days, q)}&page=$page&size=$size') as Json;

  static Future<String> exportCsv({String category = 'ALL', String severity = 'ALL', int days = 30, String q = ''}) =>
      AppApi.getText('/api/landlord/history/export.csv?${_qs(category, severity, days, q)}');
}

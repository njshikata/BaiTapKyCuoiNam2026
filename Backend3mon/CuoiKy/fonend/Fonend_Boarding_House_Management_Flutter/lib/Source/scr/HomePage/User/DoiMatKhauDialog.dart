import 'package:flutter/material.dart';
import 'package:qlpt_frontend/Source/api/AppApi.dart';
import 'package:qlpt_frontend/Source/security/Security.dart';

/// Người thuê tự đổi mật khẩu (trước đây không có: mật khẩu do chủ trọ đặt ban đầu, chủ trọ luôn biết).
/// Server kiểm mật khẩu hiện tại (sai 5 lần => tạm khóa 15 phút), đăng xuất mọi máy khác và trả token mới cho máy này.
class DoiMatKhauDialog extends StatefulWidget {
  const DoiMatKhauDialog({super.key});

  /// true = đã đổi thành công.
  static Future<bool> show(BuildContext context) async =>
      await showDialog<bool>(context: context, barrierDismissible: false, builder: (_) => const DoiMatKhauDialog()) ?? false;

  @override
  State<DoiMatKhauDialog> createState() => _DoiMatKhauDialogState();
}

class _DoiMatKhauDialogState extends State<DoiMatKhauDialog> {
  final _form = GlobalKey<FormState>();
  final _cu = TextEditingController(), _moi = TextEditingController(), _lai = TextEditingController();
  bool _an = true, _dangGui = false;
  String? _loi;

  @override
  void dispose() {
    _cu.dispose();
    _moi.dispose();
    _lai.dispose();
    super.dispose();
  }

  Future<void> _gui() async {
    setState(() => _loi = null);
    if (!_form.currentState!.validate()) return;
    setState(() => _dangGui = true);
    try {
      final r = await AppApi.put('/api/profile/doi-mat-khau', {'matKhauCu': _cu.text, 'matKhauMoi': _moi.text});
      final token = r is Map ? r['token'] as String? : null;
      if (token != null) await Security.saveAuthData(token, await Security.getRole() ?? 'TENANT');
      if (mounted) Navigator.pop(context, true);
    } on AppApiException catch (e) {
      if (mounted) setState(() => _loi = e.message);
    } catch (_) {
      if (mounted) setState(() => _loi = 'Không kết nối được máy chủ. Vui lòng thử lại.');
    } finally {
      if (mounted) setState(() => _dangGui = false);
    }
  }

  InputDecoration _o(String nhan) => InputDecoration(
        labelText: nhan,
        border: const OutlineInputBorder(),
        suffixIcon: IconButton(
          tooltip: _an ? 'Hiện mật khẩu' : 'Ẩn mật khẩu',
          icon: Icon(_an ? Icons.visibility_outlined : Icons.visibility_off_outlined),
          onPressed: () => setState(() => _an = !_an),
        ),
      );

  @override
  Widget build(BuildContext context) {
    return AlertDialog(
      title: const Text('Đổi mật khẩu'),
      content: SizedBox(
        width: 420,
        child: Form(
          key: _form,
          autovalidateMode: AutovalidateMode.onUserInteraction,
          child: SingleChildScrollView(
            child: Column(mainAxisSize: MainAxisSize.min, children: [
              TextFormField(
                controller: _cu,
                obscureText: _an,
                autofocus: true,
                maxLength: 72,
                decoration: _o('Mật khẩu hiện tại').copyWith(counterText: ''),
                validator: (v) => (v == null || v.isEmpty) ? 'Vui lòng nhập mật khẩu hiện tại' : null,
              ),
              const SizedBox(height: 14),
              TextFormField(
                controller: _moi,
                obscureText: _an,
                maxLength: 72,
                decoration: _o('Mật khẩu mới').copyWith(counterText: '', helperText: '6–72 ký tự, khác mật khẩu hiện tại'),
                validator: (v) {
                  v ??= '';
                  if (v.trim().isEmpty) return 'Vui lòng nhập mật khẩu mới';
                  if (v.length < 6) return 'Tối thiểu 6 ký tự';
                  if (v != v.trim()) return 'Không bắt đầu / kết thúc bằng khoảng trắng';
                  if (v == _cu.text) return 'Mật khẩu mới phải khác mật khẩu hiện tại';
                  return null;
                },
              ),
              const SizedBox(height: 14),
              TextFormField(
                controller: _lai,
                obscureText: _an,
                maxLength: 72,
                decoration: _o('Nhập lại mật khẩu mới').copyWith(counterText: ''),
                validator: (v) => v != _moi.text ? 'Mật khẩu nhập lại không khớp' : null,
                onFieldSubmitted: (_) => _dangGui ? null : _gui(),
              ),
              if (_loi != null)
                Padding(
                  padding: const EdgeInsets.only(top: 12),
                  child: Text(_loi!, style: TextStyle(color: Theme.of(context).colorScheme.error)),
                ),
              const SizedBox(height: 8),
              Text('Sau khi đổi, các thiết bị khác đang đăng nhập tài khoản này sẽ bị đăng xuất.',
                  style: TextStyle(fontSize: 12, color: Colors.grey.shade600)),
            ]),
          ),
        ),
      ),
      actions: [
        TextButton(onPressed: _dangGui ? null : () => Navigator.pop(context, false), child: const Text('Huỷ')),
        FilledButton(
          onPressed: _dangGui ? null : _gui,
          child: _dangGui
              ? const SizedBox(width: 18, height: 18, child: CircularProgressIndicator(strokeWidth: 2, color: Colors.white))
              : const Text('Đổi mật khẩu'),
        ),
      ],
    );
  }
}

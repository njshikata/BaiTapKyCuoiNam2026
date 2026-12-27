// Đường dẫn: lib/Source/scr/Login/RegisterScreen.dart
//
// ĐĂNG KÝ NGƯỜI THUÊ (công khai) – có captcha số. Ảnh chân dung + ngày sinh + quê quán là thông tin ghi lên thẻ.

import 'dart:convert';
import 'dart:typed_data';

import 'package:flutter/material.dart';
import 'package:image_picker/image_picker.dart';
import 'package:qlpt_frontend/Source/api/Register/Register_API.dart';
import 'package:qlpt_frontend/Source/api/Register/Register_DTO.dart';
import 'package:qlpt_frontend/Source/scr/Common/CaptchaField.dart';
import 'package:qlpt_frontend/Source/ui/AppTheme.dart';

class RegisterScreen extends StatefulWidget {
  const RegisterScreen({super.key});

  @override
  State<RegisterScreen> createState() => _RegisterScreenState();
}

class _RegisterScreenState extends State<RegisterScreen> {
  final _form = GlobalKey<FormState>();
  final _name = TextEditingController();
  final _email = TextEditingController();
  final _phone = TextEditingController();
  final _cccd = TextEditingController();
  final _hometown = TextEditingController();
  final _pass = TextEditingController();
  final _pass2 = TextEditingController();
  final _captcha = CaptchaController();
  DateTime? _dob;
  Uint8List? _photo;
  bool _saving = false;

  @override
  void initState() {
    super.initState();
    _captcha.refresh();
  }

  @override
  void dispose() {
    for (final c in [_name, _email, _phone, _cccd, _hometown, _pass, _pass2]) {
      c.dispose();
    }
    _captcha.dispose();
    super.dispose();
  }

  Future<void> _pickPhoto() async {
    final f = await ImagePicker().pickImage(source: ImageSource.gallery, maxWidth: 800, maxHeight: 800, imageQuality: 85);
    if (f == null) return;
    final b = await f.readAsBytes();
    setState(() => _photo = b);
  }

  static DateTime get _homNay { final n = DateTime.now(); return DateTime(n.year, n.month, n.day); }
  bool _daBamDangKy = false;

  /// Họ tên: giống server (chữ cái có dấu + khoảng trắng, ≤ 100 ký tự).
  static String? _kiemTen(String? v) {
    final t = (v ?? '').trim();
    if (t.isEmpty) return 'Không được để trống';
    if (t.length > 100) return 'Tối đa 100 ký tự';
    if (!RegExp(r'^[\p{L}\s]+$', unicode: true).hasMatch(t)) return 'Chỉ gồm chữ cái và khoảng trắng';
    return null;
  }

  Future<void> _pickDob() async {
    FocusScope.of(context).unfocus(); // ẩn bàn phím của ô vừa nhập – nếu không nó che nửa dưới lịch
    final d = await showDatePicker(
      context: context,
      initialDate: _dob ?? DateTime(2000, 1, 1),
      // Khớp server (15–100 tuổi). Trước đây 1940 và "365×15 ngày" (lệch ngày nhuận: chọn được người 14 tuổi 361 ngày)
      firstDate: DateTime(_homNay.year - 101, _homNay.month, _homNay.day + 1),
      lastDate: DateTime(_homNay.year - 15, _homNay.month, _homNay.day),
    );
    if (d != null) setState(() => _dob = d);
  }

  Future<void> _submit() async {
    setState(() => _daBamDangKy = true);
    if (!_form.currentState!.validate()) return;
    if (_dob == null) return AppToast.show(context, 'Vui lòng chọn ngày sinh', error: true);
    if (_photo == null) return AppToast.show(context, 'Vui lòng chọn ảnh chân dung (ảnh này được ghi lên thẻ)', error: true);
    if (!_captcha.ready) return AppToast.show(context, 'Vui lòng nhập đủ mã xác nhận', error: true);
    setState(() => _saving = true);
    try {
      final msg = await RegisterAPI.registerUser(RegisterRequest(
        email: _email.text.trim(),
        password: _pass.text,
        fullName: _name.text.trim(),
        phoneNumber: _phone.text.trim(),
        identityNumber: _cccd.text.trim(),
        dateOfBirth: Fmt.isoDate(_dob!),
        hometown: _hometown.text.trim(),
        photoBase64: base64Encode(_photo!),
        captchaId: _captcha.id!,
        captchaCode: _captcha.code,
      ));
      if (!mounted) return;
      AppToast.show(context, msg);
      Navigator.pop(context);
    } catch (e) {
      if (!mounted) return;
      AppToast.show(context, e.toString().replaceAll('Exception: ', ''), error: true);
      _captcha.refresh();
    } finally {
      if (mounted) setState(() => _saving = false);
    }
  }

  String? _req(String? v) => v == null || v.trim().isEmpty ? 'Bắt buộc' : null;

  @override
  Widget build(BuildContext context) {
    final wide = Responsive.isWide(context);
    Widget pair(Widget a, Widget b) => wide
        ? Row(crossAxisAlignment: CrossAxisAlignment.start, children: [Expanded(child: a), const SizedBox(width: 12), Expanded(child: b)])
        : Column(children: [a, const SizedBox(height: 12), b]);
    return Scaffold(
      appBar: AppBar(title: const Text('Đăng ký tài khoản người thuê')),
      body: Center(
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(20),
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 720),
            child: Card(
              child: Padding(
                padding: const EdgeInsets.all(20),
                child: Form(
                  key: _form,
                  child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                    Row(children: [
                      GestureDetector(
                        onTap: _pickPhoto,
                        child: Container(
                          width: 96,
                          height: 120,
                          decoration: BoxDecoration(
                            border: Border.all(color: AppColors.border),
                            borderRadius: BorderRadius.circular(8),
                            color: AppColors.bg,
                          ),
                          clipBehavior: Clip.antiAlias,
                          child: _photo == null
                              ? const Column(mainAxisAlignment: MainAxisAlignment.center, children: [
                                  Icon(Icons.add_a_photo_outlined, color: AppColors.muted),
                                  SizedBox(height: 6),
                                  Text('Ảnh chân dung', style: TextStyle(fontSize: 11.5, color: AppColors.muted)),
                                ])
                              : Image.memory(_photo!, fit: BoxFit.cover),
                        ),
                      ),
                      const SizedBox(width: 16),
                      const Expanded(
                        child: Text(
                          'Ảnh chân dung, ngày sinh và quê quán sẽ được mã hóa và ghi lên thẻ thông minh khi chủ trọ cấp thẻ. '
                          'Thông tin cá nhân được lưu mã hóa AES-256 trên máy chủ.',
                          style: TextStyle(color: AppColors.muted, fontSize: 13),
                        ),
                      ),
                    ]),
                    const SizedBox(height: 18),
                    pair(
                      TextFormField(controller: _name, validator: _kiemTen, maxLength: 100,
                          decoration: const InputDecoration(labelText: 'Họ và tên', counterText: '')),
                      TextFormField(
                        controller: _email,
                        keyboardType: TextInputType.emailAddress,
                        validator: (v) => v == null || !RegExp(r'^[^@\s]+@[^@\s]+\.[^@\s]+$').hasMatch(v.trim()) ? 'Email không hợp lệ' : null,
                        decoration: const InputDecoration(labelText: 'Email'),
                      ),
                    ),
                    const SizedBox(height: 12),
                    pair(
                      TextFormField(
                        controller: _phone,
                        keyboardType: TextInputType.phone,
                        validator: (v) => RegExp(r'^0\d{9}$').hasMatch(v?.trim() ?? '') ? null : '10 số, bắt đầu bằng 0',
                        decoration: const InputDecoration(labelText: 'Số điện thoại'),
                      ),
                      TextFormField(
                        controller: _cccd,
                        keyboardType: TextInputType.number,
                        validator: (v) => RegExp(r'^(\d{9}|\d{12})$').hasMatch(v?.trim() ?? '') ? null : '9 hoặc 12 chữ số',
                        decoration: const InputDecoration(labelText: 'Số CCCD / CMND'),
                      ),
                    ),
                    const SizedBox(height: 12),
                    pair(
                      InkWell(
                        onTap: _pickDob,
                        child: InputDecorator(
                          decoration: InputDecoration(labelText: 'Ngày sinh', suffixIcon: const Icon(Icons.calendar_today_outlined, size: 18),
                              errorText: _daBamDangKy && _dob == null ? 'Vui lòng chọn ngày sinh' : null),
                          child: Text(_dob == null ? 'Chọn ngày' : Fmt.date(Fmt.isoDate(_dob!))),
                        ),
                      ),
                      TextFormField(controller: _hometown, validator: _req, maxLength: 100,
                          decoration: const InputDecoration(labelText: 'Quê quán', counterText: '')),
                    ),
                    const SizedBox(height: 12),
                    pair(
                      TextFormField(
                        controller: _pass,
                        obscureText: true,
                        maxLength: 72,
                        validator: (v) => (v ?? '').length < 6 ? 'Tối thiểu 6 ký tự' : null,
                        decoration: const InputDecoration(labelText: 'Mật khẩu', counterText: ''),
                      ),
                      TextFormField(
                        controller: _pass2,
                        obscureText: true,
                        validator: (v) => v != _pass.text ? 'Mật khẩu nhập lại không khớp' : null,
                        decoration: const InputDecoration(labelText: 'Nhập lại mật khẩu'),
                      ),
                    ),
                    const SizedBox(height: 16),
                    CaptchaField(controller: _captcha, onSubmitted: _submit),
                    const SizedBox(height: 20),
                    FilledButton(
                      onPressed: _saving ? null : _submit,
                      child: _saving
                          ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2, color: Colors.white))
                          : const Text('Tạo tài khoản'),
                    ),
                  ]),
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}

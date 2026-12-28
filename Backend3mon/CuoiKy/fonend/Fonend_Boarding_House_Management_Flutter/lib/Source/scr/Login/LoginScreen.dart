import 'package:flutter/material.dart';
import 'package:qlpt_frontend/Source/scr/Common/CaptchaField.dart';
import 'package:qlpt_frontend/Source/scr/HomePage/User/UseScreen.dart';
import 'package:qlpt_frontend/Source/scr/Login/CardQuetScreen.dart';
import 'package:qlpt_frontend/Source/scr/Login/RegisterScreen.dart';
import 'package:qlpt_frontend/Source/ui/AppTheme.dart';
import '../../api/AppApi.dart';
import '../../api/Login/LoginAPI.dart';
import '../../security/Security.dart';

/// ĐĂNG NHẬP – web / desktop: 2 cột (giới thiệu + biểu mẫu); điện thoại: 1 cột.
/// Bảo vệ: captcha số (dùng 1 lần) + bắt tay RSA + giới hạn 5 lần/phút/IP + khóa 15 phút sau 5 lần sai.
class LoginScreen extends StatefulWidget {
  const LoginScreen({super.key});

  @override
  State<LoginScreen> createState() => _LoginScreenState();
}

class _LoginScreenState extends State<LoginScreen> {
  final _email = TextEditingController();
  final _password = TextEditingController();
  final _captcha = CaptchaController();

  bool _showPassword = false;
  bool _loading = false;
  String _error = "";

  @override
  void initState() {
    super.initState();
    _captcha.refresh();
  }

  @override
  void dispose() {
    _email.dispose();
    _password.dispose();
    _captcha.dispose();
    super.dispose();
  }

  /// Người dùng sửa ô => bỏ thông báo lỗi cũ (trước đây "Vui lòng nhập đầy đủ…" vẫn nằm đó sau khi đã điền đủ).
  void _xoaLoi(String _) {
    if (_error.isNotEmpty) setState(() => _error = "");
  }

  Future<void> _login() async {
    final email = _email.text.trim();
    final password = _password.text;
    if (email.isEmpty || password.isEmpty) {
      setState(() => _error = "Vui lòng nhập đầy đủ email và mật khẩu.");
      return;
    }
    // Kiểm định dạng như form đăng ký: trước đây "abc" vẫn gửi lên server (tốn 1 mã xác nhận + 1 lượt giới hạn đăng nhập)
    if (!RegExp(r'^[^@\s]+@[^@\s]+\.[^@\s]+$').hasMatch(email)) {
      setState(() => _error = "Email không hợp lệ.");
      return;
    }
    if (_captcha.id == null) {
      // Không tải được ảnh mã: trước đây báo nhầm "Vui lòng nhập đủ 5 chữ số mã xác nhận"
      setState(() => _error = _captcha.loading
          ? "Đang tải mã xác nhận, vui lòng đợi giây lát."
          : "Không tải được mã xác nhận – kiểm tra mạng rồi bấm nút đổi mã (↻).");
      return;
    }
    if (!_captcha.ready) {
      setState(() => _error = "Vui lòng nhập đủ ${_captcha.length} chữ số mã xác nhận.");
      return;
    }
    setState(() {
      _loading = true;
      _error = "";
    });
    final result = await LoginAPI.login(email, password, _captcha.id!, _captcha.code);
    if (!mounted) return;
    setState(() => _loading = false);

    if (result != "SUCCESS") {
      setState(() => _error = result);
      _captcha.refresh(); // captcha chỉ dùng 1 lần
      return;
    }
    final role = await Security.getRole();
    if (!mounted) return;
    AppApi.lyDoDangXuat = null;
    if (role == "TENANT") {
      Navigator.pushReplacement(context, MaterialPageRoute(builder: (_) => const UserScreen()));
      return;
    }
    // Ứng dụng này chỉ dành cho người thuê. Chủ trọ quản trị trên ứng dụng máy tính QuanTriQLPT.
    await Security.logout();
    if (!mounted) return;
    _captcha.refresh();
    setState(() => _error = role == "LANDLORD"
        ? "Tài khoản chủ trọ vui lòng đăng nhập ứng dụng quản trị trên máy tính (QuanTriQLPT)."
        : "Tài khoản này không dùng được trên ứng dụng.");
  }

  @override
  Widget build(BuildContext context) {
    final wide = Responsive.isDesktop(context);
    final form = _buildForm();
    return Scaffold(
      backgroundColor: wide ? AppColors.bg : Colors.white,
      body: SafeArea(
        child: wide
            ? Row(children: [
                Expanded(flex: 5, child: _brandPanel()),
                Expanded(
                  flex: 6,
                  child: Center(
                    child: SingleChildScrollView(
                      padding: const EdgeInsets.all(32),
                      child: ConstrainedBox(
                        constraints: const BoxConstraints(maxWidth: 420),
                        child: Card(child: Padding(padding: const EdgeInsets.all(28), child: form)),
                      ),
                    ),
                  ),
                ),
              ])
            : Center(
                child: SingleChildScrollView(
                  padding: const EdgeInsets.symmetric(horizontal: 22, vertical: 28),
                  child: ConstrainedBox(constraints: const BoxConstraints(maxWidth: 440), child: form),
                ),
              ),
      ),
    );
  }

  Widget _brandPanel() {
    Widget point(IconData i, String t) => Padding(
          padding: const EdgeInsets.only(bottom: 14),
          child: Row(children: [
            Icon(i, color: AppColors.sidebarText, size: 20),
            const SizedBox(width: 12),
            Expanded(child: Text(t, style: const TextStyle(color: AppColors.sidebarText, fontSize: 14.5))),
          ]),
        );
    return Container(
      color: AppColors.sidebar,
      padding: const EdgeInsets.symmetric(horizontal: 56, vertical: 48),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, mainAxisAlignment: MainAxisAlignment.center, children: [
        const Icon(Icons.domain, color: Colors.white, size: 40),
        const SizedBox(height: 20),
        const Text("QLPT", style: TextStyle(color: Colors.white, fontSize: 32, fontWeight: FontWeight.w700, letterSpacing: 1)),
        const SizedBox(height: 6),
        const Text("Hệ thống quản lý nhà trọ & thẻ thông minh",
            style: TextStyle(color: AppColors.sidebarText, fontSize: 16)),
        const SizedBox(height: 36),
        point(Icons.description_outlined, "Hợp đồng điện tử, gia hạn, trả phòng một bước"),
        point(Icons.credit_card, "Thẻ thông minh RSA riêng từng thẻ, ra vào & ví điện tử"),
        point(Icons.receipt_long_outlined, "Hóa đơn, công nợ, tiền cọc, doanh thu"),
        point(Icons.history, "Nhật ký đầy đủ mọi thao tác, xuất báo cáo"),
        point(Icons.lock_outline, "Mã hóa AES-256-GCM, chữ ký số RSA-2048, captcha"),
      ]),
    );
  }

  Widget _buildForm() {
    return AutofillGroup(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, mainAxisSize: MainAxisSize.min, children: [
        if (!Responsive.isDesktop(context)) ...[
          const Icon(Icons.domain, size: 44, color: AppColors.primary),
          const SizedBox(height: 10),
        ],
        const Text("Đăng nhập", style: TextStyle(fontSize: 24, fontWeight: FontWeight.w700, color: AppColors.text)),
        const SizedBox(height: 4),
        const Text("Dành cho người thuê – chủ trọ dùng ứng dụng quản trị trên máy tính", style: TextStyle(color: AppColors.muted)),
        if (AppApi.lyDoDangXuat != null) ...[
          const SizedBox(height: 16),
          Container(
            padding: const EdgeInsets.all(12),
            decoration: BoxDecoration(
              color: Colors.red.shade50,
              borderRadius: BorderRadius.circular(10),
              border: Border.all(color: Colors.red.shade200),
            ),
            child: Row(children: [
              Icon(Icons.lock_outline, color: Colors.red.shade700),
              const SizedBox(width: 10),
              Expanded(child: Text(AppApi.lyDoDangXuat!, style: TextStyle(color: Colors.red.shade800))),
            ]),
          ),
        ],
        const SizedBox(height: 24),
        TextField(
          controller: _email,
          onChanged: _xoaLoi,
          keyboardType: TextInputType.emailAddress,
          autofillHints: const [AutofillHints.email],
          textInputAction: TextInputAction.next,
          decoration: const InputDecoration(labelText: "Email", prefixIcon: Icon(Icons.mail_outline, size: 20)),
        ),
        const SizedBox(height: 14),
        TextField(
          controller: _password,
          onChanged: _xoaLoi,
          obscureText: !_showPassword,
          autofillHints: const [AutofillHints.password],
          textInputAction: TextInputAction.next,
          decoration: InputDecoration(
            labelText: "Mật khẩu",
            prefixIcon: const Icon(Icons.lock_outline, size: 20),
            suffixIcon: IconButton(
              tooltip: _showPassword ? "Ẩn mật khẩu" : "Hiện mật khẩu",
              icon: Icon(_showPassword ? Icons.visibility_off_outlined : Icons.visibility_outlined, size: 20),
              onPressed: () => setState(() => _showPassword = !_showPassword),
            ),
          ),
        ),
        const SizedBox(height: 14),
        CaptchaField(controller: _captcha, onSubmitted: _login),
        if (_error.isNotEmpty) ...[
          const SizedBox(height: 14),
          Container(
            padding: const EdgeInsets.all(10),
            decoration: BoxDecoration(
              color: AppColors.danger.withValues(alpha: 0.06),
              border: Border.all(color: AppColors.danger.withValues(alpha: 0.3)),
              borderRadius: BorderRadius.circular(6),
            ),
            child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
              const Icon(Icons.error_outline, color: AppColors.danger, size: 18),
              const SizedBox(width: 8),
              Expanded(child: Text(_error, style: const TextStyle(color: AppColors.danger, fontSize: 13.5))),
            ]),
          ),
        ],
        const SizedBox(height: 20),
        FilledButton(
          onPressed: _loading ? null : _login,
          child: _loading
              ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2, color: Colors.white))
              : const Text("Đăng nhập"),
        ),
        const SizedBox(height: 12),
        Row(mainAxisAlignment: MainAxisAlignment.center, children: [
          const Text("Chưa có tài khoản?", style: TextStyle(color: AppColors.muted)),
          TextButton(
            onPressed: () => Navigator.push(context, MaterialPageRoute(builder: (_) => const RegisterScreen())),
            child: const Text("Đăng ký người thuê"),
          ),
        ]),
        const Divider(height: 28),
        OutlinedButton.icon(
          onPressed: () => Navigator.push(context, MaterialPageRoute(builder: (_) => const CardQuetScreen())),
          icon: const Icon(Icons.contactless_outlined, size: 20),
          label: const Text("Trạm quẹt thẻ (kiosk)"),
        ),
      ]),
    );
  }
}

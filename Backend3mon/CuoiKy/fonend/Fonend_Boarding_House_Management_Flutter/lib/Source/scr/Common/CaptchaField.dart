// Đường dẫn: lib/Source/scr/Common/CaptchaField.dart
//
// Ô CAPTCHA SỐ: ảnh do server vẽ (đáp án không bao giờ về máy), nút đổi ảnh, ô nhập chỉ nhận chữ số.
// Mỗi captcha dùng 1 lần, hạn 2 phút => sau mỗi lần gửi (đúng hay sai) gọi controller.refresh().

import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:qlpt_frontend/Source/api/AppApi.dart';
import 'package:qlpt_frontend/Source/ui/AppTheme.dart';

class CaptchaController extends ChangeNotifier {
  String? id;
  Uint8List? image;
  int length = 5;
  bool loading = false;
  String? error;
  final TextEditingController text = TextEditingController();

  String get code => text.text.trim();
  bool get ready => id != null && code.length == length;

  Future<void> refresh() async {
    loading = true;
    error = null;
    text.clear();
    notifyListeners();
    try {
      final c = await CaptchaAPI.fetch();
      id = c.id;
      image = base64Decode(c.imageBase64);
      length = c.length;
    } catch (e) {
      id = null;
      image = null;
      error = e.toString();
    } finally {
      loading = false;
      notifyListeners();
    }
  }

  @override
  void dispose() {
    text.dispose();
    super.dispose();
  }
}

class CaptchaField extends StatelessWidget {
  final CaptchaController controller;
  final VoidCallback? onSubmitted;

  const CaptchaField({super.key, required this.controller, this.onSubmitted});

  @override
  Widget build(BuildContext context) {
    return ListenableBuilder(
      listenable: controller,
      builder: (context, _) {
        return Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Expanded(
            child: TextField(
              controller: controller.text,
              keyboardType: TextInputType.number,
              inputFormatters: [FilteringTextInputFormatter.digitsOnly, LengthLimitingTextInputFormatter(controller.length)],
              onSubmitted: (_) => onSubmitted?.call(),
              decoration: const InputDecoration(
                labelText: 'Mã xác nhận',
                hintText: 'Nhập các số trong ảnh',
                prefixIcon: Icon(Icons.verified_user_outlined, size: 20),
              ),
            ),
          ),
          const SizedBox(width: 10),
          Container(
            width: 150,
            height: 50,
            decoration: BoxDecoration(
              border: Border.all(color: AppColors.border),
              borderRadius: BorderRadius.circular(8),
              color: Colors.white,
            ),
            clipBehavior: Clip.antiAlias,
            child: controller.loading
                ? const Center(child: SizedBox(width: 18, height: 18, child: CircularProgressIndicator(strokeWidth: 2)))
                : controller.image != null
                    ? Image.memory(controller.image!, fit: BoxFit.fill, gaplessPlayback: true)
                    : Center(
                        child: Text(controller.error != null ? 'Không tải được' : '—',
                            style: const TextStyle(fontSize: 12, color: AppColors.muted)),
                      ),
          ),
          IconButton(
            tooltip: 'Đổi mã khác',
            onPressed: controller.loading ? null : controller.refresh,
            icon: const Icon(Icons.refresh),
          ),
        ]);
      },
    );
  }
}

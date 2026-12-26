// Đường dẫn: lib/Source/ui/AppTheme.dart
//
// GIAO DIỆN CHUNG cho web / điện thoại / desktop: bảng màu trung tính (xám đá + xanh than), không màu mè.
// Mọi màn mới dùng các widget ở đây để thống nhất: thẻ nội dung, ô số liệu, nhãn trạng thái, trống / lỗi, hộp xác nhận.

import 'package:flutter/material.dart';
import 'package:intl/intl.dart';

class AppColors {
  static const primary = Color(0xFF1F3A5F);      // xanh than
  static const primaryLight = Color(0xFFE8EEF5);
  static const bg = Color(0xFFF4F5F7);
  static const surface = Colors.white;
  static const border = Color(0xFFE2E5EA);
  static const text = Color(0xFF1D2433);
  static const muted = Color(0xFF6B7280);
  static const success = Color(0xFF1E7B4F);
  static const warning = Color(0xFFB4690E);
  static const danger = Color(0xFFB42318);
  static const info = Color(0xFF2F5D8A);
  static const sidebar = Color(0xFF17202E);
  static const sidebarText = Color(0xFFC9D1DC);
}

class AppTheme {
  static ThemeData light() {
    final scheme = ColorScheme.fromSeed(
      seedColor: AppColors.primary,
      primary: AppColors.primary,
      surface: AppColors.surface,
      error: AppColors.danger,
    );
    const radius = BorderRadius.all(Radius.circular(8));
    return ThemeData(
      useMaterial3: true,
      colorScheme: scheme,
      scaffoldBackgroundColor: AppColors.bg,
      fontFamily: 'Segoe UI',
      appBarTheme: const AppBarTheme(
        backgroundColor: AppColors.surface,
        foregroundColor: AppColors.text,
        elevation: 0,
        scrolledUnderElevation: 0.5,
        centerTitle: false,
        titleTextStyle: TextStyle(fontSize: 18, fontWeight: FontWeight.w600, color: AppColors.text),
        shape: Border(bottom: BorderSide(color: AppColors.border)),
      ),
      cardTheme: const CardThemeData(
        color: AppColors.surface,
        elevation: 0,
        margin: EdgeInsets.zero,
        shape: RoundedRectangleBorder(borderRadius: radius, side: BorderSide(color: AppColors.border)),
      ),
      inputDecorationTheme: const InputDecorationTheme(
        filled: true,
        fillColor: AppColors.surface,
        isDense: true,
        contentPadding: EdgeInsets.symmetric(horizontal: 12, vertical: 14),
        border: OutlineInputBorder(borderRadius: radius, borderSide: BorderSide(color: AppColors.border)),
        enabledBorder: OutlineInputBorder(borderRadius: radius, borderSide: BorderSide(color: AppColors.border)),
        focusedBorder: OutlineInputBorder(borderRadius: radius, borderSide: BorderSide(color: AppColors.primary, width: 1.4)),
      ),
      filledButtonTheme: FilledButtonThemeData(
        style: FilledButton.styleFrom(
          backgroundColor: AppColors.primary,
          minimumSize: const Size(0, 44),
          padding: const EdgeInsets.symmetric(horizontal: 18),
          shape: const RoundedRectangleBorder(borderRadius: radius),
          textStyle: const TextStyle(fontWeight: FontWeight.w600),
        ),
      ),
      elevatedButtonTheme: ElevatedButtonThemeData(
        style: ElevatedButton.styleFrom(
          backgroundColor: AppColors.primary,
          foregroundColor: Colors.white,
          elevation: 0,
          minimumSize: const Size(0, 44),
          shape: const RoundedRectangleBorder(borderRadius: radius),
        ),
      ),
      outlinedButtonTheme: OutlinedButtonThemeData(
        style: OutlinedButton.styleFrom(
          foregroundColor: AppColors.text,
          minimumSize: const Size(0, 44),
          side: const BorderSide(color: AppColors.border),
          shape: const RoundedRectangleBorder(borderRadius: radius),
        ),
      ),
      chipTheme: const ChipThemeData(
        side: BorderSide(color: AppColors.border),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.all(Radius.circular(6))),
      ),
      dividerTheme: const DividerThemeData(color: AppColors.border, space: 1),
      navigationBarTheme: NavigationBarThemeData(
        backgroundColor: AppColors.surface,
        indicatorColor: AppColors.primaryLight,
        labelTextStyle: WidgetStateProperty.all(const TextStyle(fontSize: 11.5, fontWeight: FontWeight.w500)),
      ),
      snackBarTheme: const SnackBarThemeData(behavior: SnackBarBehavior.floating),
    );
  }
}

// ============================ ĐỊNH DẠNG ============================
class Fmt {
  static final _money = NumberFormat.decimalPattern('vi_VN');
  static String money(num? v) => v == null ? '—' : '${_money.format(v)} đ';
  static String date(String? iso) {
    if (iso == null || iso.isEmpty) return '—';
    final d = DateTime.tryParse(iso);
    return d == null ? iso : DateFormat('dd/MM/yyyy').format(d);
  }

  static String dateTime(String? iso) {
    if (iso == null || iso.isEmpty) return '—';
    final d = DateTime.tryParse(iso);
    return d == null ? iso : DateFormat('dd/MM/yyyy HH:mm').format(d);
  }

  static String isoDate(DateTime d) => DateFormat('yyyy-MM-dd').format(d);
  static num numOf(dynamic v) => v is num ? v : num.tryParse('$v') ?? 0;
}

// ============================ WIDGET CHUNG ============================

/// Bố cục: rộng >= 1000 coi là desktop/web, >= 640 là máy tính bảng.
class Responsive {
  static bool isDesktop(BuildContext c) => MediaQuery.sizeOf(c).width >= 1000;
  static bool isWide(BuildContext c) => MediaQuery.sizeOf(c).width >= 640;
}

/// Khung nội dung có tiêu đề + nút bên phải.
class SectionCard extends StatelessWidget {
  final String? title;
  final Widget? trailing;
  final Widget child;
  final EdgeInsetsGeometry padding;

  const SectionCard({super.key, this.title, this.trailing, required this.child, this.padding = const EdgeInsets.all(16)});

  @override
  Widget build(BuildContext context) {
    return Card(
      child: Padding(
        padding: padding,
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            if (title != null) ...[
              Row(children: [
                Expanded(child: Text(title!, style: const TextStyle(fontSize: 15, fontWeight: FontWeight.w600, color: AppColors.text))),
                if (trailing != null) trailing!,
              ]),
              const SizedBox(height: 12),
            ],
            child,
          ],
        ),
      ),
    );
  }
}

/// Ô số liệu tổng quan.
class StatTile extends StatelessWidget {
  final String label;
  final String value;
  final String? sub;
  final IconData icon;
  final Color color;
  final VoidCallback? onTap;

  const StatTile({super.key, required this.label, required this.value, required this.icon, this.sub,
      this.color = AppColors.primary, this.onTap});

  @override
  Widget build(BuildContext context) {
    return Card(
      child: InkWell(
        borderRadius: BorderRadius.circular(8),
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.all(14),
          child: Row(children: [
            Container(
              width: 40,
              height: 40,
              decoration: BoxDecoration(color: color.withValues(alpha: 0.1), borderRadius: BorderRadius.circular(8)),
              child: Icon(icon, color: color, size: 22),
            ),
            const SizedBox(width: 12),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(label, style: const TextStyle(fontSize: 12.5, color: AppColors.muted), maxLines: 1, overflow: TextOverflow.ellipsis),
                const SizedBox(height: 2),
                Text(value, style: const TextStyle(fontSize: 19, fontWeight: FontWeight.w700, color: AppColors.text),
                    maxLines: 1, overflow: TextOverflow.ellipsis),
                if (sub != null)
                  Text(sub!, style: const TextStyle(fontSize: 11.5, color: AppColors.muted), maxLines: 1, overflow: TextOverflow.ellipsis),
              ]),
            ),
          ]),
        ),
      ),
    );
  }
}

/// Nhãn trạng thái gọn (nền nhạt + chữ đậm cùng tông).
class StatusBadge extends StatelessWidget {
  final String text;
  final Color color;

  const StatusBadge(this.text, {super.key, this.color = AppColors.info});

  factory StatusBadge.contract(String? displayStatus) {
    switch (displayStatus) {
      case 'ACTIVE':
        return const StatusBadge('Hiệu lực', color: AppColors.success);
      case 'EXPIRING':
        return const StatusBadge('Sắp hết hạn', color: AppColors.warning);
      case 'OVERDUE':
        return const StatusBadge('Quá hạn', color: AppColors.danger);
      case 'EXPIRED':
        return const StatusBadge('Hết hạn', color: AppColors.muted);
      case 'TERMINATED':
        return const StatusBadge('Đã chấm dứt', color: AppColors.muted);
      default:
        return StatusBadge(displayStatus ?? '—', color: AppColors.muted);
    }
  }

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
      decoration: BoxDecoration(
        color: color.withValues(alpha: 0.1),
        borderRadius: BorderRadius.circular(4),
        border: Border.all(color: color.withValues(alpha: 0.25)),
      ),
      child: Text(text, style: TextStyle(color: color, fontSize: 12, fontWeight: FontWeight.w600)),
    );
  }
}

/// Dòng "nhãn: giá trị" trong trang chi tiết.
class InfoRow extends StatelessWidget {
  final String label;
  final String value;
  final Widget? valueWidget;

  const InfoRow(this.label, this.value, {super.key, this.valueWidget});

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 6),
      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        SizedBox(width: 150, child: Text(label, style: const TextStyle(color: AppColors.muted, fontSize: 13.5))),
        Expanded(
          child: valueWidget ??
              Text(value, style: const TextStyle(color: AppColors.text, fontSize: 13.5, fontWeight: FontWeight.w500)),
        ),
      ]),
    );
  }
}

class EmptyState extends StatelessWidget {
  final IconData icon;
  final String message;
  final Widget? action;

  const EmptyState({super.key, required this.icon, required this.message, this.action});

  @override
  Widget build(BuildContext context) {
    return Center(
      child: Padding(
        padding: const EdgeInsets.all(32),
        child: Column(mainAxisSize: MainAxisSize.min, children: [
          Icon(icon, size: 44, color: AppColors.muted.withValues(alpha: 0.6)),
          const SizedBox(height: 12),
          Text(message, textAlign: TextAlign.center, style: const TextStyle(color: AppColors.muted)),
          if (action != null) ...[const SizedBox(height: 16), action!],
        ]),
      ),
    );
  }
}

class ErrorState extends StatelessWidget {
  final String message;
  final VoidCallback onRetry;

  const ErrorState({super.key, required this.message, required this.onRetry});

  @override
  Widget build(BuildContext context) {
    return EmptyState(
      icon: Icons.error_outline,
      message: message,
      action: OutlinedButton.icon(onPressed: onRetry, icon: const Icon(Icons.refresh, size: 18), label: const Text('Thử lại')),
    );
  }
}

class AppToast {
  static void show(BuildContext context, String msg, {bool error = false}) {
    ScaffoldMessenger.of(context)
      ..hideCurrentSnackBar()
      ..showSnackBar(SnackBar(
        content: Text(msg),
        backgroundColor: error ? AppColors.danger : AppColors.text,
        duration: Duration(seconds: error ? 5 : 3),
        width: Responsive.isDesktop(context) ? 480 : null,
      ));
  }
}

/// Hộp xác nhận chuẩn. [danger] = nút chính màu đỏ.
Future<bool> confirmDialog(BuildContext context, {required String title, required String message,
    String okText = 'Xác nhận', bool danger = false}) async {
  final r = await showDialog<bool>(
    context: context,
    builder: (c) => AlertDialog(
      title: Text(title, style: const TextStyle(fontSize: 17, fontWeight: FontWeight.w600)),
      content: ConstrainedBox(constraints: const BoxConstraints(maxWidth: 440), child: Text(message)),
      actions: [
        TextButton(onPressed: () => Navigator.pop(c, false), child: const Text('Hủy')),
        FilledButton(
          style: danger ? FilledButton.styleFrom(backgroundColor: AppColors.danger) : null,
          onPressed: () => Navigator.pop(c, true),
          child: Text(okText),
        ),
      ],
    ),
  );
  return r == true;
}

/// Lưới tự xếp cột theo bề rộng (ô số liệu, thẻ…).
class ResponsiveGrid extends StatelessWidget {
  final List<Widget> children;
  final double minItemWidth;
  final double spacing;

  const ResponsiveGrid({super.key, required this.children, this.minItemWidth = 220, this.spacing = 12});

  @override
  Widget build(BuildContext context) {
    return LayoutBuilder(builder: (context, c) {
      final cols = (c.maxWidth / minItemWidth).floor().clamp(1, 6);
      final w = (c.maxWidth - spacing * (cols - 1)) / cols;
      return Wrap(
        spacing: spacing,
        runSpacing: spacing,
        children: [for (final ch in children) SizedBox(width: w, child: ch)],
      );
    });
  }
}

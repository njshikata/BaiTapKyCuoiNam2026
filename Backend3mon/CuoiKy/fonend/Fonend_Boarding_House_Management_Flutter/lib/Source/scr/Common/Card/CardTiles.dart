// Đường dẫn: lib/Source/scr/Common/Card/CardTiles.dart
// Dòng nhật ký quẹt thẻ, dòng giao dịch ví, phân loại lỗi OTP/PIN – dùng trên màn "Thẻ của tôi" của người thuê.
// (Phần quản trị thẻ của chủ trọ đã chuyển sang ứng dụng máy tính QuanTriQLPT.)

import 'package:flutter/material.dart';
import 'package:qlpt_frontend/Source/api/SmartCard/SmartCardDTO.dart';

import 'CardDialogs.dart';

/// Lỗi OTP/PIN có thể nhập lại với CÙNG mã (sai mã, sai PIN còn lượt) – trả false nếu phải gửi mã mới.
bool walletErrorRetryable(Object e) {
  if (e is! CardApiException) return false;
  final m = e.message.toLowerCase();
  const fatal = ['hết hạn', 'bị hủy', 'không tồn tại', 'bị khóa', 'không khớp với giao dịch'];
  if (fatal.any(m.contains)) return false;
  if (e.pinTriesRemaining != null) return e.pinTriesRemaining! > 0;
  return e.statusCode == 400 && (m.contains('sai mã') || m.contains('pin'));
}


/// Dòng nhật ký quẹt thẻ (dùng chung chủ trọ + người thuê).
class CardLogTile extends StatelessWidget {
  final CardLogItem log;

  const CardLogTile({super.key, required this.log});

  @override
  Widget build(BuildContext context) => ListTile(
        dense: true,
        leading: Icon(log.granted ? Icons.check_circle : Icons.cancel, color: log.granted ? Colors.green : Colors.redAccent),
        title: Text(log.actionLabel),
        subtitle: Text([
          CardDialogs.dateTime(log.createdAt),
          if (log.deviceId != null) log.deviceId!,
          if (!log.granted && log.reason != null) log.reason!,
          if (log.note != null) log.note!,
        ].join(' • ')),
      );
}

/// Dòng giao dịch ví (dùng chung chủ trọ + người thuê).
class CardTransactionTile extends StatelessWidget {
  final CardTransactionItem tx;

  const CardTransactionTile({super.key, required this.tx});

  @override
  Widget build(BuildContext context) => ListTile(
        dense: true,
        leading: Icon(tx.isCredit ? Icons.arrow_downward : Icons.arrow_upward, color: tx.isCredit ? Colors.green : Colors.orange),
        title: Text('${tx.isCredit ? '+' : '-'}${CardDialogs.vnd(tx.amount)}  •  Số dư ${CardDialogs.vnd(tx.balanceAfter)}'),
        subtitle: Text('${CardDialogs.dateTime(tx.createdAt)}${tx.description == null ? '' : ' • ${tx.description}'}'),
        trailing: Icon(tx.macValid ? Icons.verified_user : Icons.gpp_bad, size: 18, color: tx.macValid ? Colors.green : Colors.red),
      );
}

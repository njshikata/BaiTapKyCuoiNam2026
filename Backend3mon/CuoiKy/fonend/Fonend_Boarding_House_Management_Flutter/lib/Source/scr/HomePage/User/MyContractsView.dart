// Đường dẫn: lib/Source/scr/HomePage/User/MyContractsView.dart
//
// NGƯỜI THUÊ – "Hợp đồng của tôi": thời hạn, giá, cọc, điều khoản, mã băm SHA-256 để đối chiếu.

import 'package:flutter/material.dart';
import 'package:qlpt_frontend/Source/api/Contract/ContractAPI.dart';
import 'package:qlpt_frontend/Source/ui/AppTheme.dart';

class MyContractsView extends StatefulWidget {
  const MyContractsView({super.key});

  @override
  State<MyContractsView> createState() => _MyContractsViewState();
}

class _MyContractsViewState extends State<MyContractsView> {
  List<Json>? _items;
  String? _error;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _error = null);
    try {
      final r = await ContractAPI.mine();
      if (mounted) setState(() => _items = r);
    } catch (e) {
      if (mounted) setState(() => _error = e.toString());
    }
  }

  @override
  Widget build(BuildContext context) {
    if (_error != null && _items == null) return ErrorState(message: _error!, onRetry: _load);
    if (_items == null) return const Center(child: CircularProgressIndicator());
    if (_items!.isEmpty) return const EmptyState(icon: Icons.description_outlined, message: 'Bạn chưa có hợp đồng thuê nào');
    return RefreshIndicator(
      onRefresh: _load,
      child: ListView(padding: const EdgeInsets.all(16), children: [
        for (final d in _items!) ...[_card(d), const SizedBox(height: 12)],
      ]),
    );
  }

  Widget _card(Json d) {
    final s = (d['summary'] as Map).cast<String, dynamic>();
    return Center(
      child: ConstrainedBox(
        constraints: const BoxConstraints(maxWidth: 760),
        child: SectionCard(
          title: 'Hợp đồng ${s['contractCode'] ?? ''}',
          trailing: StatusBadge.contract(s['displayStatus'] as String?),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            InfoRow('Phòng', 'Phòng ${s['roomNumber']} · ${s['propertyName'] ?? ''}'),
            InfoRow('Thời hạn', '${Fmt.date(s['startDate'])} → ${s['endDate'] == null ? 'không thời hạn' : Fmt.date(s['endDate'])}'),
            if (s['daysRemaining'] != null && s['status'] == 'ACTIVE')
              InfoRow('Còn lại', Fmt.numOf(s['daysRemaining']) >= 0 ? '${s['daysRemaining']} ngày' : 'Quá hạn ${-Fmt.numOf(s['daysRemaining'])} ngày'),
            InfoRow('Giá thuê', '${Fmt.money(Fmt.numOf(s['monthlyRent']))} / tháng'),
            InfoRow('Tiền cọc', Fmt.money(Fmt.numOf(s['depositAmount']))),
            InfoRow('Ngày đóng tiền', d['paymentDay'] == null ? '—' : 'Ngày ${d['paymentDay']} hằng tháng'),
            InfoRow('Công nợ', Fmt.money(Fmt.numOf(s['outstandingDebt']))),
            if (d['terminatedAt'] != null)
              InfoRow('Kết thúc', '${Fmt.dateTime(d['terminatedAt'] as String?)} · hoàn cọc ${Fmt.money(Fmt.numOf(d['depositRefund']))}'),
            const SizedBox(height: 8),
            ExpansionTile(
              tilePadding: EdgeInsets.zero,
              title: const Text('Điều khoản hợp đồng', style: TextStyle(fontWeight: FontWeight.w600)),
              children: [
                Align(alignment: Alignment.centerLeft, child: SelectableText('${d['terms'] ?? ''}', style: const TextStyle(height: 1.5))),
                const SizedBox(height: 10),
              ],
            ),
            Row(children: [
              Icon(d['hashValid'] == true ? Icons.verified_outlined : Icons.gpp_bad_outlined, size: 18,
                  color: d['hashValid'] == true ? AppColors.success : AppColors.danger),
              const SizedBox(width: 6),
              Expanded(
                child: SelectableText('SHA-256: ${d['contentHash'] ?? '—'}',
                    style: const TextStyle(fontFamily: 'Consolas', fontSize: 11.5, color: AppColors.muted)),
              ),
            ]),
          ]),
        ),
      ),
    );
  }
}

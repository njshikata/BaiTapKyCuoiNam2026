// Đường dẫn: lib/Source/scr/Login/CardQuetScreen.dart

import 'dart:async';
import 'dart:typed_data';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:intl/intl.dart';
import 'package:qlpt_frontend/Source/api/Card_quet/Card_Quet_DTO.dart';
import 'package:qlpt_frontend/Source/api/Card_quet/Card_quetAPI.dart';

class CardQuetScreen extends StatefulWidget {
  const CardQuetScreen({super.key});

  @override
  State<CardQuetScreen> createState() => _CardQuetScreenState();
}

class _CardQuetScreenState extends State<CardQuetScreen> {
  final _moneyFmt = NumberFormat.currency(locale: 'vi_VN', symbol: 'đ');
  // Chip lưu tiền theo đơn vị 1.000đ (như app người thuê và máy quẹt C#). Trước đây cây hiện thẳng số đơn vị
  // thành "15.000 đ" trong khi app người thuê hiện "15.000.000đ" cho cùng một thẻ.
  String _tien(int donVi) => _moneyFmt.format(donVi * 1000);
  final TextEditingController _pinCtrl = TextEditingController();

  bool _loading = false;
  bool _obscurePin = true;
  String? _error;

  Timer? _pollTimer;
  bool _polling = false;

  // Phiên trạm tự kết thúc khi RÚT THẺ hoặc BỎ ĐI (không thao tác 60 giây). Trước đây phiên (họ tên, ảnh, số dư,
  // PIN đã nhập) giữ nguyên tới khi bấm "Hoàn tất / Rút thẻ": người kế tiếp mở tủ / mượn đồ bằng PIN của người trước.
  static const Duration _hanRanh = Duration(seconds: 60);
  Timer? _idleTimer;
  Timer? _presenceTimer;
  bool _dangKiemThe = false;
  int _lastTapId = 0;

  KioskScanResult? _scanned;
  KioskChipInfo? _chipInfo;
  String _verifiedPin = '';
  int _balance = 0;

  @override
  void initState() {
    super.initState();
    _pinCtrl.addListener(_conHoatDong); // gõ PIN bằng bàn phím hệ thống cũng là đang thao tác
    _startListeningReader();
  }

  @override
  void dispose() {
    _pollTimer?.cancel();
    _idleTimer?.cancel();
    _presenceTimer?.cancel();
    _pinCtrl.dispose();
    super.dispose();
  }

  /// Tự động lắng nghe tín hiệu quẹt thẻ từ đầu đọc Java Card qua Spring Boot.
  void _startListeningReader() {
    _pollTimer?.cancel();
    _pollOnce();
    _pollTimer = Timer.periodic(const Duration(milliseconds: 1200), (_) => _pollOnce());
  }

  bool _dangQuet = false;

  /// Đọc thẳng thẻ đang cắm trên đầu đọc (qua server). Trước đây trạm CHỈ chờ lượt quẹt do phần mềm
  /// Java Card riêng gửi lên (/api/card-gateway/tap) – máy quẹt MayQuetThe không gửi, nên trạm chờ mãi.
  Future<void> _quetThuCong() async {
    if (_dangQuet || _scanned != null) return;
    setState(() => _dangQuet = true);
    try {
      final card = await CardQuetAPI.scan();
      if (!mounted) return;
      _pollTimer?.cancel();
      HapticFeedback.mediumImpact();
      setState(() {
        _scanned = card;
        _chipInfo = null;
        _verifiedPin = '';
        _error = null;
        _pinCtrl.clear();
      });
      _batDauPhien();
    } catch (e) {
      _toast(e.toString().replaceFirst('Exception: ', ''), error: true);
    } finally {
      if (mounted) setState(() => _dangQuet = false);
    }
  }

  Future<void> _pollOnce() async {
    if (_polling || _scanned != null || !mounted) return;
    _polling = true;
    try {
      final res = await CardQuetAPI.poll(afterTapId: _lastTapId);
      if (!mounted) return;

      // Server khởi động lại thì bộ đếm lượt quẹt bắt đầu lại từ đầu: hạ mốc theo server,
      // nếu không trạm bỏ qua mọi lượt quẹt cho tới khi bộ đếm mới vượt mốc cũ.
      if (!res.hasTap && res.tapId < _lastTapId) _lastTapId = res.tapId;

      if (res.hasTap && res.card != null) {
        _lastTapId = res.tapId;
        _pollTimer?.cancel();
        HapticFeedback.mediumImpact();
        setState(() {
          _scanned = res.card;
          _chipInfo = null;
          _verifiedPin = '';
          _error = null;
          _pinCtrl.clear();
        });
        _batDauPhien();
      }
    } catch (_) {
      // Bỏ qua lỗi mạng tạm thời giữa các nhịp poll
    } finally {
      _polling = false;
    }
  }

  void _batDauPhien() {
    _conHoatDong();
    _presenceTimer?.cancel();
    _presenceTimer = Timer.periodic(const Duration(seconds: 3), (_) => _kiemTheConTrenDauDoc());
  }

  /// Có thao tác trên màn hình => tính lại hạn rảnh.
  void _conHoatDong() {
    if (_scanned == null) return;
    _idleTimer?.cancel();
    _idleTimer = Timer(_hanRanh, () {
      if (!mounted || _scanned == null) return;
      if (_loading) { _conHoatDong(); return; } // đang giao dịch dở: chờ xong
      _ketThucPhien('Hết phiên do không thao tác – vui lòng quẹt lại thẻ');
    });
  }

  /// Thẻ đã rút (hoặc đổi thẻ khác) => kết thúc phiên. Lỗi mạng (mã 0) không kết thúc phiên.
  Future<void> _kiemTheConTrenDauDoc() async {
    final dangCo = _scanned;
    if (dangCo == null || _loading || _dangKiemThe || !mounted) return;
    _dangKiemThe = true;
    try {
      final now = await CardQuetAPI.scan();
      if (!mounted || _scanned == null) return;
      if (now.cardUid.toUpperCase() != dangCo.cardUid.toUpperCase()) {
        _ketThucPhien('Đã đổi thẻ trên đầu đọc – phiên trước đã kết thúc');
      }
    } on CardApiException catch (e) {
      if (mounted && _scanned != null && e.statusCode >= 400 && e.statusCode < 500) {
        _ketThucPhien('Thẻ đã được rút – phiên đã kết thúc');
      }
    } catch (_) {
      // lỗi khác: thử lại nhịp sau
    } finally {
      _dangKiemThe = false;
    }
  }

  void _ketThucPhien(String thongBao) {
    if (!mounted) return;
    Navigator.of(context).popUntil((r) => r is! PopupRoute); // đóng hộp thoại đang mở của phiên cũ
    _resetSession();
    _toast(thongBao);
  }

  void _toast(String msg, {bool error = false}) {
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(msg),
        backgroundColor: error ? Colors.red.shade700 : Colors.green.shade700,
        behavior: SnackBarBehavior.floating,
      ),
    );
  }

  /// Xác thực PIN & đọc dữ liệu giải mã AES trên chip.
  Future<void> _onVerifyPin() async {
    final pin = _pinCtrl.text.trim();
    if (pin.length < 4 || pin.length > 8) {
      setState(() => _error = 'Mã PIN phải gồm 4 đến 8 chữ số');
      return;
    }
    setState(() {
      _loading = true;
      _error = null;
    });
    try {
      final info = await CardQuetAPI.readChip(_scanned!.cardUid, pin);
      if (!mounted) return;
      setState(() {
        _verifiedPin = pin;
        _chipInfo = info;
        _balance = info.balance;
      });
    } catch (e) {
      if (!mounted) return;
      setState(() => _error = e.toString().replaceFirst('Exception: ', ''));
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  /// Mượn / trả: chọn trong danh mục của khu trọ (trước đây gõ chữ tự do, để trống vẫn "ghi nhận mượn").
  Future<void> _onItemAction({required bool borrow}) async {
    setState(() => _loading = true);
    Map<String, dynamic> data;
    try {
      data = await CardQuetAPI.items(_scanned!.cardUid);
    } catch (e) {
      _toast(e.toString().replaceFirst('Exception: ', ''), error: true);
      if (mounted) setState(() => _loading = false);
      return;
    }
    if (mounted) setState(() => _loading = false);
    final list = List<Map<String, dynamic>>.from(
        ((borrow ? data['items'] : data['borrowed']) as List? ?? const []).map((e) => Map<String, dynamic>.from(e as Map)));
    if (list.isEmpty) {
      _toast(borrow ? 'Khu trọ chưa có vật dụng cho mượn' : 'Thẻ này không mượn món đồ nào', error: true);
      return;
    }
    if (!mounted) return;
    final chon = await showDialog<Map<String, dynamic>>(
      context: context,
      builder: (ctx) => SimpleDialog(
        title: Text(borrow ? 'Chọn vật dụng muốn mượn' : 'Chọn đồ muốn trả'),
        children: list.map((it) {
          final con = borrow ? (it['available'] as num? ?? 0).toInt() : 1;
          return SimpleDialogOption(
            onPressed: con > 0 ? () => Navigator.pop(ctx, it) : null,
            child: Row(children: [
              Expanded(child: Text('${borrow ? it['name'] : it['itemName']}',
                  style: TextStyle(fontSize: 16, color: con > 0 ? null : Colors.grey))),
              Text(borrow ? (con > 0 ? 'còn $con' : 'hết') : '${it['borrowedAt'] ?? ''}',
                  style: TextStyle(color: con > 0 ? Colors.green : Colors.grey)),
            ]),
          );
        }).toList(),
      ),
    );
    if (chon == null) return;
    setState(() => _loading = true);
    try {
      final res = borrow
          ? await CardQuetAPI.borrowItem(cardUid: _scanned!.cardUid, pin: _verifiedPin, itemId: (chon['itemId'] as num).toInt())
          : await CardQuetAPI.returnItem(cardUid: _scanned!.cardUid, pin: _verifiedPin, loanId: (chon['loanId'] as num).toInt());
      _toast('${res['message'] ?? ''}', error: res['granted'] != true);
    } catch (e) {
      _toast(e.toString().replaceFirst('Exception: ', ''), error: true);
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  /// Xác thực RSA mở cổng / tủ đồ.
  Future<void> _onDoorAction(String action, String title) async {
    setState(() => _loading = true);
    try {
      final res = await CardQuetAPI.access(
        cardUid: _scanned!.cardUid,
        pin: _verifiedPin,
        action: action,
      );
      _toast(res.message, error: !res.granted);
    } catch (e) {
      _toast(e.toString().replaceFirst('Exception: ', ''), error: true);
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  /// Thanh toán dịch vụ bằng ví trên thẻ (OTP + PIN + MAC).
  static const int _gioiHanGiaoDich = 30000; // = CardOtpService.MAX_AMOUNT phía server (đơn vị 1.000đ = 30 triệu)

  Future<void> _onOpenPaymentDialog() async {
    final amountCtrl = TextEditingController(text: '50000');
    final descCtrl = TextEditingController(text: 'Thanh toán giặt sấy');
    String? loi;

    // Kiểm tra ngay trong hộp thoại (trước đây đóng hộp thoại rồi mới báo lỗi; không chặn vượt số dư / quá 30.000đ
    // nên vẫn gửi OTP về điện thoại người thuê cho một giao dịch chắc chắn thất bại).
    String? kiemTra() {
      final t = amountCtrl.text.trim();
      final vnd = int.tryParse(t);
      if (t.isEmpty) return 'Nhập số tiền';
      if (vnd == null || vnd <= 0) return 'Số tiền phải là số nguyên dương';
      if (vnd % 1000 != 0) return 'Số tiền phải tròn nghìn (VD 50000)';
      final v = vnd ~/ 1000;
      if (v > _gioiHanGiaoDich) return 'Tối đa ${_tien(_gioiHanGiaoDich)} mỗi giao dịch';
      if (v > _balance) return 'Số dư không đủ (còn ${_tien(_balance)})';
      if (descCtrl.text.trim().isEmpty) return 'Nhập nội dung dịch vụ';
      return null;
    }

    final confirmed = await showDialog<bool>(
      context: context,
      builder: (ctx) => StatefulBuilder(builder: (ctx, setD) => AlertDialog(
        title: const Text('Thanh Toán Dịch Vụ Bằng Thẻ'),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text('Số dư hiện tại: ${_tien(_balance)}',
                style: const TextStyle(fontWeight: FontWeight.bold, color: Colors.green)),
            const SizedBox(height: 12),
            TextField(
              controller: amountCtrl,
              keyboardType: TextInputType.number,
              inputFormatters: [FilteringTextInputFormatter.digitsOnly, LengthLimitingTextInputFormatter(8)],
              onChanged: (_) => setD(() => loi = null),
              decoration: InputDecoration(
                labelText: 'Số tiền cần thanh toán (tròn nghìn)',
                suffixText: 'đ',
                errorText: loi,
                border: const OutlineInputBorder(),
              ),
            ),
            const SizedBox(height: 10),
            Wrap(
              spacing: 6,
              children: [20000, 50000, 100000, 200000].map((v) {
                return ActionChip(
                  label: Text(_moneyFmt.format(v)),
                  onPressed: () => setD(() { amountCtrl.text = v.toString(); loi = null; }),
                );
              }).toList(),
            ),
            const SizedBox(height: 10),
            TextField(
              controller: descCtrl,
              maxLength: 100,
              decoration: const InputDecoration(
                labelText: 'Nội dung dịch vụ',
                border: OutlineInputBorder(),
              ),
            ),
          ],
        ),
        actions: [
          TextButton(onPressed: () => Navigator.pop(ctx, false), child: const Text('Hủy')),
          ElevatedButton(
            onPressed: () {
              final e = kiemTra();
              if (e != null) { setD(() => loi = e); return; }
              Navigator.pop(ctx, true);
            },
            child: const Text('Gửi mã OTP'),
          ),
        ],
      )),
    );

    if (confirmed != true || !mounted) return;
    final amount = int.parse(amountCtrl.text.trim()) ~/ 1000; // gửi server/chip theo đơn vị 1.000đ

    setState(() => _loading = true);
    WalletOtpTicket ticket;
    try {
      ticket = await CardQuetAPI.requestWalletOtp(cardUid: _scanned!.cardUid, amount: amount);
    } catch (e) {
      if (mounted) {
        setState(() => _loading = false);
        _toast(e.toString().replaceFirst('Exception: ', ''), error: true);
      }
      return;
    }
    if (!mounted) return;
    setState(() => _loading = false);

    final otpCtrl = TextEditingController();
    final pinLaiCtrl = TextEditingController();
    String? loiOtp;
    String? loiPin;
    // Thanh toán LUÔN nhập lại PIN (kể cả khi người thuê tắt OTP) – trước đây trạm trừ tiền bằng PIN đã nhập lúc đọc
    // thẻ, nên ai đứng vào phiên chưa kết thúc cũng thanh toán được mà không cần PIN.
    final payOk = await showDialog<bool>(
      context: context,
      barrierDismissible: false,
      builder: (ctx) => StatefulBuilder(builder: (ctx, setD) => AlertDialog(
        title: Text(ticket.otpRequired ? 'Nhập Mã OTP Và PIN' : 'Nhập Lại PIN Để Thanh Toán'),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text(ticket.otpRequired
                    ? (ticket.message ?? 'Mã 6 số đã gửi về app người thuê.')
                    : 'Thanh toán ${_tien(amount)} – nhập lại PIN thẻ để xác nhận.',
                style: const TextStyle(fontSize: 13)),
            const SizedBox(height: 12),
            if (ticket.otpRequired) ...[
              TextField(
                controller: otpCtrl,
                keyboardType: TextInputType.number,
                maxLength: 6,
                inputFormatters: [FilteringTextInputFormatter.digitsOnly],
                onChanged: (_) => setD(() => loiOtp = null),
                textAlign: TextAlign.center,
                style: const TextStyle(fontSize: 24, fontWeight: FontWeight.bold, letterSpacing: 6),
                decoration: InputDecoration(
                  labelText: 'Mã OTP',
                  hintText: '000000',
                  counterText: '',
                  errorText: loiOtp,
                  border: const OutlineInputBorder(),
                ),
              ),
              const SizedBox(height: 10),
            ],
            TextField(
              controller: pinLaiCtrl,
              keyboardType: TextInputType.number,
              obscureText: true,
              maxLength: 8,
              inputFormatters: [FilteringTextInputFormatter.digitsOnly],
              onChanged: (_) => setD(() => loiPin = null),
              textAlign: TextAlign.center,
              decoration: InputDecoration(
                labelText: 'PIN thẻ',
                counterText: '',
                errorText: loiPin,
                border: const OutlineInputBorder(),
              ),
            ),
          ],
        ),
        actions: [
          TextButton(onPressed: () => Navigator.pop(ctx, false), child: const Text('Hủy')),
          ElevatedButton(
            onPressed: () {
              if (ticket.otpRequired && !RegExp(r'^\d{6}$').hasMatch(otpCtrl.text.trim())) {
                setD(() => loiOtp = 'Mã xác nhận gồm 6 chữ số');
                return;
              }
              if (!RegExp(r'^\d{4,8}$').hasMatch(pinLaiCtrl.text.trim())) {
                setD(() => loiPin = 'PIN gồm 4 đến 8 chữ số');
                return;
              }
              Navigator.pop(ctx, true);
            },
            child: const Text('Xác nhận thanh toán'),
          ),
        ],
      )),
    );

    if (payOk != true || !mounted) return;
    setState(() => _loading = true);
    try {
      final result = await CardQuetAPI.executeWallet(
        cardUid: _scanned!.cardUid,
        amount: amount,
        requestId: ticket.requestId,
        otp: ticket.otpRequired ? otpCtrl.text.trim() : '',
        pin: pinLaiCtrl.text.trim(),
        description: descCtrl.text.trim(),
      );
      if (!mounted) return;
      setState(() => _balance = result.balance);
      _toast(
        result.macValid
            ? 'Thanh toán thành công! Số dư mới: ${_tien(result.balance)}'
            : 'Cảnh báo: Chữ ký biên lai từ chip không hợp lệ!',
        error: !result.macValid,
      );
    } catch (e) {
      _toast(e.toString().replaceFirst('Exception: ', ''), error: true);
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  void _resetSession() {
    _idleTimer?.cancel();
    _presenceTimer?.cancel();
    setState(() {
      _scanned = null;
      _chipInfo = null;
      _verifiedPin = '';
      _balance = 0;
      _error = null;
      _pinCtrl.clear();
    });
    _startListeningReader();
  }

  @override
  Widget build(BuildContext context) =>
      Listener(onPointerDown: (_) => _conHoatDong(), child: _manHinh(context));

  Widget _manHinh(BuildContext context) {
    return Scaffold(
      backgroundColor: const Color(0xFF0F172A),
      appBar: AppBar(
        backgroundColor: const Color(0xFF1E293B),
        foregroundColor: Colors.white,
        // titleTextStyle của theme (chữ tối) đè foregroundColor -> tiêu đề gần như vô hình trên nền tối
        titleTextStyle: const TextStyle(fontSize: 18, fontWeight: FontWeight.w600, color: Colors.white),
        title: const Text('TRẠM HIỂN THỊ & XÁC NHẬN THẺ'),
        actions: [
          if (_scanned != null)
            TextButton.icon(
              onPressed: _resetSession,
              icon: const Icon(Icons.eject, color: Colors.orangeAccent),
              label: const Text('Hoàn tất / Rút thẻ', style: TextStyle(color: Colors.orangeAccent)),
            ),
        ],
      ),
      body: Center(
        child: ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: 480),
          child: SingleChildScrollView(
            padding: const EdgeInsets.all(20),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                if (_error != null)
                  Container(
                    margin: const EdgeInsets.only(bottom: 16),
                    padding: const EdgeInsets.all(14),
                    decoration: BoxDecoration(
                      color: Colors.red.withOpacity(0.15),
                      border: Border.all(color: Colors.redAccent),
                      borderRadius: BorderRadius.circular(12),
                    ),
                    child: Row(
                      children: [
                        const Icon(Icons.error_outline, color: Colors.redAccent),
                        const SizedBox(width: 10),
                        Expanded(
                          child: Text(_error!, style: const TextStyle(color: Colors.redAccent)),
                        ),
                      ],
                    ),
                  ),
                if (_scanned == null) _buildWaitingReaderStep(),
                if (_scanned != null && _chipInfo == null) _buildPinInputStep(),
                if (_chipInfo != null) _buildVerifiedDashboard(),
              ],
            ),
          ),
        ),
      ),
    );
  }

  // Màn hình 1: Tự động lắng nghe đầu đọc Java Card
  Widget _buildWaitingReaderStep() {
    return Card(
      color: const Color(0xFF1E293B),
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(20)),
      child: Padding(
        padding: const EdgeInsets.all(32),
        child: Column(
          children: [
            Container(
              padding: const EdgeInsets.all(22),
              decoration: BoxDecoration(
                color: Colors.green.withOpacity(0.15),
                shape: BoxShape.circle,
              ),
              child: const Icon(Icons.contactless_rounded, size: 80, color: Colors.greenAccent),
            ),
            const SizedBox(height: 20),
            const Text(
              'ĐANG CHỜ QUẸT THẺ...',
              style: TextStyle(color: Colors.white, fontSize: 20, fontWeight: FontWeight.bold),
            ),
            const SizedBox(height: 10),
            const Text(
              'Cắm thẻ vào đầu đọc rồi bấm "Quét thẻ đang cắm".\nThẻ quẹt từ phần mềm đầu đọc Java Card cũng tự hiện ở đây.',
              textAlign: TextAlign.center,
              style: TextStyle(color: Colors.white70, fontSize: 13, height: 1.5),
            ),
            const SizedBox(height: 24),
            FilledButton.icon(
              style: FilledButton.styleFrom(
                backgroundColor: Colors.greenAccent.shade400,
                foregroundColor: const Color(0xFF0F172A),
                padding: const EdgeInsets.symmetric(horizontal: 22, vertical: 14),
              ),
              onPressed: _dangQuet ? null : _quetThuCong,
              icon: _dangQuet
                  ? const SizedBox(width: 18, height: 18, child: CircularProgressIndicator(strokeWidth: 2))
                  : const Icon(Icons.nfc_rounded),
              label: const Text('Quét thẻ đang cắm', style: TextStyle(fontWeight: FontWeight.bold)),
            ),
          ],
        ),
      ),
    );
  }

  // Màn hình 2: Nhập mã PIN xác nhận với Spring Boot
  Widget _buildPinInputStep() {
    final s = _scanned!;
    return Card(
      color: const Color(0xFF1E293B),
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(20)),
      child: Padding(
        padding: const EdgeInsets.all(24),
        child: Column(
          children: [
            Container(
              padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 4),
              decoration: BoxDecoration(
                color: s.usable ? Colors.green.withOpacity(0.2) : Colors.red.withOpacity(0.2),
                borderRadius: BorderRadius.circular(20),
              ),
              child: Text(
                'ĐÃ NHẬN THẺ • UID: ${s.cardUid}',
                style: TextStyle(
                  color: s.usable ? Colors.greenAccent : Colors.redAccent,
                  fontWeight: FontWeight.bold,
                  fontSize: 12,
                ),
              ),
            ),
            const SizedBox(height: 12),
            Text(
              s.holderName ?? 'Thẻ cư dân',
              style: const TextStyle(color: Colors.white, fontSize: 20, fontWeight: FontWeight.bold),
            ),
            Text(
              s.roomNumber != null ? 'Phòng ${s.roomNumber}' : 'Thông tin chủ thẻ mã hóa trong chip – nhập PIN để giải mã',
              textAlign: TextAlign.center,
              style: const TextStyle(color: Colors.white70, fontSize: 14),
            ),
            if (!s.usable && s.denyReason != null) ...[
              const SizedBox(height: 12),
              Text(
                '⚠️ ${s.denyReason}',
                textAlign: TextAlign.center,
                style: const TextStyle(color: Colors.orangeAccent, fontWeight: FontWeight.bold),
              ),
            ],
            const SizedBox(height: 20),
            if (s.isUnregistered)
              SizedBox(
                width: double.infinity,
                height: 48,
                child: OutlinedButton(
                  style: OutlinedButton.styleFrom(
                    foregroundColor: Colors.orangeAccent,
                    side: const BorderSide(color: Colors.orangeAccent),
                    shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14)),
                  ),
                  onPressed: _resetSession,
                  child: const Text('CHỜ THẺ KHÁC', style: TextStyle(fontWeight: FontWeight.bold)),
                ),
              )
            else ...[
              TextField(
                controller: _pinCtrl,
                autofocus: true,
                obscureText: _obscurePin,
                keyboardType: TextInputType.number,
                maxLength: 8,
                textAlign: TextAlign.center,
                style: const TextStyle(color: Colors.white, fontSize: 24, letterSpacing: 8),
                decoration: InputDecoration(
                  hintText: 'NHẬP PIN THẺ',
                  hintStyle: const TextStyle(color: Colors.white38, fontSize: 15, letterSpacing: 2),
                  counterText: '',
                  filled: true,
                  fillColor: const Color(0xFF0F172A),
                  suffixIcon: IconButton(
                    icon: Icon(_obscurePin ? Icons.visibility_off : Icons.visibility, color: Colors.white54),
                    onPressed: () => setState(() => _obscurePin = !_obscurePin),
                  ),
                  border: OutlineInputBorder(borderRadius: BorderRadius.circular(14)),
                ),
                onSubmitted: (_) => _onVerifyPin(),
              ),
              const SizedBox(height: 16),
              SizedBox(
                width: double.infinity,
                height: 50,
                child: ElevatedButton(
                  style: ElevatedButton.styleFrom(
                    backgroundColor: Colors.green,
                    foregroundColor: Colors.white,
                    shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14)),
                  ),
                  onPressed: _loading ? null : _onVerifyPin,
                  child: _loading
                      ? const SizedBox(
                    width: 22,
                    height: 22,
                    child: CircularProgressIndicator(color: Colors.white, strokeWidth: 2.5),
                  )
                      : const Text(
                    'XÁC NHẬN PIN & HIỂN THỊ THÔNG TIN',
                    style: TextStyle(fontSize: 14, fontWeight: FontWeight.bold),
                  ),
                ),
              ),
            ],
          ],
        ),
      ),
    );
  }

  // Màn hình 3: Hiển thị thông tin giải mã từ chip + Bảng điều khiển thao tác
  /// "2027-12-27" -> "27/12/2027" cho khớp định dạng ngày trên chip.
  static String _ngayVN(Object? v) {
    final d = v == null ? null : DateTime.tryParse(v.toString());
    if (d == null) return v?.toString() ?? '---';
    return '${d.day.toString().padLeft(2, '0')}/${d.month.toString().padLeft(2, '0')}/${d.year}';
  }

  Widget _buildVerifiedDashboard() {
    final info = _chipInfo!;
    final Uint8List? photo = info.photoBytes;
    final parts = info.chipInfoParts;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Container(
          padding: const EdgeInsets.all(20),
          decoration: BoxDecoration(
            gradient: const LinearGradient(
              colors: [Color(0xFF1D4ED8), Color(0xFF0F172A)],
              begin: Alignment.topLeft,
              end: Alignment.bottomRight,
            ),
            borderRadius: BorderRadius.circular(20),
            border: Border.all(color: Colors.greenAccent, width: 1.5),
          ),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                children: [
                  ClipRRect(
                    borderRadius: BorderRadius.circular(12),
                    child: Container(
                      width: 72,
                      height: 88,
                      color: Colors.white12,
                      child: photo != null
                          ? Image.memory(photo, fit: BoxFit.cover)
                          : const Icon(Icons.person, size: 42, color: Colors.white54),
                    ),
                  ),
                  const SizedBox(width: 14),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        const Text(
                          'ĐÃ XÁC THỰC CHIP',
                          style: TextStyle(color: Colors.greenAccent, fontSize: 11, fontWeight: FontWeight.bold),
                        ),
                        const SizedBox(height: 4),
                        Text(
                          info.holderName ?? '---',
                          style: const TextStyle(color: Colors.white, fontSize: 19, fontWeight: FontWeight.bold),
                        ),
                        const SizedBox(height: 2),
                        Text(
                          'Phòng ${info.roomNumber ?? '---'} • UID: ${info.cardUid}',
                          style: const TextStyle(color: Colors.white70, fontSize: 12),
                        ),
                        Text(
                          'Hạn thẻ: ${_ngayVN(info.expiryDate)}',
                          style: const TextStyle(color: Colors.white70, fontSize: 12),
                        ),
                      ],
                    ),
                  ),
                ],
              ),
              if (parts.isNotEmpty) ...[
                const Divider(color: Colors.white24, height: 22),
                const Text('Dữ liệu giải mã AES trên chip:',
                    style: TextStyle(color: Colors.white60, fontSize: 11)),
                const SizedBox(height: 4),
                Text(
                  parts.join('  •  '),
                  style: const TextStyle(color: Colors.white, fontSize: 13),
                ),
              ],
              const Divider(color: Colors.white24, height: 22),
              Row(
                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                children: [
                  const Text('Số dư ví trên chip:', style: TextStyle(color: Colors.white70)),
                  Text(
                    _tien(_balance),
                    style: const TextStyle(
                      color: Colors.amberAccent,
                      fontSize: 20,
                      fontWeight: FontWeight.bold,
                    ),
                  ),
                ],
              ),
            ],
          ),
        ),
        const SizedBox(height: 18),
        const Text('KIỂM SOÁT RA VÀO & TỦ ĐỒ (RSA)',
            style: TextStyle(color: Colors.white70, fontSize: 12, fontWeight: FontWeight.bold)),
        const SizedBox(height: 8),
        Row(
          children: [
            Expanded(
              child: _actionButton(
                icon: Icons.login,
                label: 'Vào Cổng',
                color: Colors.teal,
                onTap: () => _onDoorAction('DOOR_IN', 'Vào cổng'),
              ),
            ),
            const SizedBox(width: 10),
            Expanded(
              child: _actionButton(
                icon: Icons.logout,
                label: 'Ra Cổng',
                color: Colors.blueGrey,
                onTap: () => _onDoorAction('DOOR_OUT', 'Ra cổng'),
              ),
            ),
          ],
        ),
        const SizedBox(height: 10),
        _actionButton(
          icon: Icons.inventory_2_outlined,
          label: 'Mở Tủ Nhận Bưu Kiện',
          color: Colors.indigo,
          onTap: () => _onDoorAction('LOCKER_OPEN', 'Mở tủ bưu kiện'),
        ),
        const SizedBox(height: 10),
        Row(
          children: [
            Expanded(
              child: _actionButton(
                icon: Icons.handyman_outlined,
                label: 'Mượn Vật Dụng',
                color: Colors.deepPurple,
                onTap: () => _onItemAction(borrow: true),
              ),
            ),
            const SizedBox(width: 10),
            Expanded(
              child: _actionButton(
                icon: Icons.assignment_return_outlined,
                label: 'Trả Vật Dụng',
                color: Colors.purple,
                onTap: () => _onItemAction(borrow: false),
              ),
            ),
          ],
        ),
        const SizedBox(height: 18),
        const Text('THANH TOÁN DỊCH VỤ (OTP + PIN + RSA)',
            style: TextStyle(color: Colors.white70, fontSize: 12, fontWeight: FontWeight.bold)),
        const SizedBox(height: 8),
        _actionButton(
          icon: Icons.payments_outlined,
          label: 'Thanh Toán Dịch Vụ Khu Trọ',
          color: Colors.orange.shade700,
          onTap: _onOpenPaymentDialog,
        ),
      ],
    );
  }

  Widget _actionButton({
    required IconData icon,
    required String label,
    required Color color,
    required VoidCallback onTap,
  }) {
    return SizedBox(
      height: 48,
      child: ElevatedButton.icon(
        style: ElevatedButton.styleFrom(
          backgroundColor: color,
          foregroundColor: Colors.white,
          shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12)),
        ),
        onPressed: _loading ? null : onTap,
        icon: Icon(icon, size: 20),
        label: Text(label, style: const TextStyle(fontWeight: FontWeight.bold)),
      ),
    );
  }
}
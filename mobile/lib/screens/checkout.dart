import 'package:material_ui/material_ui.dart';

import '../api.dart';
import '../app_state.dart';
import '../widgets.dart';

/// Sau khi đặt lịch: chọn BHYT hoặc bảo hiểm tư nhân, rồi trả phí khám qua cổng thanh toán (mở bằng trình duyệt)
class CheckoutScreen extends StatefulWidget {
  const CheckoutScreen({super.key, required this.token});

  final String token;

  @override
  State<CheckoutScreen> createState() => _CheckoutScreenState();
}

class _CheckoutScreenState extends State<CheckoutScreen> {
  final _card = TextEditingController();
  final _insurer = TextEditingController();
  final _policy = TextEditingController();
  late final AppLifecycleListener _lifecycle;
  Json? _info;
  String _coverage = 'bhyt';
  bool _busy = false;
  bool _loaded = false;

  @override
  void initState() {
    super.initState();
    // Quay lại từ trình duyệt thanh toán thì xem kết quả ngay
    _lifecycle = AppLifecycleListener(onResume: _load);
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (_loaded) return;
    _loaded = true;
    _load();
  }

  @override
  void dispose() {
    _lifecycle.dispose();
    _card.dispose();
    _insurer.dispose();
    _policy.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    final app = AppScope.of(context);
    await runAction(context, () async {
      final info = await app.api.get('checkout/${widget.token}') as Json;
      if (!mounted) return;
      // Chỉ điền lần đầu, không ghi đè chữ người dùng đang nhập
      if (_info == null) {
        _coverage = info['coverage'] as String? ?? 'bhyt';
        _card.text = info['cardNo'] as String? ?? '';
        _insurer.text = info['insurer'] as String? ?? '';
        _policy.text = info['policyNo'] as String? ?? '';
      }
      setState(() => _info = info);
    });
  }

  Future<void> _confirm() async {
    final app = AppScope.of(context);
    setState(() => _busy = true);
    await runAction(context, () async {
      final result = await app.api.post('checkout/${widget.token}', {
        'coverage': _coverage,
        'cardNo': _card.text.trim(),
        'insurer': _insurer.text.trim(),
        'policyNo': _policy.text.trim(),
      }) as Json;
      final url = result['payUrl'] as String?;
      if (url != null) {
        final uri = Uri.parse(url);
        if (!(uri.isScheme('https') || uri.isScheme('http')) || !await app.openUrl(uri)) {
          throw ApiException(0, app.tr('Không mở được trang thanh toán.', 'Could not open the payment page.'));
        }
      } else if (mounted) {
        showMessage(
            context,
            (result['amount'] as num) <= 0
                ? app.tr('Đã lưu. Không phải trả trước.', 'Saved. Nothing to pay in advance.')
                : app.tr('Đã lưu. Thanh toán tại quầy khi đến khám.', 'Saved. Pay at the desk when you visit.'));
      }
    });
    if (!mounted) return;
    setState(() => _busy = false);
    await _load();
  }

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    final theme = Theme.of(context);
    final info = _info;
    final paid = (info?['paid'] as num?) ?? 0;

    return Scaffold(
      appBar: AppBar(title: Text(app.tr('Bảo hiểm và thanh toán', 'Insurance and payment'))),
      body: info == null
          ? const Center(child: CircularProgressIndicator())
          : ListView(padding: const EdgeInsets.all(16), children: [
              Card(
                child: ListTile(
                  title: Text('${info['number']} · ${dateTime(info['scheduledAt'])}', style: const TextStyle(fontWeight: FontWeight.w700)),
                  subtitle: Text('${info['specialty']} · ${info['doctor']}\n${info['room']}'),
                ),
              ),
              const SizedBox(height: 12),
              if (paid > 0)
                Highlight(title: app.tr('Đã thanh toán', 'Paid'), number: money(paid), note: app.tr('Cảm ơn bạn.', 'Thank you.'))
              else if (info['open'] != true)
                Empty(app.tr('Lịch hẹn này không còn chờ khám.', 'This appointment is no longer pending.'), icon: Icons.event_busy_outlined)
              else ...[
                SegmentedButton<String>(
                  segments: [
                    const ButtonSegment(value: 'bhyt', label: Text('BHYT')),
                    ButtonSegment(value: 'private', label: Text(app.tr('Bảo hiểm tư nhân', 'Private insurance'))),
                  ],
                  selected: {_coverage},
                  onSelectionChanged: (v) => setState(() => _coverage = v.first),
                ),
                const SizedBox(height: 12),
                if (_coverage == 'bhyt') ...[
                  TextField(
                    key: const Key('cardNo'),
                    controller: _card,
                    textCapitalization: TextCapitalization.characters,
                    decoration: InputDecoration(labelText: app.tr('Số thẻ BHYT (15 ký tự)', 'Health insurance card number (15 characters)')),
                  ),
                  const SizedBox(height: 8),
                  Text(info['bhytAmount'] == null
                      ? app.tr('Bạn trả phần cùng chi trả; số tiền được tính theo số thẻ.', 'You pay the co-payment, worked out from your card number.')
                      : app.tr('Bạn trả phần cùng chi trả, tạm tính theo đúng tuyến: ', 'You pay the co-payment, estimated for an in-network visit: ') + money(info['bhytAmount'] as num)),
                ] else ...[
                  TextField(key: const Key('insurer'), controller: _insurer, decoration: InputDecoration(labelText: app.tr('Công ty bảo hiểm', 'Insurance company'))),
                  const SizedBox(height: 12),
                  TextField(key: const Key('policyNo'), controller: _policy, decoration: InputDecoration(labelText: app.tr('Số hợp đồng / thẻ', 'Policy / card number'))),
                  const SizedBox(height: 8),
                  Text(app.tr('Bạn trả đủ phí khám rồi tự yêu cầu công ty bảo hiểm chi trả: ', 'You pay the full fee, then claim it from your insurer: ') +
                      money(info['feeAmount'] as num)),
                ],
                const SizedBox(height: 16),
                FilledButton(
                  onPressed: _busy ? null : _confirm,
                  child: Text(info['online'] == true ? app.tr('Thanh toán', 'Pay') : app.tr('Lưu lựa chọn', 'Save')),
                ),
                const SizedBox(height: 8),
                OutlinedButton(onPressed: _load, child: Text(app.tr('Tôi đã thanh toán, kiểm tra lại', 'I have paid, check again'))),
                const SizedBox(height: 8),
                Text(app.tr('Bạn cũng có thể thanh toán tại quầy khi đến khám.', 'You can also pay at the desk when you visit.'),
                    style: theme.textTheme.bodySmall),
              ],
              const SizedBox(height: 8),
              TextButton(onPressed: () => Navigator.pop(context, true), child: Text(app.tr('Đóng', 'Close'))),
            ]),
    );
  }
}

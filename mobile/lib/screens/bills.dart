import 'package:material_ui/material_ui.dart';
import 'package:qr_flutter/qr_flutter.dart';

import '../api.dart';
import '../app_state.dart';
import '../widgets.dart';

/// Chi phí các đợt khám: còn phải trả và đã quyết toán
class BillsTab extends StatelessWidget {
  const BillsTab({super.key});

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    return Loader(
      load: () => app.api.get('bills'),
      builder: (context, data, reload) => [
        if ((data as List).isEmpty) Empty(app.tr('Chưa có chi phí nào.', 'No charges yet.'), icon: Icons.receipt_long_outlined),
        for (final b in data.cast<Json>())
          TapCard(
            leading: const IconBadge(Icons.receipt_long_outlined),
            onTap: () => Navigator.push(context, MaterialPageRoute<void>(builder: (_) => BillScreen(id: b['id'] as int))),
            children: [
              Text(money(b['patient'] as num), style: const TextStyle(fontSize: 20, fontWeight: FontWeight.w800)),
              Text('${app.tr('Khám ngày', 'Visit on')} ${date(b['receivedAt'])}',
                  style: TextStyle(color: Theme.of(context).colorScheme.onSurfaceVariant)),
              const SizedBox(height: 6),
              b['settled'] == true
                  ? StatusChip(app.tr('Đã quyết toán', 'Settled'), tone: Tone.good)
                  : StatusChip(
                      (b['due'] as num) > 0 ? '${app.tr('Còn phải trả', 'Due')}: ${money(b['due'] as num)}' : app.tr('Chưa quyết toán', 'Not settled yet'),
                      tone: Tone.warning),
            ],
          ),
      ],
    );
  }
}

class BillScreen extends StatelessWidget {
  const BillScreen({super.key, required this.id});

  final int id;

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    return Scaffold(
      appBar: AppBar(title: Text(app.tr('Chi tiết viện phí', 'Bill details'))),
      body: Loader(
        load: () => app.api.get('bills/$id'),
        builder: (context, data, reload) {
          final lines = (data['lines'] as List).cast<Json>();
          final payments = (data['payments'] as List).cast<Json>();
          final transfer = data['transfer'] as Json?;
          final due = data['due'] as num;
          return [
            Section('${app.tr('Hồ sơ', 'Record')} ${data['number']}', icon: Icons.summarize_outlined, children: [
              Info(app.tr('Tổng chi phí', 'Total'), money(data['total'] as num)),
              Info(app.tr('Quỹ BHYT trả', 'Paid by insurance'), money(data['insurance'] as num)),
              Info(app.tr('Bạn trả', 'Your share'), money(data['patient'] as num), bold: true),
              if (data['settled'] != true)
                Info(due >= 0 ? app.tr('Còn phải trả', 'Still due') : app.tr('Được hoàn lại', 'To be refunded'), money(due.abs()), bold: true),
              if (data['settled'] != true)
                Text(app.tr('Số tạm tính, có thể thay đổi đến khi quyết toán.', 'Provisional figures until the bill is settled.'),
                    style: Theme.of(context).textTheme.bodySmall),
            ]),
            if (transfer != null)
              Section(app.tr('Chuyển khoản bằng VietQR', 'Pay by VietQR transfer'), icon: Icons.qr_code_2, children: [
                Center(
                  child: Container(
                    margin: const EdgeInsets.only(bottom: 10),
                    padding: const EdgeInsets.all(8),
                    decoration: BoxDecoration(color: Colors.white, borderRadius: BorderRadius.circular(14)),
                    child: QrImageView(data: transfer['payload'] as String, size: 220),
                  ),
                ),
                Info(app.tr('Chủ tài khoản', 'Account name'), transfer['accountName'] as String?),
                Info(app.tr('Số tài khoản', 'Account number'), transfer['accountNo'] as String?),
                Info(app.tr('Số tiền', 'Amount'), money(transfer['amount'] as num)),
                Info(app.tr('Nội dung', 'Reference'), transfer['memo'] as String?),
                Text(app.tr('Thu ngân xác nhận sau khi tiền về; hãy giữ biên lai chuyển khoản.', 'The cashier confirms once the money arrives; keep your transfer receipt.'),
                    style: Theme.of(context).textTheme.bodySmall),
              ]),
            Section(app.tr('Bảng kê', 'Itemised charges'), icon: Icons.list_alt, children: [
              for (final l in lines)
                ListTile(
                  contentPadding: EdgeInsets.zero,
                  dense: true,
                  title: Text(l['name'] as String),
                  subtitle: Text('${quantity(l['quantity'] as num)} ${l['unit']} × ${money(l['unitPrice'] as num)}'
                      '${(l['insurance'] as num) > 0 ? ' · ${app.tr('BHYT', 'Insurance')} ${money(l['insurance'] as num)}' : ''}'),
                  trailing: Text(money(l['amount'] as num)),
                ),
            ]),
            if (payments.isNotEmpty)
              Section(app.tr('Đã nộp', 'Payments'), icon: Icons.check_circle_outline, children: [
                for (final p in payments)
                  ListTile(
                    contentPadding: EdgeInsets.zero,
                    dense: true,
                    title: Text('${p['kind']} · ${p['method']}'),
                    subtitle: Text('${p['number']} · ${dateTime(p['paidAt'])}'),
                    trailing: Text(money(p['amount'] as num)),
                  ),
              ]),
          ];
        },
      ),
    );
  }
}

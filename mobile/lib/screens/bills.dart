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
        if ((data as List).isEmpty) Empty(app.tr('Chưa có chi phí nào.', 'No charges yet.')),
        for (final b in data.cast<Json>())
          Card(
            child: ListTile(
              title: Text('${date(b['receivedAt'])} · ${money(b['patient'] as num)}'),
              subtitle: Text(b['settled'] == true
                  ? app.tr('Đã quyết toán', 'Settled')
                  : (b['due'] as num) > 0
                      ? '${app.tr('Còn phải trả', 'Due')}: ${money(b['due'] as num)}'
                      : app.tr('Chưa quyết toán', 'Not settled yet')),
              trailing: const Icon(Icons.chevron_right),
              onTap: () => Navigator.push(context, MaterialPageRoute<void>(builder: (_) => BillScreen(id: b['id'] as int))),
            ),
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
            Section('${app.tr('Hồ sơ', 'Record')} ${data['number']}', children: [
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
              Section(app.tr('Chuyển khoản bằng VietQR', 'Pay by VietQR transfer'), children: [
                Center(
                  child: Container(
                    color: Colors.white,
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
            Section(app.tr('Bảng kê', 'Itemised charges'), children: [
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
              Section(app.tr('Đã nộp', 'Payments'), children: [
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

import 'package:material_ui/material_ui.dart';

import '../api.dart';
import '../app_state.dart';
import '../widgets.dart';

/// Các lượt khám đã kết thúc
class VisitsTab extends StatelessWidget {
  const VisitsTab({super.key});

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    return Loader(
      load: () => app.api.get('visits'),
      builder: (context, data, reload) => [
        if ((data as List).isEmpty) Empty(app.tr('Chưa có lượt khám nào đã kết thúc.', 'No completed visits yet.')),
        for (final v in data.cast<Json>())
          Card(
            child: ListTile(
              title: Text('${date(v['receivedAt'])} · ${v['type']}'),
              subtitle: Text([v['department'], v['diagnosis']].whereType<String>().join('\n')),
              trailing: const Icon(Icons.chevron_right),
              onTap: () => Navigator.push(context, MaterialPageRoute<void>(builder: (_) => VisitScreen(id: v['id'] as int))),
            ),
          ),
      ],
    );
  }
}

/// Một lượt khám: chẩn đoán, lời dặn, kết quả đã duyệt, đơn thuốc
class VisitScreen extends StatelessWidget {
  const VisitScreen({super.key, required this.id});

  final int id;

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    return Scaffold(
      appBar: AppBar(title: Text(app.tr('Chi tiết lượt khám', 'Visit details'))),
      body: Loader(
        load: () => app.api.get('visits/$id'),
        builder: (context, data, reload) {
          final results = (data['results'] as List).cast<Json>();
          final medicines = (data['medicines'] as List).cast<Json>();
          return [
            Section('${app.tr('Khám ngày', 'Visit on')} ${date(data['receivedAt'])}', children: [
              Info(app.tr('Mã hồ sơ', 'Record no.'), data['number'] as String?),
              Info(app.tr('Khoa', 'Department'), data['department'] as String?),
              Info(app.tr('Bác sĩ', 'Doctor'), data['doctor'] as String?),
              Info(app.tr('Chẩn đoán', 'Diagnosis'), data['diagnosis'] as String?, bold: true),
              Info(app.tr('Kết luận', 'Conclusion'), data['conclusion'] as String?),
              Info(app.tr('Lời dặn', 'Advice'), data['advice'] as String?),
            ]),
            Section(app.tr('Kết quả xét nghiệm, chẩn đoán hình ảnh', 'Test and imaging results'), children: [
              if (results.isEmpty) Text(app.tr('Không có.', 'None.')),
              for (final r in results) _Result(r),
              if (results.isNotEmpty)
                Text(app.tr('Hãy trao đổi với bác sĩ để hiểu đúng kết quả.', 'Ask your doctor what these results mean.'),
                    style: Theme.of(context).textTheme.bodySmall),
            ]),
            Section(app.tr('Thuốc đã kê', 'Prescribed medicines'), children: [
              if (medicines.isEmpty) Text(app.tr('Không có.', 'None.')),
              for (final m in medicines)
                ListTile(
                  contentPadding: EdgeInsets.zero,
                  leading: const Icon(Icons.medication_outlined),
                  title: Text('${m['name']} × ${quantity(m['quantity'] as num)} ${m['unit'] ?? ''}'),
                  subtitle: Text(m['dosage'] as String? ?? ''),
                ),
            ]),
          ];
        },
      ),
    );
  }
}

class _Result extends StatelessWidget {
  const _Result(this.result);

  final Json result;

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    final values = (result['values'] as List).cast<Json>();
    final bad = Theme.of(context).colorScheme.error;
    return Padding(
      padding: const EdgeInsets.only(bottom: 12),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text(result['name'] as String, style: const TextStyle(fontWeight: FontWeight.bold)),
        Text(dateTime(result['resultAt']), style: Theme.of(context).textTheme.bodySmall),
        for (final v in values)
          Padding(
            padding: const EdgeInsets.symmetric(vertical: 2),
            child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Expanded(flex: 3, child: Text(v['name'] as String)),
              Expanded(
                flex: 2,
                child: Text(
                  '${v['value'] ?? ''} ${v['unit'] ?? ''}${v['flag'] == 'H' ? ' ↑' : v['flag'] == 'L' ? ' ↓' : ''}',
                  style: v['flag'] == null ? null : TextStyle(color: bad, fontWeight: FontWeight.bold),
                ),
              ),
              Expanded(flex: 2, child: Text(v['reference'] as String? ?? '', textAlign: TextAlign.end, style: Theme.of(context).textTheme.bodySmall)),
            ]),
          ),
        if ((result['text'] as String? ?? '').isNotEmpty) Text(result['text'] as String),
        if ((result['conclusion'] as String? ?? '').isNotEmpty) Text('${app.tr('Kết luận', 'Conclusion')}: ${result['conclusion']}'),
      ]),
    );
  }
}

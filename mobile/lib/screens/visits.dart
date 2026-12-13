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
        if ((data as List).isEmpty) Empty(app.tr('Chưa có lượt khám nào đã kết thúc.', 'No completed visits yet.'), icon: Icons.medical_information_outlined),
        for (final v in data.cast<Json>())
          TapCard(
            leading: DateBadge(v['receivedAt'] as Object),
            onTap: () => Navigator.push(context, MaterialPageRoute<void>(builder: (_) => VisitScreen(id: v['id'] as int))),
            children: [
              Text((v['diagnosis'] as String?) ?? v['type'] as String, style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w700)),
              const SizedBox(height: 2),
              Text([v['type'], v['department']].whereType<String>().join(' · '),
                  style: TextStyle(color: Theme.of(context).colorScheme.onSurfaceVariant)),
              const SizedBox(height: 2),
              Text(date(v['receivedAt']), style: Theme.of(context).textTheme.bodySmall),
            ],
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
            Section('${app.tr('Khám ngày', 'Visit on')} ${date(data['receivedAt'])}', icon: Icons.assignment_outlined, children: [
              Info(app.tr('Mã hồ sơ', 'Record no.'), data['number'] as String?),
              Info(app.tr('Khoa', 'Department'), data['department'] as String?),
              Info(app.tr('Bác sĩ', 'Doctor'), data['doctor'] as String?),
              Info(app.tr('Chẩn đoán', 'Diagnosis'), data['diagnosis'] as String?, bold: true),
              Info(app.tr('Kết luận', 'Conclusion'), data['conclusion'] as String?),
              Info(app.tr('Lời dặn', 'Advice'), data['advice'] as String?),
            ]),
            Section(app.tr('Kết quả xét nghiệm, chẩn đoán hình ảnh', 'Test and imaging results'), icon: Icons.science_outlined, children: [
              if (results.isEmpty) Text(app.tr('Không có.', 'None.')),
              for (final r in results) _Result(r),
              if (results.isNotEmpty)
                Text(app.tr('Hãy trao đổi với bác sĩ để hiểu đúng kết quả.', 'Ask your doctor what these results mean.'),
                    style: Theme.of(context).textTheme.bodySmall),
            ]),
            Section(app.tr('Thuốc đã kê', 'Prescribed medicines'), icon: Icons.medication_outlined, children: [
              if (medicines.isEmpty) Text(app.tr('Không có.', 'None.')),
              for (final m in medicines)
                ListTile(
                  contentPadding: EdgeInsets.zero,
                  leading: const IconBadge(Icons.medication_outlined, size: 40),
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
    final theme = Theme.of(context);
    final values = (result['values'] as List).cast<Json>();
    final bad = theme.colorScheme.error;
    final muted = TextStyle(color: theme.colorScheme.onSurfaceVariant, fontSize: 12);
    return Container(
      margin: const EdgeInsets.only(bottom: 10),
      padding: const EdgeInsets.all(12),
      decoration: BoxDecoration(color: theme.colorScheme.surface, borderRadius: BorderRadius.circular(14)),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text(result['name'] as String, style: const TextStyle(fontWeight: FontWeight.w700)),
        Text(dateTime(result['resultAt']), style: muted),
        const SizedBox(height: 4),
        for (final v in values)
          Container(
            margin: const EdgeInsets.only(top: 4),
            padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 6),
            decoration: BoxDecoration(
              color: v['flag'] == null ? null : bad.withValues(alpha: 0.09),
              borderRadius: BorderRadius.circular(8),
            ),
            child: Row(children: [
              Expanded(
                flex: 3,
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(v['name'] as String),
                  if ((v['reference'] as String? ?? '').isNotEmpty) Text('${app.tr('Bình thường', 'Normal')}: ${v['reference']}', style: muted),
                ]),
              ),
              Expanded(
                flex: 2,
                child: Text(
                  '${v['value'] ?? ''} ${v['unit'] ?? ''}${v['flag'] == 'H' ? ' ↑' : v['flag'] == 'L' ? ' ↓' : ''}',
                  textAlign: TextAlign.end,
                  style: TextStyle(fontWeight: FontWeight.w700, color: v['flag'] == null ? null : bad),
                ),
              ),
            ]),
          ),
        if ((result['text'] as String? ?? '').isNotEmpty) ...[const SizedBox(height: 6), Text(result['text'] as String)],
        if ((result['conclusion'] as String? ?? '').isNotEmpty) ...[
          const SizedBox(height: 6),
          Text('${app.tr('Kết luận', 'Conclusion')}: ${result['conclusion']}', style: const TextStyle(fontWeight: FontWeight.w600)),
        ],
      ]),
    );
  }
}

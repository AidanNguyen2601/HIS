import 'package:material_ui/material_ui.dart';

import '../api.dart';
import '../app_state.dart';
import '../widgets.dart';
import 'booking.dart';

/// Lịch hẹn của tôi: đặt, hủy, lấy số tiếp đón trong ngày
class AppointmentsTab extends StatefulWidget {
  const AppointmentsTab({super.key});

  @override
  State<AppointmentsTab> createState() => _AppointmentsTabState();
}

class _AppointmentsTabState extends State<AppointmentsTab> {
  // Đổi khóa để tải lại danh sách sau khi đặt lịch mới
  int _version = 0;

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    return Scaffold(
      floatingActionButton: FloatingActionButton.extended(
        icon: const Icon(Icons.add),
        label: Text(app.tr('Đặt lịch', 'Book')),
        onPressed: () async {
          final booked = await Navigator.push<bool>(context, MaterialPageRoute(builder: (_) => const BookingScreen()));
          if (booked == true && mounted) setState(() => _version++);
        },
      ),
      body: Loader(
        key: ValueKey(_version),
        load: () => app.api.get('appointments'),
        builder: (context, data, reload) => [
          if ((data as List).isEmpty) Empty(app.tr('Bạn chưa có lịch hẹn.', 'You have no appointments.')),
          for (final a in data.cast<Json>())
            Card(
              child: Padding(
                padding: const EdgeInsets.only(bottom: 4),
                child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  ListTile(
                    title: Text(dateTime(a['scheduledAt'])),
                    subtitle: Text('${a['room']} · ${a['number']} · ${a['status']}'),
                  ),
                  if (a['canCheckIn'] == true || a['canCancel'] == true)
                    OverflowBar(alignment: MainAxisAlignment.end, children: [
                      if (a['canCheckIn'] == true)
                        FilledButton.tonal(onPressed: () => _ticket(a, reload), child: Text(app.tr('Lấy số tiếp đón', 'Get a ticket'))),
                      if (a['canCancel'] == true)
                        TextButton(onPressed: () => _cancel(a, reload), child: Text(app.tr('Hủy lịch', 'Cancel'))),
                    ]),
                ]),
              ),
            ),
          const SizedBox(height: 72),
        ],
      ),
    );
  }

  Future<void> _ticket(Json appointment, Future<void> Function() reload) async {
    final app = AppScope.of(context);
    await runAction(context, () async {
      final ticket = await app.api.post('appointments/${appointment['id']}/ticket') as Json;
      if (mounted) showMessage(context, '${app.tr('Số tiếp đón của bạn', 'Your reception ticket')}: ${ticket['number']}');
    });
    await reload();
  }

  Future<void> _cancel(Json appointment, Future<void> Function() reload) async {
    final app = AppScope.of(context);
    final sure = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        content: Text('${app.tr('Hủy lịch hẹn', 'Cancel the appointment on')} ${dateTime(appointment['scheduledAt'])}?'),
        actions: [
          TextButton(onPressed: () => Navigator.pop(context, false), child: Text(app.tr('Giữ lại', 'Keep it'))),
          FilledButton(onPressed: () => Navigator.pop(context, true), child: Text(app.tr('Hủy lịch', 'Cancel it'))),
        ],
      ),
    );
    if (sure != true || !mounted) return;
    await runAction(context, () => app.api.post('appointments/${appointment['id']}/cancel'));
    await reload();
  }
}

import 'package:material_ui/material_ui.dart';

import '../api.dart';
import '../app_state.dart';
import '../theme.dart';
import '../widgets.dart';
import 'booking.dart';
import 'checkout.dart';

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
          if ((data as List).isEmpty) Empty(app.tr('Bạn chưa có lịch hẹn.', 'You have no appointments.'), icon: Icons.event_busy_outlined),
          for (final a in data.cast<Json>()) _card(context, a, reload),
          const SizedBox(height: 72),
        ],
      ),
    );
  }

  Widget _card(BuildContext context, Json a, Future<void> Function() reload) {
    final app = AppScope.of(context);
    final scheme = Theme.of(context).colorScheme;
    final ticket = a['ticket'] as int?;
    final active = a['canCancel'] == true || ticket != null;
    final paid = (a['paid'] as num?) ?? 0;
    final canPay = a['payToken'] != null && a['canCancel'] == true && paid == 0;
    final actions = a['canCheckIn'] == true || a['canCancel'] == true;
    return Card(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Padding(
          padding: const EdgeInsets.all(14),
          child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            DateBadge(a['scheduledAt'] as Object),
            const SizedBox(width: 14),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(dateTime(a['scheduledAt']), style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w700)),
                const SizedBox(height: 2),
                Text('${a['room']} · ${a['number']}', style: TextStyle(color: scheme.onSurfaceVariant)),
                if (a['doctor'] != null) Text(a['doctor'] as String, style: TextStyle(color: scheme.onSurfaceVariant)),
                const SizedBox(height: 8),
                StatusChip(a['status'] as String, tone: active ? Tone.good : Tone.neutral),
                if (paid > 0) Padding(padding: const EdgeInsets.only(top: 6), child: Text('${app.tr('Đã thanh toán', 'Paid')} ${money(paid)}')),
              ]),
            ),
          ]),
        ),
        if (ticket != null)
          Container(
            margin: const EdgeInsets.fromLTRB(14, 0, 14, 12),
            padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 12),
            decoration: BoxDecoration(gradient: brandGradient, borderRadius: BorderRadius.circular(14)),
            child: Row(children: [
              const Icon(Icons.confirmation_number_outlined, color: Colors.white),
              const SizedBox(width: 10),
              Expanded(child: Text(app.tr('Số tiếp đón', 'Reception ticket'), style: const TextStyle(color: Colors.white, fontWeight: FontWeight.w600))),
              Text('$ticket', key: const Key('ticketNumber'), style: const TextStyle(color: Colors.white, fontSize: 30, height: 1, fontWeight: FontWeight.w800)),
            ]),
          ),
        if (actions) ...[
          const Divider(),
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 4),
            child: OverflowBar(alignment: MainAxisAlignment.end, spacing: 8, children: [
              if (a['canCancel'] == true)
                TextButton(
                  style: TextButton.styleFrom(foregroundColor: scheme.error),
                  onPressed: () => _cancel(a, reload),
                  child: Text(app.tr('Hủy lịch', 'Cancel')),
                ),
              if (canPay)
                TextButton(
                  onPressed: () async {
                    await Navigator.push<bool>(context, MaterialPageRoute(builder: (_) => CheckoutScreen(token: a['payToken'] as String)));
                    await reload();
                  },
                  child: Text(app.tr('Bảo hiểm, thanh toán', 'Insurance, payment')),
                ),
              if (a['canCheckIn'] == true)
                FilledButton.tonalIcon(
                  icon: const Icon(Icons.confirmation_number_outlined),
                  onPressed: () => _ticket(a, reload),
                  label: Text(app.tr('Lấy số tiếp đón', 'Get a ticket')),
                ),
            ]),
          ),
        ],
      ]),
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

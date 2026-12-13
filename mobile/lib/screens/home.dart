import 'package:material_ui/material_ui.dart';

import '../api.dart';
import '../app_state.dart';
import '../widgets.dart';
import 'account.dart';
import 'appointments.dart';
import 'bills.dart';
import 'visits.dart';

/// Khung chính sau khi đăng nhập
class HomeShell extends StatefulWidget {
  const HomeShell({super.key});

  @override
  State<HomeShell> createState() => _HomeShellState();
}

class _HomeShellState extends State<HomeShell> {
  int _tab = 0;

  void _open(int tab) => setState(() => _tab = tab);

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    final tabs = [
      (app.tr('Trang chủ', 'Home'), Icons.home_outlined, HomeTab(open: _open) as Widget),
      (app.tr('Lượt khám', 'Visits'), Icons.medical_information_outlined, const VisitsTab()),
      (app.tr('Lịch hẹn', 'Bookings'), Icons.event_outlined, const AppointmentsTab()),
      (app.tr('Viện phí', 'Bills'), Icons.receipt_long_outlined, const BillsTab()),
      (app.tr('Tài khoản', 'Account'), Icons.person_outline, const AccountTab()),
    ];
    return Scaffold(
      appBar: AppBar(title: Text(_tab == 0 ? app.hospitalName : tabs[_tab].$1), actions: const [LanguageButton()]),
      // Chỉ dựng tab đang xem: mỗi lần mở lại là số liệu mới
      body: KeyedSubtree(key: ValueKey(_tab), child: tabs[_tab].$3),
      bottomNavigationBar: NavigationBar(
        selectedIndex: _tab,
        onDestinationSelected: _open,
        destinations: [for (final t in tabs) NavigationDestination(icon: Icon(t.$2), label: t.$1)],
      ),
    );
  }
}

class HomeTab extends StatelessWidget {
  const HomeTab({super.key, required this.open});

  final void Function(int tab) open;

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    return Loader(
      load: () => app.api.get('home'),
      builder: (context, data, reload) {
        final queues = (data['queues'] as List).cast<Json>();
        final upcoming = (data['upcoming'] as List).cast<Json>();
        final ticket = data['ticket'] as Json?;
        final due = data['due'] as num;
        return [
          Text('${app.tr('Xin chào', 'Hello')}, ${app.fullName ?? ''}', style: Theme.of(context).textTheme.titleLarge),
          const SizedBox(height: 12),
          for (final q in queues)
            Section('${app.tr('Đang chờ khám', 'Waiting to be seen')} · ${q['room']}', children: [
              Info(app.tr('Số của bạn', 'Your number'), '${q['number']}', bold: true),
              Info(app.tr('Đang gọi số', 'Now calling'), q['current']?.toString()),
              Text(q['called'] == true
                  ? app.tr('Đã đến lượt bạn, mời vào phòng khám.', 'It is your turn, please go in.')
                  : '${app.tr('Còn trước bạn', 'People ahead of you')}: ${q['ahead']}'),
            ]),
          if (ticket != null)
            Section(app.tr('Số tiếp đón hôm nay', "Today's reception ticket"), children: [
              Text('${ticket['number']}', textAlign: TextAlign.center, style: Theme.of(context).textTheme.displayMedium),
              Text(
                ticket['calledAt'] == null
                    ? app.tr('Chờ gọi số ở quầy tiếp đón.', 'Wait to be called at reception.')
                    : '${app.tr('Đã gọi tới quầy', 'Called to desk')} ${ticket['counter'] ?? ''}',
                textAlign: TextAlign.center,
              ),
            ]),
          if (due > 0)
            Card(
              color: Theme.of(context).colorScheme.errorContainer,
              child: ListTile(
                leading: const Icon(Icons.payments_outlined),
                title: Text('${app.tr('Còn phải trả', 'Amount due')}: ${money(due)}'),
                subtitle: Text(app.tr('Tạm tính, có thể thay đổi đến khi quyết toán', 'Provisional until the bill is settled')),
                trailing: const Icon(Icons.chevron_right),
                onTap: () => open(3),
              ),
            ),
          Section(app.tr('Lịch hẹn sắp tới', 'Upcoming appointments'), children: [
            if (upcoming.isEmpty) Empty(app.tr('Bạn chưa có lịch hẹn.', 'You have no appointments.')),
            for (final a in upcoming)
              ListTile(
                contentPadding: EdgeInsets.zero,
                leading: const Icon(Icons.event),
                title: Text(dateTime(a['scheduledAt'])),
                subtitle: Text('${a['room']} · ${a['number']}'),
                onTap: () => open(2),
              ),
          ]),
        ];
      },
    );
  }
}

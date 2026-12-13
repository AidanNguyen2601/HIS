import 'package:material_ui/material_ui.dart';

import '../api.dart';
import '../app_state.dart';
import '../widgets.dart';
import 'account.dart';
import 'appointments.dart';
import 'bills.dart';
import 'booking.dart';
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
    final theme = Theme.of(context);
    void push(Widget screen) => Navigator.push(context, MaterialPageRoute<void>(builder: (_) => screen));

    return Loader(
      load: () => app.api.get('home'),
      builder: (context, data, reload) {
        final queues = (data['queues'] as List).cast<Json>();
        final upcoming = (data['upcoming'] as List).cast<Json>();
        final ticket = data['ticket'] as Json?;
        final due = data['due'] as num;
        return [
          Padding(
            padding: const EdgeInsets.only(bottom: 14),
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(app.tr('Xin chào,', 'Hello,'), style: TextStyle(color: theme.colorScheme.onSurfaceVariant)),
              Text(app.fullName ?? '', style: theme.textTheme.headlineSmall?.copyWith(fontWeight: FontWeight.w800)),
            ]),
          ),
          for (final q in queues)
            Highlight(
              title: '${app.tr('Đang chờ khám', 'Waiting to be seen')} · ${q['room']}',
              number: '${q['number']}',
              note: [
                if (q['current'] != null) '${app.tr('Đang gọi số', 'Now calling')} ${q['current']}',
                q['called'] == true
                    ? app.tr('Đã đến lượt bạn, mời vào phòng khám.', 'It is your turn, please go in.')
                    : '${app.tr('Còn trước bạn', 'People ahead of you')}: ${q['ahead']}',
              ].join('\n'),
            ),
          if (ticket != null)
            Highlight(
              title: app.tr('Số tiếp đón hôm nay', "Today's reception ticket"),
              number: '${ticket['number']}',
              note: ticket['calledAt'] == null
                  ? app.tr('Chờ gọi số ở quầy tiếp đón.', 'Wait to be called at reception.')
                  : '${app.tr('Đã gọi tới quầy', 'Called to desk')} ${ticket['counter'] ?? ''}',
            ),
          Padding(
            padding: const EdgeInsets.only(bottom: 12),
            child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
              _Action(Icons.edit_calendar_outlined, app.tr('Đặt lịch', 'Book'), () async {
                await Navigator.push<bool>(context, MaterialPageRoute(builder: (_) => const BookingScreen()));
                await reload();
              }),
              _Action(Icons.science_outlined, app.tr('Kết quả', 'Results'), () => open(1)),
              _Action(Icons.account_balance_wallet_outlined, app.tr('Thanh toán', 'Payments'), () => open(3)),
              _Action(Icons.vaccines_outlined, app.tr('Tiêm chủng', 'Vaccines'), () => push(const VaccinationsScreen())),
            ]),
          ),
          if (due > 0)
            TapCard(
              leading: const IconBadge(Icons.payments_outlined),
              onTap: () => open(3),
              children: [
                Text('${app.tr('Còn phải trả', 'Amount due')}: ${money(due)}',
                    style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w700)),
                const SizedBox(height: 6),
                StatusChip(app.tr('Tạm tính', 'Provisional'), tone: Tone.warning),
              ],
            ),
          Padding(
            padding: const EdgeInsets.fromLTRB(2, 6, 2, 10),
            child: Text(app.tr('Lịch hẹn sắp tới', 'Upcoming appointments'),
                style: theme.textTheme.titleMedium?.copyWith(fontWeight: FontWeight.w700)),
          ),
          if (upcoming.isEmpty) Card(child: Empty(app.tr('Bạn chưa có lịch hẹn.', 'You have no appointments.'), icon: Icons.event_busy_outlined)),
          for (final a in upcoming)
            TapCard(
              leading: DateBadge(a['scheduledAt'] as Object),
              onTap: () => open(2),
              children: [
                Text(dateTime(a['scheduledAt']), style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w700)),
                const SizedBox(height: 2),
                Text('${a['room']} · ${a['number']}', style: TextStyle(color: theme.colorScheme.onSurfaceVariant)),
                if (a['doctor'] != null) Text(a['doctor'] as String, style: TextStyle(color: theme.colorScheme.onSurfaceVariant)),
              ],
            ),
        ];
      },
    );
  }
}

/// Ô thao tác nhanh ở trang chủ
class _Action extends StatelessWidget {
  const _Action(this.icon, this.label, this.onTap);

  final IconData icon;
  final String label;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) => Expanded(
        child: InkWell(
          borderRadius: BorderRadius.circular(16),
          onTap: onTap,
          child: Padding(
            padding: const EdgeInsets.symmetric(vertical: 6),
            child: Column(children: [
              IconBadge(icon, size: 56),
              const SizedBox(height: 6),
              Text(label, textAlign: TextAlign.center, style: const TextStyle(fontSize: 12, fontWeight: FontWeight.w600)),
            ]),
          ),
        ),
      );
}

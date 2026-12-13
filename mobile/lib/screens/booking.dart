import 'package:material_ui/material_ui.dart';

import '../api.dart';
import '../app_state.dart';
import '../widgets.dart';

/// Đặt lịch khám. [guest]: người chưa có tài khoản, phải nhập họ tên và số điện thoại.
class BookingScreen extends StatefulWidget {
  const BookingScreen({super.key, this.guest = false});

  final bool guest;

  @override
  State<BookingScreen> createState() => _BookingScreenState();
}

class _BookingScreenState extends State<BookingScreen> {
  final _name = TextEditingController();
  final _phone = TextEditingController();
  final _reason = TextEditingController();
  List<Json> _rooms = const [];
  int? _room;
  DateTime? _day;
  TimeOfDay _time = const TimeOfDay(hour: 8, minute: 0);
  bool _busy = false;
  bool _loaded = false;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (_loaded) return;
    _loaded = true;
    final app = AppScope.of(context);
    runAction(context, () async {
      final rooms = (await app.api.get('rooms') as List).cast<Json>();
      // Điền sẵn số điện thoại trong hồ sơ
      if (!widget.guest) _phone.text = (await app.api.get('me') as Json)['phone'] as String? ?? '';
      if (mounted) setState(() => _rooms = rooms);
    });
  }

  @override
  void dispose() {
    _name.dispose();
    _phone.dispose();
    _reason.dispose();
    super.dispose();
  }

  Future<void> _book() async {
    final app = AppScope.of(context);
    if (_room == null || _day == null) {
      showMessage(context, app.tr('Chọn phòng khám và ngày khám.', 'Choose a clinic and a date.'));
      return;
    }
    setState(() => _busy = true);
    final at = DateTime(_day!.year, _day!.month, _day!.day, _time.hour, _time.minute);
    final done = await runAction(context, () async {
      final booked = await app.api.post(widget.guest ? 'guest-booking' : 'appointments', {
        if (widget.guest) 'fullName': _name.text.trim(),
        'phone': _phone.text.trim(),
        'roomId': _room,
        'scheduledAt': at.toIso8601String(),
        'reason': _reason.text.trim(),
      }) as Json;
      if (!mounted) return;
      await showDialog<void>(
        context: context,
        builder: (context) => AlertDialog(
          title: Text(app.tr('Đã đặt lịch', 'Appointment booked')),
          content: Text('${booked['number']} · ${dateTime(booked['scheduledAt'])}'
              '${widget.guest ? '\n\n${app.tr('Ghi lại mã này và mang theo khi đến khám.', 'Keep this code and bring it to your visit.')}' : ''}'),
          actions: [TextButton(onPressed: () => Navigator.pop(context), child: const Text('OK'))],
        ),
      );
    });
    if (!mounted) return;
    setState(() => _busy = false);
    if (done) Navigator.pop(context, true);
  }

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    final days = (app.config[widget.guest ? 'guestBookingDays' : 'bookingDays'] as int?) ?? 30;

    return Scaffold(
      appBar: AppBar(title: Text(app.tr('Đặt lịch khám', 'Book a visit'))),
      body: ListView(padding: const EdgeInsets.all(16), children: [
        if (widget.guest)
          TextField(controller: _name, textCapitalization: TextCapitalization.words, decoration: InputDecoration(labelText: app.tr('Họ và tên', 'Full name'))),
        const SizedBox(height: 12),
        TextField(controller: _phone, keyboardType: TextInputType.phone, decoration: InputDecoration(labelText: app.tr('Số điện thoại', 'Phone number'))),
        const SizedBox(height: 12),
        DropdownButtonFormField<int>(
          initialValue: _room,
          isExpanded: true,
          decoration: InputDecoration(labelText: app.tr('Phòng khám', 'Clinic')),
          items: [for (final r in _rooms) DropdownMenuItem(value: r['id'] as int, child: Text(r['name'] as String))],
          onChanged: (v) => setState(() => _room = v),
        ),
        const SizedBox(height: 12),
        _PickerField(
          icon: Icons.calendar_month,
          child: Text(_day == null ? app.tr('Chọn ngày khám', 'Choose a date') : date(_day!.toIso8601String())),
          onTap: () async {
            final today = DateUtils.dateOnly(DateTime.now());
            final picked = await showDatePicker(
              context: context,
              initialDate: _day ?? today.add(const Duration(days: 1)),
              firstDate: today,
              lastDate: today.add(Duration(days: days - 1)),
            );
            if (picked != null) setState(() => _day = picked);
          },
        ),
        const SizedBox(height: 12),
        _PickerField(
          icon: Icons.schedule,
          child: Text(_time.format(context)),
          onTap: () async {
            final picked = await showTimePicker(context: context, initialTime: _time);
            if (picked != null) setState(() => _time = picked);
          },
        ),
        const SizedBox(height: 12),
        TextField(controller: _reason, maxLength: 300, maxLines: 2, decoration: InputDecoration(labelText: app.tr('Lý do khám', 'Reason for visit'))),
        const SizedBox(height: 12),
        FilledButton(onPressed: _busy ? null : _book, child: Text(app.tr('Đặt lịch', 'Book'))),
      ]),
    );
  }
}

/// Ô chọn ngày, giờ: cùng kiểu với các ô nhập
class _PickerField extends StatelessWidget {
  const _PickerField({required this.icon, required this.child, required this.onTap});

  final IconData icon;
  final Widget child;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) => InkWell(
        borderRadius: BorderRadius.circular(14),
        onTap: onTap,
        child: InputDecorator(decoration: InputDecoration(prefixIcon: Icon(icon)), child: child),
      );
}

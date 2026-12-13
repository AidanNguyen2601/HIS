import 'package:material_ui/material_ui.dart';

import '../api.dart';
import '../app_state.dart';
import '../widgets.dart';
import 'checkout.dart';

/// Đặt lịch khám: chuyên khoa → bác sĩ → ngày → khung giờ, rồi chọn bảo hiểm và thanh toán.
/// Bệnh viện chưa khai chuyên khoa thì chọn phòng khám. [guest]: người chưa có tài khoản, phải nhập họ tên và số điện thoại.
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
  List<Json> _specialties = const [];
  List<Json> _rooms = const [];
  int? _specialty;
  int? _room;
  // Bác sĩ của chuyên khoa hoặc phòng đang chọn; phòng chưa xếp lịch thì người bệnh tự chọn giờ
  List<Json>? _doctors;
  Json? _doctor;
  List<Json>? _slots;
  Json? _slot;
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
      final specialties = (await app.api.get('specialties') as List).cast<Json>();
      final rooms = specialties.isEmpty ? (await app.api.get('rooms') as List).cast<Json>() : const <Json>[];
      // Điền sẵn số điện thoại trong hồ sơ
      if (!widget.guest) _phone.text = (await app.api.get('me') as Json)['phone'] as String? ?? '';
      if (mounted) {
        setState(() {
          _specialties = specialties;
          _rooms = rooms;
        });
      }
    });
  }

  @override
  void dispose() {
    _name.dispose();
    _phone.dispose();
    _reason.dispose();
    super.dispose();
  }

  bool get _bySpecialty => _specialties.isNotEmpty;
  bool get _byDoctor => _bySpecialty || (_doctors?.isNotEmpty ?? false);

  Future<void> _choose({int? specialty, int? room}) async {
    setState(() {
      _specialty = specialty;
      _room = room;
      _doctors = null;
      _doctor = null;
      _day = null;
      _slots = null;
      _slot = null;
    });
    final app = AppScope.of(context);
    await runAction(context, () async {
      final query = specialty != null ? 'specialtyId=$specialty' : 'roomId=$room';
      final doctors = (await app.api.get('doctors?$query') as List).cast<Json>();
      if (mounted && _specialty == specialty && _room == room) setState(() => _doctors = doctors);
    });
  }

  void _chooseDoctor(Json doctor) {
    setState(() {
      _doctor = doctor;
      if (_day != null && !_works(_day!)) _day = null;
    });
    _loadSlots();
  }

  Future<void> _loadSlots() async {
    final doctor = _doctor?['id'];
    final day = _day;
    setState(() {
      _slots = null;
      _slot = null;
    });
    if (doctor == null || day == null) return;
    final app = AppScope.of(context);
    await runAction(context, () async {
      final room = _bySpecialty ? '' : '&roomId=$_room';
      final slots = (await app.api.get('slots?doctorId=$doctor$room&date=${day.toIso8601String().substring(0, 10)}') as List).cast<Json>();
      // Bỏ qua câu trả lời của lựa chọn cũ
      if (mounted && _doctor?['id'] == doctor && _day == day) setState(() => _slots = slots);
    });
  }

  // Máy chủ đã bỏ ngày bác sĩ không có ca, ngày nghỉ và ngày lễ
  bool _works(DateTime day) => !_byDoctor || (_doctor!['dates'] as List).contains(day.toIso8601String().substring(0, 10));

  Future<void> _pickDay(int days) async {
    final app = AppScope.of(context);
    if (_byDoctor && _doctor == null) {
      showMessage(context, app.tr('Chọn bác sĩ trước.', 'Choose a doctor first.'));
      return;
    }
    final today = DateUtils.dateOnly(DateTime.now());
    final open = [for (var i = 0; i < days; i++) DateUtils.addDaysToDate(today, i)].where(_works).toList();
    if (open.isEmpty) {
      showMessage(context, app.tr('Không còn ngày khám.', 'No dates available.'));
      return;
    }
    // Mặc định là ngày khám được gần nhất kể từ ngày mai
    final initial = _day ?? open.firstWhere((d) => d.isAfter(today), orElse: () => open.first);
    final picked = await showDatePicker(
      context: context,
      initialDate: initial,
      firstDate: today,
      lastDate: today.add(Duration(days: days - 1)),
      selectableDayPredicate: _works,
    );
    if (picked == null || !mounted) return;
    setState(() => _day = picked);
    if (_byDoctor) await _loadSlots();
  }

  Future<void> _book() async {
    final app = AppScope.of(context);
    if (_byDoctor ? _slot == null : (_room == null || _day == null)) {
      showMessage(
          context,
          _bySpecialty
              ? app.tr('Chọn chuyên khoa, bác sĩ và khung giờ.', 'Choose a specialty, a doctor and a time slot.')
              : app.tr('Chọn phòng khám, ngày và khung giờ.', 'Choose a clinic, a date and a time slot.'));
      return;
    }
    setState(() => _busy = true);
    final at = _byDoctor ? DateTime.parse(_slot!['at'] as String) : DateTime(_day!.year, _day!.month, _day!.day, _time.hour, _time.minute);
    String? token;
    final done = await runAction(context, () async {
      final booked = await app.api.post(widget.guest ? 'guest-booking' : 'appointments', {
        if (widget.guest) 'fullName': _name.text.trim(),
        'phone': _phone.text.trim(),
        'roomId': _byDoctor ? _slot!['roomId'] : _room,
        if (_byDoctor) 'doctorId': _doctor!['id'],
        'scheduledAt': at.toIso8601String(),
        'reason': _reason.text.trim(),
      }) as Json;
      token = booked['payToken'] as String?;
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
    if (done && token != null) {
      // Bước tiếp theo: bảo hiểm và thanh toán
      Navigator.pushReplacement<bool, bool>(context, MaterialPageRoute(builder: (_) => CheckoutScreen(token: token!)), result: true);
    } else if (done) {
      Navigator.pop(context, true);
    } else if (_byDoctor) {
      // Khung giờ có thể vừa đầy: lấy lại danh sách
      await _loadSlots();
    }
  }

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    final theme = Theme.of(context);
    final days = (app.config[widget.guest ? 'guestBookingDays' : 'bookingDays'] as int?) ?? 30;

    return Scaffold(
      appBar: AppBar(title: Text(app.tr('Đặt lịch khám', 'Book a visit'))),
      body: ListView(padding: const EdgeInsets.all(16), children: [
        if (widget.guest)
          TextField(controller: _name, textCapitalization: TextCapitalization.words, decoration: InputDecoration(labelText: app.tr('Họ và tên', 'Full name'))),
        const SizedBox(height: 12),
        TextField(controller: _phone, keyboardType: TextInputType.phone, decoration: InputDecoration(labelText: app.tr('Số điện thoại', 'Phone number'))),
        const SizedBox(height: 12),
        if (_bySpecialty)
          DropdownButtonFormField<int>(
            key: const Key('specialty'),
            initialValue: _specialty,
            isExpanded: true,
            decoration: InputDecoration(labelText: app.tr('Chuyên khoa', 'Specialty')),
            items: [
              for (final s in _specialties) DropdownMenuItem(value: s['id'] as int, child: Text('${s['name']} · ${money(s['fee'] as num)}'))
            ],
            onChanged: (v) => _choose(specialty: v),
          )
        else
          DropdownButtonFormField<int>(
            initialValue: _room,
            isExpanded: true,
            decoration: InputDecoration(labelText: app.tr('Phòng khám', 'Clinic')),
            items: [for (final r in _rooms) DropdownMenuItem(value: r['id'] as int, child: Text(r['name'] as String))],
            onChanged: (v) => _choose(room: v),
          ),
        const SizedBox(height: 12),
        if (_doctors?.isNotEmpty ?? false) ...[
          Text(app.tr('Bác sĩ', 'Doctor'), style: theme.textTheme.titleSmall),
          const SizedBox(height: 6),
          for (final d in _doctors!)
            Card(
              color: _doctor?['id'] == d['id'] ? theme.colorScheme.primaryContainer : null,
              child: ListTile(
                minTileHeight: 80,
                leading: _DoctorPhoto(url: d['photo'] == null ? null : '${app.api.baseUrl}${d['photo']}', name: d['name'] as String),
                title: Text(d['name'] as String, style: const TextStyle(fontWeight: FontWeight.w600)),
                trailing: _doctor?['id'] == d['id'] ? const Icon(Icons.check_circle) : null,
                onTap: () => _chooseDoctor(d),
              ),
            ),
          const SizedBox(height: 12),
        ],
        _PickerField(
          icon: Icons.calendar_month,
          child: Text(_day == null ? app.tr('Chọn ngày khám', 'Choose a date') : date(_day!.toIso8601String())),
          onTap: () => _pickDay(days),
        ),
        const SizedBox(height: 12),
        if (!_byDoctor) ...[
          _PickerField(
            icon: Icons.schedule,
            child: Text(_time.format(context)),
            onTap: () async {
              final picked = await showTimePicker(context: context, initialTime: _time);
              if (picked != null) setState(() => _time = picked);
            },
          ),
          const SizedBox(height: 12),
        ] else if (_slots != null) ...[
          if (_slots!.isEmpty)
            Text(app.tr('Ngày này không còn khung giờ. Chọn ngày khác.', 'No time slots left on this day. Choose another date.'))
          else ...[
            Text(app.tr('Khung giờ', 'Time slot'), style: theme.textTheme.titleSmall),
            const SizedBox(height: 8),
            Wrap(spacing: 8, runSpacing: 4, children: [
              for (final s in _slots!)
                ChoiceChip(
                  label: Text((s['left'] as int) > 0
                      ? (s['at'] as String).substring(11, 16)
                      : '${(s['at'] as String).substring(11, 16)} · ${app.tr('Đã hết', 'Full')}'),
                  selected: _slot?['at'] == s['at'],
                  onSelected: (s['left'] as int) > 0 ? (_) => setState(() => _slot = s) : null,
                ),
            ]),
          ],
          const SizedBox(height: 12),
        ],
        TextField(controller: _reason, maxLength: 300, maxLines: 2, decoration: InputDecoration(labelText: app.tr('Lý do khám', 'Reason for visit'))),
        const SizedBox(height: 12),
        FilledButton(onPressed: _busy ? null : _book, child: Text(app.tr('Đặt lịch', 'Book'))),
      ]),
    );
  }
}

/// Ảnh bác sĩ; chưa có hoặc tải lỗi thì hiện chữ cái đầu của tên
class _DoctorPhoto extends StatelessWidget {
  const _DoctorPhoto({required this.url, required this.name});

  final String? url;
  final String name;

  @override
  Widget build(BuildContext context) {
    final initial = Center(child: Text(name.split(' ').last.substring(0, 1), style: const TextStyle(fontSize: 20, fontWeight: FontWeight.w700)));
    return ClipOval(
      child: Container(
        width: 56,
        height: 56,
        color: Theme.of(context).colorScheme.secondaryContainer,
        child: url == null ? initial : Image.network(url!, fit: BoxFit.cover, errorBuilder: (_, _, _) => initial),
      ),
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

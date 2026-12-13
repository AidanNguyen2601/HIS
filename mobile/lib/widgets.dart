import 'package:material_ui/material_ui.dart';

import 'api.dart';
import 'app_state.dart';
import 'theme.dart';

String money(num value) {
  final digits = value.round().abs().toString();
  final grouped = digits.replaceAllMapped(RegExp(r'\B(?=(\d{3})+(?!\d))'), (_) => '.');
  return '${value < 0 ? '-' : ''}$grouped đ';
}

String _two(int n) => n.toString().padLeft(2, '0');

String date(Object? iso) {
  if (iso == null) return '';
  final d = DateTime.parse(iso as String);
  return '${_two(d.day)}/${_two(d.month)}/${d.year}';
}

String dateTime(Object? iso) {
  if (iso == null) return '';
  final d = DateTime.parse(iso as String);
  return '${date(iso)} ${_two(d.hour)}:${_two(d.minute)}';
}

/// Số lượng thuốc, dịch vụ: bỏ phần thập phân thừa
String quantity(num q) => q == q.roundToDouble() ? q.toInt().toString() : q.toString().replaceAll('.', ',');

void showMessage(BuildContext context, String message) {
  ScaffoldMessenger.of(context)
    ..hideCurrentSnackBar()
    ..showSnackBar(SnackBar(content: Text(message)));
}

/// Chạy một thao tác ghi; lỗi nghiệp vụ hiện ở cuối màn hình
Future<bool> runAction(BuildContext context, Future<void> Function() action) async {
  try {
    await action();
    return true;
  } on ApiException catch (e) {
    if (context.mounted) showMessage(context, e.message);
    return false;
  }
}

/// Tải dữ liệu rồi dựng danh sách cuộn được; kéo xuống để tải lại
class Loader extends StatefulWidget {
  const Loader({super.key, required this.load, required this.builder});

  final Future<dynamic> Function() load;
  final List<Widget> Function(BuildContext context, dynamic data, Future<void> Function() reload) builder;

  @override
  State<Loader> createState() => _LoaderState();
}

class _LoaderState extends State<Loader> {
  dynamic _data;
  String? _error;
  bool _loading = true;
  String? _language;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    // Đổi ngôn ngữ thì tải lại: tên trạng thái, loại khám do máy chủ trả về
    final language = AppScope.of(context).language;
    if (language != _language) {
      _language = language;
      _reload();
    }
  }

  Future<void> _reload() async {
    try {
      final data = await widget.load();
      if (!mounted) return;
      setState(() {
        _data = data;
        _error = null;
        _loading = false;
      });
    } on ApiException catch (e) {
      if (!mounted) return;
      setState(() {
        _error = e.message;
        _loading = false;
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    if (_loading) return const Center(child: CircularProgressIndicator());
    return RefreshIndicator(
      onRefresh: _reload,
      child: ListView(
        physics: const AlwaysScrollableScrollPhysics(),
        padding: const EdgeInsets.fromLTRB(16, 8, 16, 16),
        children: _error != null
            ? [
                const SizedBox(height: 64),
                Icon(Icons.cloud_off_outlined, size: 56, color: Theme.of(context).colorScheme.outline),
                const SizedBox(height: 12),
                Text(_error!, textAlign: TextAlign.center),
                const SizedBox(height: 12),
                Center(child: FilledButton(onPressed: _reload, child: Text(app.tr('Thử lại', 'Retry')))),
              ]
            : widget.builder(context, _data, _reload),
      ),
    );
  }
}

class Section extends StatelessWidget {
  const Section(this.title, {super.key, required this.children, this.icon});

  final String title;
  final IconData? icon;
  final List<Widget> children;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Row(children: [
            if (icon != null) ...[Icon(icon, size: 20, color: theme.colorScheme.primary), const SizedBox(width: 8)],
            Expanded(child: Text(title, style: theme.textTheme.titleMedium?.copyWith(fontWeight: FontWeight.w700))),
          ]),
          const SizedBox(height: 10),
          ...children,
        ]),
      ),
    );
  }
}

/// Dòng "nhãn: giá trị"; giá trị trống thì ẩn
class Info extends StatelessWidget {
  const Info(this.label, this.value, {super.key, this.bold = false});

  final String label;
  final String? value;
  final bool bold;

  @override
  Widget build(BuildContext context) {
    if (value == null || value!.isEmpty) return const SizedBox.shrink();
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 4),
      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Expanded(flex: 2, child: Text(label, style: TextStyle(color: Theme.of(context).colorScheme.onSurfaceVariant))),
        Expanded(flex: 3, child: Text(value!, style: TextStyle(fontWeight: bold ? FontWeight.w700 : FontWeight.w500))),
      ]),
    );
  }
}

class Empty extends StatelessWidget {
  const Empty(this.message, {super.key, this.icon = Icons.inbox_outlined});

  final String message;
  final IconData icon;

  @override
  Widget build(BuildContext context) {
    final color = Theme.of(context).colorScheme.outline;
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 24),
      child: Column(children: [
        Icon(icon, size: 40, color: color.withValues(alpha: 0.7)),
        const SizedBox(height: 8),
        Text(message, textAlign: TextAlign.center, style: TextStyle(color: color)),
      ]),
    );
  }
}

enum Tone { good, warning, neutral }

/// Nhãn trạng thái nhỏ
class StatusChip extends StatelessWidget {
  const StatusChip(this.label, {super.key, this.tone = Tone.neutral});

  final String label;
  final Tone tone;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final dark = theme.brightness == Brightness.dark;
    final color = switch (tone) {
      Tone.good => dark ? const Color(0xFF7FDCA4) : const Color(0xFF1B7A43),
      Tone.warning => dark ? const Color(0xFFFFC46B) : const Color(0xFF9A5B00),
      Tone.neutral => theme.colorScheme.onSurfaceVariant,
    };
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
      decoration: BoxDecoration(color: color.withValues(alpha: 0.12), borderRadius: BorderRadius.circular(20)),
      child: Text(label, style: TextStyle(color: color, fontSize: 12, fontWeight: FontWeight.w700)),
    );
  }
}

/// Biểu tượng trên nền màu nhạt bo góc
class IconBadge extends StatelessWidget {
  const IconBadge(this.icon, {super.key, this.size = 44});

  final IconData icon;
  final double size;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    return Container(
      width: size,
      height: size,
      decoration: BoxDecoration(color: scheme.primaryContainer.withValues(alpha: 0.6), borderRadius: BorderRadius.circular(14)),
      child: Icon(icon, color: scheme.primary, size: size * 0.52),
    );
  }
}

/// Ô lịch: ngày lớn, tháng nhỏ
class DateBadge extends StatelessWidget {
  const DateBadge(this.iso, {super.key});

  final Object iso;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    final d = DateTime.parse(iso as String);
    return Container(
      width: 52,
      padding: const EdgeInsets.symmetric(vertical: 8),
      decoration: BoxDecoration(color: scheme.primaryContainer.withValues(alpha: 0.6), borderRadius: BorderRadius.circular(14)),
      child: Column(children: [
        Text('${d.day}', style: TextStyle(fontSize: 22, height: 1.1, fontWeight: FontWeight.w800, color: scheme.primary)),
        Text('${AppScope.of(context).tr('Th', 'M')}${d.month}', style: TextStyle(fontSize: 12, color: scheme.primary)),
      ]),
    );
  }
}

/// Thẻ nền màu thương hiệu cho thông tin cần nhìn thấy ngay (số thứ tự)
class Highlight extends StatelessWidget {
  const Highlight({super.key, required this.title, required this.number, required this.note});

  final String title;
  final String number;
  final String note;

  @override
  Widget build(BuildContext context) => Container(
        margin: const EdgeInsets.only(bottom: 12),
        padding: const EdgeInsets.all(18),
        decoration: BoxDecoration(gradient: brandGradient, borderRadius: BorderRadius.circular(18)),
        child: Row(children: [
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(title, style: const TextStyle(color: Colors.white, fontSize: 16, fontWeight: FontWeight.w700)),
              const SizedBox(height: 4),
              Text(note, style: TextStyle(color: Colors.white.withValues(alpha: 0.85))),
            ]),
          ),
          const SizedBox(width: 12),
          Text(number, style: const TextStyle(color: Colors.white, fontSize: 52, height: 1, fontWeight: FontWeight.w800)),
        ]),
      );
}

/// Thẻ bấm được: hình bên trái, nội dung, mũi tên
class TapCard extends StatelessWidget {
  const TapCard({super.key, required this.leading, required this.children, this.onTap});

  final Widget leading;
  final List<Widget> children;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) => Card(
        child: InkWell(
          onTap: onTap,
          child: Padding(
            padding: const EdgeInsets.all(14),
            child: Row(children: [
              leading,
              const SizedBox(width: 14),
              Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: children)),
              if (onTap != null) Icon(Icons.chevron_right, color: Theme.of(context).colorScheme.outline),
            ]),
          ),
        ),
      );
}

/// Nút chọn ngôn ngữ ở thanh tiêu đề
class LanguageButton extends StatelessWidget {
  const LanguageButton({super.key, this.color});

  final Color? color;

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    return TextButton.icon(
      style: TextButton.styleFrom(foregroundColor: color),
      icon: const Icon(Icons.language, size: 18),
      onPressed: () => app.setLanguage(app.language == 'vi' ? 'en' : 'vi'),
      label: Text(app.language == 'vi' ? 'EN' : 'VI'),
    );
  }
}

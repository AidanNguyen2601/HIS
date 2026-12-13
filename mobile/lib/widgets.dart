import 'package:material_ui/material_ui.dart';

import 'api.dart';
import 'app_state.dart';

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
        padding: const EdgeInsets.all(12),
        children: _error != null
            ? [
                const SizedBox(height: 80),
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
  const Section(this.title, {super.key, required this.children});

  final String title;
  final List<Widget> children;

  @override
  Widget build(BuildContext context) => Card(
        margin: const EdgeInsets.only(bottom: 12),
        child: Padding(
          padding: const EdgeInsets.all(14),
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Text(title, style: Theme.of(context).textTheme.titleMedium),
            const SizedBox(height: 8),
            ...children,
          ]),
        ),
      );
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
    final style = bold ? const TextStyle(fontWeight: FontWeight.bold) : null;
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 3),
      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Expanded(flex: 2, child: Text(label, style: TextStyle(color: Theme.of(context).colorScheme.outline))),
        Expanded(flex: 3, child: Text(value!, style: style)),
      ]),
    );
  }
}

class Empty extends StatelessWidget {
  const Empty(this.message, {super.key});

  final String message;

  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.symmetric(vertical: 24),
        child: Text(message, textAlign: TextAlign.center, style: TextStyle(color: Theme.of(context).colorScheme.outline)),
      );
}

/// Nút chọn ngôn ngữ ở thanh tiêu đề
class LanguageButton extends StatelessWidget {
  const LanguageButton({super.key});

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    return TextButton(
      onPressed: () => app.setLanguage(app.language == 'vi' ? 'en' : 'vi'),
      child: Text(app.language == 'vi' ? 'EN' : 'VI'),
    );
  }
}

import 'package:material_ui/material_ui.dart';

import '../api.dart';
import '../app_state.dart';
import '../widgets.dart';

/// Hồ sơ cá nhân, tiêm chủng, mật khẩu, đăng xuất
class AccountTab extends StatelessWidget {
  const AccountTab({super.key});

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    final theme = Theme.of(context);
    void push(Widget screen) => Navigator.push(context, MaterialPageRoute<void>(builder: (_) => screen));
    Widget menu(IconData icon, String title, Widget screen) => ListTile(
          leading: IconBadge(icon, size: 40),
          title: Text(title, style: const TextStyle(fontWeight: FontWeight.w600)),
          trailing: const Icon(Icons.chevron_right),
          onTap: () => push(screen),
        );

    return Loader(
      load: () => app.api.get('me'),
      builder: (context, data, reload) {
        final insurance = data['insurance'] as Json?;
        final name = data['fullName'] as String;
        final initial = name.trim().isEmpty ? '?' : name.trim().split(RegExp(r'\s+')).last.substring(0, 1);
        return [
          Padding(
            padding: const EdgeInsets.only(bottom: 16),
            child: Column(children: [
              CircleAvatar(
                radius: 38,
                backgroundColor: theme.colorScheme.primary,
                child: Text(initial, style: TextStyle(fontSize: 30, fontWeight: FontWeight.w700, color: theme.colorScheme.onPrimary)),
              ),
              const SizedBox(height: 10),
              Text(name, textAlign: TextAlign.center, style: theme.textTheme.titleLarge?.copyWith(fontWeight: FontWeight.w800)),
              Text(data['code'] as String? ?? '', style: TextStyle(color: theme.colorScheme.onSurfaceVariant)),
            ]),
          ),
          Section(app.tr('Thông tin cá nhân', 'Personal details'), icon: Icons.person_outline, children: [
            Info(app.tr('Ngày sinh', 'Date of birth'), date(data['dateOfBirth'])),
            Info(app.tr('Giới tính', 'Sex'), data['gender'] as String?),
            Info(app.tr('Điện thoại', 'Phone'), data['phone'] as String?),
            Info(app.tr('Địa chỉ', 'Address'), data['address'] as String?),
            Info(app.tr('Nhóm máu', 'Blood group'), data['bloodGroup'] as String?),
            Info(app.tr('Dị ứng', 'Allergies'), data['allergies'] as String?, bold: true),
          ]),
          if (insurance != null)
            Section(app.tr('Thẻ BHYT', 'Health insurance card'), icon: Icons.credit_card, children: [
              Info(app.tr('Số thẻ', 'Card number'), insurance['cardNo'] as String?, bold: true),
              Info(app.tr('Nơi đăng ký KCB', 'Registered facility'), insurance['facility'] as String?),
              Info(app.tr('Giá trị từ', 'Valid from'), date(insurance['from'])),
              Info(app.tr('Đến', 'Valid to'), date(insurance['to'])),
            ]),
          Card(
            child: Column(children: [
              menu(Icons.vaccines_outlined, app.tr('Lịch sử tiêm chủng', 'Vaccinations'), const VaccinationsScreen()),
              const Divider(),
              menu(Icons.lock_outline, app.tr('Đổi mật khẩu', 'Change password'), const PasswordScreen()),
              if ((app.config['phone'] as String? ?? '').isNotEmpty) ...[
                const Divider(),
                ListTile(
                  leading: const IconBadge(Icons.support_agent, size: 40),
                  title: Text('${app.tr('Liên hệ', 'Contact')}: ${app.config['phone']}', style: const TextStyle(fontWeight: FontWeight.w600)),
                  subtitle: Text(app.config['address'] as String? ?? ''),
                ),
              ],
            ]),
          ),
          const SizedBox(height: 4),
          OutlinedButton.icon(icon: const Icon(Icons.logout), label: Text(app.tr('Đăng xuất', 'Sign out')), onPressed: app.signOut),
          TextButton(
            onPressed: () => runAction(context, () => app.signOut(everywhere: true)),
            child: Text(app.tr('Đăng xuất khỏi mọi thiết bị', 'Sign out of all devices')),
          ),
        ];
      },
    );
  }
}

class VaccinationsScreen extends StatelessWidget {
  const VaccinationsScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    return Scaffold(
      appBar: AppBar(title: Text(app.tr('Lịch sử tiêm chủng', 'Vaccinations'))),
      body: Loader(
        load: () => app.api.get('vaccinations'),
        builder: (context, data, reload) => [
          if ((data as List).isEmpty) Empty(app.tr('Chưa có mũi tiêm nào.', 'No vaccinations recorded.'), icon: Icons.vaccines_outlined),
          for (final v in data.cast<Json>())
            Section('${v['vaccine']} · ${app.tr('mũi', 'dose')} ${v['doseNo']}', icon: Icons.vaccines_outlined, children: [
              Info(app.tr('Ngày tiêm', 'Given on'), date(v['givenAt'])),
              Info(app.tr('Số lô', 'Lot'), v['lotNo'] as String?),
              Info(app.tr('Vị trí', 'Site'), v['site'] as String?),
              Info(app.tr('Phản ứng', 'Reaction'), v['reaction'] as String?),
              Info(app.tr('Hẹn mũi tiếp', 'Next dose due'), date(v['nextDueDate']), bold: true),
            ]),
        ],
      ),
    );
  }
}

class PasswordScreen extends StatefulWidget {
  const PasswordScreen({super.key});

  @override
  State<PasswordScreen> createState() => _PasswordScreenState();
}

class _PasswordScreenState extends State<PasswordScreen> {
  final _current = TextEditingController();
  final _next = TextEditingController();
  final _again = TextEditingController();

  @override
  void dispose() {
    _current.dispose();
    _next.dispose();
    _again.dispose();
    super.dispose();
  }

  Future<void> _save() async {
    final app = AppScope.of(context);
    if (_next.text.length < 8 || _next.text != _again.text) {
      showMessage(context, app.tr('Mật khẩu mới từ 8 ký tự và hai lần nhập phải giống nhau.', 'The new password needs 8+ characters and both entries must match.'));
      return;
    }
    final done = await runAction(context, () async {
      final session = await app.api.post('password', {'currentPassword': _current.text, 'newPassword': _next.text});
      await app.signIn(session as Json);
    });
    if (done && mounted) {
      showMessage(context, app.tr('Đã đổi mật khẩu. Các thiết bị khác phải đăng nhập lại.', 'Password changed. Other devices must sign in again.'));
      Navigator.pop(context);
    }
  }

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    InputDecoration label(String vi, String en) => InputDecoration(labelText: app.tr(vi, en));
    return Scaffold(
      appBar: AppBar(title: Text(app.tr('Đổi mật khẩu', 'Change password'))),
      body: ListView(padding: const EdgeInsets.all(16), children: [
        TextField(controller: _current, obscureText: true, decoration: label('Mật khẩu hiện tại', 'Current password')),
        const SizedBox(height: 12),
        TextField(controller: _next, obscureText: true, decoration: label('Mật khẩu mới', 'New password')),
        const SizedBox(height: 12),
        TextField(controller: _again, obscureText: true, decoration: label('Nhập lại mật khẩu mới', 'Repeat the new password')),
        const SizedBox(height: 16),
        FilledButton(onPressed: _save, child: Text(app.tr('Lưu', 'Save'))),
      ]),
    );
  }
}

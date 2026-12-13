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
    return Loader(
      load: () => app.api.get('me'),
      builder: (context, data, reload) {
        final insurance = data['insurance'] as Json?;
        return [
          Section(data['fullName'] as String, children: [
            Info(app.tr('Mã người bệnh', 'Patient code'), data['code'] as String?),
            Info(app.tr('Ngày sinh', 'Date of birth'), date(data['dateOfBirth'])),
            Info(app.tr('Giới tính', 'Sex'), data['gender'] as String?),
            Info(app.tr('Điện thoại', 'Phone'), data['phone'] as String?),
            Info(app.tr('Địa chỉ', 'Address'), data['address'] as String?),
            Info(app.tr('Nhóm máu', 'Blood group'), data['bloodGroup'] as String?),
            Info(app.tr('Dị ứng', 'Allergies'), data['allergies'] as String?, bold: true),
          ]),
          if (insurance != null)
            Section(app.tr('Thẻ BHYT', 'Health insurance card'), children: [
              Info(app.tr('Số thẻ', 'Card number'), insurance['cardNo'] as String?, bold: true),
              Info(app.tr('Nơi đăng ký KCB', 'Registered facility'), insurance['facility'] as String?),
              Info(app.tr('Giá trị từ', 'Valid from'), date(insurance['from'])),
              Info(app.tr('Đến', 'Valid to'), date(insurance['to'])),
            ]),
          Card(
            child: Column(children: [
              ListTile(
                leading: const Icon(Icons.vaccines_outlined),
                title: Text(app.tr('Lịch sử tiêm chủng', 'Vaccinations')),
                trailing: const Icon(Icons.chevron_right),
                onTap: () => Navigator.push(context, MaterialPageRoute<void>(builder: (_) => const VaccinationsScreen())),
              ),
              ListTile(
                leading: const Icon(Icons.lock_outline),
                title: Text(app.tr('Đổi mật khẩu', 'Change password')),
                trailing: const Icon(Icons.chevron_right),
                onTap: () => Navigator.push(context, MaterialPageRoute<void>(builder: (_) => const PasswordScreen())),
              ),
              if ((app.config['phone'] as String? ?? '').isNotEmpty)
                ListTile(
                  leading: const Icon(Icons.support_agent),
                  title: Text('${app.tr('Liên hệ', 'Contact')}: ${app.config['phone']}'),
                  subtitle: Text(app.config['address'] as String? ?? ''),
                ),
            ]),
          ),
          const SizedBox(height: 12),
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
          if ((data as List).isEmpty) Empty(app.tr('Chưa có mũi tiêm nào.', 'No vaccinations recorded.')),
          for (final v in data.cast<Json>())
            Section('${v['vaccine']} · ${app.tr('mũi', 'dose')} ${v['doseNo']}', children: [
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
        TextField(controller: _next, obscureText: true, decoration: label('Mật khẩu mới', 'New password')),
        TextField(controller: _again, obscureText: true, decoration: label('Nhập lại mật khẩu mới', 'Repeat the new password')),
        const SizedBox(height: 16),
        FilledButton(onPressed: _save, child: Text(app.tr('Lưu', 'Save'))),
      ]),
    );
  }
}

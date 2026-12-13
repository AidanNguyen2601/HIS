import 'package:material_ui/material_ui.dart';

import '../api.dart';
import '../app_state.dart';
import '../widgets.dart';
import 'booking.dart';

/// Đăng nhập; chưa có tài khoản thì kích hoạt bằng mã nhận ở quầy tiếp đón
class LoginScreen extends StatefulWidget {
  const LoginScreen({super.key});

  @override
  State<LoginScreen> createState() => _LoginScreenState();
}

class _LoginScreenState extends State<LoginScreen> {
  final _form = GlobalKey<FormState>();
  final _code = TextEditingController();
  final _password = TextEditingController();
  final _activation = TextEditingController();
  DateTime? _birthday;
  bool _activating = false;
  bool _busy = false;

  @override
  void dispose() {
    _code.dispose();
    _password.dispose();
    _activation.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    final app = AppScope.of(context);
    if (!_form.currentState!.validate()) return;
    if (_activating && _birthday == null) {
      showMessage(context, app.tr('Chọn ngày sinh.', 'Choose your date of birth.'));
      return;
    }
    setState(() => _busy = true);
    await runAction(context, () async {
      final session = _activating
          ? await app.api.post('activate', {
              'patientCode': _code.text.trim(),
              'dateOfBirth': _birthday!.toIso8601String(),
              'activationCode': _activation.text.trim(),
              'password': _password.text,
            })
          : await app.api.post('login', {'patientCode': _code.text.trim(), 'password': _password.text});
      await app.signIn(session as Json);
    });
    if (mounted) setState(() => _busy = false);
  }

  @override
  Widget build(BuildContext context) {
    final app = AppScope.of(context);
    String? required(String? v) => v == null || v.trim().isEmpty ? app.tr('Không được để trống', 'Required') : null;

    return Scaffold(
      appBar: AppBar(actions: const [LanguageButton()]),
      body: SafeArea(
        child: Form(
          key: _form,
          child: ListView(padding: const EdgeInsets.all(24), children: [
            Icon(Icons.local_hospital, size: 56, color: Theme.of(context).colorScheme.primary),
            const SizedBox(height: 8),
            Text(app.hospitalName, textAlign: TextAlign.center, style: Theme.of(context).textTheme.titleLarge),
            Text(_activating ? app.tr('Kích hoạt tài khoản', 'Activate your account') : app.tr('Dành cho người bệnh', 'For patients'),
                textAlign: TextAlign.center),
            const SizedBox(height: 24),
            TextFormField(
              key: const Key('patientCode'),
              controller: _code,
              textCapitalization: TextCapitalization.characters,
              autocorrect: false,
              decoration: InputDecoration(labelText: app.tr('Mã người bệnh (BN…)', 'Patient code (BN…)')),
              validator: required,
            ),
            if (_activating) ...[
              ListTile(
                contentPadding: EdgeInsets.zero,
                title: Text(_birthday == null ? app.tr('Ngày sinh', 'Date of birth') : date(_birthday!.toIso8601String())),
                trailing: const Icon(Icons.calendar_month),
                onTap: () async {
                  final picked = await showDatePicker(
                    context: context,
                    initialDate: _birthday ?? DateTime(1990),
                    firstDate: DateTime(1900),
                    lastDate: DateTime.now(),
                  );
                  if (picked != null) setState(() => _birthday = picked);
                },
              ),
              TextFormField(
                controller: _activation,
                autocorrect: false,
                decoration: InputDecoration(labelText: app.tr('Mã kích hoạt nhận ở quầy', 'Activation code from the desk')),
                validator: required,
              ),
            ],
            TextFormField(
              key: const Key('password'),
              controller: _password,
              obscureText: true,
              decoration: InputDecoration(labelText: _activating ? app.tr('Đặt mật khẩu (từ 8 ký tự)', 'Choose a password (8+ characters)') : app.tr('Mật khẩu', 'Password')),
              validator: (v) => _activating && (v?.length ?? 0) < 8 ? app.tr('Tối thiểu 8 ký tự', 'At least 8 characters') : required(v),
              onFieldSubmitted: (_) => _submit(),
            ),
            const SizedBox(height: 20),
            FilledButton(
              key: const Key('submit'),
              onPressed: _busy ? null : _submit,
              child: Text(_activating ? app.tr('Kích hoạt', 'Activate') : app.tr('Đăng nhập', 'Sign in')),
            ),
            TextButton(
              onPressed: () => setState(() => _activating = !_activating),
              child: Text(_activating
                  ? app.tr('Đã có tài khoản? Đăng nhập', 'Already registered? Sign in')
                  : app.tr('Có mã kích hoạt? Tạo tài khoản', 'Have an activation code? Create an account')),
            ),
            if (app.config['guestBooking'] == true)
              OutlinedButton.icon(
                icon: const Icon(Icons.event_available),
                label: Text(app.tr('Đặt lịch khám không cần tài khoản', 'Book a visit without an account')),
                onPressed: () => Navigator.push(context, MaterialPageRoute<void>(builder: (_) => const BookingScreen(guest: true))),
              ),
          ]),
        ),
      ),
    );
  }
}

import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import '../api.dart';
import '../app_state.dart';
import '../theme.dart';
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
    final theme = Theme.of(context);
    String? required(String? v) => v == null || v.trim().isEmpty ? app.tr('Không được để trống', 'Required') : null;
    const gap = SizedBox(height: 12);

    return AnnotatedRegion<SystemUiOverlayStyle>(
      // Đầu trang màu đậm: biểu tượng thanh trạng thái màu trắng
      value: SystemUiOverlayStyle.light,
      child: Scaffold(
      body: Form(
        key: _form,
        child: SingleChildScrollView(
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Container(
              decoration: const BoxDecoration(gradient: brandGradient, borderRadius: BorderRadius.vertical(bottom: Radius.circular(32))),
              child: SafeArea(
                bottom: false,
                child: Padding(
                  padding: const EdgeInsets.fromLTRB(24, 4, 12, 28),
                  child: Column(children: [
                    const Align(alignment: Alignment.centerRight, child: LanguageButton(color: Colors.white)),
                    Container(
                      width: 72,
                      height: 72,
                      decoration: BoxDecoration(color: Colors.white, borderRadius: BorderRadius.circular(22)),
                      child: const Icon(Icons.health_and_safety, size: 42, color: brand),
                    ),
                    const SizedBox(height: 14),
                    Text(app.hospitalName,
                        textAlign: TextAlign.center,
                        style: theme.textTheme.titleLarge?.copyWith(color: Colors.white, fontWeight: FontWeight.w800)),
                    const SizedBox(height: 4),
                    Text(_activating ? app.tr('Kích hoạt tài khoản', 'Activate your account') : app.tr('Dành cho người bệnh', 'For patients'),
                        style: TextStyle(color: Colors.white.withValues(alpha: 0.85))),
                  ]),
                ),
              ),
            ),
            Padding(
              padding: const EdgeInsets.fromLTRB(24, 24, 24, 24),
              child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                TextFormField(
                  key: const Key('patientCode'),
                  controller: _code,
                  textCapitalization: TextCapitalization.characters,
                  autocorrect: false,
                  decoration: InputDecoration(labelText: app.tr('Mã người bệnh (BN…)', 'Patient code (BN…)'), prefixIcon: const Icon(Icons.badge_outlined)),
                  validator: required,
                ),
                gap,
                if (_activating) ...[
                  InkWell(
                    borderRadius: BorderRadius.circular(14),
                    onTap: () async {
                      final picked = await showDatePicker(
                        context: context,
                        initialDate: _birthday ?? DateTime(1990),
                        firstDate: DateTime(1900),
                        lastDate: DateTime.now(),
                      );
                      if (picked != null) setState(() => _birthday = picked);
                    },
                    child: InputDecorator(
                      decoration: const InputDecoration(prefixIcon: Icon(Icons.cake_outlined)),
                      child: Text(_birthday == null ? app.tr('Ngày sinh', 'Date of birth') : date(_birthday!.toIso8601String())),
                    ),
                  ),
                  gap,
                  TextFormField(
                    controller: _activation,
                    autocorrect: false,
                    decoration: InputDecoration(labelText: app.tr('Mã kích hoạt nhận ở quầy', 'Activation code from the desk'), prefixIcon: const Icon(Icons.key_outlined)),
                    validator: required,
                  ),
                  gap,
                ],
                TextFormField(
                  key: const Key('password'),
                  controller: _password,
                  obscureText: true,
                  decoration: InputDecoration(
                      labelText: _activating ? app.tr('Đặt mật khẩu (từ 8 ký tự)', 'Choose a password (8+ characters)') : app.tr('Mật khẩu', 'Password'),
                      prefixIcon: const Icon(Icons.lock_outline)),
                  validator: (v) => _activating && (v?.length ?? 0) < 8 ? app.tr('Tối thiểu 8 ký tự', 'At least 8 characters') : required(v),
                  onFieldSubmitted: (_) => _submit(),
                ),
                const SizedBox(height: 20),
                FilledButton(
                  key: const Key('submit'),
                  onPressed: _busy ? null : _submit,
                  child: Text(_activating ? app.tr('Kích hoạt', 'Activate') : app.tr('Đăng nhập', 'Sign in')),
                ),
                const SizedBox(height: 4),
                TextButton(
                  onPressed: () => setState(() => _activating = !_activating),
                  child: Text(_activating
                      ? app.tr('Đã có tài khoản? Đăng nhập', 'Already registered? Sign in')
                      : app.tr('Có mã kích hoạt? Tạo tài khoản', 'Have an activation code? Create an account')),
                ),
                if (app.config['guestBooking'] == true) ...[
                  const SizedBox(height: 12),
                  OutlinedButton.icon(
                    icon: const Icon(Icons.event_available),
                    label: Text(app.tr('Đặt lịch khám không cần tài khoản', 'Book a visit without an account')),
                    onPressed: () => Navigator.push(context, MaterialPageRoute<void>(builder: (_) => const BookingScreen(guest: true))),
                  ),
                ],
              ]),
            ),
          ]),
        ),
      ),
      ),
    );
  }
}

import 'package:material_ui/material_ui.dart';

import 'api.dart';
import 'app_state.dart';
import 'screens/home.dart';
import 'screens/login.dart';

void main() {
  WidgetsFlutterBinding.ensureInitialized();
  final state = AppState(api: ApiClient(), store: SecureSessionStore());
  state.start();
  runApp(PatientApp(state: state));
}

class PatientApp extends StatelessWidget {
  const PatientApp({super.key, required this.state});

  final AppState state;

  @override
  Widget build(BuildContext context) {
    return AppScope(
      state: state,
      child: ListenableBuilder(
        listenable: state,
        builder: (context, _) => MaterialApp(
          // Đăng nhập / đăng xuất thì bỏ mọi màn hình đang mở chồng lên
          key: ValueKey(state.signedIn),
          title: 'HIS',
          debugShowCheckedModeBanner: false,
          theme: ThemeData(colorSchemeSeed: const Color(0xFF1B5FCB), useMaterial3: true),
          darkTheme: ThemeData(colorSchemeSeed: const Color(0xFF1B5FCB), useMaterial3: true, brightness: Brightness.dark),
          locale: Locale(state.language),
          supportedLocales: const [Locale('vi'), Locale('en')],
          localizationsDelegates: GlobalMaterialLocalizations.delegates,
          home: !state.ready
              ? const Scaffold(body: Center(child: CircularProgressIndicator()))
              : state.signedIn
                  ? const HomeShell()
                  : const LoginScreen(),
        ),
      ),
    );
  }
}

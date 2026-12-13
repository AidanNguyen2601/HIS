import 'package:material_ui/material_ui.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:url_launcher/url_launcher.dart';

import 'api.dart';

/// Nơi lưu token và ngôn ngữ; kiểm thử thay bằng bộ nhớ
abstract class SessionStore {
  Future<String?> read(String key);
  Future<void> write(String key, String? value);
}

class SecureSessionStore implements SessionStore {
  final _storage = const FlutterSecureStorage();

  @override
  Future<String?> read(String key) => _storage.read(key: key);

  @override
  Future<void> write(String key, String? value) =>
      value == null ? _storage.delete(key: key) : _storage.write(key: key, value: value);
}

/// Trạng thái chung: phiên đăng nhập, ngôn ngữ, cấu hình bệnh viện
class AppState extends ChangeNotifier {
  AppState({required this.api, required this.store, Future<bool> Function(Uri)? openUrl})
      : openUrl = openUrl ?? ((uri) => launchUrl(uri, mode: LaunchMode.externalApplication)) {
    api.onSessionEnded = () => _setSession(null, null);
  }

  final ApiClient api;
  final SessionStore store;

  /// Mở trang thanh toán bằng trình duyệt; kiểm thử thay bằng hàm ghi lại địa chỉ
  final Future<bool> Function(Uri) openUrl;

  bool ready = false;
  String? fullName;
  Json config = const {};

  bool get signedIn => api.token != null;
  String get language => api.language;
  String get hospitalName => config['hospitalName'] as String? ?? 'HIS';

  String tr(String vi, String en) => language == 'en' ? en : vi;

  Future<void> start() async {
    try {
      api.language = await store.read('language') ?? 'vi';
      api.token = await store.read('token');
      fullName = await store.read('name');
    } on Exception {
      // Kho bảo mật hỏng (ví dụ khôi phục từ máy khác): coi như chưa đăng nhập
      api.token = null;
    }
    ready = true;
    notifyListeners();
    await loadConfig();
  }

  Future<void> loadConfig() async {
    try {
      config = await api.get('config') as Json;
      notifyListeners();
    } on ApiException {
      // Chưa có mạng: các màn hình tự báo lỗi khi tải
    }
  }

  Future<void> signIn(Json session) => _setSession(session['token'] as String, session['fullName'] as String?);

  Future<void> signOut({bool everywhere = false}) async {
    if (everywhere) await api.post('logout');
    await _setSession(null, null);
  }

  Future<void> setLanguage(String code) async {
    api.language = code;
    notifyListeners();
    await store.write('language', code);
    await loadConfig();
  }

  Future<void> _setSession(String? token, String? name) async {
    api.token = token;
    fullName = name;
    notifyListeners();
    await store.write('token', token);
    await store.write('name', name);
  }
}

/// Đưa [AppState] xuống cây widget
class AppScope extends InheritedNotifier<AppState> {
  const AppScope({super.key, required AppState state, required super.child}) : super(notifier: state);

  static AppState of(BuildContext context) => context.dependOnInheritedWidgetOfExactType<AppScope>()!.notifier!;
}

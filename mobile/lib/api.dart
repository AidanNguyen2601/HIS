import 'dart:async';
import 'dart:convert';

import 'package:http/http.dart' as http;

/// Địa chỉ máy chủ HIS, đặt khi build: flutter build apk --dart-define=HIS_URL=https://his.benhvien.vn
/// Mặc định trỏ về máy đang chạy máy ảo Android.
const serverUrl = String.fromEnvironment('HIS_URL', defaultValue: 'http://10.0.2.2:8150');

/// Lỗi có thể đưa thẳng cho người dùng đọc
class ApiException implements Exception {
  ApiException(this.status, this.message);

  /// 0: không kết nối được máy chủ
  final int status;
  final String message;

  @override
  String toString() => message;
}

typedef Json = Map<String, dynamic>;

class ApiClient {
  ApiClient({http.Client? client, this.baseUrl = serverUrl}) : _http = client ?? http.Client();

  final http.Client _http;
  final String baseUrl;

  String? token;
  String language = 'vi';

  /// Gọi khi máy chủ không còn nhận token (hết hạn, đổi mật khẩu ở nơi khác, tài khoản bị khóa)
  void Function()? onSessionEnded;

  Future<dynamic> get(String path) => _send('GET', path);

  Future<dynamic> post(String path, [Json? body]) => _send('POST', path, body);

  Future<dynamic> _send(String method, String path, [Json? body]) async {
    final request = http.Request(method, Uri.parse('$baseUrl/api/patient/$path'));
    request.headers['Accept'] = 'application/json';
    request.headers['Accept-Language'] = language;
    final sentToken = token;
    if (sentToken != null) request.headers['Authorization'] = 'Bearer $sentToken';
    if (body != null) {
      request.headers['Content-Type'] = 'application/json; charset=utf-8';
      request.body = jsonEncode(body);
    }

    final http.Response response;
    try {
      response = await http.Response.fromStream(await _http.send(request).timeout(const Duration(seconds: 20)));
    } on Exception {
      throw ApiException(0, _text('Không kết nối được máy chủ. Kiểm tra mạng rồi thử lại.', 'Cannot reach the server. Check your network and try again.'));
    }

    dynamic data;
    try {
      data = response.bodyBytes.isEmpty ? null : jsonDecode(utf8.decode(response.bodyBytes));
    } on FormatException {
      data = null;
    }
    if (response.statusCode >= 200 && response.statusCode < 300) return data;

    // Đăng nhập sai cũng trả 401 nhưng lúc đó chưa có token
    if (response.statusCode == 401 && sentToken != null) {
      token = null;
      onSessionEnded?.call();
    }
    throw ApiException(response.statusCode, _message(response.statusCode, data));
  }

  String _message(int status, dynamic data) {
    if (data is Map && data['error'] is String) return data['error'] as String;
    return switch (status) {
      401 => _text('Phiên đăng nhập đã hết. Đăng nhập lại.', 'Your session has ended. Sign in again.'),
      404 => _text('Không tìm thấy, hoặc bệnh viện chưa bật tính năng này.', 'Not found, or the hospital has not enabled this feature.'),
      429 => _text('Bạn thao tác quá nhanh. Đợi một phút rồi thử lại.', 'Too many attempts. Wait a minute and try again.'),
      _ => _text('Máy chủ gặp lỗi ($status). Thử lại sau.', 'The server reported an error ($status). Try again later.'),
    };
  }

  String _text(String vi, String en) => language == 'en' ? en : vi;
}

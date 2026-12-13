import 'dart:convert';

import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

import 'package:his_patient/api.dart';
import 'package:his_patient/app_state.dart';
import 'package:his_patient/main.dart';
import 'package:his_patient/widgets.dart';

class MemoryStore implements SessionStore {
  final values = <String, String>{};

  @override
  Future<String?> read(String key) async => values[key];

  @override
  Future<void> write(String key, String? value) async {
    if (value == null) {
      values.remove(key);
    } else {
      values[key] = value;
    }
  }
}

http.Response json(Object body, [int status = 200]) =>
    http.Response.bytes(utf8.encode(jsonEncode(body)), status, headers: {'content-type': 'application/json; charset=utf-8'});

/// Máy chủ giả: đúng mật khẩu thì cấp token, token khác "tot" bị từ chối
final requests = <http.Request>[];

MockClient server({bool expired = false}) => MockClient((request) async {
      requests.add(request);
      final path = request.url.path.replaceFirst('/api/patient/', '');
      if (path == 'config') return json({'hospitalName': 'Bệnh viện Thử', 'guestBooking': true});
      if (path == 'login') {
        final body = jsonDecode(request.body) as Map;
        return body['password'] == 'dung-mat-khau'
            ? json({'token': 'tot', 'fullName': 'NGUYỄN VĂN A'})
            : json({'error': 'Thông tin đăng nhập không đúng.'}, 401);
      }
      if (expired || request.headers['Authorization'] != 'Bearer tot') return http.Response('', 401);
      if (path == 'home') {
        return json({
          'upcoming': [
            {'id': 1, 'number': 'LH001', 'scheduledAt': '2026-12-20T08:30:00', 'room': 'Phòng khám Nội'}
          ],
          'queues': [],
          'ticket': null,
          'due': 1234000,
        });
      }
      if (path == 'rooms') {
        return json([
          {'id': 3, 'name': 'Phòng khám Nội', 'department': 'Khám bệnh'}
        ]);
      }
      if (path == 'me') return json({'phone': '0900000000'});
      if (path == 'doctors') {
        return json([
          {
            'id': 9,
            'name': 'BS.CKI Lê Văn B',
            'dates': [for (var i = 0; i < 40; i++) DateTime.now().add(Duration(days: i)).toIso8601String().substring(0, 10)],
          }
        ]);
      }
      if (path == 'slots') {
        return json([
          {'at': '2026-12-20T08:00:00', 'left': 0},
          {'at': '2026-12-20T08:30:00', 'left': 2},
        ]);
      }
      if (path == 'appointments' && request.method == 'POST') {
        return json({'id': 2, 'number': 'LH002', 'scheduledAt': '2026-12-20T08:30:00'});
      }
      if (path == 'appointments') {
        return json([
          {'id': 1, 'number': 'LH001', 'scheduledAt': '2026-12-20T08:30:00', 'room': 'Phòng khám Nội', 'status': 'Đã đặt', 'ticket': 7, 'canCancel': true, 'canCheckIn': false}
        ]);
      }
      return json([]);
    });

Future<(AppState, MemoryStore)> start(WidgetTester tester, {bool expired = false, String? token}) async {
  requests.clear();
  // Cỡ màn hình điện thoại, không dùng khung 800x600 mặc định
  tester.view.physicalSize = const Size(1080, 2400);
  tester.view.devicePixelRatio = 2.625;
  addTearDown(tester.view.reset);
  final store = MemoryStore();
  if (token != null) store.values['token'] = token;
  final state = AppState(api: ApiClient(client: server(expired: expired), baseUrl: 'http://his.test'), store: store);
  await state.start();
  await tester.pumpWidget(PatientApp(state: state));
  await tester.pumpAndSettle();
  return (state, store);
}

void main() {
  testWidgets('sai mật khẩu thì báo lỗi, đúng thì vào trang chủ và lưu token', (tester) async {
    final (_, store) = await start(tester);
    expect(find.text('Bệnh viện Thử'), findsOneWidget);

    await tester.enterText(find.byKey(const Key('patientCode')), 'BN26000001');
    await tester.enterText(find.byKey(const Key('password')), 'sai');
    await tester.tap(find.byKey(const Key('submit')));
    await tester.pumpAndSettle();
    expect(find.text('Thông tin đăng nhập không đúng.'), findsOneWidget);
    expect(store.values['token'], isNull);

    await tester.enterText(find.byKey(const Key('password')), 'dung-mat-khau');
    await tester.tap(find.byKey(const Key('submit')));
    await tester.pumpAndSettle();
    expect(find.textContaining('NGUYỄN VĂN A'), findsOneWidget);
    expect(find.textContaining('1.234.000 đ'), findsOneWidget);
    expect(find.textContaining('20/12/2026 08:30'), findsOneWidget);
    expect(store.values['token'], 'tot');
  });

  testWidgets('token hết hiệu lực thì quay về màn hình đăng nhập', (tester) async {
    final (state, store) = await start(tester, expired: true, token: 'tot');
    expect(state.signedIn, isFalse);
    expect(store.values['token'], isNull);
    expect(find.byKey(const Key('patientCode')), findsOneWidget);
  });

  testWidgets('đổi sang tiếng Anh: chữ trên màn hình và tiêu đề gửi lên máy chủ', (tester) async {
    await start(tester);
    await tester.tap(find.text('EN'));
    await tester.pumpAndSettle();
    expect(find.text('Sign in'), findsOneWidget);
    expect(requests.last.headers['Accept-Language'], 'en');
  });

  testWidgets('số tiếp đón hiện trên thẻ lịch hẹn, không còn nút lấy số', (tester) async {
    await start(tester, token: 'tot');
    await tester.tap(find.text('Lịch hẹn'));
    await tester.pumpAndSettle();
    expect(tester.widget<Text>(find.byKey(const Key('ticketNumber'))).data, '7');
    expect(find.text('Lấy số tiếp đón'), findsNothing);
    expect(find.text('Hủy lịch'), findsOneWidget);
  });

  testWidgets('đặt lịch theo bác sĩ: chọn phòng, bác sĩ, ngày rồi khung giờ còn chỗ', (tester) async {
    await start(tester, token: 'tot');
    await tester.tap(find.text('Đặt lịch').first);
    await tester.pumpAndSettle();
    await tester.tap(find.text('Phòng khám'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Phòng khám Nội').last);
    await tester.pumpAndSettle();
    await tester.tap(find.text('Bác sĩ'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('BS.CKI Lê Văn B').last);
    await tester.pumpAndSettle();
    await tester.tap(find.text('Chọn ngày khám'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('OK'));
    await tester.pumpAndSettle();

    expect(tester.widget<ChoiceChip>(find.widgetWithText(ChoiceChip, '08:00')).onSelected, isNull);
    await tester.tap(find.widgetWithText(ChoiceChip, '08:30'));
    await tester.pumpAndSettle();
    final submit = find.widgetWithText(FilledButton, 'Đặt lịch');
    await tester.ensureVisible(submit);
    await tester.tap(submit);
    await tester.pumpAndSettle();

    final sent = jsonDecode(requests.singleWhere((r) => r.method == 'POST').body) as Map;
    expect(sent['roomId'], 3);
    expect(sent['doctorId'], 9);
    expect(sent['scheduledAt'], startsWith('2026-12-20T08:30'));
  });

  test('định dạng tiền và số lượng', () {
    expect(money(0), '0 đ');
    expect(money(-1500000), '-1.500.000 đ');
    expect(quantity(2), '2');
    expect(quantity(1.5), '1,5');
  });
}

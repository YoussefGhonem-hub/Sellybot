// «المسوّقين» in the orders list (orders/list.dart) on fake answers: the marketer chip shows only for a store with marketers,
// and picking one sends ?aff= with the list's request
import 'dart:convert';
import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/api.dart';
import 'package:sellybot/core/theme.dart';
import 'package:sellybot/merchant/orders/list.dart';

final gets = <Map<String, dynamic>>[];
var withAffs = true;

class _Fake implements HttpClientAdapter {
  @override
  Future<ResponseBody> fetch(RequestOptions o, Stream<Uint8List>? body, Future<void>? cancel) async {
    final a = (o.queryParameters['a'] ?? '').toString();
    if (o.method == 'GET') gets.add(Map<String, dynamic>.from(o.queryParameters));
    Object out;
    switch (a) {
      case 'orders':
        final one = o.queryParameters['aff'] == '7';
        out = {
          'total': one ? 1 : 2, 'sum': 300, 'page': 0, 'size': 10, 'counts': {'new': 2},
          'list': [
            {'id': 1, 'no': 1001, 'status': 'new', 'name': 'منة', 'phone': '01066667777', 'total': 160, 'items': 1, 'first': 'فستان', 'at': '2026-12-21T10:00:00Z', 'seen': true, 'channel': 'chat'},
            if (!one) {'id': 2, 'no': 1002, 'status': 'new', 'name': 'رحاب', 'phone': '01077778888', 'total': 140, 'items': 1, 'first': 'شنطة', 'at': '2026-12-21T10:00:00Z', 'seen': true, 'channel': 'web'},
          ],
          'affs': withAffs ? [{'id': 7, 'name': 'منى', 'code': 'MONA'}, {'id': 8, 'name': 'أحمد', 'code': 'AHMED'}] : null,
        };
      default:
        out = {'slug': 'x', 'status': 'live', 'ok': true};
    }
    return ResponseBody.fromString(jsonEncode(out), 200, headers: {Headers.contentTypeHeader: [Headers.jsonContentType]});
  }

  @override
  void close({bool force = false}) {}
}

Future<void> _show(WidgetTester t) async {
  t.view.physicalSize = const Size(390, 2400);
  t.view.devicePixelRatio = 1;
  addTearDown(t.view.reset);
  await t.pumpWidget(MaterialApp(theme: sbTheme(Brightness.light), home: const Directionality(textDirection: TextDirection.rtl, child: OrdersScreen(st: ''))));
  await t.pumpAndSettle(const Duration(milliseconds: 100));
}

void main() {
  setUpAll(() async {
    TestWidgetsFlutterBinding.ensureInitialized();
    try {
      await Api.I.init();
    } catch (_) {}
    Api.I.dio.interceptors.clear();
    Api.I.dio.httpClientAdapter = _Fake();
  });
  setUp(() {
    gets.clear();
    withAffs = true;
  });

  testWidgets('a store with marketers: the chip, and one marketer\'s orders', (t) async {
    await _show(t);
    expect(find.textContaining('رحاب', findRichText: true), findsOneWidget);
    final chip = find.text('🤝 المسوّق');
    await t.ensureVisible(chip);
    await t.tap(chip);
    await t.pumpAndSettle();
    await t.tap(find.text('منى (MONA)'));
    await t.pumpAndSettle(const Duration(milliseconds: 100));
    expect(gets.where((g) => g['a'] == 'orders').last['aff'], '7');
    expect(find.text('🤝 منى'), findsOneWidget);
    expect(find.textContaining('رحاب', findRichText: true), findsNothing);
    expect(t.takeException(), isNull);
  });

  testWidgets('a store with no marketers: no chip', (t) async {
    withAffs = false;
    await _show(t);
    expect(find.text('🤝 المسوّق'), findsNothing);
    expect(find.textContaining('منة', findRichText: true), findsOneWidget);
    expect(t.takeException(), isNull);
  });
}

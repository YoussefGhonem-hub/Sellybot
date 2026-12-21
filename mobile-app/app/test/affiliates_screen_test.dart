// «المسوّقين» (affiliates.dart) on fake answers: the page, a marketer's screen, a payment, a new marketer, light and dark, a narrow phone
import 'dart:convert';
import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/api.dart';
import 'package:sellybot/core/theme.dart';
import 'package:sellybot/merchant/shop/affiliates.dart';

final posts = <Map<String, dynamic>>[];

Map<String, dynamic> _aff(int id, String name, {String st = 'active', num due = 40}) => {
      'id': id, 'code': id == 1 ? 'AHMED' : 'SARA10', 'name': name, 'phone': id == 1 ? '01011112222' : '', 'kind': id == 1 ? '' : 'amt', 'value': id == 1 ? null : 25,
      'rule': id == 1 ? '10% من المنتجات' : '25 ج.م على كل أوردر', 'st': st, 'note': '', 'clicks': 7, 'at': '2026-12-21T10:00:00Z',
      'link': 'https://x.sellystore.online/?aff=AHMED', 'page': 'https://x.sellystore.online/aff/0123456789abcdef0123456789abcdef',
      'orders': 3, 'done': 1, 'wait': 2, 'void': 0, 'sales': 900, 'earned': 40, 'pending': 50, 'paid': 0, 'due': due,
    };

class _Fake implements HttpClientAdapter {
  @override
  Future<ResponseBody> fetch(RequestOptions o, Stream<Uint8List>? body, Future<void>? cancel) async {
    Map<String, dynamic> b = {};
    if (o.data is Map) b = Map<String, dynamic>.from(o.data as Map);
    final a = (o.queryParameters['a'] ?? b['a'] ?? '').toString();
    if (o.method == 'POST') posts.add(b);
    Object out;
    switch (a) {
      case 'state':
        out = {'slug': 'x', 'status': 'live'};
      case 'aff':
        out = {
          'set': {'on': true, 'kind': 'pct', 'value': 10, 'days': 30}, 'url': 'https://x.sellystore.online', 'max': 500,
          'sum': {'affs': 2, 'clicks': 14, 'orders': 6, 'done': 2, 'wait': 4, 'sales': 1800, 'earned': 80, 'pending': 100, 'paid': 0, 'due': 80},
          'list': [_aff(1, 'أحمد سمير'), _aff(2, 'سارة', st: 'stopped', due: 0)],
        };
      case 'aff-one':
        out = {
          ..._aff(1, 'أحمد سمير'), 'wa': 'أهلًا أحمد',
          'sales': [
            for (var i = 0; i < 12; i++) {'no': 1001 + i, 'st': i == 0 ? 'earned' : i == 1 ? 'void' : 'pending', 'stName': '', 'amt': 40, 'base': 400, 'at': '2026-12-21T10:00:00Z', 'done': '', 'order': 50 + i, 'how': i == 2 ? 'hand' : 'link', 'ost': 'new'},
          ],
          'pays': [{'id': 9, 'amt': 20, 'note': 'فودافون كاش', 'at': '2026-12-21T12:00:00Z'}],
        };
      case 'aff-save':
        out = {'ok': true, 'id': 3, 'tab': {}};
      default:
        out = {'ok': true, 'one': _aff(1, 'أحمد سمير', due: 0)};
    }
    return ResponseBody.fromString(jsonEncode(out), 200, headers: {Headers.contentTypeHeader: [Headers.jsonContentType]});
  }

  @override
  void close({bool force = false}) {}
}

Future<void> _show(WidgetTester t, {Brightness b = Brightness.light, double w = 360}) async {
  t.view.physicalSize = Size(w, 2400);
  t.view.devicePixelRatio = 1;
  addTearDown(t.view.reset);
  await t.pumpWidget(MaterialApp(theme: sbTheme(b), home: const Directionality(textDirection: TextDirection.rtl, child: AffiliatesScreen())));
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
  setUp(posts.clear);

  for (final b in [Brightness.light, Brightness.dark]) {
    testWidgets('the page: switch, commission, sums, marketers ($b)', (t) async {
      await _show(t, b: b);
      expect(find.text('المسوّقين في متجري'), findsOneWidget);
      expect(find.text('أحمد سمير'), findsOneWidget);
      expect(find.text('موقوف'), findsOneWidget);
      expect(find.textContaining('العمولة على ٩٠٠ ج.م = ٩٠ ج.م'), findsOneWidget);
      expect(find.text('ضيف مسوّق'), findsOneWidget);
      expect(t.takeException(), isNull);
    });
  }

  testWidgets('a narrow phone', (t) async {
    await _show(t, w: 320);
    expect(t.takeException(), isNull);
  });

  testWidgets('a change shows the save button and sends the setting', (t) async {
    await _show(t);
    await t.enterText(find.widgetWithText(TextField, 'النسبة'), '12');
    await t.pumpAndSettle();
    final save = find.byType(FloatingActionButton);
    expect(save, findsOneWidget);
    await t.tap(save);
    await t.pumpAndSettle();
    final s = posts.firstWhere((x) => x['a'] == 'settings');
    expect((s['settings'] as Map)['aff']['value'], 12);
    expect(t.takeException(), isNull);
  });

  testWidgets('a marketer: links, orders 10 a page, a payment', (t) async {
    await _show(t);
    await t.tap(find.text('أحمد سمير'));
    await t.pumpAndSettle();
    expect(find.text('لينكه للزباين'), findsOneWidget);
    expect(find.text('أوردر #1001'), findsOneWidget);
    expect(find.text('أوردر #1011'), findsNothing);   // the 11th is on the next page
    expect(find.text('أوردر #1003 · حطّيته بإيدك'), findsOneWidget);
    expect(find.textContaining('فودافون كاش'), findsOneWidget);
    await t.scrollUntilVisible(find.text('سجّل دفعة'), 300, scrollable: find.byType(Scrollable).first);
    await t.tap(find.text('سجّل دفعة'));
    await t.pumpAndSettle();
    expect(find.text('دفعة لـ أحمد سمير'), findsOneWidget);
    await t.tap(find.text('سجّلها'));
    await t.pumpAndSettle();
    final p = posts.firstWhere((x) => x['a'] == 'aff-pay');
    expect(p['id'], 1);
    expect(p['amount'], 40);
    expect(t.takeException(), isNull);
  });

  testWidgets('a new marketer with his own commission', (t) async {
    await _show(t);
    await t.tap(find.text('ضيف مسوّق'));
    await t.pumpAndSettle();
    expect(find.text('مسوّق جديد'), findsOneWidget);
    await t.enterText(find.widgetWithText(TextField, 'الاسم'), 'كريم');
    await t.enterText(find.widgetWithText(TextField, 'الكود في اللينك'), 'KARIM');
    await t.tap(find.text('عمولته'));
    await t.pumpAndSettle();
    await t.tap(find.text('مبلغ ثابت خاص بيه').last);
    await t.pumpAndSettle();
    await t.enterText(find.widgetWithText(TextField, 'المبلغ على كل أوردر'), '30');
    await t.tap(find.text('ضيفه'));
    await t.pumpAndSettle();
    final s = posts.firstWhere((x) => x['a'] == 'aff-save');
    expect([s['name'], s['code'], s['kind'], s['value']], ['كريم', 'KARIM', 'amt', 30]);
    expect(t.takeException(), isNull);
  });
}

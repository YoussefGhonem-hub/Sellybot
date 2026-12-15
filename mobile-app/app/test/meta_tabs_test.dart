// The admin's «مسنجر وإنستجرام» in tabs (features/meta/meta_screen.dart, the user 2026-12-15: the page was too long): each tab
// shows only its own part, the counts and the «!» on them, the pagers send their own page, light and dark, no drawing error.
// meta-admin.ashx is answered from here (a Dio adapter), so it needs no server.
import 'dart:convert';
import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/api.dart';
import 'package:sellybot/core/theme.dart';
import 'package:sellybot/features/meta/meta_screen.dart';

final calls = <RequestOptions>[];
bool ready = true;

Map<String, dynamic> _state(Map<String, dynamic> q) => {
      'appId': ready ? '1' : '',
      'hasSecret': ready,
      'agentName': ready ? 'Sellybot Care' : '',
      'agentUrl': ready ? 'https://www.facebook.com/s' : '',
      'easyOpen': ready,
      'asksWaiting': 4,
      'asksF': 'all',
      'asksPage': int.parse('${q['page'] ?? 1}'),
      'asksPages': 2,
      'asksTotal': 12,
      'asksCounts': {'pending': 4, 'problem': 5, 'done': 3, 'all': 12},
      'asks': [
        for (var i = 0; i < 10; i++)
          {'store': 100 + i, 'slug': 'store-$i', 'storeName': 'متجر رقم $i', 'status': 'pending', 'note': '', 'updatedAt': '2026-12-15T09:00:00Z', 'pageUrl': 'https://www.facebook.com/x$i', 'igUser': '', 'fb': {'allowed': true}, 'ig': {'allowed': true}},
      ],
      'linksAll': 25,
      'linksPage': int.parse('${q['lpage'] ?? 1}'),
      'linksPages': 3,
      'linksTotal': 25,
      'links': [
        for (var i = 0; i < 10; i++) {'storeId': i, 'store': 'متجر $i', 'slug': 's-$i', 'channel': i.isOdd ? 'ig' : 'fb', 'account': '55$i', 'name': 'صفحة مربوطة $i', 'enabled': true, 'status': '', 'lastAt': ''},
      ],
      'site': {'fb': <String, dynamic>{}, 'ig': <String, dynamic>{}},
    };

class _Fake implements HttpClientAdapter {
  @override
  Future<ResponseBody> fetch(RequestOptions o, Stream<Uint8List>? body, Future<void>? cancel) async {
    final meta = o.path.contains('meta-admin');
    if (meta) calls.add(o);
    return ResponseBody.fromString(jsonEncode(meta ? _state(o.queryParameters) : {}), 200, headers: {Headers.contentTypeHeader: ['application/json']});
  }

  @override
  void close({bool force = false}) {}
}

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();
  setUpAll(() async {
    await Api.I.init();
    Api.I.dio
      ..interceptors.clear()   // the cookies' encrypted store isn't here
      ..httpClientAdapter = _Fake();
  });

  for (final b in Brightness.values) {
    testWidgets('one part a tab (${b.name})', (t) async {
      t.view.physicalSize = const Size(1080, 2400);
      t.view.devicePixelRatio = 3;
      addTearDown(t.view.reset);
      ready = true;
      calls.clear();

      Future<void> settle() async {
        for (var i = 0; i < 12; i++) {
          await t.runAsync(() => Future<void>.delayed(const Duration(milliseconds: 10)));   // dio answers outside the test's clock
          await t.pump(const Duration(milliseconds: 100));
        }
      }

      Future<void> open(String k) async {
        final f = find.byKey(ValueKey('meta-tab-$k'));
        await t.ensureVisible(f);
        await settle();
        await t.tap(f);
        await settle();
      }

      Future<void> show() async {
        await t.pumpWidget(MaterialApp(
          key: UniqueKey(),
          theme: sbTheme(b),
          home: const Directionality(textDirection: TextDirection.rtl, child: MetaScreen()),
        ));
        await settle();
      }

      await show();
      final ask = find.text('متجر رقم 0'), link = find.text('صفحة مربوطة 0'), own = find.text('صفحة Sellybot نفسها'), account = find.text('الحساب اللي التجار بيضيفوه'), app = find.text('تطبيق Meta بتاع Sellybot');
      expect(ask, findsOneWidget);
      expect([link, own, account, app].every((f) => f.evaluate().isEmpty), isTrue);
      expect(find.descendant(of: find.byKey(const ValueKey('meta-tab-asks')), matching: find.text('٤')), findsOneWidget);
      expect(find.descendant(of: find.byKey(const ValueKey('meta-tab-links')), matching: find.text('٢٥')), findsOneWidget);
      expect(find.byIcon(Icons.error_rounded), findsNothing);

      await open('links');
      expect(link, findsOneWidget);
      expect(ask, findsNothing);
      await t.scrollUntilVisible(find.text('٢'), 400, scrollable: find.descendant(of: find.byType(ListView), matching: find.byType(Scrollable)).first);
      await settle();
      await t.tap(find.text('٢').last);
      await settle();
      expect(calls.last.queryParameters['lpage'], '2');
      expect(calls.last.queryParameters['page'], '1');

      await open('site');
      expect(own, findsOneWidget);
      expect(link, findsNothing);

      await open('setup');
      expect(account, findsOneWidget);
      expect(find.text('Sellybot Care'), findsOneWidget);
      expect(app, findsNothing);

      // the account and the Meta app missing: «!» on «الإعدادات», and the app's values are there
      ready = false;
      await show();
      expect(find.byIcon(Icons.error_rounded), findsOneWidget);
      await open('setup');
      await t.scrollUntilVisible(app, 200, scrollable: find.descendant(of: find.byType(ListView), matching: find.byType(Scrollable)).first);
      expect(app, findsOneWidget);
      expect(t.takeException(), isNull);
      await t.pumpWidget(const SizedBox());
      await t.pump(const Duration(seconds: 1));
    });
  }
}

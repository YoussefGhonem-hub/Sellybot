// «واتساب» and «مسنجر وإنستجرام» in tabs (wa_screen.dart, meta_screen.dart; the user, 2026-12-28): every tab opens on its own part,
// a link's tab (?tab=) opens it, the two feature tabs follow the plan (me.hide), «صفحتك وحسابك» comes first once a Page is linked,
// light and dark, no drawing error. The api is answered from here (a Dio adapter), so it needs no server.
import 'dart:convert';
import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/api.dart';
import 'package:sellybot/core/me.dart';
import 'package:sellybot/core/theme.dart';
import 'package:sellybot/merchant/channels/meta_screen.dart';
import 'package:sellybot/merchant/channels/wa_screen.dart';

bool fbLinked = false;

Map<String, dynamic> _answer(String path) {
  if (path.contains('wa-lines')) {
    return {
      'mainConnected': true, 'team': <String>[], 'ownerPhone': '201011111111',
      'lines': [{'id': 1, 'index': 1, 'label': '01001234567', 'main': true, 'linked': true, 'works': true, 'assigned': true, 'staff': '', 'stats': {'chats': 3, 'bot': 5, 'staff': 1}}],
    };
  }
  if (path.contains('whatsapp')) return {'connected': true, 'linked': true, 'live': 'WORKING', 'enabled': true, 'phone': '201001234567', 'service': {'on': true}, 'stores': <dynamic>[]};
  if (path.contains('growth')) {
    return {
      'service': true, 'whatsapp': true, 'ownerPhone': '201011111111', 'shopify': true,
      'carts': {'on': true, 'delay': 60, 'coupon': '', 'scope': true, 'stats': {'sent': 2}, 'recent': <dynamic>[]},
      'images': {'on': true}, 'restock': {'on': false}, 'handoff': {'on': true}, 'browse': <String, dynamic>{}, 'report': {'on': true, 'daily': false},
    };
  }
  if (path.contains('meta')) {
    return {
      'easy': {'open': true, 'agentName': 'Sellybot Care', 'agentUrl': '', 'request': null},
      'fb': {'allowed': true, 'ready': true, 'link': fbLinked ? {'id': '55', 'name': 'صفحة المتجر', 'enabled': true, 'subscribed': true, 'lastAt': '', 'chatUrl': ''} : null, 'chats7d': 4},
      'ig': {'allowed': true, 'ready': true},
      'stores': <dynamic>[],
    };
  }
  return {};
}

class _Fake implements HttpClientAdapter {
  @override
  Future<ResponseBody> fetch(RequestOptions o, Stream<Uint8List>? body, Future<void>? cancel) async =>
      ResponseBody.fromString(jsonEncode(_answer(o.path)), 200, headers: {Headers.contentTypeHeader: ['application/json']});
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

  Future<void> settle(WidgetTester t) async {
    for (var i = 0; i < 10; i++) {
      await t.runAsync(() => Future<void>.delayed(const Duration(milliseconds: 10)));   // dio answers outside the test's clock
      await t.pump(const Duration(milliseconds: 100));
    }
  }

  Future<void> show(WidgetTester t, Widget w, Brightness b, {List<String> hide = const []}) async {
    t.view.physicalSize = const Size(1080, 2400);
    t.view.devicePixelRatio = 3;
    addTearDown(t.view.reset);
    Me.I.value = {'slug': 'x', 'meta': true, 'hide': hide, 'linked': {'fb': fbLinked}, 'waService': {'on': true}};
    await t.pumpWidget(MaterialApp(key: UniqueKey(), theme: sbTheme(b), home: Directionality(textDirection: TextDirection.rtl, child: w)));
    await settle(t);
  }

  Future<void> open(WidgetTester t, String k) async {
    final f = find.byKey(ValueKey('pf-tab-$k'));
    await t.ensureVisible(f);
    await t.tap(f);
    await settle(t);
  }

  for (final b in Brightness.values) {
    testWidgets('«واتساب»: five tabs, each its own part (${b.name})', (t) async {
      await show(t, const MWaScreen(), b);
      for (final k in ['link', 'lines', 'sell', 'alerts', 'info']) {
        expect(find.byKey(ValueKey('pf-tab-$k')), findsOneWidget, reason: k);
      }
      expect(find.text('ربط واتساب المتجر'), findsOneWidget);   // «الربط»: the linked number's card
      expect(find.text('المساعد بيرد على الواتساب'), findsOneWidget);
      expect(find.text('إزاي بيشتغل؟'), findsNothing);
      await open(t, 'lines');
      expect(find.text('01001234567'), findsWidgets);
      await open(t, 'sell');
      expect(find.textContaining('استرجاع السلة المتروكة'), findsWidgets);
      expect(find.textContaining('التقرير الأسبوعي'), findsNothing);
      await open(t, 'alerts');
      expect(find.text('📱 رقمك انت على الواتساب'), findsOneWidget);
      expect(find.textContaining('التقرير الأسبوعي'), findsWidgets);
      expect(find.textContaining('استرجاع السلة المتروكة'), findsNothing);
      await open(t, 'info');
      expect(find.text('إزاي بيشتغل؟'), findsOneWidget);
      expect(find.text('📷 المساعد بيفهم الصور'), findsOneWidget);
      expect(t.takeException(), isNull);
    });
  }

  testWidgets('«واتساب»: a link\'s tab, and the feature tabs follow the plan', (t) async {
    await show(t, const MWaScreen(tab: 'alerts'), Brightness.light);
    expect(find.text('📱 رقمك انت على الواتساب'), findsOneWidget);
    await t.pumpWidget(const SizedBox());
    await show(t, const MWaScreen(), Brightness.light, hide: ['carts', 'restock']);
    expect(find.byKey(const ValueKey('pf-tab-sell')), findsNothing);
    expect(find.byKey(const ValueKey('pf-tab-alerts')), findsOneWidget);
    expect(t.takeException(), isNull);
  });

  for (final linked in [false, true]) {
    testWidgets('«مسنجر وإنستجرام»: three tabs, linked: $linked', (t) async {
      fbLinked = linked;
      await show(t, const MMetaScreen(), linked ? Brightness.dark : Brightness.light);
      for (final k in ['link', 'pages', 'info']) {
        expect(find.byKey(ValueKey('pf-tab-$k')), findsOneWidget, reason: k);
      }
      final easy = find.text('الطريقة السهلة: ضيفنا على صفحتك'), fb = find.text('مسنجر صفحتك');
      // not linked: «الربط» first; linked: «صفحتك وحسابك» first
      expect(easy, linked ? findsNothing : findsOneWidget);
      expect(fb, linked ? findsOneWidget : findsNothing);
      if (linked) expect(find.text('صفحة المتجر'), findsOneWidget);
      await open(t, 'pages');
      expect(fb, findsOneWidget);
      if (!linked) {
        expect(find.text('🔗 اربط صفحتك'), findsOneWidget);
        await t.tap(find.text('🔗 اربط صفحتك'));
        await settle(t);
        expect(easy, findsOneWidget);
      }
      await open(t, 'info');
      expect(find.text('إزاي بيشتغل؟'), findsOneWidget);
      expect(fb, findsNothing);
      expect(t.takeException(), isNull);
      fbLinked = false;
    });
  }
}

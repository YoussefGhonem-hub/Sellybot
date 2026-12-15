// «المتاجر» (features/stores/stores_screen.dart + stores_bulk.dart, the user 2026-12-15): rows a page, «علّم على الكل», stop, start and
// delete the ticked stores. superadmin.ashx is answered from here (a Dio adapter that keeps the stores), so it needs no server.
import 'dart:convert';
import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/api.dart';
import 'package:sellybot/core/fmt.dart';
import 'package:sellybot/core/theme.dart';
import 'package:sellybot/features/stores/stores_screen.dart';
import 'package:shared_preferences/shared_preferences.dart';

List<Map<String, dynamic>> stores = [];
final posts = <(String, Map<String, dynamic>)>[];

class _Fake implements HttpClientAdapter {
  @override
  Future<ResponseBody> fetch(RequestOptions o, Stream<Uint8List>? body, Future<void>? cancel) async {
    final a = o.uri.queryParameters['action'] ?? '';
    Map<String, dynamic> b = {};
    if (body != null) {
      final raw = utf8.decode([for (final x in await body.toList()) ...x]);
      if (raw.isNotEmpty) b = jsonDecode(raw) as Map<String, dynamic>;
    }
    Object r = {};
    var code = 200;
    if (a == 'stores') {
      r = {'stores': stores, 'plans': []};
    } else if (a == 'stores-pause') {
      posts.add((a, b));
      for (final s in stores) {
        if ((b['ids'] as List).contains(s['id'])) s['status'] = b['on'] == true ? 'suspended' : 'active';
      }
      r = {'done': (b['ids'] as List).length, 'failed': []};
    } else if (a == 'stores-wipe') {
      r = {
        'stores': [
          for (final s in stores)
            if ((b['ids'] as List).contains(s['id'])) {'id': s['id'], 'name': s['name'], 'slug': s['slug'], 'orders': s['id'] == 25 ? 3 : 0, 'linked': [], 'shops': []},
        ],
      };
    } else if (a == 'store-delete') {
      posts.add((a, b));
      if (b['id'] == 27) {
        code = 400;
        r = {'error': 'مانفعش'};
      } else {
        stores.removeWhere((s) => s['id'] == b['id'] && s['slug'] == b['confirm']);
      }
    }
    return ResponseBody.fromString(jsonEncode(r), code, headers: {Headers.contentTypeHeader: ['application/json']});
  }

  @override
  void close({bool force = false}) {}
}

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();
  setUpAll(() async {
    SharedPreferences.setMockInitialValues({});
    await Api.I.init();
    Api.I.dio
      ..interceptors.clear()
      ..httpClientAdapter = _Fake();
  });

  for (final b in Brightness.values) {
    testWidgets('rows a page, then stop, start and delete the ticked ones (${b.name})', (t) async {
      t.view.physicalSize = const Size(1080, 2400);
      t.view.devicePixelRatio = 3;
      addTearDown(t.view.reset);
      SharedPreferences.setMockInitialValues({});
      posts.clear();
      stores = [
        {'id': 1, 'name': 'Sellybot', 'slug': 'admin', 'email': '', 'phone': '', 'status': 'active', 'isAdmin': true},
        for (var i = 10; i < 60; i++) {'id': i, 'name': 'متجر $i', 'slug': 'blk-$i', 'email': '', 'phone': i.isEven ? '010000000$i' : '', 'status': 'active'},
      ];

      Future<void> settle([int n = 12]) async {
        for (var i = 0; i < n; i++) {
          await t.runAsync(() => Future<void>.delayed(const Duration(milliseconds: 10)));
          await t.pump(const Duration(milliseconds: 100));
        }
      }

      Finder starts(String p) => find.byWidgetPredicate((w) => w is Text && (w.data ?? '').startsWith(p));
      Future<void> tap(Finder f) async {
        await t.tap(f);
        await settle();
      }

      await t.pumpWidget(MaterialApp.router(
        key: UniqueKey(),
        theme: sbTheme(b),
        builder: (_, w) => Directionality(textDirection: TextDirection.rtl, child: w!),
        routerConfig: GoRouter(initialLocation: '/stores', routes: [GoRoute(path: '/stores', builder: (_, _) => const StoresScreen())]),
      ));
      await settle();
      final list = find.descendant(of: find.byType(ListView), matching: find.byWidgetPredicate((w) => w is Scrollable && w.axisDirection == AxisDirection.down)).last;
      final per = find.byKey(const ValueKey('stPer'));

      // rows a page
      await t.scrollUntilVisible(per, 500, scrollable: list, maxScrolls: 60);
      expect(starts('${fmt(1)}–${fmt(10)} من'), findsOneWidget);
      await t.ensureVisible(per);
      await settle();
      await tap(per);
      await tap(find.text(fmt(20)).last);
      await t.scrollUntilVisible(per, 500, scrollable: list, maxScrolls: 60);
      expect(starts('${fmt(1)}–${fmt(20)} من'), findsOneWidget);
      expect((await SharedPreferences.getInstance()).getInt('sb.stPer'), 20);

      // the ten of «blk-2»: tick all, stop, start
      await t.enterText(find.byType(TextField).first, 'blk-2');
      await settle();
      final all = find.byType(CheckboxListTile);
      await tap(all);
      expect(find.text('معلّم على ${fmt(10)} متاجر'), findsOneWidget);
      await tap(starts('⏸️ وقّفهم'));
      await tap(find.text('وقّفهم'));
      expect(stores.where((s) => s['status'] == 'suspended').map((s) => s['id']), [for (var i = 20; i < 30; i++) i]);
      expect(starts('معلّم على'), findsNothing);
      await settle(50);   // the toast goes
      await tap(all);
      await tap(starts('▶️ رجّعهم'));
      await tap(find.text('رجّعهم'));
      expect(stores.every((s) => s['status'] == 'active'), isTrue);
      await settle(50);

      // delete: the one with orders first; × takes it off; the number opens the button; one that fails doesn't stop the rest
      await tap(all);
      await tap(starts('🗑️ احذفهم'));
      expect(find.text('🗑️ حذف ${fmt(10)} متاجر نهائيًا'), findsOneWidget);
      final go = find.widgetWithText(FilledButton, '🗑️ امسحهم نهائيًا');
      await tap(find.byIcon(Icons.close_rounded).hitTestable().first);
      expect(find.text('🗑️ حذف ${fmt(9)} متاجر نهائيًا'), findsOneWidget);
      expect(t.widget<FilledButton>(go).onPressed, isNull);
      await t.enterText(find.byKey(const ValueKey('delManyN')), '٩');
      await settle();
      expect(t.widget<FilledButton>(go).onPressed, isNotNull);
      await t.tap(go);
      await settle(30);
      expect(posts.where((p) => p.$1 == 'store-delete').length, 9);
      expect(stores.where((s) => '${s['slug']}'.startsWith('blk-2')).map((s) => s['id']), [25, 27], reason: '25 taken off the list, 27 refused by the server');
      expect(stores.length, 51 - 8);
      expect(starts('معلّم على'), findsNothing);

      // «الكل» never ticks an admin's own store
      await t.enterText(find.byType(TextField).first, '');
      await settle();
      expect(find.text('علّم على الكل (${fmt(42)} متجر)'), findsOneWidget);
      expect(t.takeException(), isNull);
      await t.pumpWidget(const SizedBox());
      await t.pump(const Duration(seconds: 6));
    });
  }
}

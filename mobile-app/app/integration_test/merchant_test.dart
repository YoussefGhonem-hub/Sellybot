// Every store owner's screen on a real phone or emulator, against a test site:
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/merchant_test.dart \
//     --dart-define=SB_BASE=http://localhost:5960 --dart-define=SB_USER=mtest@test.local --dart-define=SB_PASS=... -d emulator-5554
// It signs in as the owner, opens each route, waits for it to load, and takes a picture (build/shots/m-<name>.png), in light and
// dark. A drawing error on any screen (overflow, a null, an exception) fails the test with the screen's name.
// SB_ONLY=a,b runs a few; the ids of a real order / product / customer / ticket / offer come from the site itself.
import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/api.dart';
import 'package:sellybot/core/json.dart';
import 'package:sellybot/core/session.dart';
import 'package:sellybot/core/theme.dart';
import 'package:sellybot/main.dart' as app;
import 'package:sellybot/router.dart';

const user = String.fromEnvironment('SB_USER', defaultValue: 'mtest@test.local');
const pass = String.fromEnvironment('SB_PASS');
const only = String.fromEnvironment('SB_ONLY');

const tabs = {'/m/home', '/m/chats', '/m/shop', '/m/more'};

/// the screens; {order} {product} {customer} {ticket} {offer} are filled from the site
const screens = <(String, String)>[
  ('home', '/m/home'),
  ('chats', '/m/chats'),
  ('shop', '/m/shop'),
  ('more', '/m/more'),
  ('account', '/m/account'),
  ('devices', '/m/devices'),
  ('password', '/m/password'),
  ('delete', '/m/delete'),
  ('news', '/m/news'),
  ('notify', '/m/notify'),
  ('brands', '/m/brands'),
  ('inbox-team', '/m/inbox-team'),
  ('chat', '/m/chat?chan=wa0&chat=201000000771'),
  ('orders-pay', '/m/orders?st=pay'),
  ('order', '/m/orders/{order}'),
  ('order-new', '/m/orders/new'),
  ('prep', '/m/prep'),
  ('returns', '/m/returns'),
  ('reviews', '/m/reviews'),
  ('products', '/m/products'),
  ('product', '/m/products/{product}'),
  ('product-new', '/m/products/0'),
  ('categories', '/m/categories'),
  ('shop-home', '/m/shop-home'),
  ('shop-domain', '/m/shop-domain'),
  ('ship', '/m/ship'),
  ('pay-settings', '/m/pay-settings'),
  ('team', '/m/team'),
  ('rewards', '/m/rewards'),
  ('reports', '/m/reports'),
  ('plan', '/m/plan'),
  ('plan-renew', '/m/plan?kind=renew'),
  ('plan-wa', '/m/plan?kind=wa'),
  ('support', '/m/support'),
  ('ticket', '/m/support/{ticket}'),
  ('council', '/m/council'),
  ('crm', '/m/crm'),
  ('customer', '/m/crm/{customer}'),
  ('stats', '/m/stats'),
  ('stats-costs', '/m/stats/costs'),
  ('calc', '/m/calc'),
  ('offers', '/m/offers'),
  ('offer-new', '/m/offers/new'),
  ('offer', '/m/offers/{offer}'),
  ('data', '/m/data'),
  ('wa', '/m/wa'),
  ('wa-lines', '/m/wa-lines'),
  ('growth', '/m/growth'),
  ('meta', '/m/meta'),
  ('tg', '/m/tg'),
  ('shopify', '/m/shopify'),
  ('easyorders', '/m/easyorders'),
  ('assistant', '/m/assistant'),
  ('chat-look', '/m/chat-look'),
  ('install', '/m/install'),
];

/// the main screens that also get a dark picture
const darkToo = {'home', 'chats', 'shop', 'more', 'order', 'product', 'shop-home', 'plan', 'crm', 'stats', 'calc', 'wa', 'data', 'council', 'account'};

Future<String> _first(String path, Map<String, String> q, String list, [String key = 'id']) async {
  try {
    final r = asJson(await Api.I.get(path, q: q));
    final l = r.ls(list);
    return l.isEmpty ? '' : l.first.s(key);
  } catch (_) {
    return '';
  }
}

void main() {
  final binding = IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  Future<void> wait(WidgetTester t, [int ms = 2500]) async {
    for (var i = 0; i < ms ~/ 100; i++) {
      await t.pump(const Duration(milliseconds: 100));
    }
  }

  testWidgets('every store owner screen', (t) async {
    final errors = <String>[];
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    await app.main();
    FlutterError.onError = (d) => errors.add('[$at] ${d.exceptionAsString().split('\n').first}');
    try {
      await wait(t, 4000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();
      if (Session.I.signedIn && !Session.I.isMerchant) {
        step('sign out the admin');
        await Session.I.logout();
        await wait(t, 1500);
      }
      if (!Session.I.isMerchant) {
        step('sign in');
        await t.enterText(find.byType(TextField).at(0), user);
        await t.enterText(find.byType(TextField).at(1), pass);
        await t.tap(find.text('ادخل').last);
        await wait(t, 6000);
      }
      expect(Session.I.isMerchant, isTrue, reason: 'signed in as a store owner');

      step('ids');
      final ids = {
        'order': await _first('shop.ashx', {'a': 'orders'}, 'list'),
        'product': await _first('shop.ashx', {'a': 'products'}, 'list'),
        'customer': await _first('customers.ashx', {}, 'rows', 'phone'),
        'ticket': await _first('support.ashx', {}, 'tickets'),
        'offer': await _first('offers.ashx', {}, 'history'),
      };
      // ignore: avoid_print
      print('IDS $ids');

      final picked = screens.where((s) => only.isEmpty || only.split(',').contains(s.$1)).toList();
      for (final mode in [ThemeMode.light, ThemeMode.dark]) {
        await ThemeChoice.I.set(mode);
        final tag = mode == ThemeMode.dark ? 'dark' : 'light';
        for (final (name, raw) in picked) {
          if (mode == ThemeMode.dark && !darkToo.contains(name)) continue;
          var route = raw;
          var skip = false;
          ids.forEach((k, v) {
            if (route.contains('{$k}')) {
              if (v.isEmpty) skip = true;
              route = route.replaceAll('{$k}', v);
            }
          });
          if (skip) {
            // ignore: avoid_print
            print('SKIP $name (no $raw on the site)');
            continue;
          }
          step('$tag/$name');
          final tab = tabs.contains(route);
          router.go(tab ? route : '/m/home');
          if (!tab) {
            await wait(t, 300);
            router.push(route);
          }
          await wait(t, 3500);
          await binding.takeScreenshot('m-$tag-$name');
          final scroll = find.byType(Scrollable);
          if (scroll.evaluate().isNotEmpty) {
            try {
              await t.drag(scroll.last, const Offset(0, -900), warnIfMissed: false);
              await wait(t, 800);
              await binding.takeScreenshot('m-$tag-$name-2');
            } catch (_) {}
          }
        }
      }
      // «🧮 احسبها الأول»: a new price moves the answer, and «📥 املاها من أرقام متجري» fills it from the store's own orders
      if (only.isEmpty || only.split(',').contains('calc')) {
        await ThemeChoice.I.set(ThemeMode.light);
        step('calc: a price');
        router.go('/m/home');
        await wait(t, 300);
        router.push('/m/calc');
        await wait(t, 2500);
        String bar() => (t.widget<Text>(find.byKey(const ValueKey('calc-bar')))).data ?? '';
        final before = bar();
        await t.enterText(find.byKey(const ValueKey('calc-p')), '600');
        await wait(t, 600);
        expect(bar(), isNot(before), reason: 'a new price changes «صافي الأوردر المتسلّم»');
        // the whole screen, part by part: the result, the 100 orders, the price bar, the three answers, the month, the table
        for (var i = 1; i <= 6; i++) {
          await t.drag(find.byType(Scrollable).first, const Offset(0, -700), warnIfMissed: false);
          await wait(t, 700);
          await binding.takeScreenshot('m-light-calc-part$i');
        }
        await t.drag(find.byType(Scrollable).first, const Offset(0, 6000), warnIfMissed: false);
        await wait(t, 700);
        final mine = find.text('📥 املاها من أرقام متجري');
        if (mine.evaluate().isNotEmpty) {
          step('calc: the store\'s numbers');
          await t.ensureVisible(mine);
          await t.tap(mine);
          await wait(t, 5000);
          expect(find.textContaining('اتملت من').evaluate().isNotEmpty || find.textContaining('لسه مفيش أوردرات').evaluate().isNotEmpty, isTrue,
              reason: 'the button says what it filled');
          await binding.takeScreenshot('m-light-calc-mine');
        }
      }
      await ThemeChoice.I.set(ThemeMode.system);
    } catch (e, st) {
      // ignore: avoid_print
      print('TEST FAILED at [$at]: $e\n$st');
      FlutterError.onError = FlutterError.presentError;
      rethrow;
    }
    FlutterError.onError = FlutterError.presentError;
    if (errors.isNotEmpty) {
      // ignore: avoid_print
      print('DRAWING ERRORS:\n${errors.toSet().join('\n')}');
    }
    expect(errors.toSet().toList(), isEmpty, reason: 'drawing errors on these screens');
  });
}

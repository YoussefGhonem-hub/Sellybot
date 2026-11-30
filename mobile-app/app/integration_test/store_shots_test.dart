// The store listing's screenshots (Google Play, the App Store): the main owner screens, light and dark, on a test site
// that has real-looking data. Same driver as merchant_test.dart (pictures in build/shots/<name>.png):
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/store_shots_test.dart \
//     --dart-define=SB_BASE=http://localhost:6360 --dart-define=SB_USER=<owner email> --dart-define=SB_PASS=<password> \
//     --dart-define=SB_CHAT=wa0:201014523678 -d emulator-5554
// Size the emulator to the store's shape first (Google Play: no side longer than twice the other), e.g.
//   adb shell wm size 1080x1920 && adb shell wm density 420
// SB_ONLY=a,b takes a few. SB_CHAT is the conversation to open (chan:chat; not «|», which Windows' flutter.bat reads as a pipe); the order / product / customer come from the site.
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

const user = String.fromEnvironment('SB_USER');
const pass = String.fromEnvironment('SB_PASS');
const only = String.fromEnvironment('SB_ONLY');
const chat = String.fromEnvironment('SB_CHAT');

const tabs = {'/m/home', '/m/chats', '/m/shop', '/m/more'};

/// name, route, also in dark; {order} {product} {customer} {chan} {chat} are filled in
const screens = <(String, String, bool)>[
  ('home', '/m/home', true),
  ('chats', '/m/chats', true),
  ('chat', '/m/chat?chan={chan}&chat={chat}', true),
  ('shop', '/m/shop', false),
  ('orders', '/m/orders', false),
  ('order', '/m/orders/{order}', false),
  ('products', '/m/products', true),
  ('product', '/m/products/{product}', false),
  ('stats', '/m/stats', true),
  ('crm', '/m/crm', false),
  ('customer', '/m/crm/{customer}', false),
  ('offer-new', '/m/offers/new', false),
  ('shop-home', '/m/shop-home', false),
  ('calc', '/m/calc', false),
  ('council', '/m/council', false),
  ('assistant', '/m/assistant', false),
  ('wa', '/m/wa', false),
  ('plan', '/m/plan', false),
  ('more', '/m/more', false),
];

Future<String> _first(String path, Map<String, String> q, String list, [String key = 'id']) async {
  try {
    final l = asJson(await Api.I.get(path, q: q)).ls(list);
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

  testWidgets('store listing screenshots', (t) async {
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    await app.main();
    try {
      await wait(t, 4000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();
      if (Session.I.signedIn && !Session.I.isMerchant) {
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
      final cut = chat.indexOf(':');
      final ids = {
        'order': await _first('shop.ashx', {'a': 'orders'}, 'list'),
        'product': await _first('shop.ashx', {'a': 'products'}, 'list'),
        'customer': await _first('customers.ashx', {}, 'rows', 'phone'),
        'chan': cut < 0 ? chat : chat.substring(0, cut),
        'chat': cut < 0 ? '' : chat.substring(cut + 1),
      };
      // ignore: avoid_print
      print('IDS $ids');
      for (final mode in [ThemeMode.light, ThemeMode.dark]) {
        await ThemeChoice.I.set(mode);
        final tag = mode == ThemeMode.dark ? 'dark' : 'light';
        for (final (name, raw, dark) in screens) {
          if (only.isNotEmpty && !only.split(',').contains(name)) continue;
          if (mode == ThemeMode.dark && !dark) continue;
          var route = raw;
          ids.forEach((k, v) => route = route.replaceAll('{$k}', Uri.encodeQueryComponent(v)));
          step('$tag/$name');
          final tab = tabs.contains(route);
          router.go(tab ? route : '/m/home');
          if (!tab) {
            await wait(t, 300);
            router.push(route);
          }
          await wait(t, 4000);
          // «المحادثات»: every chat on every channel, not only the ones waiting for an answer
          final all = find.text('كلها');
          if (name == 'chats' && all.evaluate().isNotEmpty) {
            await t.tap(all.first, warnIfMissed: false);
            await wait(t, 2000);
          }
          await binding.takeScreenshot('s-$tag-$name');
          final scroll = find.byType(Scrollable);
          if (scroll.evaluate().isNotEmpty) {
            try {
              await t.drag(scroll.last, const Offset(0, -900), warnIfMissed: false);
              await wait(t, 900);
              await binding.takeScreenshot('s-$tag-$name-2');
            } catch (_) {}
          }
        }
      }
      await ThemeChoice.I.set(ThemeMode.system);
    } catch (e, st) {
      // ignore: avoid_print
      print('TEST FAILED at [$at]: $e\n$st');
      rethrow;
    }
  });
}

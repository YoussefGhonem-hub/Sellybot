// Every admin screen on a real phone or emulator, against a test site:
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/screens_test.dart \
//     --dart-define=SB_BASE=http://localhost:5960 --dart-define=SB_USER=admin --dart-define=SB_PASS=... -d emulator-5554
// It signs in, opens each route, waits for it to load, and takes a picture (build/shots/<name>.png), in light and dark.
// A drawing error on any screen (overflow, a null, an exception) fails the test with the screen's name.
import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/session.dart';
import 'package:sellybot/core/theme.dart';
import 'package:sellybot/main.dart' as app;
import 'package:sellybot/features/money/money_screen.dart' show MoneyScreen;
import 'package:sellybot/router.dart';
import 'package:sellybot/ui/shell.dart' show TabBack;

const user = String.fromEnvironment('SB_USER', defaultValue: 'admin');
const pass = String.fromEnvironment('SB_PASS');
const only = String.fromEnvironment('SB_ONLY'); // a comma list of shot names, to run a few

const screens = <(String, String)>[
  ('home', '/home'),
  ('inbox-requests', '/inbox'),
  ('inbox-tickets', '/inbox?tab=tickets'),
  ('request', '/requests/4'),
  ('ticket', '/tickets/2'),
  ('stores', '/stores'),
  ('store-plan', '/stores/3'),
  ('store-usage', '/stores/3?tab=usage'),
  ('store-history', '/stores/3?tab=history'),
  ('store-data', '/stores/3?tab=data'),
  ('store-tickets', '/stores/3?tab=tickets'),
  ('store-new', '/stores/new'),
  ('more', '/more'),
  ('shops', '/shops'),
  ('shop', '/shops/4'),
  ('shops-setup', '/shops/setup'),
  ('wa', '/wa'),
  ('meta', '/meta'),
  ('tg', '/tg'),
  ('money', '/money'),
  ('subs', '/subs'),
  ('plans', '/plans'),
  ('plan-edit', '/plans/1'),
  ('plan-new', '/plans/0'),
  ('locks', '/locks'),
  ('sellychat', '/sellychat'),
  ('council', '/council'),
  ('settings', '/settings'),
  ('notify', '/settings/notify'),
  ('devices', '/settings/devices'),
  ('apns', '/settings/apns'),
  ('jobs', '/settings/jobs'),
  ('password', '/settings/password'),
  ('merchants-phones', '/merchants/phones'),
  ('merchants-activity', '/merchants/activity'),
  ('welcome', '/settings/welcome'),
];

void main() {
  final binding = IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  Future<void> wait(WidgetTester t, [int ms = 2500]) async {
    for (var i = 0; i < ms ~/ 100; i++) {
      await t.pump(const Duration(milliseconds: 100));
    }
  }

  testWidgets('every admin screen', (t) async {
    final errors = <String>[];
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    bool want(String name) => only.isEmpty || only.split(',').contains(name);
    await app.main();
    // after main(): drawing errors are collected per screen instead of going to the site's error log
    FlutterError.onError = (d) => errors.add('[$at] ${d.exceptionAsString().split('\n').first}');
    // a failing step would hide behind that (the binding can't report it): say which one, put it back, then fail
    try {
      await wait(t, 4000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();

      // the login, in both looks: halfway through its entrance and settled, then a wrong password (the card shakes, the error shows)
      if (want('login')) {
        step('login: sign out');
        if (Session.I.state == SessionState.admin) {
          await Session.I.logout();
          await wait(t, 1500);
        }
        step('light/login');
        await ThemeChoice.I.set(ThemeMode.light);
        await wait(t, 900);
        await binding.takeScreenshot('light-login-intro');
        await wait(t, 2600);
        await binding.takeScreenshot('light-login');
        step('dark/login');
        await ThemeChoice.I.set(ThemeMode.dark);
        await wait(t, 1000);
        await binding.takeScreenshot('dark-login');
        step('dark/login wrong password');
        await t.enterText(find.byType(TextField).at(0), user);
        await t.enterText(find.byType(TextField).at(1), 'wrong-password-1');
        await t.tap(find.text('ادخل').last);
        await wait(t, 2500);
        await binding.takeScreenshot('dark-login-wrong');
        await ThemeChoice.I.set(ThemeMode.light);
      }
      if (Session.I.state != SessionState.admin) {
        step('sign in');
        expect(find.text('ادخل'), findsWidgets, reason: 'the login screen');
        await t.enterText(find.byType(TextField).at(0), user);
        await t.enterText(find.byType(TextField).at(1), pass);
        await t.tap(find.text('ادخل').last);
        await wait(t, 6000);
      }
      expect(Session.I.state, SessionState.admin, reason: 'signed in');

      // the bar: «رجوع» on a tab goes to the tab before it, then to الرئيسية; the «S» opens the quick actions
      if (want('bar')) {
        String where() => router.routerDelegate.currentConfiguration.uri.path;
        step('bar: tabs back');
        router.go('/home');
        await wait(t, 800);
        router.go('/stores');
        await wait(t, 800);
        router.go('/more');
        await wait(t, 800);
        await t.tap(find.byType(TabBack).last);
        await wait(t, 800);
        expect(where(), '/stores', reason: 'back from المزيد goes to المتاجر');
        await t.tap(find.byType(TabBack).last);
        await wait(t, 800);
        expect(where(), '/home', reason: 'then to الرئيسية');
        for (final mode in [ThemeMode.light, ThemeMode.dark]) {
          final tag = mode == ThemeMode.dark ? 'dark' : 'light';
          step('$tag/quick open');
          await ThemeChoice.I.set(mode);
          await wait(t, 1200);
          await t.tap(find.byWidgetPredicate((w) => w is Semantics && (w.properties.label ?? '').startsWith('إجراءات سريعة')));
          await wait(t, 1000);
          await binding.takeScreenshot('$tag-quick');
          step('$tag/quick action');
          await t.tap(find.text('المكسب والتكلفة').last);
          await wait(t, 2000);
          // a pushed page doesn't change the shell's address: look for the page itself
          expect(find.byType(MoneyScreen), findsOneWidget, reason: 'a quick action opens its page');
          router.pop();
          await wait(t, 800);
        }
      }

      final picked = only.isEmpty ? screens : screens.where((s) => only.split(',').contains(s.$1)).toList();
      for (final mode in [ThemeMode.light, ThemeMode.dark]) {
        await ThemeChoice.I.set(mode);
        final tag = mode == ThemeMode.dark ? 'dark' : 'light';
        for (final (name, route) in picked) {
          if (mode == ThemeMode.dark && !const {'home', 'inbox-requests', 'request', 'ticket', 'stores', 'store-plan', 'shops', 'shop', 'money', 'plans', 'settings', 'more'}.contains(name)) continue;
          step('$tag/$name');
          router.go(route == '/home' || route.startsWith('/inbox') || route == '/stores' || route == '/more' ? route : '/home');
          if (!(route == '/home' || route.startsWith('/inbox') || route == '/stores' || route == '/more')) {
            await wait(t, 300);
            router.push(route);
          }
          await wait(t, 3500);
          await binding.takeScreenshot('$tag-$name');
          // the rest of a long page
          final scroll = find.byType(Scrollable);
          if (scroll.evaluate().isNotEmpty) {
            try {
              await t.drag(scroll.last, const Offset(0, -900), warnIfMissed: false);
              await wait(t, 800);
              await binding.takeScreenshot('$tag-$name-2');
            } catch (_) {}
          }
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

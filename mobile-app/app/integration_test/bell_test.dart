// The 🔔 in the header: on the tabs, for a store owner and for the admin; it opens «الإشعارات», a row opens its page; a live event
// adds to the count. Same driver as merchant_test.dart (pictures in build/shots/<name>.png):
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/bell_test.dart \
//     --dart-define=SB_BASE=http://localhost:6360 --dart-define=SB_USER=<owner email> --dart-define=SB_PASS=<password> \
//     --dart-define=SB_ADMIN=admin --dart-define=SB_ADMIN_PASS=<password>
import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/feed.dart';
import 'package:sellybot/core/json.dart';
import 'package:sellybot/core/live.dart';
import 'package:sellybot/core/session.dart';
import 'package:sellybot/core/theme.dart';
import 'package:sellybot/main.dart' as app;
import 'package:sellybot/router.dart';
import 'package:sellybot/ui/bell.dart';

const user = String.fromEnvironment('SB_USER');
const pass = String.fromEnvironment('SB_PASS');
const admin = String.fromEnvironment('SB_ADMIN');
const adminPass = String.fromEnvironment('SB_ADMIN_PASS');

void main() {
  final binding = IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  Future<void> wait(WidgetTester t, [int ms = 2500]) async {
    for (var i = 0; i < ms ~/ 100; i++) {
      await t.pump(const Duration(milliseconds: 100));
    }
  }

  testWidgets('the bell', (t) async {
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    await app.main();
    try {
      await wait(t, 4000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();

      Future<void> signIn(String u, String p) async {
        if (Session.I.signedIn) {
          await Session.I.logout();
          await wait(t, 2000);
        }
        step('sign in $u');
        await t.enterText(find.byType(TextField).at(0), u);
        await t.enterText(find.byType(TextField).at(1), p);
        await t.tap(find.text('ادخل').last);
        await wait(t, 6000);
      }

      Future<void> tabs(List<String> routes, String who) async {
        for (final r in routes) {
          step('$who bell on $r');
          router.go(r);
          await wait(t, 3000);
          expect(find.byType(NotifBell), findsWidgets, reason: 'a bell on $r');
        }
      }

      Future<void> openList(String who, String home) async {
        router.go(home);
        await wait(t, 3000);
        await binding.takeScreenshot('bell-$who-home');
        step('$who opens the list');
        await t.tap(find.byType(NotifBell).first);
        await wait(t, 3500);
        expect(find.byType(NotificationsScreen), findsOneWidget);
        await binding.takeScreenshot('bell-$who-list');
        expect(Feed.I.unread, 0, reason: 'opening the list reads them all');
        // a live event goes on top and counts as new
        step('$who live event');
        router.go(home);
        await wait(t, 1500);
        Live.I.events.add({'key': 'test-${DateTime.now().millisecondsSinceEpoch}', 'type': 'order', 'title': '🛒 تجربة الجرس', 'body': 'إشعار تجريبي', 'at': DateTime.now().toUtc().toIso8601String(), 'route': home});
        await wait(t, 800);
        expect(Feed.I.unread, 1, reason: 'the live event is new');
        await binding.takeScreenshot('bell-$who-badge');
        if (Feed.I.items.length > 1) {
          step('$who tap a row');
          await t.tap(find.byType(NotifBell).first);
          await wait(t, 2500);
          final rows = find.descendant(of: find.byType(NotificationsScreen), matching: find.byType(InkWell));
          await t.tap(rows.at(1), warnIfMissed: false);
          await wait(t, 3000);
          expect(find.byType(NotificationsScreen).hitTestable(), findsNothing, reason: 'the row opened its page');
          await binding.takeScreenshot('bell-$who-opened');
        }
      }

      if (user.isNotEmpty) {
        await signIn(user, pass);
        expect(Session.I.isMerchant, isTrue);
        await tabs(['/m/home', '/m/chats', '/m/shop', '/m/more'], 'owner');
        await openList('owner', '/m/home');
        await ThemeChoice.I.set(ThemeMode.dark);
        router.go('/m/home');
        await wait(t, 1500);
        await t.tap(find.byType(NotifBell).first);
        await wait(t, 2500);
        await binding.takeScreenshot('bell-owner-list-dark');
        await ThemeChoice.I.set(ThemeMode.system);
      }
      if (admin.isNotEmpty) {
        await signIn(admin, adminPass);
        expect(Session.I.signedIn && !Session.I.isMerchant, isTrue);
        expect(Feed.I.stale || Feed.I.items.every((e) => !e.s('title').contains('تجربة الجرس')), isTrue, reason: "the owner's list doesn't show for the admin");
        await tabs(['/home', '/inbox', '/stores', '/more'], 'admin');
        await openList('admin', '/home');
      }
    } catch (e, st) {
      // ignore: avoid_print
      print('TEST FAILED at [$at]: $e\n$st');
      rethrow;
    }
  });
}

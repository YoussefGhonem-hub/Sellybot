// «🎬 فيديو الشرح» in the app (lib/ui/reels.dart): 🎬 in the bar of the screens that have a reel and not elsewhere, it opens
// reels.html?app=1 inside the app on that reel; «المزيد» › «فيديوهات الشرح». Same driver as merchant_test.dart (build/shots):
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/reels_test.dart \
//     --dart-define=SB_BASE=http://localhost:6360 --dart-define=SB_USER=<owner email> --dart-define=SB_PASS=<password>
import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/me.dart';
import 'package:sellybot/core/session.dart';
import 'package:sellybot/main.dart' as app;
import 'package:sellybot/router.dart';
import 'package:sellybot/ui/web_screen.dart';

const user = String.fromEnvironment('SB_USER');
const pass = String.fromEnvironment('SB_PASS');

void main() {
  final binding = IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  Future<void> wait(WidgetTester t, [int ms = 2500]) async {
    for (var i = 0; i < ms ~/ 100; i++) {
      await t.pump(const Duration(milliseconds: 100));
    }
  }

  testWidgets('the reels', (t) async {
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    await app.main();
    try {
      await wait(t, 4000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();
      if (!Session.I.isMerchant) {
        if (Session.I.signedIn) {
          await Session.I.logout();
          await wait(t, 2000);
        }
        step('sign in');
        await t.enterText(find.byType(TextField).at(0), user);
        await t.enterText(find.byType(TextField).at(1), pass);
        await t.tap(find.text('ادخل').last);
        await wait(t, 6000);
      }
      expect(Session.I.isMerchant, isTrue);
      expect(Me.I.hasShop, isTrue, reason: 'the test store has «متجري»');
      final film = find.text('🎬');

      // a screen with a reel and one without
      for (final (route, has) in [('/m/data', true), ('/m/install', true), ('/m/orders', true), ('/m/ship', true), ('/m/products', true), ('/m/assistant', true), ('/m/crm', true), ('/m/offers', true), ('/m/plan', false), ('/m/wa', false), ('/m/council', false), ('/m/stats', true), ('/m/calc', true), ('/m/tg', true)]) {
        step('🎬 on $route: $has');
        router.go('/m/home');
        await wait(t, 600);
        router.push(route);
        await wait(t, 3000);
        expect(film.evaluate().isNotEmpty, has, reason: '🎬 on $route');
      }
      // the bar's «متجري» tab (orders)
      step('🎬 on the «متجري» tab');
      router.go('/m/shop');
      await wait(t, 3000);
      expect(film, findsWidgets);

      step('open the reel of «الشحن»');
      router.go('/m/home');
      await wait(t, 600);
      router.push('/m/ship');
      await wait(t, 3000);
      await t.tap(film.first);
      await wait(t, 9000);
      final web = t.widget<WebScreen>(find.byType(WebScreen));
      expect(web.url, 'reels.html?app=1&list=matjari#mj-ship');
      await binding.takeScreenshot('reels-ship');

      step('«المزيد» › «فيديوهات الشرح»');
      router.go('/m/more');
      await wait(t, 2500);
      final row = find.text('فيديوهات الشرح');
      await t.scrollUntilVisible(row, 300, scrollable: find.byType(Scrollable).last);
      await wait(t, 500);
      await binding.takeScreenshot('reels-more');
      await t.tap(row);
      await wait(t, 9000);
      expect(t.widget<WebScreen>(find.byType(WebScreen)).url, 'reels.html?app=1');
      await binding.takeScreenshot('reels-all');
    } catch (e, st) {
      // ignore: avoid_print
      print('TEST FAILED at [$at]: $e\n$st');
      rethrow;
    }
  });
}

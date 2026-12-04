// «🧭 ابدأ هنا», the Messenger + Instagram nudge and the lock (lib/ui/guide.dart). Same driver as merchant_test.dart (build/shots):
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/guide_test.dart \
//     --dart-define=SB_BASE=http://localhost:6370 --dart-define=SB_USER=<new owner email> --dart-define=SB_PASS=<password> \
//     --dart-define=SB_LOCKED=<a locked owner's email>
import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/me.dart';
import 'package:sellybot/core/session.dart';
import 'package:sellybot/main.dart' as app;
import 'package:sellybot/router.dart';
import 'package:sellybot/ui/guide.dart';

const user = String.fromEnvironment('SB_USER');
const pass = String.fromEnvironment('SB_PASS');
const lockedUser = String.fromEnvironment('SB_LOCKED');

void main() {
  final binding = IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  Future<void> wait(WidgetTester t, [int ms = 2500]) async {
    for (var i = 0; i < ms ~/ 100; i++) {
      await t.pump(const Duration(milliseconds: 100));
    }
  }

  testWidgets('the guide and the lock', (t) async {
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    await app.main();
    try {
      await wait(t, 4000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();

      Future<void> signIn(String u) async {
        if (Session.I.signedIn) {
          await Session.I.logout();
          await wait(t, 2000);
        }
        step('sign in $u');
        await t.enterText(find.byType(TextField).at(0), u);
        await t.enterText(find.byType(TextField).at(1), pass);
        await t.tap(find.text('ادخل').last);
        await wait(t, 7000);
      }

      await signIn(user);
      expect(Session.I.isMerchant, isTrue);
      expect(Me.I.lock, isNull);

      step('the nudge on «الرئيسية»');
      await wait(t, 3000);
      expect(find.text('خلّي المساعد يرد على المسنجر والإنستجرام'), findsOneWidget);
      expect(find.textContaining('ضيف داتا متجرك الأول'), findsOneWidget);
      await binding.takeScreenshot('guide-nudge');
      await t.tap(find.text('بعدين'));
      await wait(t, 1200);

      step('🧭 next to the 🔔 on the tabs');
      for (final r in ['/m/home', '/m/chats', '/m/shop', '/m/more']) {
        router.go(r);
        await wait(t, 2500);
        expect(find.byType(GuideButton), findsWidgets, reason: '🧭 on $r');
      }
      router.go('/m/home');
      await wait(t, 2000);
      await t.tap(find.byType(GuideButton).first);
      await wait(t, 2000);
      expect(find.text('ابدأ متجرك في 3 خطوات'), findsOneWidget);
      expect(find.text('📚 ضيف الداتا بتاعتك علشان تبدأ'), findsOneWidget);
      expect(find.text('🔗 اربط البوت بالواتساب والمسنجر والإنستجرام'), findsOneWidget);
      await binding.takeScreenshot('guide-sheet');
      step('a step opens its screen');
      await t.tap(find.text('🎓 افتح «علّم مساعدك»'));
      await wait(t, 3000);
      expect(router.routerDelegate.currentConfiguration.last.matchedLocation, '/m/data');   // a pushed screen is the last match

      if (lockedUser.isNotEmpty) {
        await signIn(lockedUser);
        step('locked: «الرئيسية»');
        expect(Me.I.lock, isNotNull);
        await wait(t, 2000);
        expect(find.byType(LockBody), findsOneWidget);
        expect(find.textContaining('حسابك مقفول دلوقتي'), findsOneWidget);
        if (defaultTargetPlatform == TargetPlatform.android || defaultTargetPlatform == TargetPlatform.iOS) {
          expect(find.text('تفاصيل باقتك'), findsOneWidget, reason: 'the phone sells nothing');
          expect(find.textContaining('جدّد'), findsNothing);
        }
        await binding.takeScreenshot('guide-locked');
        for (final (r, shut) in [('/m/data', true), ('/m/wa', true), ('/m/plan', false), ('/m/support', false), ('/m/account', false)]) {
          step('locked: $r → $shut');
          router.go('/m/home');
          await wait(t, 800);
          router.push(r);
          await wait(t, 2500);
          expect(find.byType(LockBody).hitTestable().evaluate().isNotEmpty, shut, reason: r);
        }
        router.go('/m/more');
        await wait(t, 2000);
        expect(find.byType(LockBody), findsNothing, reason: '«المزيد» stays open');
      }
    } catch (e, st) {
      // ignore: avoid_print
      print('TEST FAILED at [$at]: $e\n$st');
      rethrow;
    }
  });
}

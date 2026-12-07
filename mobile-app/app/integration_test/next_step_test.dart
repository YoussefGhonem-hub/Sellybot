// «خطوة واحدة» in the app (lib/ui/guide.dart NextStepCard, the web's nextOne / oneHtml): a new account with nothing linked gets
// «اربط صفحتك أو رقمك» under the greeting on «الرئيسية» (WhatsApp first, the 15-second video, the 🛡️ line) and the same one step on
// top of «ابدأ هنا» with the full list folded; linked but no data → «ابعتله منتجاتك»; linked + data → no card. Three web accounts
// in their trial (SB_A nothing linked, SB_B a Page linked, SB_C a Page + data; password store-pass-123):
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/next_step_test.dart --no-enable-impeller \
//     --dart-define=SB_BASE=http://localhost:5980 --dart-define=SB_A=<email> --dart-define=SB_B=<email> --dart-define=SB_C=<email>
import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/session.dart';
import 'package:sellybot/core/theme.dart';
import 'package:sellybot/main.dart' as app;
import 'package:sellybot/router.dart' show openRoute;

const a = String.fromEnvironment('SB_A'), b = String.fromEnvironment('SB_B'), c = String.fromEnvironment('SB_C');

void main() {
  final binding = IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  Future<void> wait(WidgetTester t, [int ms = 2500]) async {
    for (var i = 0; i < ms ~/ 100; i++) {
      await t.pump(const Duration(milliseconds: 100));
    }
  }

  testWidgets('«خطوة واحدة»', (t) async {
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    await app.main();
    try {
      await wait(t, 5000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();
      bool has(Pattern p) => find.byWidgetPredicate((w) => w is Text && ((w.data ?? w.textSpan?.toPlainText() ?? '').contains(p)), skipOffstage: false).evaluate().isNotEmpty;
      Future<void> signIn(String email) async {
        if (Session.I.signedIn) {
          await Session.I.logout();
          await wait(t, 2000);
        }
        await ThemeChoice.I.set(ThemeMode.light);
        await Session.I.login(email, 'store-pass-123');
        await wait(t, 4000);
        openRoute('/m/home');
        await wait(t, 3000);
      }

      step('A: nothing linked → «اربط صفحتك أو رقمك» under the greeting');
      await signIn(a);
      final card = find.byKey(const Key('next-step-link'));
      expect(card, findsOneWidget);
      expect(has('اربط صفحتك أو رقمك'), isTrue);
      expect(find.byKey(const Key('next-wa')), findsOneWidget);
      expect(find.byKey(const Key('next-video')), findsOneWidget);
      expect(has('المساعد مش هيألّف أسعار'), isTrue);
      expect(has('المساعد لسه مش مربوط بأي قناة'), isTrue);
      // the card is high on the page: its top within the first screen
      final top = t.getTopLeft(card).dy, h = t.view.physicalSize.height / t.view.devicePixelRatio;
      expect(top < h * .75, isTrue, reason: 'card top $top of $h');
      await binding.takeScreenshot('next-a-home');

      step('A: «ابدأ هنا» shows the same one step, the full list folded');
      await t.tap(find.byTooltip('ابدأ هنا: دليل سريع'));
      await wait(t, 1500);
      expect(has('خطوة واحدة وتبدأ'), isTrue);
      expect(find.byKey(const Key('next-step-link')), findsNWidgets(2));   // the home's, and the sheet's on top of it
      await binding.takeScreenshot('next-a-guide');
      // the full list, folded, under the card (the sheet's list builds lazily: scroll to it)
      final sheetList = find.descendant(of: find.byType(DraggableScrollableSheet), matching: find.byType(Scrollable)).first;
      await t.scrollUntilVisible(find.byKey(const Key('guide-all-steps')), 300, scrollable: sheetList);
      expect(find.byKey(const Key('guide-all-steps')), findsOneWidget);
      final sheetWa = find.descendant(of: find.byType(DraggableScrollableSheet), matching: find.byKey(const Key('next-wa')));
      await t.scrollUntilVisible(sheetWa, -300, scrollable: sheetList);
      await wait(t, 500);
      // «اربط رقم الواتساب» in the sheet: the sheet closes and the WhatsApp page opens
      await t.tap(sheetWa);
      await wait(t, 3000);
      expect(find.byKey(const Key('guide-all-steps')), findsNothing);
      expect(has('الأجهزة المرتبطة') || has('اربط') && has('واتساب'), isTrue);
      await binding.takeScreenshot('next-a-wa');

      step('B: a Page linked, no data → «ابعتله منتجاتك»');
      await signIn(b);
      expect(find.byKey(const Key('next-step-data')), findsOneWidget);
      expect(find.byKey(const Key('next-step-link')), findsNothing);
      expect(find.byKey(const Key('next-file')), findsOneWidget);
      expect(has('اتربطت'), isTrue);
      expect(has('ولسه مايعرفش منتجاتك'), isTrue);
      await binding.takeScreenshot('next-b-home');
      await t.tap(find.byKey(const Key('next-file')));
      await wait(t, 3000);
      expect(find.byKey(const Key('next-step-data')), findsNothing);   // «علّم مساعدك» is open over «الرئيسية»

      step('C: linked + data → no card');
      await signIn(c);
      expect(find.byKey(const Key('next-step-data')), findsNothing);
      expect(find.byKey(const Key('next-step-link')), findsNothing);
      await binding.takeScreenshot('next-c-home');
      step('done');
    } catch (e) {
      // ignore: avoid_print
      print('FAILED AT $at: $e');
      rethrow;
    }
  });
}

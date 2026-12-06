// The admin's «المتاجر»: search by the owner's phone however it's typed (the user, 2026-12-06: «عايز اعمل سيرش برقم التليفون بردو»),
// like admin.html stHit: 010…, +20 10…, 0020…, dashes, Arabic digits; the row shows the number as 01…
// reg2 (site 5940): store «Store nour» has 201011111111.
//   adb -s emulator-5562 reverse tcp:5940 tcp:5940
//   flutter drive -d emulator-5562 --driver=test_driver/integration_test.dart --target=integration_test/stores_search_test.dart --no-enable-impeller \
//     --dart-define=SB_BASE=http://localhost:5940 --dart-define=SB_PASS=<admin password>
import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/session.dart';
import 'package:sellybot/main.dart' as app;
import 'package:sellybot/router.dart';

const pass = String.fromEnvironment('SB_PASS');

void main() {
  final binding = IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  Future<void> wait(WidgetTester t, [int ms = 2500]) async {
    for (var i = 0; i < ms ~/ 100; i++) {
      await t.pump(const Duration(milliseconds: 100));
    }
  }

  testWidgets('«المتاجر»: search by phone', (t) async {
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    await app.main();
    try {
      await wait(t, 4000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();
      bool shows(String p) => find.byWidgetPredicate((w) => w is Text && (w.data ?? w.textSpan?.toPlainText() ?? '').contains(p)).evaluate().isNotEmpty;

      step('admin sign in');
      if (Session.I.state != SessionState.admin) {
        await Session.I.login('admin', pass);
        await wait(t, 4000);
      }
      expect(Session.I.state, SessionState.admin);

      step('open «المتاجر»');
      router.go('/stores');
      await wait(t, 6000);
      final box = find.byType(TextField).first;
      expect(find.widgetWithText(TextField, 'دوّر بالاسم أو المعرّف أو الإيميل أو الموبايل').evaluate().isNotEmpty || shows('دوّر بالاسم أو المعرّف أو الإيميل أو الموبايل'), true);

      for (final q in ['01011111111', '+20 101 111 1111', '00201011111111', '٠١٠١١١١١١١١', '0101-111-1111']) {
        step('«$q»');
        await t.enterText(box, q);
        await wait(t, 1500);
        expect(shows('Store nour'), true, reason: '«$q» finds «Store nour»');
        expect(shows('01011111111'), true, reason: 'the row shows the number as 01…');
      }
      await binding.takeScreenshot('stsearch-found');

      step('a number nobody has');
      await t.enterText(box, '01299999998');
      await wait(t, 1500);
      expect(shows('Store nour'), false);
      await binding.takeScreenshot('stsearch-none');
      await t.enterText(box, '');
      await wait(t, 800);
      // ignore: avoid_print
      print('SAY ALL GOOD');
    } catch (e) {
      // ignore: avoid_print
      print('SAY FAILED at «$at»: $e');
      rethrow;
    }
  });
}

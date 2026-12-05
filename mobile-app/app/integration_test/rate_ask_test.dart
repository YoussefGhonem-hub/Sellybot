// «⭐ قيّم Sellybot» as a window (lib/merchant/base/rate_ask.dart): an owner with no review gets it right after signing in, «بعدين»
// holds it back on this phone for 3 days (signing in again doesn't wait), an account in its first 3 days doesn't get it, and once
// the review is sent it never comes again. SB_OWNER must be an owner older than 3 days with no review (D:/sellystore-work/ratepop):
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/rate_ask_test.dart --no-enable-impeller \
//     --dart-define=SB_BASE=http://localhost:5940 --dart-define=SB_OWNER=<owner email> --dart-define=SB_OWNER_PASS=<password>
import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/api.dart';
import 'package:sellybot/core/json.dart';
import 'package:sellybot/core/me.dart';
import 'package:sellybot/core/session.dart';
import 'package:sellybot/core/theme.dart';
import 'package:sellybot/main.dart' as app;
import 'package:sellybot/merchant/base/rate_ask.dart';
import 'package:shared_preferences/shared_preferences.dart';

const owner = String.fromEnvironment('SB_OWNER');
const ownerPass = String.fromEnvironment('SB_OWNER_PASS');

void main() {
  final binding = IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  Future<void> wait(WidgetTester t, [int ms = 2500]) async {
    for (var i = 0; i < ms ~/ 100; i++) {
      await t.pump(const Duration(milliseconds: 100));
    }
  }

  testWidgets('«⭐ قيّم Sellybot» window', (t) async {
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    await app.main();
    try {
      await wait(t, 5000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();
      final window = find.text('رأيك في Sellybot يهمنا');
      bool has(Pattern p) => find.byWidgetPredicate((w) => w is Text && ((w.data ?? w.textSpan?.toPlainText() ?? '').contains(p)), skipOffstage: false).evaluate().isNotEmpty;
      Future<bool> comes(int seconds) async {
        for (var i = 0; i < seconds * 2; i++) {
          await wait(t, 500);
          if (window.evaluate().isNotEmpty) return true;
        }
        return false;
      }

      step('signed out, then in as the owner');
      if (Session.I.signedIn) {
        // an account from an earlier run may have its own window up
        if (window.evaluate().isNotEmpty) await t.tap(find.text('بعدين'));
        await Session.I.logout();
        await wait(t, 2500);
      }
      final base = RateAsk.I.shown;
      final p = await SharedPreferences.getInstance();
      await ThemeChoice.I.set(ThemeMode.light);
      await Session.I.login(owner, ownerPass);
      final id = Me.I.id;
      await p.remove(RateAsk.laterKey(id));
      expect(Session.I.state, SessionState.merchant);
      final mine = asJson(await Api.I.get('rate.ashx', q: {'action': 'mine'}));
      expect(mine['review'], isNull, reason: 'SB_OWNER already has a review: use an owner with none');

      step('the window right after signing in');
      expect(await comes(15), isTrue, reason: 'no window after signing in');
      expect(RateAsk.I.shown, base + 1);
      expect(has('هيظهر باسم «${mine.m('store').s('name')}»'), isTrue);
      await binding.takeScreenshot('rate-ask-0-light');
      await ThemeChoice.I.set(ThemeMode.dark);
      await wait(t, 1200);
      await binding.takeScreenshot('rate-ask-1-dark');
      await ThemeChoice.I.set(ThemeMode.light);
      await wait(t, 800);

      step('«بعدين» closes it and holds it back');
      await t.tap(find.text('بعدين'));
      await wait(t, 1500);
      expect(window, findsNothing);
      expect(p.getString(RateAsk.laterKey(id)), isNotNull);
      await RateAsk.I.check();
      await wait(t, 1500);
      expect(window, findsNothing, reason: 'came back within the 3 days');
      expect(RateAsk.I.shown, base + 1);

      step('an account in its first 3 days: no window');
      await p.remove(RateAsk.laterKey(id));
      final real = Me.I.value;
      final now = DateTime.now();
      Me.I.set({...real, 'created': '${now.year}-${now.month.toString().padLeft(2, '0')}-${now.day.toString().padLeft(2, '0')}'});
      await RateAsk.I.check(fresh: true);
      await wait(t, 1500);
      expect(window, findsNothing, reason: 'a new account got it');
      Me.I.set(real);

      step('back after the 3 days (no «بعدين» kept)');
      final back = RateAsk.I.check();
      expect(await comes(12), isTrue, reason: 'no window once «بعدين» is gone');
      expect(RateAsk.I.shown, base + 2);

      step('no stars: it says so and stays');
      await t.tap(find.text('ابعت تقييمك'));
      await wait(t, 1200);
      expect(has('اختار عدد النجوم الأول'), isTrue);
      expect(window, findsOneWidget);

      step('4 stars and a few words, sent');
      await t.tap(find.byKey(const ValueKey('rate-star-4')));
      await wait(t, 500);
      expect(has('٤ من ٥ · حلو جدًا'), isTrue);
      await t.enterText(find.byType(TextField).first, 'الأبلكيشن سهل وبتابع الأوردرات منه أول بأول');
      await wait(t, 600);
      FocusManager.instance.primaryFocus?.unfocus();
      await wait(t, 800);
      await binding.takeScreenshot('rate-ask-2-filled');
      await t.tap(find.text('ابعت تقييمك'));
      await wait(t, 1300);
      expect(has('شكرًا ليك 🙏 تقييمك وصلنا'), isTrue);
      await wait(t, 1500);
      expect(window, findsNothing);
      await back;
      final r = asJson(await Api.I.get('rate.ashx', q: {'action': 'mine'})).mOrNull('review');
      expect(r, isNotNull);
      expect(r!.i('stars'), 4);
      expect(r.s('text'), 'الأبلكيشن سهل وبتابع الأوردرات منه أول بأول');
      expect(r.s('status'), 'new');
      expect(r.b('anon'), isFalse);
      expect(r.s('name'), mine.m('store').s('name'));
      await binding.takeScreenshot('rate-ask-3-sent');

      step('a review there: never again, even on signing in');
      await p.remove(RateAsk.laterKey(id));
      await RateAsk.I.check(fresh: true);
      await wait(t, 2500);
      expect(window, findsNothing);
      expect(RateAsk.I.shown, base + 2);
      // ignore: avoid_print
      print('RATE ASK OK');
    } catch (e) {
      // ignore: avoid_print
      print('TEST FAILED at $at: $e');
      rethrow;
    }
  });
}

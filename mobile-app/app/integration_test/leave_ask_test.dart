// «عندك تعديلات ماتحفظتش» (the CRO review, 2026-12-03; the web's leaveAsk): «المساعد» and «شكل الشات» ask before going back with
// changes not saved: «احفظها» saves then goes back, «سيبها» goes back without saving, nothing changed goes back without asking.
// Owner only:
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/leave_ask_test.dart --no-enable-impeller \
//     --dart-define=SB_BASE=http://localhost:5950 --dart-define=SB_OWNER=<owner email> --dart-define=SB_OWNER_PASS=<password>
import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/json.dart';
import 'package:sellybot/core/me.dart';
import 'package:sellybot/core/session.dart';
import 'package:sellybot/main.dart' as app;
import 'package:sellybot/router.dart';

const owner = String.fromEnvironment('SB_OWNER');
const ownerPass = String.fromEnvironment('SB_OWNER_PASS');

void main() {
  final binding = IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  Future<void> wait(WidgetTester t, [int ms = 2500]) async {
    for (var i = 0; i < ms ~/ 100; i++) {
      await t.pump(const Duration(milliseconds: 100));
    }
  }

  testWidgets('«عندك تعديلات ماتحفظتش» on «المساعد» and «شكل الشات»', (t) async {
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    await app.main();
    // drawing errors are collected and fail the test at the end (the app sets its own handler in main)
    final errors = <String>[];
    final orig = FlutterError.onError;
    FlutterError.onError = (d) => errors.add('[$at] ${d.exceptionAsString().split('\n').first}');
    try {
      await wait(t, 4000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();
      bool shows(Pattern p) => find.byWidgetPredicate((w) => w is Text && ((w.data ?? w.textSpan?.toPlainText() ?? '').contains(p))).evaluate().isNotEmpty;
      Finder field(String label) => find.widgetWithText(TextField, label, skipOffstage: false).first;
      Future<void> back() async {
        await t.binding.handlePopRoute();   // the phone's «رجوع»
        await wait(t, 1200);
      }

      step('sign in');
      if (Session.I.state != SessionState.merchant) {
        await Session.I.login(owner, ownerPass);
        await wait(t, 3000);
      }
      expect(Session.I.state, SessionState.merchant);
      router.go('/m/more');
      await wait(t, 2000);

      step('«المساعد»: nothing changed goes back without asking');
      router.push('/m/assistant');
      await wait(t, 2000);
      expect(shows('اسم المساعد'), true);
      await back();
      expect(shows('عندك تعديلات ماتحفظتش'), false);
      expect(shows('اسم المساعد'), false, reason: 'went back');

      step('«المساعد»: a change, «رجوع», «سيبها»');
      final before = Me.I.value.s('botName');
      router.push('/m/assistant');
      await wait(t, 2000);
      await t.enterText(field('اسم المساعد'), 'كلام مش محفوظ');
      await wait(t, 600);
      await back();
      expect(shows('عندك تعديلات ماتحفظتش'), true, reason: 'asked first');
      expect(shows('اسم المساعد'), true, reason: 'still on the page while asking');
      await t.tap(find.text('سيبها'));
      await wait(t, 1500);
      expect(shows('اسم المساعد'), false, reason: '«سيبها» went back');
      await Me.I.reload();
      expect(Me.I.value.s('botName'), before, reason: 'nothing saved');

      step('«المساعد»: a change, «رجوع», «احفظها»');
      router.push('/m/assistant');
      await wait(t, 2000);
      expect(t.widget<TextField>(field('اسم المساعد')).controller!.text, before, reason: 'the saved words, not the dropped ones');
      await t.enterText(field('اسم المساعد'), 'سارة من الأبلكيشن');
      await wait(t, 600);
      await back();
      await t.tap(find.text('احفظها'));
      await wait(t, 3000);
      expect(shows('اسم المساعد'), false, reason: 'saved, then went back');
      await Me.I.reload();
      expect(Me.I.value.s('botName'), 'سارة من الأبلكيشن');

      step('«شكل الشات»: a name typed, «رجوع», «سيبها»');
      router.push('/m/chat-look');
      await wait(t, 3000);
      await t.ensureVisible(field('اسم الشات'));
      await wait(t, 600);
      await t.enterText(field('اسم الشات'), 'اسم جديد');
      await wait(t, 600);
      await back();
      expect(shows('الشكل واللون اللي اخترتهم لسه ماتحفظوش'), true);
      await t.tap(find.text('سيبها'));
      await wait(t, 1500);
      expect(shows('اسم الشات'), false, reason: '«سيبها» went back');
      step('done');
    } catch (e, st) {
      // ignore: avoid_print
      print('FAILED AT: $at: $e\n$st');
      FlutterError.onError = orig;
      rethrow;
    }
    FlutterError.onError = orig;
    // ignore: avoid_print
    if (errors.isNotEmpty) print('DRAWING ERRORS:\n${errors.toSet().join('\n')}');
    expect(errors, isEmpty);
  });
}

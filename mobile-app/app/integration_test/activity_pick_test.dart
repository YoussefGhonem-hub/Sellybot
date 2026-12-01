// The admin's «📈 نشاط التجار» (2026-12-01, like the web's admin-growth.js): tick merchants one by one or «علّم على الكل», the bar under
// the list counts them, «شيل العلامات» clears them, «✉️ ابعتلهم» opens «رسالة للتجار» with them ticked. Same driver as the others:
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/activity_pick_test.dart \
//     --dart-define=SB_BASE=http://localhost:5980 --dart-define=SB_PASS=<admin password>
// The site needs at least two merchants with a WhatsApp number (and may have some without).
import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/session.dart';
import 'package:sellybot/main.dart' as app;
import 'package:sellybot/router.dart';
import 'package:sellybot/ui/kit.dart';

const pass = String.fromEnvironment('SB_PASS');

void main() {
  final binding = IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  Future<void> wait(WidgetTester t, [int ms = 2500]) async {
    for (var i = 0; i < ms ~/ 100; i++) {
      await t.pump(const Duration(milliseconds: 100));
    }
  }

  testWidgets('«نشاط التجار»: tick, «علّم على الكل», send', (t) async {
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    // ignore: avoid_print
    void say(String s) => print('SAY $s');
    await app.main();
    try {
      await wait(t, 4000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();
      String texts() => find
          .byType(Text, skipOffstage: false)
          .evaluate()
          .map((e) => (e.widget as Text).data ?? (e.widget as Text).textSpan?.toPlainText() ?? '')
          .join(' | ');
      bool has(Pattern p) => find.byWidgetPredicate((w) => w is Text && ((w.data ?? w.textSpan?.toPlainText() ?? '').contains(p))).evaluate().isNotEmpty;

      step('admin sign in');
      // straight through the session (the sign-in screen has its own tests): what's tested here is «نشاط التجار»
      if (Session.I.state != SessionState.admin) {
        try {
          await Session.I.login('admin', pass);
        } catch (e) {
          say('sign-in error: $e');
        }
        await wait(t, 4000);
      }
      expect(Session.I.state, SessionState.admin);

      step('open «نشاط التجار»');
      router.go('/home');
      await wait(t, 600);
      router.push('/merchants/activity');
      await wait(t, 5000);
      expect(has('علّم على التجار اللي عايز تبعتلهم رسالة'), true, reason: 'the bar under the list, nothing ticked');
      // the list builds what's on the screen only: scroll down to [f], then bring it to the middle (plain pumps: the app never settles)
      final vlist = find.byWidgetPredicate((w) => w is Scrollable && w.axisDirection == AxisDirection.down);
      Future<void> reveal(Finder f) async {
        for (var i = 0; i < 20 && f.evaluate().isEmpty; i++) {
          await t.drag(vlist.first, const Offset(0, -350), warnIfMissed: false);
          await wait(t, 500);
        }
        if (f.evaluate().isEmpty) throw StateError('not on the screen after scrolling: $f');
        unawaited(Scrollable.ensureVisible(f.evaluate().first, alignment: .4));
        await wait(t, 900);
      }
      final all = find.byWidgetPredicate((w) => w is CheckboxListTile && w.title is Text && ((w.title as Text).data ?? '').startsWith('علّم على الكل'));
      await reveal(all);
      expect(all, findsOneWidget);
      final allText = ((t.widget(all) as CheckboxListTile).title as Text).data!;
      say('select-all says: $allText');
      await binding.takeScreenshot('activity-0-start');

      step('«علّم على الكل»');
      await t.tap(all);
      await wait(t, 800);
      final n = RegExp(r'\((.+)\)').firstMatch(allText)!.group(1)!;   // «٣ تجار»
      expect(has('معلّم على $n'), true, reason: 'the bar counts what «الكل» ticked ($n): ${texts()}');
      expect(find.text('شيل العلامات'), findsOneWidget);
      await binding.takeScreenshot('activity-1-all');

      step('«شيل العلامات»');
      await t.tap(find.text('شيل العلامات'));
      await wait(t, 800);
      expect(has('علّم على التجار اللي عايز تبعتلهم رسالة'), true);

      step('tick one card');
      // a card's own box (not the one inside «علّم على الكل»)
      final boxes = find.descendant(of: find.byType(CardBox), matching: find.byWidgetPredicate((w) => w is Checkbox && w.onChanged != null));
      await reveal(boxes);
      await t.tap(boxes.first);
      await wait(t, 800);
      expect(has('معلّم على تاجر واحد'), true, reason: texts());

      step('«علّم على الكل» again, then «✉️ ابعتلهم»');
      await t.drag(vlist.first, const Offset(0, 3000), warnIfMissed: false);
      await wait(t, 800);
      await reveal(all);
      await t.tap(all);
      await wait(t, 800);
      expect(has('معلّم على $n'), true, reason: texts());
      final go = find.byWidgetPredicate((w) => w is Text && (w.data ?? '').startsWith('✉️ ابعتلهم ('));
      expect(go, findsOneWidget);
      await t.tap(go);
      await wait(t, 5000);
      expect(router.state.uri.path, '/merchants/phones');
      expect(has('معلّم على $n'), true, reason: '«رسالة للتجار» opens with them ticked: ${texts()}');
      await binding.takeScreenshot('activity-2-phones');
      say('ALL GOOD');
    } catch (e) {
      say('FAILED at «$at»: $e');
      rethrow;
    }
  });
}

// The admin's «المتاجر» tab (2026-12-02, like the web's admin.html stores page): 10 a page with a pager, a tick on each store (off for an
// admin account, no number, a second store), «علّم على الكل» across the pages, the bar under the list, and «✉️ ابعتلهم» → «رسالة للتجار»
// with them ticked. Same driver as the others:
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/stores_pick_test.dart \
//     --dart-define=SB_BASE=http://localhost:5980 --dart-define=SB_PASS=<admin password>
// The site needs more than 10 stores, some of them merchants with a WhatsApp number.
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

  testWidgets('«المتاجر»: 10 a page, tick, «علّم على الكل», send', (t) async {
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    // ignore: avoid_print
    void say(String s) => print('SAY $s');
    await app.main();
    try {
      await wait(t, 4000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();
      // every text on the screen, with Latin digits (fmt writes Arabic ones)
      String lat(String x) => x.replaceAllMapped(RegExp('[٠-٩]'), (m) => '${'٠١٢٣٤٥٦٧٨٩'.indexOf(m[0]!)}');
      String texts() => lat(find
          .byType(Text, skipOffstage: false)
          .evaluate()
          .map((e) => (e.widget as Text).data ?? (e.widget as Text).textSpan?.toPlainText() ?? '')
          .join(' | '));
      bool has(String p) => texts().contains(p);

      step('admin sign in');
      if (Session.I.state != SessionState.admin) {
        try {
          await Session.I.login('admin', pass);
        } catch (e) {
          say('sign-in error: $e');
        }
        await wait(t, 4000);
      }
      expect(Session.I.state, SessionState.admin);

      step('open «المتاجر»');
      router.go('/stores');
      await wait(t, 5000);
      final vlist = find.byWidgetPredicate((w) => w is Scrollable && w.axisDirection == AxisDirection.down);
      Future<void> reveal(Finder f) async {
        for (var i = 0; i < 25 && f.evaluate().isEmpty; i++) {
          await t.drag(vlist.last, const Offset(0, -400), warnIfMissed: false);
          await wait(t, 400);
        }
        if (f.evaluate().isEmpty) throw StateError('not on the screen after scrolling: $f');
        unawaited(Scrollable.ensureVisible(f.evaluate().first, alignment: .5));
        await wait(t, 900);
      }

      final cards = find.descendant(of: find.byType(CardBox), matching: find.byType(Checkbox));
      final on = find.descendant(of: find.byType(CardBox), matching: find.byWidgetPredicate((w) => w is Checkbox && w.onChanged != null));
      expect(has('علّم على المتاجر اللي عايز تبعتلهم رسالة واتساب'), true, reason: 'the bar, nothing ticked: ${texts()}');
      final all = find.byWidgetPredicate((w) => w is CheckboxListTile && w.title is Text && ((w.title as Text).data ?? '').startsWith('علّم على الكل'));
      expect(all, findsOneWidget);
      final allText = lat(((t.widget(all) as CheckboxListTile).title as Text).data!);
      say('select-all says: $allText');
      await binding.takeScreenshot('stores-0-start');

      step('the pager: 10 a page');
      final pager = find.byKey(const ValueKey('stPager'));
      await reveal(pager);
      expect(has('1–10 من 20 متجر'), true, reason: texts());
      final cardsOnPage = find.byType(CardBox, skipOffstage: false).evaluate().length;
      say('cards built on page 1: $cardsOnPage');
      await binding.takeScreenshot('stores-1-pager');
      await t.tap(find.widgetWithText(TextButton, fmt(2)));
      await wait(t, 1500);
      await reveal(pager);
      expect(has('11–20 من 20 متجر'), true, reason: texts());

      step('«علّم على الكل»');
      await t.drag(vlist.last, const Offset(0, 4000), warnIfMissed: false);
      await wait(t, 800);
      await t.tap(all);
      await wait(t, 800);
      final n = RegExp(r'\((.+)\)').firstMatch(allText)!.group(1)!; // «13 متجر»
      expect(has('معلّم على $n'), true, reason: 'the bar counts what «الكل» ticked ($n): ${texts()}');
      await binding.takeScreenshot('stores-2-all');

      step('«شيل العلامات», then one store');
      await t.tap(find.text('شيل العلامات'));
      await wait(t, 800);
      expect(has('علّم على المتاجر اللي عايز تبعتلهم رسالة واتساب'), true);
      expect(cards.evaluate().isNotEmpty, true);
      await reveal(on);
      await t.tap(on.first);
      await wait(t, 800);
      expect(has('معلّم على متجر واحد'), true, reason: texts());
      expect(router.state.uri.path, '/stores', reason: 'a tick doesn\'t open the store');

      step('«✉️ ابعتلهم»');
      final go = find.byWidgetPredicate((w) => w is Text && (w.data ?? '').startsWith('✉️ ابعتلهم ('));
      expect(go, findsOneWidget);
      await t.tap(go);
      await wait(t, 5000);
      expect(router.state.uri.path, '/merchants/phones');
      expect(has('معلّم على تاجر واحد'), true, reason: '«رسالة للتجار» opens with it ticked: ${texts()}');
      await binding.takeScreenshot('stores-3-phones');
      say('ALL GOOD');
    } catch (e) {
      say('FAILED at «$at»: $e');
      rethrow;
    }
  });
}

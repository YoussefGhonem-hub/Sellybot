// The admin's «سيرفر الواتساب» in tabs (features/wa: wa_screen.dart, unlinks.dart; WhatsApp.cs, WaUnlinks.cs), the app twin of
// admin.html's #waTabs: «📱 الأرقام» 10 a page from the server with the kinds and the search, «فك» with the owner's WhatsApp message
// read first («شيله وابعت الرسالة» / «شيله من غير رسالة»), «📜 سجل الفك» (what it had, the message, «اقرا الرسالة»), «⚙️ السيرفر والأسعار»;
// light and dark, no drawing error. Screens in build/shots/wa-*.png.
//   (D:/sellystore-work/wasrv: setup.ps1, node test.mjs once, then node app-prep.mjs running = 15 numbers + the pretend server on 6293)
//   adb reverse tcp:6272 tcp:6272; adb reverse tcp:6293 tcp:6293
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/wa_admin_test.dart \
//     --dart-define=SB_BASE=http://localhost:6272 --dart-define=SB_PASS=<admin password> -d emulator-5554
import 'dart:convert';
import 'dart:io';

import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/session.dart';
import 'package:sellybot/core/theme.dart';
import 'package:sellybot/features/wa/wa_screen.dart';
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

  /// what the pretend WhatsApp server sent (app-prep.mjs GET /__sent)
  Future<List<Map>> sent() async {
    final c = HttpClient();
    try {
      final r = await (await c.getUrl(Uri.parse('http://localhost:6293/__sent'))).close();
      return ((jsonDecode(await r.transform(utf8.decoder).join()) as Map)['sent'] as List).cast<Map>();
    } finally {
      c.close();
    }
  }

  testWidgets('«سيرفر الواتساب»: tabs, pages, «فك» with the message, «سجل الفك»', (t) async {
    final errors = <String>[];
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    // ignore: avoid_print
    void say(String s) => print('SAY $s');
    await app.main();
    final orig = FlutterError.onError;
    FlutterError.onError = (d) => errors.add('[$at] ${d.exceptionAsString().split('\n').first}');
    try {
      await wait(t, 4000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();

      String textOf(Widget w) => w is Text ? (w.data ?? w.textSpan?.toPlainText() ?? '') : w is RichText ? w.text.toPlainText() : '';
      Finder withText(Pattern p, {bool skipOffstage = true}) =>
          find.byWidgetPredicate((w) => (w is Text || w is RichText) && textOf(w).contains(p), skipOffstage: skipOffstage);
      bool has(Pattern p) => withText(p).evaluate().isNotEmpty;
      Future<bool> waitFor(Finder f, [int ms = 12000]) async {
        for (var i = 0; i < ms ~/ 200; i++) {
          if (f.evaluate().isNotEmpty) return true;
          await wait(t, 200);
        }
        return f.evaluate().isNotEmpty;
      }

      Finder keyed(String prefix) => find.byWidgetPredicate((w) => w.key is ValueKey<String> && (w.key as ValueKey<String>).value.startsWith(prefix), skipOffstage: false);
      // the number cards are wa-<id>; the tabs above them are wa-tab-<part>
      final numCards = find.byWidgetPredicate((w) => w.key is ValueKey<String> && (w.key as ValueKey<String>).value.startsWith('wa-') && !(w.key as ValueKey<String>).value.startsWith('wa-tab-'), skipOffstage: false);
      Finder card(String id) => find.byKey(ValueKey('wa-$id'), skipOffstage: false);
      final vlist = find.byWidgetPredicate((w) => w is Scrollable && w.axisDirection == AxisDirection.down);
      Future<void> reveal(Finder any) async {
        for (var i = 0; i < 20 && any.evaluate().isEmpty; i++) {
          await t.drag(vlist.first, const Offset(0, -400), warnIfMissed: false);
          await wait(t, 400);
        }
        final els = any.evaluate().toList();
        if (els.isEmpty) throw StateError('not on the screen after scrolling: $any');
        await Scrollable.ensureVisible(els.first, alignment: .2);
        await wait(t, 700);
      }

      Future<void> top() async {
        for (var i = 0; i < 6; i++) {
          await t.drag(vlist.first, const Offset(0, 600), warnIfMissed: false);
          await wait(t, 150);
        }
        await wait(t, 600);
      }

      /// every number card on this page: scroll down to the pager, gathering their keys
      Future<Set<String>> cardsOnPage() async {
        await top();
        final seen = <String>{};
        for (var i = 0; i < 14; i++) {
          seen.addAll(numCards.evaluate().map((e) => (e.widget.key as ValueKey<String>).value.substring(3)));
          if (has(RegExp(r'^(?:[٠-٩]+–[٠-٩]+ من )?[٠-٩]+ رقم$'))) break;
          await t.drag(vlist.first, const Offset(0, -350), warnIfMissed: false);
          await wait(t, 350);
        }
        seen.addAll(numCards.evaluate().map((e) => (e.widget.key as ValueKey<String>).value.substring(3)));
        return seen;
      }

      Future<void> unlinkFrom(String id) async {
        await reveal(find.descendant(of: card(id), matching: find.text('فك', skipOffstage: false), skipOffstage: false));
        await t.tap(find.descendant(of: card(id), matching: find.text('فك')));
        await wait(t, 900);
        expect(has('تحذف الرقم من السيرفر كمان؟'), isTrue);
        await t.tap(find.text('سيبه على السيرفر'));
        expect(await waitFor(withText('تشيل الرقم من «')), isTrue, reason: 'the second question, with the message');
        await wait(t, 600);
      }

      Future<void> chip(String label) async {
        final f = find.descendant(of: find.byType(ChoiceChip), matching: withText(label)).first;
        await Scrollable.ensureVisible(f.evaluate().first, alignment: .5);
        await wait(t, 500);
        await t.tap(f);
      }

      String quote() => find.byType(SelectableText).evaluate().map((e) => (e.widget as SelectableText).data ?? '').join('\n');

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
      await ThemeChoice.I.set(ThemeMode.light);

      step('«سيرفر الواتساب»: the three tabs');
      router.go('/wa');
      await wait(t, 1000);
      expect(find.byType(WaScreen), findsOneWidget);
      expect(await waitFor(numCards), isTrue, reason: 'the numbers loaded');
      await wait(t, 800);
      // (2026-12-05) line icons, no emoji, keyed wa-tab-<part>
      for (final k in ['nums', 'log', 'server']) {
        final tab = find.byKey(ValueKey('wa-tab-$k'));
        expect(tab, findsOneWidget, reason: 'tab $k');
        expect(find.descendant(of: tab, matching: find.byType(Icon)), findsOneWidget, reason: 'tab $k has its icon');
        final words = t.widgetList<Text>(find.descendant(of: tab, matching: find.byType(Text))).map((w) => w.data ?? '').join(' ');
        expect(words.runes.any((r) => r >= 0x1F000 || (r >= 0x2600 && r <= 0x27BF) || r == 0xFE0F), isFalse, reason: 'no emoji in tab $k: $words');
      }
      // all three on a phone, none past the edge
      final screenW = t.view.physicalSize.width / t.view.devicePixelRatio;
      for (final k in ['nums', 'log', 'server']) {
        final r = t.getRect(find.byKey(ValueKey('wa-tab-$k')));
        expect(r.left >= 0 && r.right <= screenW, isTrue, reason: 'tab $k on the screen ($r of $screenW)');
      }
      await binding.takeScreenshot('wa-nums-light');

      step('page 1: 10 numbers of 15');
      final p1 = await cardsOnPage();
      say('page 1: ${p1.length} ${p1.join(',')}');
      expect(p1.length, 10);
      expect(has('١–١٠ من ١٥ رقم'), isTrue, reason: 'the pager says 1–10 of 15');
      await binding.takeScreenshot('wa-pager-light');

      step('page 2: the other 5');
      await t.tap(find.text('٢').last);
      await wait(t, 2000);
      final p2 = await cardsOnPage();
      say('page 2: ${p2.length} ${p2.join(',')}');
      expect(p2.length, 5);
      expect(p1.intersection(p2), isEmpty, reason: 'no number on both pages');

      step('the kind «خدمته خلصت»: the 3 stores whose WhatsApp ended');
      await top();
      await chip('خدمته خلصت');
      await wait(t, 2000);
      final ended = await cardsOnPage();
      say('ended: ${ended.join(',')}');
      expect(ended, {'inst-2', 'inst-3', 'inst-4'});

      step('the search «inst-0» in «الكل»');
      await top();
      await chip('الكل');
      await wait(t, 1500);
      await t.enterText(find.byType(TextField).first, 'inst-0');
      await wait(t, 2000);
      expect(numCards.evaluate().map((e) => (e.widget.key as ValueKey<String>).value).toSet(), {'wa-inst-0'});
      await t.enterText(find.byType(TextField).first, '');
      await wait(t, 2000);

      step('«فك» a store in its free days that ended, with the message');
      await top();
      await chip('خدمته خلصت');
      await wait(t, 2000);
      await unlinkFrom('inst-2');
      final q1 = quote();
      say('message: ${q1.split('\n').first}');
      expect(q1, contains('الفترة المجانية للواتساب'));
      expect(has('شيله وابعت الرسالة'), isTrue);
      await binding.takeScreenshot('wa-unlink-message');
      final before = (await sent()).length;
      await t.tap(find.text('شيله وابعت الرسالة'));
      expect(await waitFor(withText('والرسالة رايحة لصاحبه'), 5000), isTrue, reason: 'the toast: on its way');
      await wait(t, 2500);
      final s1 = await sent();
      expect(s1.length, before + 1, reason: 'one message went');
      expect('${s1.last['text']}', contains('الفترة المجانية للواتساب'));
      expect(card('inst-2').evaluate(), isEmpty, reason: 'off the «خدمته خلصت» list');

      step('«فك» a store still paid for, without the message');
      await top();
      await chip('مربوط');
      await wait(t, 2000);
      await unlinkFrom('inst-0');
      expect(quote(), contains('فكّينا رقم الواتساب'));
      await t.tap(find.text('شيله من غير رسالة'));
      expect(await waitFor(withText('من غير رسالة.'), 5000), isTrue, reason: 'the toast: without a message');
      await wait(t, 2500);
      expect((await sent()).length, before + 1, reason: 'no second message');

      step('«📜 سجل الفك»: the two, what they had, the message');
      await t.tap(find.byKey(const ValueKey('wa-tab-log')));
      await wait(t, 2500);
      expect(await waitFor(keyed('wl-')), isTrue, reason: 'the log loaded');
      expect(has('٢ رقم اتفك'), isTrue, reason: 'the sum line');
      expect(has('الفترة المجانية'), isTrue);
      expect(has('مشترك والخدمة كانت شغالة'), isTrue);
      await binding.takeScreenshot('wa-log-light');
      await chip('الفترة المجانية');
      await wait(t, 2000);
      expect(keyed('wl-').evaluate().length, 1, reason: 'the kind «الفترة المجانية»: one');
      expect(has('✅ اتبعتت'), isTrue, reason: 'the message went');
      await t.tap(find.text('اقرا الرسالة'));
      await wait(t, 900);
      expect(quote(), contains('الفترة المجانية للواتساب'));
      await binding.takeScreenshot('wa-log-read');
      await t.tap(find.text('تمام'));
      await wait(t, 800);
      await chip('كان مشترك');
      await wait(t, 2000);
      expect(keyed('wl-').evaluate().length, 1, reason: 'the kind «كان مشترك»: one');
      expect(has('من غير رسالة'), isTrue);

      step('«⚙️ السيرفر»: the server and the prices');
      await t.tap(find.byKey(const ValueKey('wa-tab-server')));
      await wait(t, 1500);
      expect(has('حالة السيرفر'), isTrue);
      await reveal(withText('سعر خدمة الواتساب في الشهر', skipOffstage: false));
      expect(has('سعر خدمة الواتساب في الشهر'), isTrue);
      await binding.takeScreenshot('wa-server-light');

      step('dark');
      await ThemeChoice.I.set(ThemeMode.dark);
      await wait(t, 1200);
      await binding.takeScreenshot('wa-server-dark');
      await t.tap(find.byKey(const ValueKey('wa-tab-log')));
      await wait(t, 1500);
      await binding.takeScreenshot('wa-log-dark');
      await t.tap(find.byKey(const ValueKey('wa-tab-nums')));
      await wait(t, 1500);
      await binding.takeScreenshot('wa-nums-dark');
      await ThemeChoice.I.set(ThemeMode.light);
      await wait(t, 800);

      step('done');
      expect(errors, isEmpty, reason: errors.join('\n'));
    } catch (e) {
      // ignore: avoid_print
      print('TEST FAILED at [$at]: $e');
      rethrow;
    } finally {
      FlutterError.onError = orig;
    }
  });
}

// The admin's «🎯 من الإعلان للاشتراك» (funnel_screen.dart, the web's admin-funnel.js, Funnel.cs): the red card on «الرئيسية» opens it,
// the alerts come in their colours with Arabic digits, every part of the page draws (light and dark), «✉️ ابعتلهم رسالة واتساب» opens
// «رسالة للتجار» with the stores ticked, and «آخر ٧ يوم» loads that period. Same driver as the others (build/shots/cro-*.png):
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/funnel_test.dart \
//     --dart-define=SB_BASE=http://localhost:6390 --dart-define=SB_PASS=<admin password> -d emulator-5556
// The site needs data that makes at least one red alert in the last 7 days (the local seed-funnel.sql makes 6–7 alerts).
// One sign-in per run: the site allows 10 admin sign-ins in 15 minutes.
import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/session.dart';
import 'package:sellybot/core/theme.dart';
import 'package:sellybot/features/merchants/funnel_screen.dart';
import 'package:sellybot/features/merchants/phones_screen.dart';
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

  testWidgets('«🎯 من الإعلان للاشتراك»', (t) async {
    final errors = <String>[];
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    // ignore: avoid_print
    void say(String s) => print('SAY $s');
    await app.main();
    // drawing errors (an overflow, a null) are collected per step and fail the test at the end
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

      step('«الرئيسية»: the red 🎯 card');
      router.go('/home');
      final card = find.byKey(const ValueKey('croWarn'));
      expect(await waitFor(card), isTrue, reason: 'the 🎯 card on the home (a red alert in the last 7 days)');
      final cardText = find.descendant(of: card, matching: find.byType(Text)).evaluate().map((e) => textOf(e.widget)).join(' ');
      say('home card: $cardText');
      expect(cardText, contains('في التحويل'));
      expect(RegExp(r'[0-9]').hasMatch(cardText), isFalse, reason: 'Arabic digits on the card');
      await wait(t, 800);
      await binding.takeScreenshot('cro-home-light');

      step('the card opens «من الإعلان للاشتراك»');
      await t.tap(card);
      await wait(t, 1000);
      expect(find.byType(FunnelScreen), findsOneWidget);
      expect(await waitFor(withText('🚨 التنبيهات')), isTrue, reason: 'the page loaded');
      await wait(t, 800);

      final vlist = find.byWidgetPredicate((w) => w is Scrollable && w.axisDirection == AxisDirection.down);
      // [any] (made with skipOffstage: false) built and brought to the middle of the screen; plain pumps, the app never settles
      Future<void> reveal(Finder any, {double by = -400}) async {
        for (var i = 0; i < 25 && any.evaluate().isEmpty; i++) {
          await t.drag(vlist.first, Offset(0, by), warnIfMissed: false);
          await wait(t, 400);
        }
        final els = any.evaluate().toList();
        if (els.isEmpty) throw StateError('not on the screen after scrolling: $any');
        unawaited(Scrollable.ensureVisible(els.first, alignment: .15));
        await wait(t, 900);
      }

      final alerts = find.byWidgetPredicate((w) => w.key is ValueKey<String> && (w.key as ValueKey<String>).value.startsWith('crAlert-'), skipOffstage: false);
      say('alerts built: ${alerts.evaluate().map((e) => (e.widget.key as ValueKey<String>).value).join(', ')}');
      expect(alerts, findsWidgets);
      final firstTitle = textOf(find.descendant(of: alerts.first, matching: find.byType(Text, skipOffstage: false), skipOffstage: false).evaluate().first.widget);
      say('first alert: $firstTitle');
      expect(firstTitle.startsWith('🔴'), isTrue, reason: 'red alerts come first');
      expect(RegExp(r'[0-9%]').hasMatch(firstTitle), isFalse, reason: 'the server\'s Latin digits shown as Arabic ones');

      const parts = [
        ('steps', '🪜 الخطوات من أول زيارة لحد الدفع'),
        ('sources', '📍 جايين منين'),
        ('ending', '⏳ تجارب بتخلص خلال ٣ أيام'),
        ('daily', '📅 يوم بيوم'),
        ('errors', '📝 أخطاء فورم التسجيل'),
        ('timing', '⏱️ بسرعة ولا ببطء؟'),
      ];
      for (final mode in [ThemeMode.light, ThemeMode.dark]) {
        final tag = mode == ThemeMode.dark ? 'dark' : 'light';
        step('$tag: the top');
        await ThemeChoice.I.set(mode);
        await reveal(find.byKey(const ValueKey('crDays14'), skipOffstage: false), by: 1500);
        await t.drag(vlist.first, const Offset(0, 3000), warnIfMissed: false);
        await wait(t, 1200);
        await binding.takeScreenshot('cro-$tag-1-top');
        step('$tag: the alerts');
        await t.drag(vlist.first, const Offset(0, -650), warnIfMissed: false);
        await wait(t, 900);
        await binding.takeScreenshot('cro-$tag-2-alerts');
        await t.drag(vlist.first, const Offset(0, -650), warnIfMissed: false);
        await wait(t, 900);
        await binding.takeScreenshot('cro-$tag-3-alerts');
        step('$tag: the numbers');
        await reveal(find.byKey(const ValueKey('crKpis'), skipOffstage: false));
        await binding.takeScreenshot('cro-$tag-4-kpis');
        for (final (name, title) in parts) {
          step('$tag: $name');
          await reveal(find.text(title, skipOffstage: false));
          expect(find.text(title), findsOneWidget);
          await binding.takeScreenshot('cro-$tag-4-$name');
        }
        if (mode == ThemeMode.light) {
          step('the day-by-day table slides sideways');
          final side = find.byWidgetPredicate((w) => w is Scrollable && (w.axisDirection == AxisDirection.left || w.axisDirection == AxisDirection.right));
          await reveal(find.text('📅 يوم بيوم', skipOffstage: false));
          expect(side, findsWidgets);
          await t.drag(side.first, const Offset(400, 0), warnIfMissed: false);
          await wait(t, 900);
          await binding.takeScreenshot('cro-light-5-daily-slid');
        }
      }

      step('«✉️ ابعتلهم رسالة واتساب» on an alert → «رسالة للتجار»');
      // the first alert with stores to message (the list builds lazily: back to the top first, then down to it)
      for (var i = 0; i < 4; i++) {
        await t.drag(vlist.first, const Offset(0, 3000), warnIfMissed: false);
        await wait(t, 500);
      }
      bool isMsg(Widget w) => w.key is ValueKey<String> && (w.key as ValueKey<String>).value.startsWith('crMsg-');
      await reveal(find.byWidgetPredicate(isMsg, skipOffstage: false));
      // its own key from here on: scrolling builds other alerts' buttons above it
      final msgKey = find.byWidgetPredicate(isMsg, skipOffstage: false).evaluate().first.widget.key!;
      say('message button of: $msgKey');
      final msg = find.byKey(msgKey, skipOffstage: false);
      await reveal(msg);
      final label = textOf(find.descendant(of: msg, matching: find.byType(Text)).evaluate().first.widget);
      say('message button: $label');
      await t.tap(msg);
      await wait(t, 4000);
      expect(find.byType(MerchantsPhonesScreen), findsOneWidget, reason: 'the message screen opens');
      await binding.takeScreenshot('cro-dark-6-message');
      router.pop();
      await wait(t, 1500);

      step('«آخر ٧ يوم»');
      await ThemeChoice.I.set(ThemeMode.light);
      final seven = find.byKey(const ValueKey('crDays7'), skipOffstage: false);
      await reveal(seven, by: 1500);
      await t.drag(vlist.first, const Offset(0, 3000), warnIfMissed: false);
      await wait(t, 900);
      await t.tap(seven);
      await wait(t, 800);
      expect(await waitFor(withText('مقارنة بالـ ٧ يوم')), isTrue, reason: 'the 7 days loaded');
      await wait(t, 1000);
      await binding.takeScreenshot('cro-light-7-days7');
      say('after 7 days: ${has('🚨 التنبيهات') ? 'alerts shown' : 'no alerts header'}');
      await ThemeChoice.I.set(ThemeMode.system);
    } catch (e, st) {
      // ignore: avoid_print
      print('TEST FAILED at [$at]: $e\n$st');
      try {
        await binding.takeScreenshot('cro-FAIL');
      } catch (_) {}
      FlutterError.onError = orig;
      rethrow;
    }
    FlutterError.onError = orig;
    if (errors.isNotEmpty) {
      // ignore: avoid_print
      print('DRAWING ERRORS:\n${errors.toSet().join('\n')}');
    }
    expect(errors.toSet().toList(), isEmpty, reason: 'drawing errors on «من الإعلان للاشتراك»');
  });
}

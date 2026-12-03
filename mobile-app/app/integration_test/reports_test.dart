// «التقارير» of «متجري» (the user, 2026-12-03: the web's page with its parts, charts and more details): /m/reports, every part, light and
// dark. The owner's store has «متجري» orders over months (the reg2 bench: D:/sellystore-work/reg2/seed-report.mjs on store cyt9ta).
//   adb -s emulator-5560 reverse tcp:5940 tcp:5940
//   flutter drive -d emulator-5560 --driver=test_driver/integration_test.dart --target=integration_test/reports_test.dart --no-enable-impeller \
//     --dart-define=SB_BASE=http://localhost:5940 --dart-define=SB_OWNER=<owner email> --dart-define=SB_OWNER_PASS=<password>
// Pictures: build/shots/rp-*.png
import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/session.dart';
import 'package:sellybot/core/theme.dart';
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

  testWidgets('«التقارير»: the parts, the charts, the comparison', (t) async {
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    // ignore: avoid_print
    void say(String s) => print('SAY $s');
    await app.main();
    try {
      await wait(t, 4000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();
      bool shows(Pattern p) => find.byWidgetPredicate((w) => w is Text && ((w.data ?? w.textSpan?.toPlainText() ?? '').contains(p))).evaluate().isNotEmpty;
      bool has(Pattern p) => find.byWidgetPredicate((w) => w is Text && ((w.data ?? w.textSpan?.toPlainText() ?? '').contains(p)), skipOffstage: false).evaluate().isNotEmpty;
      final vlist = find.byWidgetPredicate((w) => w is Scrollable && w.axisDirection == AxisDirection.down);
      Future<void> reveal(Finder any, {double alignment = .1}) async {
        for (var i = 0; i < 25 && any.evaluate().isEmpty; i++) {
          await t.drag(vlist.last, const Offset(0, -500), warnIfMissed: false);
          await wait(t, 400);
        }
        final els = any.evaluate().toList();
        if (els.isEmpty) throw StateError('not on the screen after scrolling: $any');
        unawaited(Scrollable.ensureVisible(els.first, alignment: alignment));
        await wait(t, 900);
      }

      Future<void> toTop() async {
        for (var i = 0; i < 12; i++) {
          await t.drag(vlist.last, const Offset(0, 900), warnIfMissed: false);
          await t.pump(const Duration(milliseconds: 60));
        }
        await wait(t, 900);
      }

      Future<void> part(String k) async {
        await toTop();
        await reveal(find.byKey(ValueKey('rp-$k'), skipOffstage: false), alignment: .3);
        await t.tap(find.byKey(ValueKey('rp-$k')));
        await wait(t, 1200);
      }

      step('owner sign in');
      if (Session.I.state != SessionState.merchant) {
        await Session.I.login(owner, ownerPass);
        await wait(t, 4000);
      }
      expect(Session.I.state, SessionState.merchant);

      for (final mode in [ThemeMode.light, ThemeMode.dark]) {
        final tag = mode == ThemeMode.dark ? 'dark' : 'light';
        await ThemeChoice.I.set(mode);

        step('$tag: the summary');
        router.go('/m/reports');
        await wait(t, 6000);
        expect(shows('📊 التقارير'), true, reason: 'the period card');
        expect(shows('ومقارنة بـ'), true, reason: 'what it is compared with');
        expect(shows('بعت بـ'), true, reason: 'the one sentence');
        expect(has('متوسط الأوردر'), true, reason: 'the new tile');
        for (final p in ['الملخص', 'المنتجات', 'الأقسام', 'الزباين', 'المحافظات', 'جايين منين', 'أوقات البيع', 'رحلة الشراء', 'دوّروا على إيه']) {
          expect(has(p), true, reason: 'the part «$p»');
        }
        await binding.takeScreenshot('rp-$tag-1-top');
        await reveal(find.byKey(const ValueKey('rp-sum'), skipOffstage: false), alignment: .02);
        await binding.takeScreenshot('rp-$tag-2-tiles');
        await reveal(find.byKey(const ValueKey('rp-trend'), skipOffstage: false), alignment: .05);
        expect(has('المبيعات والأوردرات كل يوم'), true, reason: 'the trend');
        await binding.takeScreenshot('rp-$tag-3-trend');
        await reveal(find.byKey(const ValueKey('rp-state'), skipOffstage: false), alignment: .05);
        expect(has('دفعوا إزاي'), true, reason: 'how they paid');
        await binding.takeScreenshot('rp-$tag-4-state');

        step('$tag: the products');
        await part('prods');
        await reveal(find.byKey(const ValueKey('rp-top'), skipOffstage: false), alignment: .05);
        expect(has('بتتباع قليل'), true, reason: 'seen a lot, sold little');
        await binding.takeScreenshot('rp-$tag-5-prods');

        step('$tag: the customers');
        await part('custs');
        await reveal(find.byKey(const ValueKey('rp-custs'), skipOffstage: false), alignment: .05);
        expect(has('أحسن زباينك'), true, reason: 'the best customers');
        await binding.takeScreenshot('rp-$tag-6-custs');

        step('$tag: the hours');
        await part('time');
        await reveal(find.byKey(const ValueKey('rp-hours'), skipOffstage: false), alignment: .05);
        expect(has('أكتر وقت بييجي فيه أوردرات'), true, reason: 'the best time');
        await binding.takeScreenshot('rp-$tag-7-time');

        step('$tag: the buying journey');
        await part('fun');
        await reveal(find.byKey(const ValueKey('rp-fun'), skipOffstage: false), alignment: .05);
        expect(has('أكتر مكان بيقفوا فيه'), true, reason: 'where they stop');
        await binding.takeScreenshot('rp-$tag-8-fun');

        if (mode == ThemeMode.light) {
          step('the governorates and the sources');
          await part('govs');
          await binding.takeScreenshot('rp-light-9-govs');
          await part('srcs');
          await binding.takeScreenshot('rp-light-10-srcs');
          await part('find');
          await binding.takeScreenshot('rp-light-11-find');
        }
        await part('sum');
      }
      await ThemeChoice.I.set(ThemeMode.system);
      say('ALL GOOD');
    } catch (e) {
      say('FAILED at «$at»: $e');
      rethrow;
    }
  });
}

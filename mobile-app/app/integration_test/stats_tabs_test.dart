// «📊 التحليلات» as a dashboard (the user, 2026-12-03): the Shopify / EasyOrders screens' «📊 التحليلات» tab, its button to
// /m/stats?src=… (that source only), and /m/stats (every source, old links), light and dark. The owner has orders from more than one source and the plan's "statsplus" (the pstats bench).
//   adb reverse tcp:6280 tcp:6280
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/stats_tabs_test.dart --no-enable-impeller \
//     --dart-define=SB_BASE=http://localhost:6280 --dart-define=SB_OWNER=<owner email> --dart-define=SB_OWNER_PASS=<password>
// Pictures: build/shots/ps-*.png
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

  testWidgets('the analytics: Shopify / EasyOrders «📊 التحليلات» and /m/stats', (t) async {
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
      // the open tab's vertical list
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

      step('owner sign in');
      if (Session.I.state != SessionState.merchant) {
        await Session.I.login(owner, ownerPass);
        await wait(t, 4000);
      }
      expect(Session.I.state, SessionState.merchant);

      for (final mode in [ThemeMode.light, ThemeMode.dark]) {
        final tag = mode == ThemeMode.dark ? 'dark' : 'light';
        await ThemeChoice.I.set(mode);

        step('$tag: Shopify «📊 التحليلات» → its button');
        router.go('/m/shopify?tab=stats');
        await wait(t, 4000);
        expect(shows('افتح تحليلات Shopify'), true, reason: "the tab's button");
        await t.tap(find.textContaining('افتح تحليلات Shopify').first);
        await wait(t, 5000);
        expect(shows('📊 تحليلات Shopify'), true, reason: "the screen's own title");
        expect(shows('أرقام متجرك على Shopify بس'), true, reason: "the tab's line");
        expect(shows('صحة متجرك على Shopify'), true, reason: 'the health part, Shopify only');
        expect(find.byKey(const ValueKey('stats-hero')).evaluate().isNotEmpty, true, reason: 'the hero number');
        expect(shows('مبيعات الفترة على Shopify'), true, reason: 'the hero says Shopify');
        expect(shows('كل المصادر'), false, reason: 'no source chips on a store system tab');
        await binding.takeScreenshot('ps-$tag-1-shop-top');

        step('$tag: the goal and the trend');
        await reveal(find.byKey(const ValueKey('stats-goal'), skipOffstage: false), alignment: .05);
        await binding.takeScreenshot('ps-$tag-2-shop-goal-trend');
        // hold a finger on the last sales column: its tooltip
        final trend = find.byKey(const ValueKey('stats-trend'));
        if (trend.evaluate().isNotEmpty) {
          final r = t.getRect(trend);
          final g = await t.startGesture(Offset(r.left + 60, r.top + 150));
          await wait(t, 700);
          await binding.takeScreenshot('ps-$tag-3-shop-tip');
          await g.up();
          await wait(t, 500);
        }

        step('$tag: the tiles');
        await reveal(find.byKey(const ValueKey('stats-calc'), skipOffstage: false), alignment: .8);
        await binding.takeScreenshot('ps-$tag-4-shop-tiles');

        step('$tag: the products ring and their sales over time');
        await reveal(find.byKey(const ValueKey('stats-ring'), skipOffstage: false), alignment: .05);
        expect(has('القطع اللي اتباعت حسب المنتج'), true, reason: 'the ring');
        await binding.takeScreenshot('ps-$tag-5-shop-ring');
        await reveal(find.byKey(const ValueKey('stats-mix'), skipOffstage: false), alignment: .05);
        await binding.takeScreenshot('ps-$tag-6-shop-mix');
        await reveal(find.byKey(const ValueKey('stats-state'), skipOffstage: false), alignment: .05);
        await binding.takeScreenshot('ps-$tag-7-shop-state');
        await reveal(find.byKey(const ValueKey('stats-months'), skipOffstage: false), alignment: .05);
        await binding.takeScreenshot('ps-$tag-8-shop-months');

        if (mode == ThemeMode.light) {
          step('the period: «آخر ٣ شهور» → by week');
          await toTop();
          await t.tap(find.byKey(const ValueKey('stats-period')));
          await wait(t, 1200);
          expect(shows('📅 الفترة'), true, reason: 'the period sheet');
          await binding.takeScreenshot('ps-light-9-period-sheet');
          await t.tap(find.text('آخر ٣ شهور').last);
          await wait(t, 3500);
          expect(shows('بالـأسبوع'), true, reason: 'by day / week / month');
          await binding.takeScreenshot('ps-light-10-3m');
          await t.tap(find.text('بالـشهر').first);
          await wait(t, 3000);
          await binding.takeScreenshot('ps-light-11-3m-month');
        }

        step('$tag: /m/stats, every source');
        router.go('/m/stats');
        await wait(t, 5000);
        expect(shows('كل المصادر'), true, reason: 'the source chips');
        expect(shows('صحة متجرك'), true, reason: 'the health part');
        await binding.takeScreenshot('ps-$tag-12-all-top');
        await reveal(find.byKey(const ValueKey('stats-trend'), skipOffstage: false), alignment: .05);
        await binding.takeScreenshot('ps-$tag-13-all-trend');

        step('$tag: EasyOrders «📊 التحليلات» → its button');
        router.go('/m/easyorders?tab=stats');
        await wait(t, 4000);
        await t.tap(find.textContaining('افتح تحليلات EasyOrders').first);
        await wait(t, 5000);
        expect(shows('أرقام متجرك على EasyOrders بس'), true, reason: "EasyOrders only");
        expect(shows('مبيعات الفترة على EasyOrders'), true, reason: 'the hero says EasyOrders');
        await binding.takeScreenshot('ps-$tag-14-eo-top');
      }
      await ThemeChoice.I.set(ThemeMode.system);
      say('ALL GOOD');
    } catch (e) {
      say('FAILED at «$at»: $e');
      rethrow;
    }
  });
}

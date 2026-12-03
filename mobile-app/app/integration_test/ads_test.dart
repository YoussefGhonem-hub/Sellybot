// «قياس الإعلانات» on its own screen (the user, 2026-12-03: «مش لاقي كارت «قياس الإعلانات»»): /m/shop-ads from the «متجري» menu,
// the pixels saved, «القياس من السيرفر» for Meta and TikTok, the catalogue links, «الإعلانات جابت كام» with «التقرير كله» → «جايين منين».
// The owner's store has «متجري» orders over months (the reg2 bench: D:/sellystore-work/reg2/seed-report.mjs on store cyt9ta).
//   adb -s emulator-5562 reverse tcp:5940 tcp:5940
//   flutter drive -d emulator-5562 --driver=test_driver/integration_test.dart --target=integration_test/ads_test.dart --no-enable-impeller \
//     --dart-define=SB_BASE=http://localhost:5940 --dart-define=SB_OWNER=<owner email> --dart-define=SB_OWNER_PASS=<password>
// Pictures: build/shots/ads-*.png
import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/session.dart';
import 'package:sellybot/main.dart' as app;
import 'package:sellybot/merchant/shop/common.dart';
import 'package:sellybot/router.dart';
import 'package:sellybot/ui/kit.dart';

const owner = String.fromEnvironment('SB_OWNER');
const ownerPass = String.fromEnvironment('SB_OWNER_PASS');

void main() {
  final binding = IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  Future<void> wait(WidgetTester t, [int ms = 2500]) async {
    for (var i = 0; i < ms ~/ 100; i++) {
      await t.pump(const Duration(milliseconds: 100));
    }
  }

  testWidgets('«قياس الإعلانات»: its own screen', (t) async {
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    await app.main();
    try {
      await wait(t, 4000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();
      // Text, and SelectableText (CopyLine: the catalogue links)
      Finder txt(Pattern p) => find.byWidgetPredicate((w) => (w is Text && (w.data ?? w.textSpan?.toPlainText() ?? '').contains(p)) || (w is SelectableText && (w.data ?? '').contains(p)), skipOffstage: false);
      bool shows(Pattern p) => find.byWidgetPredicate((w) => w is Text && ((w.data ?? w.textSpan?.toPlainText() ?? '').contains(p))).evaluate().isNotEmpty;
      final vlist = find.byWidgetPredicate((w) => w is Scrollable && w.axisDirection == AxisDirection.down);
      Future<void> reveal(Finder any) async {
        for (var i = 0; i < 25 && any.evaluate().isEmpty; i++) {
          await t.drag(vlist.last, const Offset(0, -500), warnIfMissed: false);
          await wait(t, 400);
        }
        final els = any.evaluate().toList();
        if (els.isEmpty) throw StateError('not on the screen after scrolling: $any');
        unawaited(Scrollable.ensureVisible(els.first, alignment: .2));
        await wait(t, 900);
      }

      step('owner sign in');
      if (Session.I.state != SessionState.merchant) {
        await Session.I.login(owner, ownerPass);
        await wait(t, 5000);
      }
      expect(Session.I.state, SessionState.merchant);

      step('«متجري» has «قياس الإعلانات» in «الإعدادات»');
      router.go('/m/shop-home');
      await wait(t, 6000);
      await reveal(txt('قياس الإعلانات'));
      expect(shows('قياس الإعلانات'), true);
      await binding.takeScreenshot('ads-0-menu');
      await t.tap(txt('قياس الإعلانات').first);
      await wait(t, 6000);

      step('the screen: the pixels first');
      expect(shows('Meta Pixel'), true, reason: 'the pixels card');
      expect(txt('TikTok Pixel').evaluate().isNotEmpty && txt('Snapchat Pixel').evaluate().isNotEmpty && txt('Google Analytics').evaluate().isNotEmpty, true);
      await binding.takeScreenshot('ads-1-top');

      step('save a Meta Pixel');
      final old = ShopState.I.settings.m('pixel').s('meta');
      final meta = find.widgetWithText(TextField, 'Meta Pixel');
      await t.enterText(meta, '123456789012345');
      await wait(t, 800);
      expect(find.text('احفظ'), findsWidgets, reason: 'the save button shows');
      await t.tap(find.text('احفظ').last);
      await wait(t, 4000);
      expect(ShopState.I.settings.m('pixel').s('meta'), '123456789012345');

      step('«القياس من السيرفر» shows the pixel');
      await reveal(txt('القياس من السيرفر'));
      await wait(t, 1500);
      expect(txt('الـ Pixel: 123456789012345').evaluate().isNotEmpty, true);
      expect(txt('ابعت من السيرفر لـ TikTok').evaluate().isNotEmpty, true);
      await binding.takeScreenshot('ads-2-server');

      step('the catalogue and what the ads brought');
      await reveal(txt('/feed/facebook.csv'));
      expect(txt('/feed/google.xml').evaluate().isNotEmpty, true);
      await reveal(txt('الإعلانات جابت كام'));
      await wait(t, 1500);
      await reveal(txt('كل الأوردرات'));
      expect(txt('أوردرات من السوشيال والإعلانات').evaluate().isNotEmpty, true);
      expect(txt(' أوردر · ').evaluate().isNotEmpty, true, reason: 'the sources rows');
      await binding.takeScreenshot('ads-3-got');

      step('«التقرير كله» opens «التقارير» on «جايين منين»');
      await t.tap(find.text('التقرير كله'));
      await wait(t, 6000);
      expect(shows('الأوردرات جاية منين'), true);
      await binding.takeScreenshot('ads-4-report');

      step('put the pixel back');
      await shopPost('settings', {
        'settings': {
          'pixel': {'meta': old},
        },
      });
      // ignore: avoid_print
      print('SAY ALL GOOD');
    } catch (e) {
      // ignore: avoid_print
      print('SAY FAILED at «$at»: $e');
      rethrow;
    }
  });
}

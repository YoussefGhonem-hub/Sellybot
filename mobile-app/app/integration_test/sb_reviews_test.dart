// «⭐ آراء التجار» (2026-12-02, SellyReviews.cs): an owner rates Sellybot from «المزيد» → «⭐ قيّم Sellybot» (/m/rate), and the admin
// publishes it from «المزيد» → «⭐ آراء التجار» (/merchants/reviews), whose «✉️ ابعت للتجار رسالة التقييم» opens «أرقام التجار» with the
// ready message. Two runs, because switching from the owner to the admin inside one run drops the driver (workmanager's second engine):
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/sb_reviews_test.dart --no-enable-impeller \
//     --dart-define=SB_BASE=http://localhost:5980 --dart-define=SB_ONLY=owner --dart-define=SB_OWNER=<owner email> --dart-define=SB_OWNER_PASS=<password>
//   ... --dart-define=SB_ONLY=admin --dart-define=SB_PASS=<admin password>
// The owner run first: it leaves a review waiting, and the admin run publishes it.
import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/session.dart';
import 'package:sellybot/main.dart' as app;
import 'package:sellybot/router.dart';

const only = String.fromEnvironment('SB_ONLY', defaultValue: 'owner');
const pass = String.fromEnvironment('SB_PASS');
const owner = String.fromEnvironment('SB_OWNER');
const ownerPass = String.fromEnvironment('SB_OWNER_PASS');

void main() {
  final binding = IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  Future<void> wait(WidgetTester t, [int ms = 2500]) async {
    for (var i = 0; i < ms ~/ 100; i++) {
      await t.pump(const Duration(milliseconds: 100));
    }
  }

  testWidgets('«⭐ آراء التجار»: $only', (t) async {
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
      bool has(Pattern p) => find.byWidgetPredicate((w) => w is Text && ((w.data ?? w.textSpan?.toPlainText() ?? '').contains(p)), skipOffstage: false).evaluate().isNotEmpty;
      final vlist = find.byWidgetPredicate((w) => w is Scrollable && w.axisDirection == AxisDirection.down);
      // plain drags + ensureVisible: the app animates, so it never settles
      Future<void> reveal(Finder f) async {
        for (var i = 0; i < 20 && f.hitTestable().evaluate().isEmpty; i++) {
          if (f.evaluate().isNotEmpty) {
            unawaited(Scrollable.ensureVisible(f.evaluate().first, alignment: .4));
            await wait(t, 900);
            if (f.hitTestable().evaluate().isNotEmpty) break;
          }
          await t.drag(vlist.first, const Offset(0, -320), warnIfMissed: false);
          await wait(t, 500);
        }
        if (f.evaluate().isEmpty) throw StateError('not on the screen after scrolling: $f');
      }

      if (only == 'owner') {
        step('owner sign in');
        if (Session.I.state != SessionState.merchant) {
          await Session.I.login(owner, ownerPass);
          await wait(t, 4000);
        }
        expect(Session.I.state, SessionState.merchant);

        step('«المزيد» has «⭐ قيّم Sellybot»');
        router.go('/m/more');
        await wait(t, 2000);
        final item = find.text('قيّم Sellybot');
        await reveal(item);
        await t.tap(item);
        await wait(t, 4000);
        expect(router.state.uri.path, '/m/rate');

        // a review from an earlier run: back to the form through «✏️ عدّل تقييمك»
        if (has('✏️ عدّل تقييمك')) {
          step('edit the earlier review');
          await t.tap(find.text('✏️ عدّل تقييمك'));
          await wait(t, 800);
        }

        step('no stars: the app says so');
        expect(has('دوس على النجوم') || has('من ٥ ·'), true, reason: texts());
        await binding.takeScreenshot('rate-0-form');

        step('5 stars, a comment, no name');
        final stars = find.byWidgetPredicate((w) => w is Text && w.data == '★' && (w.style?.fontSize ?? 0) >= 40);
        expect(stars, findsNWidgets(5));
        await t.tap(stars.at(4));
        await wait(t, 500);
        expect(has('٥ من ٥ · ممتاز'), true, reason: texts());
        await t.enterText(find.byType(TextField).first, 'المساعد بيرد على زباين متجري بالليل وأنا نايم، تجربة حلوة جدًا');
        await wait(t, 500);
        final anon = find.byType(SwitchListTile);
        await reveal(anon);
        if (!(t.widget(anon) as SwitchListTile).value) await t.tap(anon);
        await wait(t, 600);
        expect(has('تاجر على Sellybot'), true, reason: 'the preview shows the hidden name: ${texts()}');
        await binding.takeScreenshot('rate-1-filled');

        step('send');
        final send = find.byWidgetPredicate((w) => w is Text && (w.data == 'ابعت تقييمك' || w.data == 'احفظ التعديل'));
        await reveal(send);
        await t.tap(send);
        await wait(t, 4000);
        expect(has('⏳ مستني موافقة Sellybot'), true, reason: texts());
        expect(has('✏️ عدّل تقييمك'), true);
        await binding.takeScreenshot('rate-2-waiting');
      } else {
        step('admin sign in');
        if (Session.I.state != SessionState.admin) {
          await Session.I.login('admin', pass);
          await wait(t, 4000);
        }
        expect(Session.I.state, SessionState.admin);

        step('«المزيد» → «⭐ آراء التجار»');
        router.go('/more');
        await wait(t, 2000);
        await t.tap(find.text('آراء التجار'));
        await wait(t, 5000);
        expect(router.state.uri.path, '/merchants/reviews');
        expect(has('مستنية موافقتك'), true, reason: texts());
        await binding.takeScreenshot('reviews-0-waiting');

        step('publish the first waiting one');
        final pub = find.text('✅ انشر');
        if (pub.evaluate().isEmpty) {
          say('nothing waiting (run the owner part first)');
        } else {
          await reveal(pub);
          await t.tap(pub.first);
          await wait(t, 3000);
          // exactly «منشورة» (the tile / chip that filters), not «المتوسط (المنشورة)» which only shows the average
          await t.tap(find.text('منشورة').first);
          await wait(t, 4000);
          expect(has('✅ منشور'), true, reason: texts());
          await binding.takeScreenshot('reviews-1-published');
        }

        step('«✉️ ابعت للتجار رسالة التقييم»');
        router.pop();
        await wait(t, 800);
        router.push('/merchants/reviews');
        await wait(t, 5000);
        await t.tap(find.text('ابعت للتجار رسالة التقييم'));
        await wait(t, 5000);
        expect(router.state.uri.path, '/merchants/phones');
        final box = find.byWidgetPredicate((w) => w is TextField && (w.controller?.text ?? '').contains('{لينك التقييم}'));
        expect(box, findsOneWidget, reason: 'the ready message is in the box');
        await binding.takeScreenshot('reviews-2-phones');
      }
      say('ALL GOOD');
    } catch (e) {
      say('FAILED at «$at»: $e');
      rethrow;
    }
  });
}

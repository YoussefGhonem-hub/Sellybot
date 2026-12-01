// What the web got on 2026-11-30 / 12-01, in the app: the admin's «📱 أرقام التجار» (10 a page + the services icons), «📈 نشاط
// التجار» («📡 مين مستخدم إيه»), «المتاجر المؤجرة» (tabs, «🔒 اقفل» / «🔓 افتحه تاني» on every store), the stores waiting for review
// on «طلبات الاشتراك», the «رقم موبايل مش رقم مرجعي» warning, «📱 ابعتله من رقم Sellybot» on a store; then the owner's 🎬 on
// «الرئيسية», «المساعد», «زبايني», «ابعت عرض» (and not on «فكّر معانا»). Same driver as the others (build/shots):
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/parity_test.dart \
//     --dart-define=SB_BASE=http://localhost:6240 --dart-define=SB_PASS=<admin password> \
//     --dart-define=SB_MUSER=<owner email> --dart-define=SB_MPASS=<owner password> --dart-define=SB_STORE=<a store id with a phone> \
//     --dart-define=SB_REQ=<a pending request id whose refNo is a mobile number>
import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/live.dart';
import 'package:sellybot/core/session.dart';
import 'package:sellybot/features/merchants/common.dart';
import 'package:sellybot/main.dart' as app;
import 'package:sellybot/router.dart';

const pass = String.fromEnvironment('SB_PASS');
const muser = String.fromEnvironment('SB_MUSER');
const mpass = String.fromEnvironment('SB_MPASS');
const store = String.fromEnvironment('SB_STORE');
const req = String.fromEnvironment('SB_REQ');

/// owner = the owner's part alone (signing in as the owner after the admin starts the background check, a second engine the driver loses)
const only = String.fromEnvironment('SB_ONLY');

void main() {
  final binding = IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  Future<void> wait(WidgetTester t, [int ms = 2500]) async {
    for (var i = 0; i < ms ~/ 100; i++) {
      await t.pump(const Duration(milliseconds: 100));
    }
  }

  testWidgets('the web changes of 30 Nov / 1 Dec, in the app', (t) async {
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    // ignore: avoid_print
    void say(String s) => print('SAY $s');
    await app.main();
    try {
      await wait(t, 4000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();

      Future<void> signIn(String u, String p) async {
        if (Session.I.signedIn) {
          await Session.I.logout();
          await wait(t, 2000);
        }
        await t.enterText(find.byType(TextField).at(0), u);
        await t.enterText(find.byType(TextField).at(1), p);
        await t.tap(find.text('ادخل').last);
        await wait(t, 6000);
      }

      Future<void> open(String route, [int ms = 3500]) async {
        router.go(Session.I.isMerchant ? '/m/home' : '/home');
        await wait(t, 600);
        router.push(route);
        await wait(t, ms);
      }

      bool hasText(Pattern p) => find
          .byWidgetPredicate((w) {
            if (w is Text) return (w.data ?? w.textSpan?.toPlainText() ?? '').contains(p);
            if (w is RichText) return w.text.toPlainText().contains(p);
            return false;
          })
          .evaluate()
          .isNotEmpty;

      // ---------------- the admin ----------------
      if (only != 'owner') {
        step('admin sign in');
        if (Session.I.state != SessionState.admin) await signIn('admin', pass);
        expect(Session.I.state, SessionState.admin);

        // the page's vertical list
        final vlist = find.byWidgetPredicate((w) => w is Scrollable && w.axisDirection == AxisDirection.down);
        // brings [f] (built, or built after scrolling down a bit) to the middle of the screen, with plain pumps (no settling:
        // the app has animations that never stop)
        // [any] is a finder made with skipOffstage: false (built but maybe off screen)
        Future<void> reveal(Finder any, {double by = -400}) async {
          for (var i = 0; i < 15 && any.evaluate().isEmpty; i++) {
            await t.drag(vlist.first, Offset(0, by), warnIfMissed: false);
            await wait(t, 500);
          }
          final els = any.evaluate().toList();
          if (els.isEmpty) throw StateError('not on the screen after scrolling: $any');
          unawaited(Scrollable.ensureVisible(els.first, alignment: .5));
          await wait(t, 900);
        }

        String textsIn(Finder f) => find
            .descendant(of: f, matching: find.byType(Text, skipOffstage: false), skipOffstage: false)
            .evaluate()
            .map((e) => (e.widget as Text).data ?? '')
            .where((x) => x.contains('من'))
            .join();

        step('«أرقام التجار»: 10 a page');
        await open('/merchants/phones', 5000);
        final pager = find.byKey(const ValueKey('mpPager'), skipOffstage: false);
        await reveal(pager);
        final rangeText = textsIn(pager);
        say('pager page 1: $rangeText');
        expect(rangeText, startsWith('١–١٠ من '));
        await binding.takeScreenshot('parity-phones-1');
        await t.tap(find.descendant(of: pager, matching: find.text('٢')));
        await wait(t, 1500);
        final range2 = textsIn(pager);
        say('pager page 2: $range2');
        expect(range2, startsWith('١١–'));
        // the rows of page 2, with their icons, and what each icon says on a tap
        final icons = find.byType(ServiceIcons, skipOffstage: false);
        expect(icons, findsWidgets);
        final tips = find
            .descendant(of: icons, matching: find.byType(Tooltip, skipOffstage: false), skipOffstage: false)
            .evaluate()
            .map((e) => (e.widget as Tooltip).message ?? '')
            .toSet();
        say('icons on page 2: ${tips.join(' | ')}');
        await reveal(icons);
        await binding.takeScreenshot('parity-phones-2');

        step('«نشاط التجار»: «📡 مين مستخدم إيه»');
        await open('/merchants/activity', 5000);
        expect(hasText('📡 مين مستخدم إيه'), isTrue);
        await t.tap(find.text('💬 رابطين واتساب'));
        await wait(t, 800);
        expect(hasText('القايمة تحت بقت فيهم بس'), isTrue);
        await binding.takeScreenshot('parity-activity');

        step('«طلبات الاشتراك»: the stores waiting for review + the warning');
        router.go('/inbox?tab=requests');
        await wait(t, 5000);
        say('badges: requests ${Badges.I.n('requests')} (shopRev ${Badges.I.value['shopRev']}), shops ${Badges.I.n('shops')}');
        expect(hasText('🏪 متاجر مستنية مراجعتك'), isTrue);
        expect(hasText('ده رقم موبايل مش رقم مرجعي'), isTrue);
        expect(Badges.I.value['shopRev'], isNotNull, reason: 'the server sends shopRev');
        await binding.takeScreenshot('parity-requests');
        if (req.isNotEmpty) {
          await open('/requests/$req', 4500);
          expect(hasText('ده رقم التحويل بتاعنا'), isTrue);
          await binding.takeScreenshot('parity-request-one');
        }

        if (store.isNotEmpty) {
          step('a store: «📱 ابعتله من رقم Sellybot»');
          await open('/stores/$store', 5000);
          await binding.takeScreenshot('parity-store-head');
          await t.tap(find.text('📱 ابعتله من رقم Sellybot'));
          await wait(t, 1200);
          await t.enterText(find.byType(TextField).last, 'أهلًا يا {المتجر} 👋 رسالة تجربة من التطبيق');
          await wait(t, 300);
          await binding.takeScreenshot('parity-store-wa-ask');
          await t.tap(find.text('ابعت'));
          await wait(t, 1300); // the toast stays 2.6 s
          final ok = hasText('الرسالة اتبعتت على الواتساب ✅'), bad = hasText('الرسالة ماتبعتتش');
          say(
            'store-wa: ${ok
                ? 'sent'
                : bad
                ? 'refused'
                : 'nothing shown'}',
          );
          await binding.takeScreenshot('parity-store-wa-done');
          expect(ok || bad, isTrue);
        }

        step('«المتاجر المؤجرة»: tabs + close / reopen');
        await open('/shops', 5000);
        expect(find.text('🏪 المتاجر'), findsOneWidget);
        expect(find.text('🔒 اقفل'), findsWidgets);
        await binding.takeScreenshot('parity-shops-list');
        await t.tap(find.text('🚩 البلاغات والمشاكل'));
        await wait(t, 1500);
        await binding.takeScreenshot('parity-shops-issues');
        await t.tap(find.text('🏪 المتاجر'));
        await wait(t, 1200);
        await reveal(find.text('🔒 اقفل', skipOffstage: false));
        await t.tap(find.text('🔒 اقفل').first);
        await wait(t, 1200);
        await t.enterText(find.byType(TextField).last, 'تجربة من التطبيق');
        await wait(t, 300);
        await binding.takeScreenshot('parity-shops-close-ask');
        await t.tap(find.text('🔒 اقفل المتجر'));
        await wait(t, 2500);
        // the toast says it's closed (and, with no WhatsApp for that owner here, that the message won't reach him)
        final closedToast = hasText('اتقفل');
        say(
          'after close: toast ${closedToast ? 'shown' : 'missing'}, «افتحه تاني» ${find.text('🔓 افتحه تاني', skipOffstage: false).evaluate().length}',
        );
        expect(closedToast, isTrue);
        await binding.takeScreenshot('parity-shops-closed');
        await wait(t, 3000);
        await reveal(find.text('🔓 افتحه تاني', skipOffstage: false));
        await t.tap(find.text('🔓 افتحه تاني').first);
        await wait(t, 1200);
        await t.tap(find.text('افتحه'));
        await wait(t, 2500);
        expect(hasText('اتفتح تاني'), isTrue);
      }

      // ---------------- the owner: 🎬 on the pages that got a reel ----------------
      if (muser.isNotEmpty) {
        step('owner sign in');
        if (!Session.I.isMerchant) await signIn(muser, mpass);
        expect(Session.I.isMerchant, isTrue);
        final film = find.text('🎬');
        for (final (route, has) in [
          ('/m/assistant', true),
          ('/m/crm', true),
          ('/m/offers', true),
          ('/m/council', false),
          ('/m/plan', false),
        ]) {
          step('🎬 on $route: $has');
          await open(route, 3000);
          say('🎬 on $route: ${film.evaluate().isNotEmpty}');
          expect(film.evaluate().isNotEmpty, has, reason: '🎬 on $route');
        }
        step('🎬 on «الرئيسية»');
        router.go('/m/home');
        await wait(t, 3000);
        expect(film, findsWidgets);
        await binding.takeScreenshot('parity-owner-home');
        step('🎬 on the second tab');
        router.go('/m/chats');
        await wait(t, 3000);
        say('🎬 on /m/chats: ${film.evaluate().isNotEmpty}');
        expect(film, findsWidgets);
      }
    } catch (e, st) {
      // ignore: avoid_print
      print('TEST FAILED at [$at]: $e\n$st');
      try {
        await binding.takeScreenshot('parity-FAIL');
      } catch (_) {}
      rethrow;
    }
  });
}

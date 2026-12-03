// Shopify / EasyOrders / WooCommerce in tabs, «ضيفه لمتجرك» → «🌐 موقع تاني», and «ℹ️ معلومات» as the last tab with the messages, the shipping companies and «طلبي فين؟»
// (the user, 2026-12-03): accordions (the first open, «↕️ افتح الكل») and WhatsApp previews. The owner has Shopify fully linked and EasyOrders
// not linked (set on the test site's database before the run). Owner only:
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/store_tabs_test.dart --no-enable-impeller \
//     --dart-define=SB_BASE=http://localhost:6250 --dart-define=SB_OWNER=<owner email> --dart-define=SB_OWNER_PASS=<password>
import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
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

  testWidgets('the store pages in tabs and «موقع تاني»', (t) async {
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    // ignore: avoid_print
    void say(String s) => print('SAY $s');
    await app.main();
    try {
      await wait(t, 4000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();
      bool has(Pattern p) => find.byWidgetPredicate((w) => w is Text && ((w.data ?? w.textSpan?.toPlainText() ?? '').contains(p)), skipOffstage: false).evaluate().isNotEmpty;
      bool shows(Pattern p) => find.byWidgetPredicate((w) => w is Text && ((w.data ?? w.textSpan?.toPlainText() ?? '').contains(p))).evaluate().isNotEmpty;
      Future<void> tab(String label) async {
        final f = find.descendant(of: find.byType(TabBar), matching: find.textContaining(label)).first;
        await t.ensureVisible(f);   // 6 tabs scroll sideways on a phone
        await wait(t, 600);
        expect(t.getRect(f).right <= t.view.physicalSize.width / t.view.devicePixelRatio && t.getRect(f).left >= 0, true, reason: '«$label» fits on the screen');
        await t.tap(f);
        await wait(t, 1800);
      }
      // the tabs' keys, in order (each tab is keyed pf-tab-<key>)
      List<String> tabKeys() => t.widget<TabBar>(find.byType(TabBar)).tabs.map((w) => (w.key! as ValueKey<String>).value.replaceFirst('pf-tab-', '')).toList();
      // the open tab's list scrolls down to [text] (the list builds lazily, so a far card isn't there before); drags, not
      // scrollUntilVisible (the app animates forever: parity_test.dart's reveal)
      Future<void> scrollTo(String text) async {
        final list = find.byWidgetPredicate((w) => w is Scrollable && w.axisDirection == AxisDirection.down).hitTestable();
        final want = find.textContaining(text, skipOffstage: false);
        for (var i = 0; i < 25 && want.evaluate().isEmpty; i++) {
          await t.drag(list.first, const Offset(0, -400), warnIfMissed: false);
          await wait(t, 400);
        }
        final els = want.evaluate().toList();
        if (els.isEmpty) throw StateError('not on the screen after scrolling: $text');
        unawaited(Scrollable.ensureVisible(els.first, alignment: .15));
        await wait(t, 900);
      }

      step('owner sign in');
      if (Session.I.state != SessionState.merchant) {
        await Session.I.login(owner, ownerPass);
        await wait(t, 4000);
      }
      expect(Session.I.state, SessionState.merchant);

      step('«المزيد»: «موقع تاني» under «ربط بحساباتك», no «ضيفه لمتجرك»');
      router.go('/m/more');
      await wait(t, 2500);
      expect(has('موقع تاني'), true, reason: 'the new item');
      expect(has('ضيفه لمتجرك'), false, reason: 'the old page');
      await binding.takeScreenshot('st-0-more');

      step('«🌐 موقع تاني»: the chat on any site, and the chat link');
      router.go('/m/install');
      await wait(t, 3500);
      expect(has('موقع تاني') && has('الشات على موقعك') && has('لينك الشات'), true, reason: 'title + two tabs');
      expect(shows('1. الكود بتاعك') && has('2. حطه في موقعك') && has('3. دومينات متجرك'), true, reason: 'code, steps, domains');
      expect(has('Shopify ← 💬 الشات'), true, reason: 'Shopify stores sent to their own screen');
      await binding.takeScreenshot('st-1-site');
      await tab('لينك الشات');
      expect(shows('لينك الشات: من غير موقع خالص'), true, reason: 'the link tab');
      expect(shows('1. الكود بتاعك'), false, reason: 'no code on the link tab');
      await binding.takeScreenshot('st-2-site-link');

      step('Shopify ?tab=chat: its steps');
      router.go('/m/shopify?tab=chat');
      await wait(t, 4000);
      expect(tabKeys().join(','), matches(RegExp(r'^link,chat,orders,(stats,)?(ship,)?info$')), reason: 'the tabs, «معلومات» last');
      expect(find.descendant(of: find.byType(TabBar), matching: find.byType(Icon)).evaluate().length, tabKeys().length, reason: 'a line icon on every tab (no emoji)');
      expect(find.descendant(of: find.byType(TabBar), matching: find.textContaining(RegExp(r'[🔗ℹ💬📲📊🚚]'))).evaluate().isEmpty, true, reason: 'no emoji in the tab names');
      expect(shows('2. حطه في Shopify'), true, reason: "Shopify's steps open");
      await binding.takeScreenshot('st-3-shop-chat');

      step('Shopify orders tab: the full link switches');
      await tab('الطلبات');
      expect(shows('📲 تأكيد الطلبات على واتساب'), true, reason: 'the switches are here');
      await binding.takeScreenshot('st-4-shop-orders');
      await tab('الربط');
      expect(shows('اربط متجرك على Shopify') && has('ربط كامل'), true, reason: 'the link tab: the state');
      expect(shows('📲 تأكيد الطلبات على واتساب'), false, reason: 'no switches on the link tab');
      expect(shows('ليه الربط الكامل أحسن') || shows('الداتا اللي اتسحبت من Shopify'), false, reason: 'the link tab holds the linking only');
      await binding.takeScreenshot('st-5-shop-link');

      step('Shopify «ℹ️ الربط بيعمل إيه؟ ←» → «ℹ️ معلومات»');
      await t.tap(find.text('ℹ️ الربط بيعمل إيه؟ ←').first);
      await wait(t, 1800);
      expect(shows('الربط بيعمل إيه؟') && shows('ملفاتك'), true, reason: 'what the link does + which wins (the first card open)');
      expect(has('ليه الربط الكامل أحسن من السريع؟') && !has('فاضل 3 قطع'), true, reason: 'the other cards closed');
      await t.tap(find.text('↕️ افتح الكل').first);
      await wait(t, 1200);
      expect(has('فاضل 3 قطع') && has('⬆️ اقفل الكل'), true, reason: '«افتح الكل» opens every card');
      expect(shows('اربط متجرك على Shopify'), false, reason: 'no link card on «معلومات»');
      expect(tabKeys().last, 'info', reason: '«معلومات» is the last tab');
      await binding.takeScreenshot('st-5b-shop-info');

      step('Shopify «معلومات»: the messages, the shipping companies, «طلبي فين؟»');
      await scrollTo('الرسايل بتمشي إزاي؟');
      expect(shows('الزبون طلب') && shows('للزبون'), true, reason: 'the order\'s way, who gets each message');
      await t.tap(find.textContaining('ده اللي بيوصل لزبونك على الواتساب').first);
      await wait(t, 1200);
      expect(has('من فضلك أكّد طلبك'), true, reason: 'the WhatsApp preview opens');
      await binding.takeScreenshot('st-5c-shop-msgs');
      await scrollTo('شركة الشحن كبّرت حجم الشحنة');
      expect(has('إنت شحنته «Small»، وبوسطة سجّلته «Large»'), true, reason: 'the size message as it goes');
      await binding.takeScreenshot('st-5d-shop-msgs2');
      await scrollTo('شركات الشحن: بتستفيد إيه؟');
      await binding.takeScreenshot('st-5e-shop-ship');
      await scrollTo('«طلبي فين؟»: الزبون يعرف لوحده');
      expect(has('وشركة الشحن ولينك التتبع'), true, reason: 'Shopify gives the carrier and the tracking link');
      await binding.takeScreenshot('st-5f-shop-track');
      await t.tap(find.text('📲 الطلبات والواتساب ←').hitTestable().first);
      await wait(t, 1800);
      expect(shows('📲 تأكيد الطلبات على واتساب'), true, reason: 'the link inside «معلومات» opens «📲 الطلبات»');

      step('EasyOrders ?tab=orders, not linked: «اربط متجرك الأول»');
      router.go('/m/easyorders?tab=orders');
      await wait(t, 4000);
      expect(shows('اربط متجرك الأول'), true, reason: 'the need card');
      await binding.takeScreenshot('st-6-eo-need');
      await t.tap(find.text('🔗 روح للربط ←').first);
      await wait(t, 1800);
      expect(shows('اربط متجرك على EasyOrders'), true, reason: '«روح للربط» opens the link tab');
      expect(shows('هتاخد إيه من EasyOrders') || shows('الربط محتاج حاجتين'), false, reason: 'the link tab holds the linking only');
      await binding.takeScreenshot('st-7-eo-link');

      step('EasyOrders «ℹ️ معلومات»: the key + webhook and the comparison');
      await tab('معلومات');
      expect(shows('الربط محتاج حاجتين: API Key و Webhook'), true, reason: 'what the link needs');
      await t.tap(find.text('↕️ افتح الكل').first);
      await wait(t, 1200);
      await binding.takeScreenshot('st-8-eo-info');
      await scrollTo('الرسايل بتمشي إزاي؟');
      await scrollTo('الأوردر خرج للتوصيل');
      expect(has('«In delivery»'), true, reason: 'EasyOrders\' delivery-day words');
      await binding.takeScreenshot('st-8b-eo-msgs');
      await scrollTo('«طلبي فين؟»: الزبون يعرف لوحده');
      expect(has('مابتدّيناش اسم شركة الشحن ولا رقم التتبع'), true, reason: 'EasyOrders gives no carrier name');
      await scrollTo('ليه EasyOrders أقل؟');
      expect(has('هتاخد إيه من EasyOrders، وإيه اللي في Shopify بس؟'), true, reason: 'the comparison, open');
      await binding.takeScreenshot('st-8c-eo-cmp');

      step('WooCommerce: its tabs, the one-store rule (Shopify is linked), «ℹ️ معلومات»');
      router.go('/m/woocommerce');
      await wait(t, 4000);
      if (has('باقتك مافيهاش ربط WooCommerce')) {
        say('the plan has no WooCommerce: its screen says so (nothing more to check)');
      } else {
        expect(tabKeys().join(','), matches(RegExp(r'^link,chat,orders,(stats,)?(ship,)?info$')), reason: 'the tabs, «معلومات» last');
        expect(find.descendant(of: find.byType(TabBar), matching: find.byType(Icon)).evaluate().length, tabKeys().length, reason: 'a line icon on every tab (no emoji)');
        expect(shows('اربط متجرك على WooCommerce'), true, reason: 'the link card');
        expect(has('ربط بضغطة') || has('ألغي ربط Shopify الأول'), true, reason: 'the one-click link, or the one-store rule');
        await binding.takeScreenshot('st-9-woo-link');
        await tab('الشات');
        expect(shows('2. حطه في WordPress'), true, reason: 'WordPress steps');
        await tab('معلومات');
        expect(shows('الربط محتاج إيه؟'), true, reason: 'what the link needs');
        await t.tap(find.text('↕️ افتح الكل').first);
        await wait(t, 1200);
        await scrollTo('هتاخد إيه من WooCommerce');
        expect(has('أسعار الشحن لكل منطقة'), true, reason: 'the comparison');
        await binding.takeScreenshot('st-9b-woo-info');
      }
      say('ALL GOOD');
    } catch (e) {
      say('FAILED at «$at»: $e');
      rethrow;
    }
  });
}

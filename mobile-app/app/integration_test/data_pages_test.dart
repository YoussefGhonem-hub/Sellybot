// «علّم مساعدك» = the owner's files and texts only, Shopify and EasyOrders under «ربط بحساباتك» (2026-12-02): «المزيد» has the group,
// /m/data has the two ways in (and no sources, no usage, no chat link), a ready shape opens the editor filled, and the two store
// screens open. Owner only:
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/data_pages_test.dart --no-enable-impeller \
//     --dart-define=SB_BASE=http://localhost:6250 --dart-define=SB_OWNER=<owner email> --dart-define=SB_OWNER_PASS=<password>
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

  testWidgets('«علّم مساعدك» and «ربط بحساباتك»', (t) async {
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

      step('owner sign in');
      if (Session.I.state != SessionState.merchant) {
        await Session.I.login(owner, ownerPass);
        await wait(t, 4000);
      }
      expect(Session.I.state, SessionState.merchant);

      step('«المزيد»: the group «ربط بحساباتك» with Shopify and EasyOrders');
      router.go('/m/more');
      await wait(t, 2500);
      expect(has('ربط بحساباتك'), true, reason: 'the group');
      expect(has('القنوات'), false, reason: 'the old name');
      expect(has('Shopify') && has('EasyOrders'), true, reason: 'both stores in it');
      await binding.takeScreenshot('dp-0-more');

      step('«علّم مساعدك»: files and texts only');
      router.go('/m/data');
      await wait(t, 5000);
      expect(has('ضيف داتا جديدة') && has('ارفع ملف') && has('اكتب نص'), true, reason: 'the two ways in');
      expect(has('الشحن والتوصيل') && has('الاستبدال والاسترجاع') && has('أسئلة بتتكرر') && has('المواعيد والتواصل'), true, reason: 'the four shapes');
      expect(has('مصادر الداتا') || has('لينك الشات بتاعك') || has('الاستهلاك الشهر ده'), false, reason: 'no sources, chat link or usage');
      await binding.takeScreenshot('dp-1-data');

      step('a ready shape opens the editor filled');
      final chip = find.text('↩️ الاستبدال والاسترجاع');
      await t.ensureVisible(chip);
      await wait(t, 600);
      await t.tap(chip);
      await wait(t, 3000);
      expect(router.state.uri.path, '/m/data/0');
      final title = find.byWidgetPredicate((w) => w is TextField && (w.controller?.text ?? '') == 'سياسة الاستبدال والاسترجاع');
      expect(title, findsOneWidget, reason: 'the title');
      await binding.takeScreenshot('dp-2-shape');
      router.pop();
      await wait(t, 1500);

      step('the store screens');
      router.go('/m/shopify');
      await wait(t, 4000);
      expect(has('Shopify'), true);
      await binding.takeScreenshot('dp-3-shopify');
      router.go('/m/easyorders');
      await wait(t, 4000);
      expect(has('EasyOrders'), true);
      await binding.takeScreenshot('dp-4-easyorders');
      say('ALL GOOD');
    } catch (e) {
      say('FAILED at «$at»: $e');
      rethrow;
    }
  });
}

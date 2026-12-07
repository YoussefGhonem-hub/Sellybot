// The admin's «المتاجر» filters (the user, 2026-12-07: «لما عملت "بدون باقه" مش بيعمل فلتر صح / اتاكد ان كل الفلاتر شغاله»), like admin.html stStatus:
// «بدون باقة» = no plan, not the free trial running now, not an admin account; «هتخلص قريب» = a plan ending within 7 days (not one with no end date).
// reg2 (site 5940) after D:/sellystore-work/reg2/seed-stf.sql (18 stores):
//   adb -s emulator-5562 reverse tcp:5940 tcp:5940
//   flutter drive -d emulator-5562 --driver=test_driver/integration_test.dart --target=integration_test/stores_filter_test.dart --no-enable-impeller \
//     --dart-define=SB_BASE=http://localhost:5940 --dart-define=SB_PASS=<admin password>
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

  testWidgets('«المتاجر»: every filter', (t) async {
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    await app.main();
    try {
      await wait(t, 4000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();
      String lat(String x) => x.replaceAllMapped(RegExp('[٠-٩]'), (m) => '${'٠١٢٣٤٥٦٧٨٩'.indexOf(m[0]!)}');
      String chipText(Widget w) => lat(((w as ChoiceChip).label as Text).data ?? '');
      Finder chip(String label) => find.byWidgetPredicate((w) => w is ChoiceChip && RegExp('^${RegExp.escape(label)}( \\d+)?\$').hasMatch(chipText(w)));
      // the chip rows scroll sideways: a chip off the screen has to come into view before a tap reaches it
      Future<void> pick(String label) async {
        await t.ensureVisible(chip(label));
        await wait(t, 500);
        await t.tap(chip(label));
        await wait(t, 1200);
      }

      int count(String label) {
        final m = RegExp(r' (\d+)$').firstMatch(chipText(t.widget(chip(label))));
        return m == null ? 0 : int.parse(m.group(1)!);
      }
      // each card built now: its texts joined
      List<String> built() => find
          .byType(CardBox, skipOffstage: false)
          .evaluate()
          .map((e) => find.descendant(of: find.byWidget(e.widget), matching: find.byType(Text, skipOffstage: false)).evaluate().map((x) => (x.widget as Text).data ?? '').join(' | '))
          .where((x) => x.isNotEmpty)
          .toList();
      // every card in the list: the list builds only what's near the screen, so scroll down it and gather them (by the store's slug line)
      final vlist = find.byWidgetPredicate((w) => w is Scrollable && w.axisDirection == AxisDirection.down);
      Future<List<String>> cards() async {
        final got = <String>{};
        for (var i = 0; i < 12; i++) {
          final before = got.length;
          got.addAll(built());
          if (i > 0 && got.length == before) break;
          await t.drag(vlist.last, const Offset(0, -350), warnIfMissed: false);
          await wait(t, 500);
        }
        await t.drag(vlist.last, const Offset(0, 5000), warnIfMissed: false);
        await wait(t, 500);
        return got.toList();
      }

      step('admin sign in');
      if (Session.I.state != SessionState.admin) {
        await Session.I.login('admin', pass);
        await wait(t, 4000);
      }
      expect(Session.I.state, SessionState.admin);

      step('open «المتاجر»');
      router.go('/stores');
      await wait(t, 6000);

      step('each filter counts its stores');
      final want = {'الكل': 18, 'مشترك': 6, 'هتخلص قريب': 1, 'خلص اشتراكه': 1, 'بدون باقة': 3, '🏪 متجري من غير باقة': 1, 'موقوف': 5};
      for (final e in want.entries) {
        expect(count(e.key), e.value, reason: '«${e.key}»');
      }
      expect(count('🎁 المجانية'), 2, reason: '«🎁 المجانية» under «الكل»');

      step('«بدون باقة»');
      await pick('بدون باقة');
      final none = await cards();
      expect(none.length, 3, reason: none.join('\n'));
      for (final n in ['Store gone', 'Store fresh', 'Store rent']) {
        expect(none.any((x) => x.contains(n)), true, reason: n);
      }
      expect(none.every((x) => x.contains('بدون باقة') && !x.contains('المجانية') && !x.contains('أدمن')), true, reason: none.join('\n'));
      expect(count('🎁 المجانية'), 0, reason: 'no trial store under «بدون باقة»');
      await binding.takeScreenshot('stfilter-none');

      step('«هتخلص قريب»');
      await pick('هتخلص قريب');
      final soon = await cards();
      expect(soon.length == 1 && soon.first.contains('Store soon'), true, reason: soon.join('\n'));

      step('the pills: admin, a plan with no end date');
      await pick('الكل');
      await t.enterText(find.byType(TextField).first, 'Store open');
      await wait(t, 1200);
      final open = await cards();
      expect(open.length == 1 && open.first.contains('المتقدمة') && !open.first.contains('يوم'), true, reason: open.join('\n'));
      await t.enterText(find.byType(TextField).first, 'boss');
      await wait(t, 1200);
      final adm = await cards();
      expect(adm.length == 1 && adm.first.contains('حساب أدمن') && !adm.first.contains('بدون باقة'), true, reason: adm.join('\n'));
      await t.enterText(find.byType(TextField).first, '');
      await wait(t, 800);
      // ignore: avoid_print
      print('SAY ALL GOOD');
    } catch (e) {
      // ignore: avoid_print
      print('SAY FAILED at «$at»: $e');
      rethrow;
    }
  });
}

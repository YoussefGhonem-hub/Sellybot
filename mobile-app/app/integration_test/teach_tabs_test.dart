// «علّم مساعدك» in three tabs (the user, 2026-12-13; the web's #ddData + #dataTabs): «ضيف داتا», «ملفاتك», «أسئلة» (with the number
// waiting), /m/data?tab= opens one, a new text lands in «ملفاتك». An owner with at least one text and one open question:
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/teach_tabs_test.dart --no-enable-impeller \
//     --dart-define=SB_BASE=http://localhost:5940 --dart-define=SB_OWNER=<owner email> --dart-define=SB_OWNER_PASS=<password>
import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/json.dart';
import 'package:sellybot/core/me.dart';
import 'package:sellybot/core/session.dart';
import 'package:sellybot/main.dart' as app;
import 'package:sellybot/router.dart';
import 'package:sellybot/ui/kit.dart' show fmt;

const owner = String.fromEnvironment('SB_OWNER');
const ownerPass = String.fromEnvironment('SB_OWNER_PASS');

void main() {
  final binding = IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  Future<void> wait(WidgetTester t, [int ms = 2500]) async {
    for (var i = 0; i < ms ~/ 100; i++) {
      await t.pump(const Duration(milliseconds: 100));
    }
  }

  testWidgets('«علّم مساعدك» in three tabs', (t) async {
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    // ignore: avoid_print
    void say(String s) => print('SAY $s');
    await app.main();
    try {
      await wait(t, 4000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();
      // on screen now (the other tabs are offstage)
      bool shows(Pattern p) => find.byWidgetPredicate((w) => w is Text && ((w.data ?? w.textSpan?.toPlainText() ?? '').contains(p))).evaluate().isNotEmpty;
      int index() => DefaultTabController.of(t.element(find.byType(TabBar))).index;

      step('owner sign in');
      if (Session.I.state != SessionState.merchant) {
        await Session.I.login(owner, ownerPass);
        await wait(t, 4000);
      }
      expect(Session.I.state, SessionState.merchant);

      step('/m/data: three tabs, «ضيف داتا» open');
      router.go('/m/data');
      await wait(t, 5000);
      for (final k in ['add', 'items', 'ask']) {
        expect(find.byKey(ValueKey('pf-tab-$k')), findsOneWidget, reason: 'the tab $k');
      }
      expect(index(), 0);
      expect(shows('ضيف داتا جديدة') && shows('ارفع ملف') && shows('اكتب نص'), true, reason: 'the two ways in');
      expect(shows('الداتا اللي ضفتها'), false, reason: 'the list is on its own tab');
      final n = Me.I.value.i('gaps') + Me.I.value.i('conflicts');
      expect(n > 0, true, reason: 'the bench has a question waiting');
      expect(shows('أسئلة ($n)') || shows('أسئلة (${fmt(n)})'), true, reason: 'the number on «أسئلة»');
      await binding.takeScreenshot('tt-1-add');

      step('«ملفاتك»: the list');
      await t.tap(find.byKey(const ValueKey('pf-tab-items')));
      await wait(t, 1500);
      expect(index(), 1);
      expect(shows('الداتا اللي ضفتها'), true, reason: 'the list');
      expect(shows('ضيف داتا جديدة'), false);
      await binding.takeScreenshot('tt-2-items');

      step('«أسئلة»: the questions');
      await t.tap(find.byKey(const ValueKey('pf-tab-ask')));
      await wait(t, 3000);
      expect(index(), 2);
      expect(shows('أسئلة المساعد ماعرفش يرد عليها'), true, reason: 'the questions card');
      await binding.takeScreenshot('tt-3-ask');

      step('/m/data?tab=items and ?tab=ask open that tab');
      router.go('/m/home');
      await wait(t, 2000);
      router.go('/m/data?tab=items');
      await wait(t, 4000);
      expect(index(), 1);
      expect(shows('الداتا اللي ضفتها'), true);
      router.go('/m/home');
      await wait(t, 2000);
      router.go('/m/data?tab=ask');
      await wait(t, 4000);
      expect(index(), 2);

      step('a new text: there it is, in «ملفاتك»');
      router.go('/m/home');
      await wait(t, 2000);
      router.go('/m/data');
      await wait(t, 4000);
      expect(index(), 0);
      final write = find.text('✍️ اكتب نص جديد');
      await t.ensureVisible(write);
      await wait(t, 500);
      await t.tap(write);
      await wait(t, 2500);
      expect(router.state.uri.path, '/m/data/0');
      final stamp = DateTime.now().millisecondsSinceEpoch % 100000;
      // the editor's own fields (the page under it has its upload title field too)
      Finder field(String label) => find.byWidgetPredicate((w) => w is TextField && (w.decoration?.labelText ?? '').startsWith(label));
      await t.enterText(field('العنوان'), 'مواعيد التوصيل $stamp');
      await t.enterText(field('المحتوى'), 'التوصيل في القاهرة من يوم ليومين، والمحافظات من 3 لـ 5 أيام.');
      await wait(t, 500);
      FocusManager.instance.primaryFocus?.unfocus();   // the keyboard down, so the editor's «حفظ» is on the screen
      await wait(t, 1200);
      final content = t.widget<TextField>(field('المحتوى')).controller?.text ?? '';
      expect(content.contains('التوصيل في القاهرة'), true, reason: 'the content typed');
      final save = find.descendant(of: find.byType(ListView).last, matching: find.text('حفظ'));
      await t.scrollUntilVisible(save, 200, scrollable: find.descendant(of: find.byType(ListView).last, matching: find.byType(Scrollable)).first);
      await wait(t, 400);
      say('save buttons: ${find.text('حفظ').evaluate().length}');
      await t.tap(save);
      final t0 = DateTime.now();
      for (var i = 0; i < 300 && router.state.uri.path != '/m/data'; i++) {
        await t.pump(const Duration(milliseconds: 100));
      }
      say('saved after ${DateTime.now().difference(t0).inMilliseconds} ms');
      await wait(t, 2500);
      if (router.state.uri.path != '/m/data') {
        final texts = find.byType(Text).evaluate().map((e) => (e.widget as Text).data ?? '').where((s) => s.trim().isNotEmpty).toList();
        say('ON SCREEN: ${texts.join(' | ')}');
      }
      expect(router.state.uri.path, '/m/data');
      expect(index(), 1, reason: 'the list opened by itself');
      expect(shows('مواعيد التوصيل $stamp'), true, reason: 'the new text in the list');
      await binding.takeScreenshot('tt-4-new');
      say('ALL GOOD');
    } catch (e) {
      say('FAILED at «$at»: $e');
      rethrow;
    }
  });
}

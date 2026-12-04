// «اختار القالب» as tiles (the user, 2026-12-04: «عايز اغير الديزاين بتاع عرض القوالب»), the twin of look.js tiles: two tiles a row,
// each with the template's name, who it is for and its own line; the draft's is ringed and says «قالبك»; a tile picks; the 👁️ opens
// the sample store; under the tiles the draft's template with its whole description and «شوف القوالب بمنتجات تجريبية».
// The draft's template is put back at the end. reg2 (site 5940), store cyt9ta.
//   adb -s emulator-5562 reverse tcp:5940 tcp:5940
//   flutter drive -d emulator-5562 --driver=test_driver/integration_test.dart --target=integration_test/templates_test.dart --no-enable-impeller \
//     --dart-define=SB_BASE=http://localhost:5940 --dart-define=SB_OWNER=<owner email> --dart-define=SB_OWNER_PASS=<password>
// Pictures: build/shots/tpl-*.png
import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/json.dart';
import 'package:sellybot/core/session.dart';
import 'package:sellybot/core/theme.dart';
import 'package:sellybot/main.dart' as app;
import 'package:sellybot/merchant/shop/common.dart';
import 'package:sellybot/merchant/shop/templates.dart';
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

  testWidgets('«اختار القالب»: the tiles', (t) async {
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    await app.main();
    var orig = '';
    try {
      await wait(t, 4000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();
      Finder anyTxt(Pattern p) => find.byWidgetPredicate((w) => w is Text && (w.data ?? w.textSpan?.toPlainText() ?? '').contains(p), skipOffstage: false);
      // only on the templates screen («الشكل» under it shows the template's name too)
      Finder txt(Pattern p) => find.descendant(of: find.byType(TemplatesScreen), matching: anyTxt(p), skipOffstage: false);

      step('owner sign in');
      if (Session.I.state != SessionState.merchant) {
        await Session.I.login(owner, ownerPass);
        await wait(t, 5000);
      }
      expect(Session.I.state, SessionState.merchant);
      final st = await ShopState.I.ensure();
      orig = st.m('draft').s('template');
      final ids = st.ss('templates');
      final ms = await Future.wait(ids.map(tplMeta));
      final hasDemo = st.s('demo').isNotEmpty;
      expect(ids.length > 1, true, reason: 'the store can pick between templates');

      for (final mode in [ThemeMode.light, ThemeMode.dark]) {
        final tag = mode == ThemeMode.dark ? 'dark' : 'light';
        await ThemeChoice.I.set(mode);
        step('the tiles ($tag)');
        router.go('/m/shop-look');
        await wait(t, 4000);
        router.push('/m/shop-templates');
        await wait(t, 5000);
        expect(txt('دوس على القالب اللي عايزه').evaluate().isNotEmpty, true, reason: 'the line above the tiles');
        expect(txt('قالبك').evaluate().length, 1, reason: 'only the draft\'s template says «قالبك»');
        expect(txt('اختار ده').evaluate().isEmpty, true, reason: 'the old cards are gone');
        // two tiles a row on a phone: the first two names side by side, the third under them
        final names = [for (final m in ms) txt(m.ss('n').first).first];
        final p0 = t.getTopLeft(names[0]), p1 = t.getTopLeft(names[1]);
        expect((p0.dy - p1.dy).abs() < 2 && (p0.dx - p1.dx).abs() > 100, true, reason: 'two tiles a row: $p0 $p1');
        if (names.length > 2) expect(t.getTopLeft(names[2]).dy > p0.dy + 100, true, reason: 'the third tile on the next row');
        // each tile: who it is for, and for «سيللي …» its own line (its description up to «:»)
        for (final m in ms) {
          if (m.s('for').isNotEmpty) expect(txt(m.s('for')).evaluate().isNotEmpty, true, reason: 'for: ${m.s('id')}');
          final tg = tplTag(m.s('about'));
          if (tg.isNotEmpty) expect(txt(tg).evaluate().isNotEmpty, true, reason: 'its line: ${m.s('id')}');
        }
        expect(find.descendant(of: find.byType(TemplatesScreen), matching: find.byTooltip('شوفه بمنتجات تجريبية')).evaluate().length, hasDemo ? ids.length : 0, reason: 'a 👁️ on every tile');
        await binding.takeScreenshot('tpl-1-$tag');
        // under the tiles: the draft's template, its whole description, «شوف القوالب بمنتجات تجريبية»
        final mine = ms.firstWhere((m) => m.s('id') == orig);
        final about = txt(mine.s('about'));
        await t.scrollUntilVisible(about, 300, scrollable: find.byType(Scrollable).last);
        await wait(t, 800);
        expect(about.evaluate().isNotEmpty, true);
        if (hasDemo) expect(txt('شوف القوالب بمنتجات تجريبية').evaluate().isNotEmpty, true);
        await binding.takeScreenshot('tpl-2-$tag');
        router.pop();
        await wait(t, 1500);
      }
      await ThemeChoice.I.set(ThemeMode.system);

      step('a tile picks its template');
      router.go('/m/shop-look');
      await wait(t, 4000);
      router.push('/m/shop-templates');
      await wait(t, 5000);
      final other = ms.firstWhere((m) => m.s('id') != orig);
      await t.tap(txt(other.ss('n').first).first);
      await wait(t, 4000);
      expect(ShopState.I.value.m('draft').s('template'), other.s('id'));
      expect(find.byType(TemplatesScreen).evaluate().isEmpty, true, reason: 'back to «الشكل» after picking');
      await binding.takeScreenshot('tpl-3-picked');

      if (hasDemo) {
        step('the 👁️ opens the sample store on that template');
        router.push('/m/shop-templates');
        await wait(t, 5000);
        await t.tap(find.byTooltip('شوفه بمنتجات تجريبية').first);
        await wait(t, 5000);
        expect(find.byType(DemoScreen).evaluate().isNotEmpty, true);
        await binding.takeScreenshot('tpl-4-demo');
        router.pop();
        await wait(t, 1500);
        router.pop();
        await wait(t, 1500);
      }

      step('put the template back');
      await shopPost('template', {'t': orig});
      expect(ShopState.I.value.m('draft').s('template'), orig);
      // ignore: avoid_print
      print('SAY ALL GOOD');
    } catch (e) {
      // ignore: avoid_print
      print('SAY FAILED at «$at»: $e');
      if (orig.isNotEmpty) {
        try {
          await shopPost('template', {'t': orig});
        } catch (_) {}
      }
      rethrow;
    }
  });
}

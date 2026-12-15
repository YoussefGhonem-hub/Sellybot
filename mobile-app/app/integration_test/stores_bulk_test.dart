// The admin's «المتاجر» tab: the ticked stores stopped, started again and deleted together, and 10 / 20 / 30 / 50 rows a page (2026-12-15).
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/stores_bulk_test.dart \
//     --dart-define=SB_BASE=http://localhost:5940 --dart-define=SB_PASS=<admin password>
// The site needs the stores «Blk 20» … «Blk 29» (blk-20 …, active) and more than 20 stores named blk-. Deletes nine of them.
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

  testWidgets('«المتاجر»: stop, start, delete the ticked ones; rows a page', (t) async {
    await app.main();
    try {
    await wait(t, 4000);
    if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();
    if (Session.I.state != SessionState.admin) {
      await Session.I.login('admin', pass);
      await wait(t, 4000);
    }
    expect(Session.I.state, SessionState.admin);
    router.go('/stores');
    await wait(t, 5000);

    Finder starts(String p) => find.byWidgetPredicate((w) => w is Text && (w.data ?? '').startsWith(p));
    Future<List<Json>> blk(String p) async => (await Api.I.sa('stores')).ls('stores').where((s) => s.s('slug').startsWith(p)).toList();
    Future<void> search(String q) async {
      await t.tap(find.byType(TextField).first);   // after the unfocus below, enterText alone doesn't reach the field
      await wait(t, 800);
      await t.enterText(find.byType(TextField).first, q);
      await wait(t, 1500);
      FocusManager.instance.primaryFocus?.unfocus();
      await wait(t, 800);
    }

    // rows a page
    await search('blk-');
    final list = find.byWidgetPredicate((w) => w is Scrollable && w.axisDirection == AxisDirection.down).last;
    final per = find.byKey(const ValueKey('stPer'));
    await t.scrollUntilVisible(per, 500, scrollable: list, maxScrolls: 60);
    await wait(t, 800);
    await t.ensureVisible(per);
    await wait(t, 500);
    await t.tap(per);
    await wait(t, 1000);
    await t.tap(find.text(fmt(20)).last);
    await wait(t, 1500);
    await t.scrollUntilVisible(per, 500, scrollable: list, maxScrolls: 60);
    expect(starts('${fmt(1)}–${fmt(20)} من'), findsOneWidget, reason: '20 rows a page');
    await binding.takeScreenshot('bulk-1-per');

    // stop, then start
    await search('blk-2');
    expect((await blk('blk-2')).length, 10);
    final all = find.byType(CheckboxListTile);
    await t.tap(all);
    await wait(t, 800);
    await binding.takeScreenshot('bulk-2-bar');
    expect(find.text('معلّم على ${fmt(10)} متاجر'), findsOneWidget);
    await t.tap(starts('⏸️ وقّفهم'));
    await wait(t, 1200);
    await t.tap(find.text('وقّفهم'));
    await wait(t, 5000);
    expect((await blk('blk-2')).every((s) => s.s('status') == 'suspended'), true, reason: 'all ten stopped');
    await t.tap(all);
    await wait(t, 800);
    await t.tap(starts('▶️ رجّعهم'));
    await wait(t, 1200);
    await t.tap(find.text('رجّعهم'));
    await wait(t, 5000);
    expect((await blk('blk-2')).every((s) => s.s('status') == 'active'), true, reason: 'all ten running again');

    // delete: × takes one off, the number opens the button
    await t.tap(all);
    await wait(t, 800);
    await t.tap(starts('🗑️ احذفهم'));
    await wait(t, 5000);
    expect(find.text('🗑️ حذف ${fmt(10)} متاجر نهائيًا'), findsOneWidget);
    await binding.takeScreenshot('bulk-3-delete');
    final go = find.widgetWithText(FilledButton, '🗑️ امسحهم نهائيًا');
    await t.tap(find.byIcon(Icons.close_rounded).hitTestable().first);
    await wait(t, 800);
    expect(find.text('🗑️ حذف ${fmt(9)} متاجر نهائيًا'), findsOneWidget);
    expect(t.widget<FilledButton>(go).onPressed, isNull);
    await t.enterText(find.byKey(const ValueKey('delManyN')), '٩');
    await wait(t, 1200);
    expect(t.widget<FilledButton>(go).onPressed, isNotNull);
    await binding.takeScreenshot('bulk-4-typed');
    await t.tap(go);
    for (var i = 0; i < 60 && go.evaluate().isNotEmpty; i++) {
      await wait(t, 500);
    }
    await wait(t, 6000);
    expect((await blk('blk-2')).length, 1, reason: 'nine deleted, the one taken off the list kept');
    expect(starts('معلّم على'), findsNothing, reason: 'the ticks are cleared');
    await binding.takeScreenshot('bulk-5-after');
    } catch (e) {
      // ignore: avoid_print
      print('SAY FAILED: $e'); print('SAY SCREEN ${find.byType(Text).evaluate().map((e) => (e.widget as Text).data ?? "").join(" | ")}');
      rethrow;
    }
  });
}

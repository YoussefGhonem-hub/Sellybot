// The admin's «مسنجر وإنستجرام» → «🤝 ضيفنا على صفحتك» asks, 10 a page from the server (features/meta/meta_screen.dart,
// MetaEasy.ForAdmin in Meta.cs), the app twin of admin.html's #mtAsks + #mtAskPg: the first look (the waiting ones), the
// pages, the kinds, the search; light and dark, no drawing error. Screens in build/shots/meta-*.png.
//   (D:/sellystore-work/wasrv: setup.ps1, then node meta.mjs once = 25 asks: 13 waiting, 4 the owner's turn, 6 linked, 2 unlinked)
//   adb reverse tcp:6272 tcp:6272
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/meta_admin_test.dart \
//     --dart-define=SB_BASE=http://localhost:6272 --dart-define=SB_PASS=<admin password> -d <emulator>
import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/session.dart';
import 'package:sellybot/core/theme.dart';
import 'package:sellybot/features/meta/meta_screen.dart';
import 'package:sellybot/main.dart' as app;
import 'package:sellybot/router.dart';
import 'package:sellybot/ui/kit.dart';

const pass = String.fromEnvironment('SB_PASS');
// a store whose Instagram got linked without the owner asking (before 2026-12-05 the Page brought it by itself): its slug, to search
const unasked = String.fromEnvironment('SB_UNASKED');

void main() {
  final binding = IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  Future<void> wait(WidgetTester t, [int ms = 2500]) async {
    for (var i = 0; i < ms ~/ 100; i++) {
      await t.pump(const Duration(milliseconds: 100));
    }
  }

  testWidgets('«ضيفنا على صفحتك»: 10 asks a page from the server', (t) async {
    final errors = <String>[], fails = <String>[];
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    // ignore: avoid_print
    void say(String s) => print('SAY $s');
    void check(bool c, String why) {
      if (c) return;
      fails.add('[$at] $why');
      // ignore: avoid_print
      print('FAIL [$at] $why');
    }

    await app.main();
    final orig = FlutterError.onError;
    FlutterError.onError = (d) => errors.add('[$at] ${d.exceptionAsString().split('\n').first}');
    try {
      await wait(t, 4000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();

      String textOf(Widget w) => w is Text ? (w.data ?? w.textSpan?.toPlainText() ?? '') : w is RichText ? w.text.toPlainText() : '';
      Finder withText(Pattern p) => find.byWidgetPredicate((w) => (w is Text || w is RichText) && textOf(w).contains(p));
      bool has(Pattern p) => withText(p).evaluate().isNotEmpty;
      Future<bool> waitFor(Finder f, [int ms = 12000]) async {
        for (var i = 0; i < ms ~/ 200; i++) {
          if (f.evaluate().isNotEmpty) return true;
          await wait(t, 200);
        }
        return f.evaluate().isNotEmpty;
      }

      Finder asks() => find.byWidgetPredicate((w) => w.key is ValueKey<String> && (w.key as ValueKey<String>).value.startsWith('ask-'), skipOffstage: false);
      final vlist = find.byWidgetPredicate((w) => w is Scrollable && w.axisDirection == AxisDirection.down);
      final pager = RegExp(r'^(?:[٠-٩]+–[٠-٩]+ من )?[٠-٩]+ طلب$');

      Future<void> top() async {
        for (var i = 0; i < 8; i++) {
          await t.drag(vlist.first, const Offset(0, 700), warnIfMissed: false);
          await wait(t, 150);
        }
        await wait(t, 600);
      }

      /// every ask card on this page: scroll down to the pager, gathering their keys
      Future<Set<String>> onPage() async {
        await top();
        final seen = <String>{};
        for (var i = 0; i < 24; i++) {
          seen.addAll(asks().evaluate().map((e) => (e.widget.key as ValueKey<String>).value.substring(4)));
          if (has(pager)) break;
          await t.drag(vlist.first, const Offset(0, -350), warnIfMissed: false);
          await wait(t, 350);
        }
        seen.addAll(asks().evaluate().map((e) => (e.widget.key as ValueKey<String>).value.substring(4)));
        return seen;
      }

      Future<void> chip(String label) async {
        final f = find.descendant(of: find.byType(ChoiceChip), matching: withText(label)).first;
        await Scrollable.ensureVisible(f.evaluate().first, alignment: .5);
        await wait(t, 500);
        await t.tap(f);
      }

      String pagerText() => withText(pager).evaluate().map((e) => textOf(e.widget)).join(' | ');

      step('admin sign in');
      if (Session.I.state != SessionState.admin) {
        try {
          await Session.I.login('admin', pass);
        } catch (e) {
          say('sign-in error: $e');
        }
        await wait(t, 4000);
      }
      check(Session.I.state == SessionState.admin, 'signed in');
      await ThemeChoice.I.set(ThemeMode.light);

      step('«مسنجر وإنستجرام»: the first look is the waiting ones');
      router.go('/meta');
      await wait(t, 1000);
      check(find.byType(MetaScreen).evaluate().length == 1, 'the screen');
      check(await waitFor(asks()), 'the asks loaded');
      say('asks: ${asks().evaluate().length}; chips: ${find.byType(ChoiceChip).evaluate().map((e) => (e.widget as ChoiceChip).selected).toList()}; texts: ${find.byType(Text).evaluate().take(30).map((e) => textOf(e.widget)).join(' / ')}');
      await wait(t, 800);
      check(find.descendant(of: find.byType(ChoiceChip), matching: withText('مستنية الربط')).evaluate().isNotEmpty, 'the «مستنية الربط» chip');
      final selected = find.byWidgetPredicate((w) => w is ChoiceChip && w.selected);
      check(find.descendant(of: selected, matching: withText('مستنية الربط')).evaluate().isNotEmpty, '«مستنية الربط» picked by the server');
      await binding.takeScreenshot('meta-asks-light');

      step('page 1: 10 of 13 waiting');
      final p1 = await onPage();
      say('page 1: ${p1.length} ${p1.join(',')} / ${pagerText()}');
      check(p1.length == 10, 'p1.length == 10: ${p1.length}');
      check(has('١–١٠ من ١٣ طلب'), 'the pager: 1–10 of 13: ${pagerText()}');
      await binding.takeScreenshot('meta-pager-light');

      step('page 2: the other 3');
      await t.tap(find.text('٢').last);
      await wait(t, 2000);
      final p2 = await onPage();
      say('page 2: ${p2.length} ${p2.join(',')} / ${pagerText()}');
      check(p2.length == 3, 'p2.length == 3: ${p2.length}');
      check(p1.intersection(p2).isEmpty, 'no ask on both pages');
      check(has('١١–١٣ من ١٣ طلب'), 'the pager: 11–13 of 13: ${pagerText()}');

      step('«اتربطت»: the 6 linked, one page');
      await top();
      await chip('اتربطت');
      await wait(t, 2000);
      final done = await onPage();
      say('linked: ${done.length} / ${pagerText()}');
      check(done.length == 6, 'done.length == 6: ${done.length}');
      check(has('٦ طلب'), 'one page: only how many');

      step('«الكل»: 25 in 3 pages');
      await top();
      await chip('الكل');
      await wait(t, 2000);
      final all1 = await onPage();
      check(all1.length == 10, 'all1.length == 10: ${all1.length}');
      check(has('١–١٠ من ٢٥ طلب'), pagerText());

      step('the search «العطور» in «الكل»');
      await top();
      final box = find.descendant(of: find.byType(SearchBox), matching: find.byType(TextField));
      await t.enterText(box, 'العطور');
      await wait(t, 2500);
      final found = await onPage();
      say('found: ${found.length} / ${pagerText()}');
      check(found.length == 5, 'found.length == 5: ${found.length}');
      check(has('٥ طلب'), 'the pager: 5: ${pagerText()}');
      await top();
      await t.enterText(find.descendant(of: find.byType(SearchBox), matching: find.byType(TextField)), 'مفيش حاجة بالاسم ده');
      await wait(t, 2500);
      check(asks().evaluate().isEmpty, 'no ask found');
      check(has('مفيش طلبات مطابقة للبحث.'), 'nothing found line');
      await t.enterText(find.descendant(of: find.byType(SearchBox), matching: find.byType(TextField)), '');
      await wait(t, 2500);
      final back = await onPage();
      check(back.length == 10, 'all again: ${back.length}');

      if (unasked.isNotEmpty) {
        step('an Instagram the owner didn''t ask for, linked anyway: shown with «فك الربط», not «مش مطلوب»');
        await top();
        await t.enterText(find.descendant(of: find.byType(SearchBox), matching: find.byType(TextField)), unasked);
        await wait(t, 2500);
        final note = find.byKey(const ValueKey('meta-ig-unasked'), skipOffstage: false);
        check(await waitFor(note), 'the note «التاجر ماطلبش الإنستجرام»');
        if (note.evaluate().isNotEmpty) {
          await Scrollable.ensureVisible(note.evaluate().first, alignment: .3);
          await wait(t, 700);
          check(!has('مش مطلوب'), 'no «مش مطلوب» on it');
          check(withText('فك الربط').evaluate().length >= 2, '«فك الربط» on the Page and on the Instagram');
          await binding.takeScreenshot('meta-ig-unasked');
        }
        await top();
        await t.enterText(find.descendant(of: find.byType(SearchBox), matching: find.byType(TextField)), '');
        await wait(t, 2500);
      }

      step('dark');
      await ThemeChoice.I.set(ThemeMode.dark);
      await top();
      await wait(t, 1200);
      await binding.takeScreenshot('meta-asks-dark');
      await onPage();
      await binding.takeScreenshot('meta-pager-dark');
      await ThemeChoice.I.set(ThemeMode.light);
      await wait(t, 800);

      say('errors: ${errors.length} ${errors.take(5).join(' || ')}');
    } finally {
      FlutterError.onError = orig;
    }
    say('fails: ${fails.length}');
    expect(fails, isEmpty);
    expect(errors, isEmpty);
  });
}

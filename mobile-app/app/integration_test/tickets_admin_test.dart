// The admin's «الدعم الفني» (features/tickets), the app twin of admin.html's support page after WaTicket (2026-12-05): 10 a page from
// the server with a search and counts on the kinds, the «📱 واتساب» mark, a ticket سيلّي opened on Sellybot's WhatsApp for a number with
// no account (his number + copy, no «المتجر»), and the reply toast «ووصله على الواتساب». Light and dark, no drawing error.
// Screens in build/shots/tk-*.png.
//   (D:/sellystore-work/reg3: reset.ps1 with REG_CODE=<this worktree>, fakes.mjs, then node tk.mjs once: 30 tickets, 8 waiting,
//    P1 201066600011's from WhatsApp with its store deleted)
//   adb reverse tcp:5970 tcp:5970
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/tickets_admin_test.dart \
//     --dart-define=SB_BASE=http://localhost:5970 --dart-define=SB_PASS=<admin password> -d <emulator>
import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/session.dart';
import 'package:sellybot/core/theme.dart';
import 'package:sellybot/features/tickets/ticket_screen.dart';
import 'package:sellybot/features/tickets/tickets_screen.dart';
import 'package:sellybot/main.dart' as app;
import 'package:sellybot/router.dart';
import 'package:sellybot/ui/kit.dart';

const pass = String.fromEnvironment('SB_PASS');
const p1 = '201066600011';

void main() {
  final binding = IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  Future<void> wait(WidgetTester t, [int ms = 2500]) async {
    for (var i = 0; i < ms ~/ 100; i++) {
      await t.pump(const Duration(milliseconds: 100));
    }
  }

  testWidgets('«الدعم الفني»: 10 a page, search, a WhatsApp ticket', (t) async {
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

      String textOf(Widget w) => w is Text
          ? (w.data ?? w.textSpan?.toPlainText() ?? '')
          : w is SelectableText
              ? (w.data ?? w.textSpan?.toPlainText() ?? '')
              : w is RichText
                  ? w.text.toPlainText()
                  : '';
      Finder withText(Pattern p) => find.byWidgetPredicate((w) => (w is Text || w is SelectableText || w is RichText) && textOf(w).contains(p));
      bool has(Pattern p) => withText(p).evaluate().isNotEmpty;
      Future<bool> waitFor(Finder f, [int ms = 12000]) async {
        for (var i = 0; i < ms ~/ 200; i++) {
          if (f.evaluate().isNotEmpty) return true;
          await wait(t, 200);
        }
        return f.evaluate().isNotEmpty;
      }

      Finder cards() => find.byWidgetPredicate((w) => w.key is ValueKey<String> && (w.key as ValueKey<String>).value.startsWith('tk-') && (w.key as ValueKey<String>).value != 'tk-wa', skipOffstage: false);
      final list = find.descendant(of: find.byType(TicketsScreen), matching: find.byWidgetPredicate((w) => w is Scrollable && w.axisDirection == AxisDirection.down));
      final pager = RegExp(r'^(?:[٠-٩]+–[٠-٩]+ من )?[٠-٩]+ تذكرة$');

      Future<void> top() async {
        for (var i = 0; i < 6; i++) {
          await t.drag(list.first, const Offset(0, 700), warnIfMissed: false);
          await wait(t, 150);
        }
        await wait(t, 600);
      }

      /// every ticket card on this page: scroll down to the pager, gathering their ids
      Future<Set<String>> onPage() async {
        await top();
        final seen = <String>{};
        for (var i = 0; i < 24; i++) {
          seen.addAll(cards().evaluate().map((e) => (e.widget.key as ValueKey<String>).value.substring(3)));
          if (has(pager)) break;
          await t.drag(list.first, const Offset(0, -350), warnIfMissed: false);
          await wait(t, 350);
        }
        seen.addAll(cards().evaluate().map((e) => (e.widget.key as ValueKey<String>).value.substring(3)));
        return seen;
      }

      String pagerText() => withText(pager).evaluate().map((e) => textOf(e.widget)).join(' | ');
      Future<void> chip(String label) async {
        await t.tap(find.descendant(of: find.byType(ChoiceChip), matching: withText(label)).first);
        await wait(t, 2000);
      }

      Finder box() => find.descendant(of: find.byType(SearchBox), matching: find.byType(TextField));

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

      step('«الدعم الفني»: the waiting ones first, counts on the kinds');
      router.go('/inbox?tab=tickets');
      await wait(t, 1500);
      check(find.byType(TicketsScreen).evaluate().isNotEmpty, 'the screen');
      check(await waitFor(cards()), 'the tickets loaded');
      final selected = find.byWidgetPredicate((w) => w is ChoiceChip && w.selected);
      check(find.descendant(of: selected, matching: withText(RegExp(r'^محتاجة رد [٠-٩]+$'))).evaluate().isNotEmpty, '«محتاجة رد» picked, with its count');
      check(find.descendant(of: find.byType(ChoiceChip), matching: withText(RegExp(r'^الكل [٠-٩]+$'))).evaluate().isNotEmpty, '«الكل» with its count');
      final waiting = await onPage();
      say('waiting: ${waiting.length} / ${pagerText()}');
      check(waiting.isNotEmpty && waiting.length <= 10, 'waiting on one page: ${waiting.length}');
      await binding.takeScreenshot('tk-list-light');

      step('«الكل»: 10 a page');
      await top();
      await chip('الكل');
      final a1 = await onPage();
      say('all p1: ${a1.length} / ${pagerText()}');
      check(a1.length == 10, 'all p1 == 10: ${a1.length}');
      check(has(RegExp(r'^١–١٠ من [٠-٩]+ تذكرة$')), 'the pager: 1–10 of all: ${pagerText()}');
      await binding.takeScreenshot('tk-pager-light');
      await t.tap(find.text('٢').last);
      await wait(t, 2000);
      final a2 = await onPage();
      say('all p2: ${a2.length} / ${pagerText()}');
      check(a2.length == 10 && a1.intersection(a2).isEmpty, 'page 2: 10 others (${a2.length})');
      check(has(RegExp(r'^١١–٢٠ من [٠-٩]+ تذكرة$')), 'the pager: 11–20: ${pagerText()}');

      step('search his number: the WhatsApp ticket');
      await top();
      await t.enterText(box(), p1.substring(2));
      await wait(t, 2500);
      final found = await onPage();
      say('found: ${found.length} / ${pagerText()}');
      check(found.length == 1, 'one ticket for his number: ${found.length}');
      check(has('📱 واتساب'), 'the «📱 واتساب» mark');
      check(has('+$p1'), 'named by his number');
      check(has('١ تذكرة'), 'one: only how many');

      step('his ticket: the number, copy, no «المتجر»');
      await top();
      await t.tap(cards().first);
      await wait(t, 2500);
      check(find.byType(TicketScreen).evaluate().isNotEmpty, 'the ticket opened');
      check(find.widgetWithText(TextButton, 'المتجر').evaluate().isEmpty, 'no «المتجر» (the store was deleted)');
      check(find.byWidgetPredicate((w) => w is TextField && (w.decoration?.hintText ?? '').contains('هيوصله على الواتساب')).evaluate().isNotEmpty, 'the box says it goes to WhatsApp');
      // the head (with the WhatsApp row) is the oldest item of a reversed list: scroll up to it
      final conv = find.descendant(of: find.byType(TicketScreen), matching: find.byWidgetPredicate((w) => w is Scrollable && w.axisDirection == AxisDirection.up));
      await waitFor(conv);
      for (var i = 0; i < 10 && find.byKey(const ValueKey('tk-wa')).evaluate().isEmpty; i++) {
        await t.drag(conv.first, const Offset(0, 600), warnIfMissed: false);
        await wait(t, 300);
      }
      for (var i = 0; i < 2; i++) {
        await t.drag(conv.first, const Offset(0, 600), warnIfMissed: false);
        await wait(t, 300);
      }
      await wait(t, 600);
      check(find.byKey(const ValueKey('tk-wa')).evaluate().isNotEmpty, 'the WhatsApp row');
      check(find.descendant(of: find.byKey(const ValueKey('tk-wa')), matching: withText('+$p1')).evaluate().isNotEmpty, 'his number in it');
      check(find.byTooltip('انسخ الرقم').evaluate().isNotEmpty, 'copy');
      check(has('مفيش حساب على الرقم ده'), 'no account on it');
      await binding.takeScreenshot('tk-ticket-light');

      step('reply: it reaches his WhatsApp');
      final mine = 'تمام، ده رد من الأبلكيشن ${DateTime.now().millisecondsSinceEpoch % 100000}';
      await t.enterText(find.byWidgetPredicate((w) => w is TextField && (w.decoration?.hintText ?? '').contains('هيوصله')), mine);
      await wait(t, 400);
      await t.tap(find.widgetWithText(FilledButton, 'إرسال ➤'));
      check(await waitFor(withText('ووصله على الواتساب'), 8000), 'the toast «ووصله على الواتساب»');
      await wait(t, 1500);
      // back down to the newest message (the list was scrolled up to the head for the picture)
      for (var i = 0; i < 12 && !has(mine); i++) {
        await t.drag(conv.first, const Offset(0, -600), warnIfMissed: false);
        await wait(t, 300);
      }
      check(has(mine), 'the reply in the conversation');

      step('dark');
      await ThemeChoice.I.set(ThemeMode.dark);
      await wait(t, 1200);
      await binding.takeScreenshot('tk-ticket-dark');
      router.go('/inbox?tab=tickets');
      await wait(t, 2500);
      await binding.takeScreenshot('tk-list-dark');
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

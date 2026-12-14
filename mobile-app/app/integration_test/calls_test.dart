// The admin's «📞 تجارب محتاجة مكالمة» (calls_screen.dart, the web's admin-calls.js, TrialCalls.cs): the «ظبطهولي» card on «الرئيسية»
// opens it, the ones who asked come first with «🙋 طلب مساعدة», the search narrows it, «✓ اتكلمت معاه» (a note in the dialog) moves a
// row to «✓ اتكلّموا» with the admin's name and the menu's count goes down, «↩️ رجّعه للقايمة» puts it back; light and dark; the
// «المزيد» row with its count. Same driver as the others (build/shots/calls-*.png):
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/calls_test.dart --no-enable-impeller \
//     --dart-define=SB_BASE=http://localhost:6530 --dart-define=SB_PASS=<admin password> -d emulator-5556
// The site needs the data D:/sellystore-work/follow/follow.mjs leaves (asks + «تجربة رقم 1..12»). One sign-in per run.
// (2026-12-12) «عايز: 🛍️ متجري» / «عايز: 🤖 المساعد (البوت)» on «مطبخ ياسمين» / «ورشة النجار»: C:/sellystore-work/follow-zabat/follow.mjs (section D) leaves them.
import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/live.dart';
import 'package:sellybot/core/session.dart';
import 'package:sellybot/core/theme.dart';
import 'package:sellybot/features/merchants/calls_screen.dart';
import 'package:sellybot/main.dart' as app;
import 'package:sellybot/router.dart';
import 'package:sellybot/ui/kit.dart' show Api, JsonRead, SearchBox;

const pass = String.fromEnvironment('SB_PASS');

void main() {
  final binding = IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  Future<void> wait(WidgetTester t, [int ms = 2500]) async {
    for (var i = 0; i < ms ~/ 100; i++) {
      await t.pump(const Duration(milliseconds: 100));
    }
  }

  testWidgets('«📞 تجارب محتاجة مكالمة»', (t) async {
    final errors = <String>[];
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    // ignore: avoid_print
    void say(String s) => print('SAY $s');
    await app.main();
    final orig = FlutterError.onError;
    FlutterError.onError = (d) => errors.add('[$at] ${d.exceptionAsString().split('\n').first}');
    try {
      await wait(t, 4000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();

      String textOf(Widget w) => w is Text ? (w.data ?? w.textSpan?.toPlainText() ?? '') : w is RichText ? w.text.toPlainText() : '';
      Finder withText(Pattern p) => find.byWidgetPredicate((w) => (w is Text || w is RichText) && textOf(w).contains(p));
      Future<bool> waitFor(Finder f, [int ms = 12000]) async {
        for (var i = 0; i < ms ~/ 200; i++) {
          if (f.evaluate().isNotEmpty) return true;
          await wait(t, 200);
        }
        return f.evaluate().isNotEmpty;
      }

      final cards = find.byWidgetPredicate((w) => w.key is ValueKey<String> && (w.key as ValueKey<String>).value.startsWith('cl-'));
      String cardText(Finder card) => find.descendant(of: card, matching: find.byType(Text)).evaluate().map((e) => textOf(e.widget)).join(' | ');
      String nameOf(Finder card) => textOf(find.descendant(of: card, matching: find.byType(Text)).evaluate().first.widget);

      step('admin sign in');
      if (Session.I.state != SessionState.admin) {
        try {
          await Session.I.login('admin', pass);
        } catch (e) {
          say('sign-in error: $e');
        }
        await wait(t, 4000);
      }
      expect(Session.I.state, SessionState.admin);
      await ThemeChoice.I.set(ThemeMode.light);
      await Badges.I.refresh();
      final waiting = Badges.I.n('calls'), asked = Badges.I.n('callsAsked');
      say('badges: calls $waiting, callsAsked $asked');
      expect(waiting, greaterThan(10), reason: 'follow.mjs left more than a page waiting');
      expect(asked, greaterThan(0), reason: 'follow.mjs left asks');

      step('«الرئيسية»: the «ظبطهولي» card');
      router.go('/home');
      final card = find.byKey(const ValueKey('callsWarn'));
      expect(await waitFor(card), isTrue, reason: 'the 📞 card on the home');
      final ct = cardText(card);
      say('home card: $ct');
      expect(ct, contains('«ظبطهولي»'));
      await wait(t, 800);
      await binding.takeScreenshot('calls-home');

      step('the card opens the list');
      await t.tap(card);
      await wait(t, 1000);
      expect(find.byType(TrialCallsScreen), findsOneWidget);
      expect(await waitFor(cards), isTrue, reason: 'the list loaded');
      await wait(t, 800);
      final first = cardText(cards.first);
      say('first card: $first');
      expect(first, contains('🙋 طلب مساعدة'), reason: 'the ones who asked come first');
      expect(first, contains('📞 اتصل'));
      expect(first, contains('✓ اتكلمت معاه'));
      expect(withText('⏳ مستنيين مكالمة').evaluate().isNotEmpty, isTrue);
      await binding.takeScreenshot('calls-list-light');

      step('«عايز: …» on the cards: the answer to «عايزنا نظبطلك إيه؟» (2026-12-12)');
      final box = find.descendant(of: find.byType(SearchBox), matching: find.byType(TextField));
      await t.enterText(box, 'مطبخ ياسمين');
      await wait(t, 2500);
      expect(await waitFor(withText('عايز: 🛍️ متجري')), isTrue, reason: 'he answered 1 («متجري»)');
      await t.enterText(box, 'ورشة النجار');
      await wait(t, 2500);
      expect(await waitFor(withText('عايز: 🤖 المساعد (البوت)')), isTrue, reason: 'he answered 2 (the assistant only)');
      expect(withText('عايز: 🛍️ متجري').evaluate().isEmpty, isTrue);
      await binding.takeScreenshot('calls-want');
      await t.enterText(box, '');
      await wait(t, 2500);

      step('search «تجربة رقم 1»');
      await t.enterText(box, 'تجربة رقم 1');
      await wait(t, 2500);
      // the list builds lazily: scroll to see every card the search kept, then back to the top (the search box)
      final seen = <String>[];
      for (var i = 0; i < 6; i++) {
        for (final e in cards.evaluate()) {
          final n = nameOf(find.byWidget(e.widget));
          if (!seen.contains(n)) seen.add(n);
        }
        if (seen.length >= 4 || cards.evaluate().isEmpty) break;
        await t.drag(find.ancestor(of: cards.first, matching: find.byType(Scrollable)).first, const Offset(0, -300));
        await wait(t, 600);
      }
      if (cards.evaluate().isNotEmpty) {
        await t.drag(find.ancestor(of: cards.first, matching: find.byType(Scrollable)).first, const Offset(0, 3000));
        await wait(t, 800);
      }
      final found = seen;
      say('found: $found');
      expect(found.length, 4);
      expect(found.every((n) => n.startsWith('تجربة رقم 1')), isTrue);
      await t.enterText(box, '');
      await wait(t, 2500);

      step('«✓ اتكلمت معاه» with a note');
      final name = nameOf(cards.first);
      say('marking: $name');
      final done = find.descendant(of: cards.first, matching: find.widgetWithText(OutlinedButton, '✓ اتكلمت معاه'));
      await t.ensureVisible(done);
      await wait(t, 500);
      await t.tap(done);
      await wait(t, 1200);
      expect(withText('اتكلمت مع «$name»؟').evaluate().isNotEmpty, isTrue, reason: 'the app\'s own dialog');
      await t.enterText(find.descendant(of: find.byType(Dialog), matching: find.byType(TextField)), 'كلمته من الأبلكيشن');
      await binding.takeScreenshot('calls-done-dialog');
      await t.tap(find.descendant(of: find.byType(Dialog), matching: find.widgetWithText(FilledButton, '✓ اتكلمت معاه')));
      await wait(t, 3000);
      final names = cards.evaluate().map((e) => nameOf(find.byWidget(e.widget))).toList();
      expect(names.contains(name), isFalse, reason: 'it left «مستنيين مكالمة»');
      await Badges.I.refresh();
      expect(Badges.I.n('calls'), waiting - 1, reason: 'the menu\'s count went down');

      step('«✓ اتكلّموا»');
      await t.tap(withText('✓ اتكلّموا').first);
      await wait(t, 2500);
      final d = cardText(cards.first);
      say('done card: $d');
      expect(d, contains(name));
      expect(d, contains('✓ اتكلمنا · admin'));
      expect(d, contains('كلمته من الأبلكيشن'));
      await binding.takeScreenshot('calls-done-light');

      step('«↩️ رجّعه للقايمة»');
      // the bar under the list («علّم على اللي عايز تبعتلهم») can sit over the card's last row: bring the button up first
      final back = find.descendant(of: cards.first, matching: find.widgetWithText(OutlinedButton, '↩️ رجّعه للقايمة'));
      await t.ensureVisible(back);
      await wait(t, 500);
      await t.tap(back);
      await wait(t, 2500);
      await Badges.I.refresh();
      expect(Badges.I.n('calls'), waiting, reason: 'back on the list');

      // one WhatsApp message to many (2026-12-07): a tick, «علّم على الكل» (every page), the bar → «رسالة للتجار» with the
      // ready message made for them in the box and «📞 مقترحة» first
      step('a tick on a card, the bar');
      await t.tap(withText('⏳ مستنيين مكالمة').first);
      await wait(t, 2500);
      await t.drag(find.ancestor(of: cards.first, matching: find.byType(Scrollable)).first, const Offset(0, 3000));
      await wait(t, 600);
      final tick = find.descendant(of: cards.first, matching: find.byType(Checkbox));
      await t.ensureVisible(tick);
      await wait(t, 400);
      await t.tap(tick);
      await wait(t, 600);
      expect(withText('معلّم على تاجر واحد').evaluate().isNotEmpty, isTrue, reason: 'the bar counts one');
      expect(withText('✉️ ابعتلهم (').evaluate().isNotEmpty, isTrue);

      step('«علّم على الكل»');
      final got = await Api.I.sa('trial-calls', q: {'ids': '1', 'f': 'wait'});
      final ids = got.l('all').length, phones = got.l('ids').length;   // every one is ticked; the message goes to the ones with a number
      say('in «مستنيين مكالمة»: $ids, with a number: $phones');
      await t.drag(find.ancestor(of: cards.first, matching: find.byType(Scrollable)).first, const Offset(0, 3000));
      await wait(t, 600);
      await t.tap(find.byKey(const ValueKey('calls-all')));
      await wait(t, 2500);
      String digits(String s) => s.replaceAllMapped(RegExp('[٠-٩]'), (m) => '${'٠١٢٣٤٥٦٧٨٩'.indexOf(m[0]!)}').replaceAll(RegExp(r'\D'), '');
      final bar = textOf(withText('معلّم على').evaluate().first.widget); // a Text and the RichText under it both match
      say('bar: $bar');
      expect(digits(bar.split('(').first), '$ids', reason: 'every page, not only this one');
      await binding.takeScreenshot('calls-ticked');

      step('«✉️ ابعتلهم» → «رسالة للتجار»');
      await t.tap(find.byKey(const ValueKey('calls-send')));
      await wait(t, 3500);
      expect(await waitFor(withText('📞 مقترحة للي محتاجين مكالمة')), isTrue, reason: 'its three ready messages first');
      final box2 = find.byWidgetPredicate((w) => w is TextField && (w.controller?.text ?? '').contains('رد هنا بكلمة «ظبطهولي»'));
      expect(box2, findsOneWidget, reason: '«🤝 نظبطهولك سوا» in the box');
      expect(withText('معلّم على').evaluate().map((e) => textOf(e.widget)).any((x) => digits(x.split('(').first) == '$phones'), isTrue, reason: 'the ones with a number come ticked');
      await binding.takeScreenshot('calls-to-phones');
      router.go('/merchants/calls');
      await wait(t, 2500);

      step('dark');
      await t.tap(withText('⏳ مستنيين مكالمة').first);
      await wait(t, 2000);
      await ThemeChoice.I.set(ThemeMode.dark);
      await wait(t, 1500);
      await binding.takeScreenshot('calls-list-dark');
      await ThemeChoice.I.set(ThemeMode.light);

      step('«المزيد» › التجار');
      router.go('/more');
      await wait(t, 2000);
      expect(await waitFor(withText('تجارب محتاجة مكالمة')), isTrue);
      await t.ensureVisible(withText('تجارب محتاجة مكالمة').first);
      await wait(t, 800);
      await binding.takeScreenshot('calls-more');
      await ThemeChoice.I.set(ThemeMode.system);
    } catch (e, st) {
      // ignore: avoid_print
      print('TEST FAILED at [$at]: $e\n$st');
      try {
        await binding.takeScreenshot('calls-FAIL');
      } catch (_) {}
      FlutterError.onError = orig;
      rethrow;
    }
    FlutterError.onError = orig;
    if (errors.isNotEmpty) {
      // ignore: avoid_print
      print('DRAWING ERRORS:\n${errors.toSet().join('\n')}');
    }
    expect(errors.toSet().toList(), isEmpty, reason: 'drawing errors on «تجارب محتاجة مكالمة»');
  });
}

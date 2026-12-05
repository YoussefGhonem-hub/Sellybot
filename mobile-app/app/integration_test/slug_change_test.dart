// The CRO review (2026-12-05), with the user's yes: «المساعد» ← «🔗 لينك الشات بتاعك» changes the id in the chat link
// (SlugChange.cs), the old one keeps working; «موقع تاني» ← «لينك الشات» leads there. A new account each run:
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/slug_change_test.dart --no-enable-impeller \
//     --dart-define=SB_BASE=http://localhost:5950
import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/me.dart';
import 'package:sellybot/core/session.dart';
import 'package:sellybot/main.dart' as app;
import 'package:sellybot/router.dart';

void main() {
  final binding = IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  Future<void> wait(WidgetTester t, [int ms = 2500]) async {
    for (var i = 0; i < ms ~/ 100; i++) {
      await t.pump(const Duration(milliseconds: 100));
    }
  }

  testWidgets('«🔗 لينك الشات بتاعك»: the id changes, the old link stays', (t) async {
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    await app.main();
    final errors = <String>[];
    final orig = FlutterError.onError;
    FlutterError.onError = (d) => errors.add('[$at] ${d.exceptionAsString().split('\n').first}');
    try {
      await wait(t, 4000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();
      bool shows(Pattern p) => find.byWidgetPredicate((w) => w is Text && ((w.data ?? w.textSpan?.toPlainText() ?? '').contains(p)), skipOffstage: false).evaluate().isNotEmpty;
      // the list builds lazily: drag down until [text] is there (store_tabs_test.dart's scrollTo)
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

      Finder box(String l) => find.byWidgetPredicate((w) => w is TextField && (w.decoration?.labelText ?? '').contains(l), skipOffstage: false);

      step('a new account');
      if (Session.I.state != SessionState.signedOut) {
        await Session.I.logout();
        await wait(t, 2000);
      }
      final stamp = DateTime.now().millisecondsSinceEpoch;
      await Session.I.signup(name: 'Slug Test', email: 'slugapp$stamp@test.local', phone: '01001234577', password: 'store-pass-123');
      for (var i = 0; i < 40 && Session.I.state != SessionState.merchant; i++) {
        await wait(t, 250);
      }
      expect(Session.I.state, SessionState.merchant);
      await Me.I.reload();
      final old = Me.I.slug;
      expect(RegExp(r'^slug-test-\d{4}$').hasMatch(old), true, reason: 'made from the name: $old');

      step('«المساعد»: the box with the id now');
      router.go('/m/assistant');
      await wait(t, 2500);
      await scrollTo('🔗 لينك الشات بتاعك');
      expect(shows('🔗 لينك الشات بتاعك'), true);
      final slugBox = box('آخر لينك الشات');
      expect(slugBox.evaluate().length, 1);
      expect(t.widget<TextField>(slugBox).controller!.text, old);

      step('typing: capitals, spaces and signs go');
      await t.ensureVisible(slugBox);
      await wait(t, 300);
      await t.enterText(slugBox, 'Rose Shop!');
      await wait(t, 300);
      expect(t.widget<TextField>(slugBox).controller!.text, 'roseshop');

      step('another store\'s id: the server says so');
      t.widget<TextField>(slugBox).controller!.text = 'nour-shop';
      await wait(t, 300);
      final go = find.text('غيّر اللينك', skipOffstage: false);
      await t.ensureVisible(go);
      await t.tap(go);
      await wait(t, 2500);
      expect(shows('مستخدم لمتجر تاني'), true);
      expect(Me.I.slug, old);

      step('a free id: changed');
      final next = 'app-rose-${stamp % 100000}';
      t.widget<TextField>(slugBox).controller!.text = next;
      await wait(t, 300);
      await t.ensureVisible(go);
      await t.tap(go);
      for (var i = 0; i < 40 && Me.I.slug != next; i++) {
        await wait(t, 250);
      }
      await wait(t, 800);
      expect(Me.I.slug, next);
      expect(shows('لسه شغال'), true, reason: 'the old link «لسه شغال»');
      expect(shows('?store=$next'), true);

      step('«موقع تاني» ← «لينك الشات»: the new link, and the way to the box');
      router.go('/m/install?tab=link');
      await wait(t, 2500);
      final copy = find.byWidgetPredicate((w) => w is SelectableText && (w.data ?? '').endsWith('?store=$next'), skipOffstage: false);   // CopyBox
      expect(copy.evaluate().length, 1, reason: 'the new link in the copy box');
      final lead = find.textContaining('غيّره من «المساعد»', skipOffstage: false);
      expect(lead.evaluate().length, 1);
      await t.ensureVisible(lead);
      await t.tap(lead);
      await wait(t, 2000);
      expect(box('اسم المساعد').evaluate().isNotEmpty, true, reason: '«المساعد» opened');
      await scrollTo('🔗 لينك الشات بتاعك');
      step('done');
    } catch (e, st) {
      // ignore: avoid_print
      print('FAILED AT: $at: $e\n$st');
      FlutterError.onError = orig;
      rethrow;
    }
    FlutterError.onError = orig;
    // ignore: avoid_print
    if (errors.isNotEmpty) print('DRAWING ERRORS:\n${errors.toSet().join('\n')}');
    expect(errors, isEmpty);
  });
}

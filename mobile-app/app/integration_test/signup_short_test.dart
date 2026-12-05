// The CRO review (2026-12-05): «يلا نبدأ 🚀» on the phone asks for 4 things like the website (store name, email, WhatsApp number,
// password), no «معرّف المتجر»: the server makes it from the name (an Arabic name → store-1234). A new account each run:
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/signup_short_test.dart --no-enable-impeller \
//     --dart-define=SB_BASE=http://localhost:5950
import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/json.dart';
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

  testWidgets('«يلا نبدأ»: 4 fields, the store id made by the server', (t) async {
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
      bool label(String l) => find.byWidgetPredicate((w) => w is TextField && (w.decoration?.labelText ?? '').contains(l), skipOffstage: false).evaluate().isNotEmpty;

      step('signed out, the form');
      if (Session.I.state != SessionState.signedOut) {
        await Session.I.logout();
        await wait(t, 2000);
      }
      router.go('/signup');
      await wait(t, 2500);
      expect(shows('يلا نبدأ'), true);
      expect(label('معرّف المتجر'), false, reason: 'no store id field');
      expect(find.byType(TextField, skipOffstage: false).evaluate().length, 4, reason: 'name, email, phone, password');
      for (final l in ['اسم المتجر', 'الإيميل', 'رقمك على الواتساب', 'الباسورد']) {
        expect(label(l), true, reason: l);
      }

      step('a too-short password is refused on the phone');
      Finder box(String l) => find.byWidgetPredicate((w) => w is TextField && (w.decoration?.labelText ?? '').contains(l), skipOffstage: false);
      final stamp = DateTime.now().millisecondsSinceEpoch;
      await t.enterText(box('اسم المتجر'), 'بوتيك الورد');
      await t.enterText(box('الإيميل'), 'short$stamp@test.local');
      await t.enterText(box('رقمك على الواتساب'), '01001234567');
      await t.enterText(box('الباسورد'), 'short');
      FocusManager.instance.primaryFocus?.unfocus();
      await wait(t, 600);
      final go = find.text('إنشاء الحساب ←', skipOffstage: false);
      await t.ensureVisible(go);
      await t.tap(go);
      await wait(t, 1200);
      expect(shows('الباسورد لازم يكون 8 حروف على الأقل'), true);

      step('the account is made, with a store id from the server');
      await t.ensureVisible(box('الباسورد'));
      await wait(t, 400);
      // a second enterText into the same hidden field doesn't reach it on the emulator (the first one does): the text goes in directly
      t.widget<TextField>(box('الباسورد')).controller!.text = 'store-pass-123';
      await wait(t, 400);
      FocusManager.instance.primaryFocus?.unfocus();
      await wait(t, 800);
      final vals = find.byType(TextField, skipOffstage: false).evaluate().map((e) => '${(e.widget as TextField).decoration?.labelText}=${(e.widget as TextField).controller?.text.length}').toList();
      // ignore: avoid_print
      print('FIELDS $vals');
      await t.ensureVisible(go);
      await wait(t, 400);
      await t.tap(go, warnIfMissed: true);
      for (var i = 0; i < 60 && Session.I.state != SessionState.merchant; i++) {
        await wait(t, 250);
      }
      final said = find.byWidgetPredicate((w) => w is Text && (w.data ?? '').length > 12, skipOffstage: false).evaluate().map((e) => (e.widget as Text).data).where((x) => !(x ?? '').contains('رقمك الشخصي')).toList();
      expect(Session.I.state, SessionState.merchant, reason: 'on screen: $said');
      await wait(t, 2500);
      final slug = Me.I.slug;
      expect(RegExp(r'^store-\d{4}$').hasMatch(slug), true, reason: 'an Arabic name → store-1234: $slug');
      expect(Me.I.value.s('name'), 'بوتيك الورد');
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

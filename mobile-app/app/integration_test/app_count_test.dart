// «📈 نشاط التجار» → «📱 الأبلكيشن» (the user, 2026-12-07: «عايز اعرف من عند الادمن كام واحد نزل الابلكيشن»), the twin of
// admin-growth.js MA_APP: who signed in from the phone app, Android / iPhone, opened lately; a tile filters the list; the gift codes line.
// reg2 (site 5940) after D:/sellystore-work/reg2/appcount.mjs (it signs up «عدّاد and / ios / web <tag>»):
//   adb -s emulator-5562 reverse tcp:5940 tcp:5940
//   flutter drive -d emulator-5562 --driver=test_driver/integration_test.dart --target=integration_test/app_count_test.dart --no-enable-impeller \
//     --dart-define=SB_BASE=http://localhost:5940 --dart-define=SB_PASS=<admin password>
import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/api.dart';
import 'package:sellybot/core/json.dart';
import 'package:sellybot/core/session.dart';
import 'package:sellybot/main.dart' as app;
import 'package:sellybot/router.dart';

const pass = String.fromEnvironment('SB_PASS');

void main() {
  final binding = IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  Future<void> wait(WidgetTester t, [int ms = 2500]) async {
    for (var i = 0; i < ms ~/ 100; i++) {
      await t.pump(const Duration(milliseconds: 100));
    }
  }

  testWidgets('«📱 الأبلكيشن» on the merchants activity', (t) async {
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    await app.main();
    try {
      await wait(t, 4000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();
      String lat(String x) => x.replaceAllMapped(RegExp('[٠-٩]'), (m) => '${'٠١٢٣٤٥٦٧٨٩'.indexOf(m[0]!)}');
      Finder txt(Pattern p) => find.byWidgetPredicate((w) => w is Text && (w.data ?? '').contains(p), skipOffstage: false);

      step('admin sign in');
      if (Session.I.state != SessionState.admin) {
        await Session.I.login('admin', pass);
        await wait(t, 5000);
      }
      expect(Session.I.state, SessionState.admin);

      // what the server says, to count against
      final d = await Api.I.sa('merchants');
      final all = d.ls('merchants');
      final want = {
        'دخلوا من الأبلكيشن': all.where((m) => m.b('appEver')).length,
        'أندرويد': all.where((m) => m.b('appAndroid')).length,
        'آيفون': all.where((m) => m.b('appIos')).length,
        'فتحوه آخر ٧ أيام': all.where((m) => m.i('app7') > 0).length,
        'فتحوه آخر ٣٠ يوم': all.where((m) => m.i('app30') > 0).length,
      };
      final ios = all.firstWhere((m) => m.b('appIos') && m.s('name').startsWith('عدّاد ios'));
      final and = all.firstWhere((m) => m.b('appAndroid') && m.s('name').startsWith('عدّاد and'));

      step('«نشاط التجار»');
      router.go('/merchants/activity');
      await wait(t, 6000);
      expect(txt('📱 الأبلكيشن').evaluate().isNotEmpty, true, reason: 'the card');
      for (final e in want.entries) {
        // a tile = a Column of the count and «<icon> <label>»
        final label = txt(RegExp('^\\S+ ${RegExp.escape(e.key)}\$'));
        expect(label.evaluate().isNotEmpty, true, reason: 'tile ${e.key}');
        final col = find.ancestor(of: label.first, matching: find.byType(Column)).first;
        final n = find.descendant(of: col, matching: find.byType(Text)).evaluate().map((x) => lat((x.widget as Text).data ?? '')).first;
        expect(int.tryParse(n.replaceAll(RegExp(r'\D'), '')), e.value, reason: 'tile ${e.key} = ${e.value} (shows $n)');
      }
      final gift = find.byKey(const ValueKey('ma-app-gift'));
      expect(gift.evaluate().isNotEmpty, true, reason: 'the gift codes line');
      expect(((t.widget(gift) as Text).data ?? '').contains('أكواد هدية الأبلكيشن'), true);
      expect(txt('🍎 آيفون: ').evaluate().isEmpty, true, reason: 'no app line before a tap');
      await binding.takeScreenshot('appcount-app');

      step('🍎 آيفون filters the list');
      final tile = txt(RegExp(r'^\S+ آيفون$')).first;
      await t.ensureVisible(tile);
      await wait(t, 500);
      await t.tap(tile);
      await wait(t, 1500);
      expect(txt('🍎 آيفون: ').evaluate().isNotEmpty, true, reason: 'the line under the app card');
      expect(txt('🏪 عملوا متاجر: ').evaluate().isEmpty, true, reason: 'the channels card has no line now');
      final vlist = find.byWidgetPredicate((w) => w is Scrollable && w.axisDirection == AxisDirection.down);
      var seenIos = false, seenAnd = false;
      for (var i = 0; i < 10; i++) {
        seenIos = seenIos || txt(ios.s('name')).evaluate().isNotEmpty;
        seenAnd = seenAnd || txt(and.s('name')).evaluate().isNotEmpty;
        await t.drag(vlist.last, const Offset(0, -400), warnIfMissed: false);
        await wait(t, 400);
      }
      expect(seenIos, true, reason: 'the iPhone owner is listed');
      expect(seenAnd, false, reason: 'the Android owner is not');
      await binding.takeScreenshot('appcount-app-ios');
      // ignore: avoid_print
      print('SAY ALL GOOD');
    } catch (e) {
      // ignore: avoid_print
      print('SAY FAILED at «$at»: $e');
      rethrow;
    }
  });
}

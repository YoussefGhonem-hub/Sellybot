// «❓ أسئلة المساعد ماعرفش يرد عليها»: «مين سأل» under each question (the user, 2026-12-07: «لو الرساله دي جت من الواتس او الماسنجر نذكر اسم
// الشخص اللي بعت الرساله والبوت ماردش»), the twin of dashboard.html gapWho: each customer's name and channel; a tap opens the chat.
// reg2 (site 5940) after D:/sellystore-work/reg2/gapwho.mjs, with the question open again and «محادثاتي» on for nour-shop (InboxTesters).
//   adb -s emulator-5562 reverse tcp:5940 tcp:5940
//   flutter drive -d emulator-5562 --driver=test_driver/integration_test.dart --target=integration_test/gaps_who_test.dart --no-enable-impeller \
//     --dart-define=SB_BASE=http://localhost:5940 --dart-define=SB_OWNER=<owner email> --dart-define=SB_OWNER_PASS=<password>
import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/session.dart';
import 'package:sellybot/main.dart' as app;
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

  testWidgets('«مين سأل» on the unanswered questions', (t) async {
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    await app.main();
    try {
      await wait(t, 4000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();
      String plain(Widget w) => w is Text ? (w.data ?? w.textSpan?.toPlainText() ?? '') : w is RichText ? w.text.toPlainText() : '';
      Finder txt(Pattern p) => find.byWidgetPredicate((w) => (w is Text || w is RichText) && plain(w).contains(p), skipOffstage: false);
      final vlist = find.byWidgetPredicate((w) => w is Scrollable && w.axisDirection == AxisDirection.down);
      Future<void> reveal(Finder f) async {
        for (var i = 0; i < 20 && f.hitTestable().evaluate().isEmpty; i++) {
          await t.drag(vlist.first, const Offset(0, -300), warnIfMissed: false);
          await wait(t, 400);
        }
      }

      step('owner sign in');
      if (Session.I.state != SessionState.merchant) {
        await Session.I.login(owner, ownerPass);
        await wait(t, 5000);
      }
      expect(Session.I.state, SessionState.merchant);

      step('«علّم مساعدك»');
      router.go('/m/data');
      await wait(t, 6000);
      final q = txt('عندكم فرع في طنطا؟');
      await reveal(q);
      expect(q.evaluate().isNotEmpty, true, reason: 'the open question');
      final who = txt('مين سأل:');
      await reveal(who);
      expect(who.evaluate().isNotEmpty, true, reason: '«مين سأل» under it');
      for (final n in ['سارة واتساب', 'منى عادل واتساب', '01055550002 واتساب', 'Ahmed Ali ماسنجر', 'زبون على المسنجر ماسنجر']) {
        expect(txt(n).evaluate().isNotEmpty, true, reason: n);
      }
      await binding.takeScreenshot('gapwho-app');

      step('a name opens the chat');
      final mona = txt('منى عادل واتساب').first;
      await reveal(mona);
      await t.tap(mona);
      await wait(t, 5000);
      expect(router.state.uri.path, '/m/chat');
      expect(router.state.uri.queryParameters['chan'], 'wa0');
      expect(router.state.uri.queryParameters['chat'], '201055550001');
      expect(txt('منى عادل').evaluate().isNotEmpty, true, reason: 'her chat, by her WhatsApp name');
      await binding.takeScreenshot('gapwho-app-chat');
      // ignore: avoid_print
      print('SAY ALL GOOD');
    } catch (e) {
      // ignore: avoid_print
      print('SAY FAILED at «$at»: $e');
      rethrow;
    }
  });
}

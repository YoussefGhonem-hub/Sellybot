// The CRO review (2026-12-04), the app's twins:
// - «❓ أسئلة المساعد ماعرفش يرد عليها» on «علّم مساعدك» (GapsCard, api/gaps.ashx): answer one (it goes into the data), «مش مهم» asks
//   first, and with data and nothing waiting the card says «لسه مفيش ✓».
// - «الجديد في Sellybot» seen per account (NewsSeen, app.ashx whats-new «seen» / news-seen): what the account saw elsewhere counts on
//   the phone, and what the phone sees reaches the account.
// The host seeds two open questions for the owner's store and the account's «seen» first (reg-b gaps41.ps1). Owner only:
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/gaps_news_test.dart --no-enable-impeller \
//     --dart-define=SB_BASE=http://localhost:5950 --dart-define=SB_OWNER=<owner email> --dart-define=SB_OWNER_PASS=<password>
import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/api.dart';
import 'package:sellybot/core/json.dart';
import 'package:sellybot/core/session.dart';
import 'package:sellybot/main.dart' as app;
import 'package:sellybot/merchant/base/news_screen.dart';
import 'package:sellybot/router.dart';
import 'package:shared_preferences/shared_preferences.dart';

const owner = String.fromEnvironment('SB_OWNER');
const ownerPass = String.fromEnvironment('SB_OWNER_PASS');

void main() {
  final binding = IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  Future<void> wait(WidgetTester t, [int ms = 2500]) async {
    for (var i = 0; i < ms ~/ 100; i++) {
      await t.pump(const Duration(milliseconds: 100));
    }
  }

  testWidgets('«أسئلة المساعد» on the phone + «الجديد» seen per account', (t) async {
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

      step('sign in');
      if (Session.I.state != SessionState.merchant) {
        await Session.I.login(owner, ownerPass);
        await wait(t, 3000);
      }
      expect(Session.I.state, SessionState.merchant);

      step('«الجديد»: the account had seen up to the third entry, the phone nothing');
      await (await SharedPreferences.getInstance()).remove('sb.m.news.seen');
      final l = await NewsSeen.load();
      final wn = asJson(await Api.I.app('whats-new'));
      final ids = wn.ls('items').map((e) => e.s('id')).toList();
      expect(wn.s('seen').isNotEmpty, true, reason: 'the host set the account\'s «seen»');
      final seen = await NewsSeen.get();
      expect(l.any((e) => e.s('id') == seen) || !ids.contains(seen), true, reason: 'one of the entries the phone shows: $seen');
      expect(ids.indexOf(seen) >= ids.indexOf(wn.s('seen')), true, reason: 'not newer than what the account saw');
      expect(seen == l.first.s('id'), false, reason: 'the newest entries are still new');

      step('«الجديد»: opening the list on the phone moves the account');
      router.go('/m/news');
      await wait(t, 3000);
      final after = asJson(await Api.I.app('whats-new'));
      expect(after.s('seen'), l.first.s('id'), reason: 'the account keeps what the phone saw');
      expect(await NewsSeen.get(), l.first.s('id'));

      step('«علّم مساعدك»: the questions waiting');
      router.go('/m/data');
      await wait(t, 3500);
      expect(shows('أسئلة المساعد ماعرفش يرد عليها (٢)'), true);
      expect(shows('عندكم توصيل لأسوان؟'), true);
      expect(shows('سأله ٣ زباين على واتساب و ماسنجر') || shows('سأله ٣ زباين على واتساب وماسنجر'), true);

      step('an empty answer is refused');
      final add = find.text('✓ ضيف الإجابة', skipOffstage: false).first;
      await t.ensureVisible(add);
      await wait(t, 500);
      await t.tap(add);
      await wait(t, 800);
      expect(shows('اكتب الإجابة الأول'), true);
      await wait(t, 3000);

      step('answer the first one');
      final box = find.widgetWithText(TextField, 'الإجابة', skipOffstage: false).first;
      await t.ensureVisible(box);
      await t.enterText(box, 'أيوه بنوصّل لأسوان في ٤ أيام، والشحن ٩٠ جنيه');
      await wait(t, 500);
      FocusManager.instance.primaryFocus?.unfocus();
      await wait(t, 800);
      final add2 = find.text('✓ ضيف الإجابة', skipOffstage: false).first;
      await t.ensureVisible(add2);
      await wait(t, 400);
      await t.tap(add2);
      for (var i = 0; i < 40 && !shows('أسئلة المساعد ماعرفش يرد عليها (١)'); i++) {
        await wait(t, 250);
      }
      expect(shows('عندكم توصيل لأسوان؟'), false, reason: 'answered');
      final titles = find.byWidgetPredicate((w) => w is Text && (w.data ?? '').contains('أسئلة المساعد'), skipOffstage: false).evaluate().map((e) => (e.widget as Text).data).toList();
      expect(shows('أسئلة المساعد ماعرفش يرد عليها (١)'), true, reason: 'one left: $titles');
      final kn = asJson(await Api.I.get('knowledge.ashx')).ls('items');
      expect(kn.isNotEmpty, true, reason: 'the answer went into the data');

      step('«مش مهم» asks first; «سيبه» keeps it');
      final skip = find.text('مش مهم', skipOffstage: false).first;
      await t.ensureVisible(skip);
      await t.tap(skip);
      await wait(t, 1000);
      expect(shows('تشيل السؤال ده؟'), true);
      await t.tap(find.text('سيبه'));
      await wait(t, 1000);
      expect(shows('ممكن أدفع بفودافون كاش؟'), true, reason: 'kept');

      step('«مش مهم» → «شيله»');
      await t.tap(find.text('مش مهم', skipOffstage: false).first);
      await wait(t, 1000);
      await t.tap(find.text('شيله'));
      await wait(t, 3000);
      expect(shows('ممكن أدفع بفودافون كاش؟'), false, reason: 'gone');
      expect(shows('لسه مفيش ✓'), true, reason: 'data, nothing waiting: the empty line');
      expect(shows('أسئلة المساعد ماعرفش يرد عليها'), true);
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

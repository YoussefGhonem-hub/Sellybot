// The admin «مسنجر وإنستجرام» link warnings (LinkWarn in features/meta/meta_screen.dart, the web's askWarn): a box the width of
// its place on a phone, the part before the first «: » as its bold title, Facebook's English between Unicode isolates; light
// and dark, no drawing error (it was a one-line pill, the user 2026-12-05).
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/theme.dart';
import 'package:sellybot/features/meta/meta_screen.dart';

const _moderate = '⚠️ الربط تم، بس فيسبوك ماوافقش يبعتلنا الرسايل: حساب Sellybot عنده «الرسائل» بس على الصفحة دي، وفيسبوك مش بيبعت رسايل '
    'الصفحة غير لحد عنده «نشاط المجتمع» كمان. فعّل «نشاط المجتمع» لحساب Sellybot من «الوصول إلى الصفحة» ← «الأشخاص الذين لديهم حق '
    'الوصول إلى المهام»، وبعدها دوس «🔄 جدّد الربط».';
const _english = '⚠️ آخر رد على كومنت مااتنشرش: فيسبوك رفض الطلب: (#200) Permissions error: the Page must grant '
    'pages_manage_engagement and pages_read_user_content to reply to comments on its posts (403 #200).';
const _plain = '⚠️ الربط بفيسبوك وقف (الصلاحية اتشالت، أو الباسورد اتغيّر). اربط تاني من «مسنجر وإنستجرام».';

void main() {
  for (final b in Brightness.values) {
    testWidgets('long warnings wrap in their box on a phone (${b.name})', (t) async {
      t.view.physicalSize = const Size(1080, 2400);
      t.view.devicePixelRatio = 3;
      addTearDown(t.view.reset);
      await t.pumpWidget(MaterialApp(
        theme: sbTheme(b),
        home: Directionality(
          textDirection: TextDirection.rtl,
          child: Scaffold(
            body: Padding(
              padding: const EdgeInsets.all(16),
              child: Column(children: [
                // as in «صفحة Sellybot نفسها»: the name and its pill in a Wrap, the box under it
                Wrap(spacing: 8, children: const [Text('Sellybot'), Text('مربوط ✅')]),
                const SizedBox(height: 8),
                const LinkWarn(_moderate),
                const SizedBox(height: 8),
                const LinkWarn(_english),
                const SizedBox(height: 8),
                const LinkWarn(_plain),
              ]),
            ),
          ),
        ),
      ));
      await t.pumpAndSettle();
      expect(t.takeException(), isNull);

      final boxes = find.byType(LinkWarn);
      expect(boxes, findsNWidgets(3));
      for (var i = 0; i < 3; i++) {
        final r = t.getRect(boxes.at(i));
        expect(r.left >= 15.9 && r.right <= 360 - 15.9, isTrue, reason: 'box $i inside the screen: $r');
      }
      expect(t.getSize(boxes.at(0)).height, greaterThan(60), reason: 'the long one wraps onto several lines');

      // the titles: the part before «: »; the plain one (no «: ») is one line with its ⚠️
      expect(find.text('⚠️ الربط تم، بس فيسبوك ماوافقش يبعتلنا الرسايل'), findsOneWidget);
      expect(find.text('⚠️ آخر رد على كومنت مااتنشرش'), findsOneWidget);
      expect(find.text(_plain), findsOneWidget);

      // Facebook's English: one left-to-right piece between FSI … PDI
      final body = t.widget<Text>(find.descendant(of: boxes.at(1), matching: find.byType(Text)).last).data!;
      expect(body, contains('\u2068(#200) Permissions error: the Page must grant pages_manage_engagement and pages_read_user_content to reply to comments on its posts (403 #200).\u2069'));
      expect(body.startsWith('فيسبوك رفض الطلب: '), isTrue, reason: body);
    });
  }
}

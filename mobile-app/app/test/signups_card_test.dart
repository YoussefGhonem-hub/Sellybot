// «📅 اللي سجّلوا يوم بيوم» on the admin's home (SignupsCard, features/home/signups_card.dart, the user 2026-12-06):
// 14 bars, today picked first with who signed up, tap another day → its people, a day with nobody → the empty line;
// on a phone, light and dark, no drawing error.
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/theme.dart';
import 'package:sellybot/features/home/signups_card.dart';

Map<String, dynamic> _su() {
  final days = <Map<String, dynamic>>[];
  for (var i = 0; i < 14; i++) {
    final d = DateTime.utc(2026, 11, 23).add(Duration(days: i));
    final ymd = '${d.year}-${d.month.toString().padLeft(2, '0')}-${d.day.toString().padLeft(2, '0')}';
    days.add({'day': ymd, 'label': '${d.day}', 'n': 0, 'fb': 0, 'web': 0, 'other': 0, 'trial': 0, 'paid': 0, 'people': <Map<String, dynamic>>[]});
  }
  // 3 Dec (Thursday): one from the app who is trying
  days[10]
    ..['n'] = 1
    ..['other'] = 1
    ..['people'] = [
      {'id': 7, 'name': 'متجر سو تيست', 'slug': 'so', 'phone': '201063516160', 'at': '2026-12-03T18:46:00Z', 'src': 'other', 'trial': true, 'data': false, 'linked': false, 'asked': false, 'paid': false},
    ];
  // today, 6 Dec (Sunday): one from a Facebook ad who paid, one from the site with nothing yet and a long name
  days[13]
    ..['n'] = 2
    ..['fb'] = 1
    ..['web'] = 1
    ..['people'] = [
      {'id': 9, 'name': 'Second Owner', 'slug': 'b', 'phone': '971501234567', 'at': '2026-12-06T08:27:00Z', 'src': 'fb', 'trial': true, 'data': true, 'linked': true, 'asked': true, 'paid': true},
      {'id': 8, 'name': 'متجر بإسم طويل جدًا علشان نشوف إنه بيتقطع صح على الموبايل من غير ما يكسر الكارت', 'slug': 'a', 'phone': '', 'at': '2026-12-06T08:20:00Z', 'src': 'web', 'trial': false, 'data': false, 'linked': false, 'asked': false, 'paid': false},
    ];
  return {'days': days, 'today': 2, 'yesterday': 0, 'week': 3, 'total': 3};
}

void main() {
  for (final b in Brightness.values) {
    testWidgets('the card on a phone, pick a day (${b.name})', (t) async {
      t.view.physicalSize = const Size(1080, 2400);
      t.view.devicePixelRatio = 3;
      addTearDown(t.view.reset);
      await t.pumpWidget(MaterialApp(
        theme: sbTheme(b),
        home: Directionality(
          textDirection: TextDirection.rtl,
          child: Scaffold(body: SingleChildScrollView(padding: const EdgeInsets.all(16), child: SignupsCard(_su()))),
        ),
      ));
      await t.pumpAndSettle();
      expect(t.takeException(), isNull);

      // the line on top, in Arabic digits
      expect(find.text('النهارده ٢ · امبارح ٠ · آخر ٧ أيام ٣ · آخر ١٤ يوم ٣'), findsOneWidget);
      // 14 bars, today picked: its two people, newest first, with their phone and how far they got
      expect(find.byWidgetPredicate((w) => w.key is ValueKey && '${(w.key as ValueKey).value}'.startsWith('su-')), findsNWidgets(14));
      expect(find.text('الحد، ٦ ديسمبر: ٢ سجّلوا'), findsOneWidget);
      expect(find.text('📣 إعلان فيسبوك ١ · 🌐 من الموقع ١'), findsOneWidget);
      expect(find.text('Second Owner'), findsOneWidget);
      expect(find.text('+971501234567'), findsOneWidget);
      expect(find.text('💎 دفع'), findsOneWidget);
      expect(find.text('🔗 ربط قناة'), findsOneWidget);
      expect(find.text('لسه مابدأش'), findsOneWidget);
      expect(find.text('🎁 بيجرّب'), findsNothing); // paid: no «trying»

      // tap 3 Dec
      await t.tap(find.byKey(const ValueKey('su-2026-12-03')));
      await t.pumpAndSettle();
      expect(find.text('الخميس، ٣ ديسمبر: ١ سجّل'), findsOneWidget);
      expect(find.text('متجر سو تيست'), findsOneWidget);
      expect(find.text('🎁 بيجرّب'), findsOneWidget);
      expect(find.text('Second Owner'), findsNothing);

      // a day with nobody
      await t.tap(find.byKey(const ValueKey('su-2026-12-01')));
      await t.pumpAndSettle();
      expect(find.text('الثلاثاء، ١ ديسمبر: محدش سجّل').evaluate().isNotEmpty || find.textContaining('١ ديسمبر: محدش سجّل').evaluate().isNotEmpty, isTrue);
      expect(find.text('محدش سجّل اليوم ده'), findsOneWidget);
      expect(t.takeException(), isNull);
    });
  }

  testWidgets('no days from the server: no crash, no list', (t) async {
    await t.pumpWidget(MaterialApp(
      theme: sbTheme(Brightness.light),
      home: const Directionality(textDirection: TextDirection.rtl, child: Scaffold(body: SignupsCard({}))),
    ));
    await t.pumpAndSettle();
    expect(t.takeException(), isNull);
    expect(find.text('📅 اللي سجّلوا يوم بيوم'), findsOneWidget);
  });
}

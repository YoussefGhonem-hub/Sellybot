// «2027» (ui/new_year.dart, the user 2026-12-22): on until 10 January, the card's words before and after the day,
// a big show once a day for a home, a small one for a tab, nothing after the season; the card, the sky and the badge
// draw on a phone, light and dark, with no error.
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/theme.dart';
import 'package:sellybot/ui/new_year.dart';
import 'package:shared_preferences/shared_preferences.dart';

void main() {
  tearDown(() => NewYear.now = DateTime.now);

  test('the season and its words', () {
    NewYear.now = () => DateTime(2026, 12, 22, 10);
    expect(NewYear.I.on, isTrue);
    expect(NewYear.I.daysLeft, 10);
    expect(NewYear.I.title, '2027 على الأبواب');
    expect(NewYear.I.sub, startsWith('باقي ١٠ أيام'));
    NewYear.now = () => DateTime(2026, 12, 30, 23);
    expect(NewYear.I.sub, startsWith('باقي يومين'));
    NewYear.now = () => DateTime(2026, 12, 31, 23, 59);
    expect(NewYear.I.sub, startsWith('باقي يوم واحد'));
    NewYear.now = () => DateTime(2026, 12, 11);
    expect(NewYear.I.sub, startsWith('باقي ٢١ يوم'));
    NewYear.now = () => DateTime(2027, 1, 1, 0, 0, 5);
    expect(NewYear.I.arrived, isTrue);
    expect(NewYear.I.title, 'سنة سعيدة 2027');
    NewYear.now = () => DateTime(2027, 1, 10, 23, 59);
    expect(NewYear.I.on, isTrue);
    NewYear.now = () => DateTime(2027, 1, 11);
    expect(NewYear.I.on, isFalse);
  });

  test('a big show for a home once a day, a small one for a tab, none off season', () async {
    SharedPreferences.setMockInitialValues({});
    NewYear.now = () => DateTime(2026, 12, 22, 10);
    NewYear.I.show.value = null;
    await NewYear.I.opened('/m/home');
    expect(NewYear.I.show.value?.$1, SkyKind.full);
    NewYear.I.show.value = null;
    await NewYear.I.opened('/m/home');
    expect(NewYear.I.show.value, isNull, reason: 'the same launch');
    await NewYear.I.opened('/m/chats');
    expect(NewYear.I.show.value?.$1, SkyKind.small);
    NewYear.I.show.value = null;
    // already seen today (another launch, same day)
    SharedPreferences.setMockInitialValues({'ny2027./inbox': '2026-12-22'});
    await NewYear.I.opened('/inbox');
    expect(NewYear.I.show.value, isNull);
    NewYear.now = () => DateTime(2027, 1, 12);
    NewYear.I.play();
    await NewYear.I.opened('/stores');
    expect(NewYear.I.show.value, isNull);
  });

  for (final b in Brightness.values) {
    testWidgets('the card, the sky and the badge draw (${b.name})', (t) async {
      t.view.physicalSize = const Size(1080, 2400);
      t.view.devicePixelRatio = 3;
      addTearDown(t.view.reset);
      SharedPreferences.setMockInitialValues({});
      NewYear.now = () => DateTime(2026, 12, 22, 10);
      NewYear.I.hidden.value = false;
      await t.pumpWidget(MaterialApp(
        theme: sbTheme(b),
        home: Directionality(
          textDirection: TextDirection.rtl,
          child: NewYearLayer(
            child: Scaffold(body: ListView(padding: const EdgeInsets.all(16), children: const [NewYearBanner(), SizedBox(height: 40), Center(child: NewYearBadge())])),
          ),
        ),
      ));
      expect(find.text('2027 على الأبواب'), findsOneWidget);
      await t.tap(find.byType(NewYearBanner));
      for (var i = 0; i < 90; i++) {
        await t.pump(const Duration(milliseconds: 100));
      }
      expect(t.takeException(), isNull);
      expect(NewYear.I.show.value, isNull, reason: 'the show ends by itself');
      await t.tap(find.byTooltip('اخفي الكارت'));
      await t.pump();
      expect(find.text('2027 على الأبواب'), findsNothing);
    });
  }
}

// /m/calc drawn on a phone-sized screen, light and dark, in profit and in loss (the striped red part of the price bar), with no drawing error.
import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/theme.dart';
import 'package:sellybot/merchant/stats/calc_screen.dart';
import 'package:shared_preferences/shared_preferences.dart';

void main() {
  Future<void> show(WidgetTester t, Map<String, num> kept, Brightness b) async {
    SharedPreferences.setMockInitialValues({'sb.calc': jsonEncode(kept)});
    t.view.physicalSize = const Size(1080, 2400);
    t.view.devicePixelRatio = 3;
    addTearDown(t.view.reset);
    await t.pumpWidget(MaterialApp(
      theme: sbTheme(b),
      home: const Directionality(textDirection: TextDirection.rtl, child: CalcScreen()),
    ));
    await t.pumpAndSettle();
  }

  // the list builds what's on screen only: scroll to a text first
  Future<void> see(WidgetTester t, Finder f) async {
    await t.scrollUntilVisible(f, 300, scrollable: find.byType(Scrollable).first);
    await t.pumpAndSettle();
  }

  for (final b in Brightness.values) {
    testWidgets('the example earns (${b.name})', (t) async {
      await show(t, {}, b);
      await see(t, find.text('هتكسب في كل أوردر يتسلّم'));
      await see(t, find.text('مكسبك'));
      expect(find.text('مكسبك'), findsOneWidget);
      expect(t.takeException(), isNull);
    });

    testWidgets('ads eat the price: a loss, the striped part, the answers (${b.name})', (t) async {
      await show(t, {'a': 250, 'dl': 50}, b);
      await see(t, find.text('هتخسر في كل أوردر يتسلّم'));
      await see(t, find.text('خسارتك'));
      expect(find.text('المصاريف عدّت السعر، والمخطط هو خسارتك'), findsOneWidget);
      await see(t, find.text('مستحيل'));
      expect(find.text('مستحيل'), findsOneWidget, reason: 'beD > 100: no delivery rate saves it');
      await see(t, find.text('التسليم / الإعلان'));
      expect(t.takeException(), isNull);
    });
  }

  testWidgets('a 320 px phone: no overflow anywhere', (t) async {
    SharedPreferences.setMockInitialValues({});
    t.view.physicalSize = const Size(640, 1400);
    t.view.devicePixelRatio = 2;
    addTearDown(t.view.reset);
    await t.pumpWidget(MaterialApp(theme: sbTheme(Brightness.light), home: const Directionality(textDirection: TextDirection.rtl, child: CalcScreen())));
    await t.pumpAndSettle();
    for (var i = 0; i < 12; i++) {
      await t.drag(find.byType(Scrollable).first, const Offset(0, -500));
      await t.pumpAndSettle();
      expect(t.takeException(), isNull, reason: 'step $i');
    }
  });
}

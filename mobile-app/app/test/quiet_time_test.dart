// «المساعد يسكت قد إيه لما ترد بنفسك» (quiet_time.dart): the words, the chosen time, the box for another time
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/me.dart';
import 'package:sellybot/core/theme.dart';
import 'package:sellybot/merchant/channels/quiet_time.dart';

Future<void> _show(WidgetTester t, Map<String, dynamic> me) async {
  t.view.physicalSize = const Size(360, 1400);
  t.view.devicePixelRatio = 1;
  addTearDown(t.view.reset);
  Me.I.set(me);
  await t.pumpWidget(MaterialApp(
    theme: sbTheme(Brightness.light),
    home: const Directionality(textDirection: TextDirection.rtl, child: Scaffold(body: SingleChildScrollView(child: QuietCard()))),
  ));
  await t.pump();
}

void main() {
  test('the words', () {
    expect([1, 2, 15, 30, 60, 75, 90, 120].map(quietWords).toList(), ['دقيقة', 'دقيقتين', 'ربع ساعة', 'نص ساعة', 'ساعة', 'ساعة وربع', 'ساعة ونص', 'ساعتين']);
  });
  testWidgets('a ready time: chosen, no box; «مدة تانية» opens it', (t) async {
    await _show(t, {'slug': 'x', 'quietMin': 60});
    expect(t.widget<ChoiceChip>(find.widgetWithText(ChoiceChip, 'ساعة')).selected, isTrue);
    expect(find.byType(TextField), findsNothing);
    await t.tap(find.text('مدة تانية'));
    await t.pump();
    expect(find.byType(TextField), findsOneWidget);
    await t.enterText(find.byType(TextField), '30');
    await t.tap(find.text('احفظ المدة'));
    await t.pump();
    expect(find.textContaining('من دقيقة لـ 24 ساعة'), findsOneWidget);   // 30 hours
    expect(t.takeException(), isNull);
    await t.pumpAndSettle(const Duration(seconds: 1));
  });
  testWidgets('an older site without the setting: no card', (t) async {
    await _show(t, {'slug': 'x'});
    expect(find.text('مدة تانية'), findsNothing);
  });
}

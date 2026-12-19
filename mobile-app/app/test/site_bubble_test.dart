// «فقاعة الشات على متجرك» (site_bubble.dart): shown only for a linked store, the switch says what is on
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/me.dart';
import 'package:sellybot/core/theme.dart';
import 'package:sellybot/merchant/channels/site_bubble.dart';

Future<void> _show(WidgetTester t, Map<String, dynamic> me) async {
  t.view.physicalSize = const Size(360, 1000);
  t.view.devicePixelRatio = 1;
  addTearDown(t.view.reset);
  Me.I.set(me);
  await t.pumpWidget(MaterialApp(
    theme: sbTheme(Brightness.light),
    home: const Directionality(textDirection: TextDirection.rtl, child: Scaffold(body: SingleChildScrollView(child: SiteBubbleCard()))),
  ));
  await t.pump();
}

void main() {
  testWidgets('a linked store: the switch', (t) async {
    await _show(t, {'slug': 'x', 'siteBubble': {'name': 'Zid', 'url': 'https://a.zid.store', 'on': true}});
    expect(find.text('فقاعة الشات على متجرك في Zid'), findsOneWidget);
    expect(t.widget<Switch>(find.byType(Switch)).value, isTrue);
    expect(t.takeException(), isNull);
  });
  testWidgets('not linked: nothing', (t) async {
    await _show(t, {'slug': 'x', 'siteBubble': null});
    expect(find.byType(Switch), findsNothing);
  });
}

// «Zid» (zid_screen.dart): linked, open to link, and «قريب» until Zid approves the app
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/me.dart';
import 'package:sellybot/core/theme.dart';
import 'package:sellybot/merchant/channels/zid_screen.dart';

Future<void> _show(WidgetTester t, Map<String, dynamic> me) async {
  t.view.physicalSize = const Size(360, 1600);
  t.view.devicePixelRatio = 1;
  addTearDown(t.view.reset);
  Me.I.set(me);
  await t.pumpWidget(MaterialApp(theme: sbTheme(Brightness.light), home: const Directionality(textDirection: TextDirection.rtl, child: MZidScreen())));
  await t.pump();
  expect(t.takeException(), isNull);
}

void main() {
  testWidgets('linked: the state, the bubble, unlink', (t) async {
    await _show(t, {'slug': 'x', 'zid': {'open': false, 'connected': true, 'url': 'https://a.zid.store', 'status': '2 منتج'}, 'siteBubble': {'name': 'Zid', 'on': true}});
    expect(find.text('متجرك مربوط'), findsOneWidget);
    expect(find.text('افصل المتجر'), findsOneWidget);
    expect(find.byType(Switch), findsOneWidget);
  });
  testWidgets('open: the link button', (t) async {
    await _show(t, {'slug': 'x', 'zid': {'open': true, 'connected': false}});
    expect(find.text('اربط متجرك على Zid'), findsNWidgets(2));
  });
  testWidgets('not open yet', (t) async {
    await _show(t, {'slug': 'x', 'zid': {'open': false, 'connected': false}});
    expect(find.text('الربط مع Zid هيتفتح قريب'), findsOneWidget);
    expect(find.byType(Switch), findsNothing);
  });
}

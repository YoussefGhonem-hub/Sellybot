// «Zid» (zid_screen.dart): linked, open to link, and «قريب» until Zid approves the app
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/me.dart';
import 'package:sellybot/core/theme.dart';
import 'package:sellybot/merchant/channels/zid_screen.dart';

Future<void> _show(WidgetTester t, Map<String, dynamic> me, {String? tab, Brightness b = Brightness.light}) async {
  t.view.physicalSize = const Size(360, 3200);
  t.view.devicePixelRatio = 1;
  addTearDown(t.view.reset);
  Me.I.set(me);
  await t.pumpWidget(MaterialApp(theme: sbTheme(b), home: Directionality(textDirection: TextDirection.rtl, child: MZidScreen(tab: tab))));
  await t.pump(const Duration(milliseconds: 400));
  expect(t.takeException(), isNull);
}

final Map<String, dynamic> _on = {'slug': 'x', 'zid': {'open': false, 'connected': true, 'url': 'https://a.zid.store', 'status': '2 منتج', 'confirm': {'on': true, 'scope': 'cod', 'whatsapp': true, 'follow': {'hours': 3, 'choices': [1, 3, 6], 'team': [], 'owner': true, 'stats': {'sent': 0}}, 'recent': []}}, 'siteBubble': {'name': 'Zid', 'on': true}};

void main() {
  for (final b in Brightness.values) {
    for (final on in [true, false]) {
      testWidgets('every tab opens, linked: $on, ${b.name}', (t) async {
        final me = {...(on ? _on : {'slug': 'x', 'zid': {'open': false, 'connected': false}}), 'shipOutCan': true, 'features': ['stats', 'tracking', 'carts', 'returns']};
        for (final tab in ['products', 'chat', 'orders', 'stats', 'ship', 'info']) {
          await t.pumpWidget(const SizedBox());
          await _show(t, me, tab: tab, b: b);
          if (!on && tab != 'info' && tab != 'stats') expect(find.text('اربط متجرك الأول'), findsOneWidget, reason: tab);
          if (tab == 'info') expect(find.text('كل اللي بتاخده من ربط Zid'), findsOneWidget);
        }
      });
    }
  }
  testWidgets('linked: the state, the bubble, unlink', (t) async {
    await _show(t, _on);
    expect(find.text('متجرك مربوط'), findsOneWidget);
    expect(find.text('افصل المتجر'), findsOneWidget);
    await t.pumpWidget(const SizedBox());
    await _show(t, _on, tab: 'orders');
    expect(find.byType(Switch), findsNWidgets(3));   // the confirmation, the order's page, «اتشحن»
    expect(find.textContaining('يتشحن في Zid'), findsOneWidget);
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

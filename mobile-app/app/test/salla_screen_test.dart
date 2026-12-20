// «سلة» (salla_screen.dart): the steps before the link, the state and the switches after it, nothing for a store it isn't open to
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/me.dart';
import 'package:sellybot/core/theme.dart';
import 'package:sellybot/merchant/channels/growth_screen.dart';
import 'package:sellybot/merchant/channels/salla_screen.dart';

Future<void> _show(WidgetTester t, Map<String, dynamic> me, {String? tab, Brightness b = Brightness.light}) async {
  t.view.physicalSize = const Size(360, 1600);
  t.view.devicePixelRatio = 1;
  addTearDown(t.view.reset);
  Me.I.set(me);
  await t.pumpWidget(MaterialApp(theme: sbTheme(b), home: Directionality(textDirection: TextDirection.rtl, child: MSallaScreen(tab: tab))));
  await t.pump(const Duration(milliseconds: 400));
}

Map<String, dynamic> _me(bool on) => {
      'slug': 'x',
      'siteBubble': on ? {'name': 'سلة', 'url': 'https://demo.salla.sa', 'on': true} : null,
      'orderExtras': {'invoice': true, 'ship': true},
      'salla': {
        'connected': on, 'status': on ? '12 منتج' : '', 'url': on ? 'https://demo.salla.sa' : '', 'syncedAt': '', 'orders': true, 'blocked': null,
        'confirm': {'on': true, 'scope': 'cod', 'whatsapp': true, 'follow': {'hours': 3, 'choices': [1, 3, 6], 'team': [], 'owner': true, 'stats': {'sent': 0}}, 'recent': []},
      },
    };

void main() {
  for (final on in [true, false]) {
    testWidgets('every tab opens, linked: $on', (t) async {
      final me = {..._me(on), 'shipOutCan': true, 'features': ['stats', 'tracking', 'carts', 'returns']};
      for (final tab in ['products', 'chat', 'orders', 'stats', 'ship', 'info']) {
        await t.pumpWidget(const SizedBox());
        await _show(t, me, tab: tab, b: on ? Brightness.light : Brightness.dark);
        if (!on && tab != 'info' && tab != 'stats') expect(find.text('اربط متجرك الأول'), findsOneWidget, reason: tab);
        if (tab == 'info') expect(find.text('كل اللي بتاخده من ربط سلة'), findsOneWidget);
        expect(t.takeException(), isNull, reason: tab);
      }
    });
  }
  testWidgets('not open to this store', (t) async {
    await _show(t, {'slug': 'x', 'salla': null});
    expect(find.text('هات كود الربط'), findsNothing);
    expect(t.takeException(), isNull);
  });
  testWidgets('not linked: the steps and the code button', (t) async {
    await _show(t, _me(false));
    expect(find.text('هات كود الربط'), findsOneWidget);
    expect(t.takeException(), isNull);
  });
  testWidgets('linked: the state, the bubble and the confirmation', (t) async {
    await _show(t, _me(true));
    expect(find.text('مربوط بسلة'), findsOneWidget);
    await t.pumpWidget(const SizedBox());
    await _show(t, _me(true), tab: 'orders', b: Brightness.dark);
    expect(find.textContaining('تأكيد الطلبات على واتساب'), findsWidgets);
    expect(find.text('«طلبك اتشحن» برقم التتبع'), findsOneWidget);
    expect(t.takeException(), isNull);
  });
  testWidgets('the abandoned cart: switch, delay, the last ones', (t) async {
    t.view.physicalSize = const Size(360, 1600);
    t.view.devicePixelRatio = 1;
    addTearDown(t.view.reset);
    const g = <String, dynamic>{
      'service': true, 'whatsapp': true, 'salla': true,
      'carts': {'on': true, 'delay': 60, 'coupon': '', 'stats': {'sent': 3, 'recovered': 1, 'waiting': 2, 'nophone': 0}, 'recent': [{'customer': 'سارة', 'items': 'فستان × 2', 'total': '314 ر.س', 'status': 'recovered', 'note': '', 'at': ''}]},
    };
    await t.pumpWidget(MaterialApp(theme: sbTheme(Brightness.light), home: const Directionality(textDirection: TextDirection.rtl, child: Scaffold(body: SingleChildScrollView(child: SallaCartPart(state: g))))));
    expect(find.text('تذكير السلة المتروكة'), findsOneWidget);
    expect(find.textContaining('فستان × 2'), findsOneWidget);
    expect(t.takeException(), isNull);
  });
}

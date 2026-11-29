// The merchant app: phase 5 («متجري»: الأوردرات) + the order side of phase 11 (send to the carriers, labels, pickup, returns, reviews).
// See ../../../../MERCHANT-PHASES.md. The exported names below are what lib/router.dart uses.
//   /m/orders?st=<todo|ship|pay|new|...|''>&q=<search>   the orders on top (the tab is MOrdersScreen)
//   /m/orders/new      «أوردر بالتليفون»
//   /m/orders/:id      one order
//   /m/prep            «قايمة التجهيز»
//   /m/returns?st=<new|approved|received|done|''|back>   «المرتجعات والاستبدال» (back = «📦 رجعت من الشحن»)
//   /m/reviews         «التقييمات»
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/nav.dart';
import 'list.dart';
import 'order.dart';
import 'phone_order.dart';
import 'prep.dart';
import 'returns.dart';
import 'reviews.dart';

/// this folder's screens on top of the bar
final ordersRoutes = <RouteBase>[
  mTop('/m/orders', (s) => OrdersScreen(st: qp(s, 'st', 'todo'), q: qp(s, 'q'))),
  mTop('/m/orders/new', (s) => const PhoneOrderScreen()),
  mTop('/m/orders/:id', (s) => OrderScreen(id: idOf(s))),
  mTop('/m/prep', (s) => const PrepScreen()),
  mTop('/m/returns', (s) => ReturnsScreen(st: qp(s, 'st', 'new'))),
  mTop('/m/reviews', (s) => const ReviewsScreen()),
];

/// the bottom bar's tab: «متجري» opens on the orders
class MOrdersScreen extends StatelessWidget {
  const MOrdersScreen({super.key});
  @override
  Widget build(BuildContext context) => const OrdersScreen(tab: true);
}

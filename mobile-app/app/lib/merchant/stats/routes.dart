// «📊 تحليلات متجري» (the web's stats.js, server Stats.cs / api/stats.ashx): the store's numbers from every place it sells.
//   /m/stats          the page: the period, the tips, the numbers, profit or loss, the charts, products, customers, cities, hours;
//                     ?src=shopify|eo from the Shopify / EasyOrders screens' «📊 التحليلات» (the menus don't have it since 2026-12-03)
//   /m/stats/costs    «حساب المكسب»: shipping, returns, the margin, the monthly costs, and each product's cost (plan gate statsplus)
//   /m/calc           «🧮 احسبها الأول»: one product's real earning out of 100 orders (the web's calc.js), every plan; filled from the store
//                     with "stats"; employees don't get it (their "stats" is always hidden)
import 'package:go_router/go_router.dart';

import '../../ui/nav.dart';
import 'calc_screen.dart';
import 'costs_screen.dart';
import 'stats_screen.dart';

final statsRoutes = <RouteBase>[
  mTop('/m/calc', (s) => const CalcScreen()),
  mTop('/m/stats/costs', (s) => const StatsCostsScreen()),
  mTop('/m/stats', (s) => StatsScreen(only: s.uri.queryParameters['src'] ?? '', off: s.uri.queryParameters['off'] == '1')),   // ?src=shopify|eo: that source only; &off=1: not linked yet
];

// «📊 تحليلات متجري» (the web's stats.js, server Stats.cs / api/stats.ashx): the store's numbers from every place it sells.
//   /m/stats          the page: the period, the tips, the numbers, profit or loss, the charts, products, customers, cities, hours
//   /m/stats/costs    «حساب المكسب»: shipping, returns, the margin, the monthly costs, and each product's cost (plan gate statsplus)
import 'package:go_router/go_router.dart';

import '../../ui/nav.dart';
import 'costs_screen.dart';
import 'stats_screen.dart';

final statsRoutes = <RouteBase>[
  mTop('/m/stats/costs', (s) => const StatsCostsScreen()),
  mTop('/m/stats', (s) => const StatsScreen()),
];

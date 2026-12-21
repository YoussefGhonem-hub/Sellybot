// The merchant app: phase 12 («متجري»: الإعداد والشكل والنشر) + the settings side of phase 11 (zones, carriers, payments, team, rewards, reports). See ../../../../MERCHANT-PHASES.md.
// The exported name below is what lib/router.dart uses; keep it.
//   /m/shop-home        the store: status, link, preview / publish / review, the setup steps, the rent, «جهّزلي متجري», the way to everything
//   /m/shop-templates   «اختار شكل متجرك» (?first=1 right after the first screen) · /m/shop-demo?t=<id> the sample store
//   /m/shop-look        the look on the phone (?g=logo|color|lang|ann|hero|tpl opens that part)
//   /m/shop-info        the store's data · /m/shop-domain its own domain
//   /m/shop-pages       the pages (returns, privacy, …) · /m/shop-blog the blog · /m/shop-seasons the seasons
//   /m/shop-ads         «قياس الإعلانات»: the pixels, «القياس من السيرفر», the catalogue, what the ads brought
//   /m/ship             shipping · /m/pay-settings payments and branches · /m/team the staff · /m/rewards gifts and points · /m/affiliates «المسوّقين» · /m/reports
import 'package:go_router/go_router.dart';

import '../../ui/nav.dart';
import 'ads.dart';
import 'blog.dart';
import 'clinic.dart';
import 'domain.dart';
import 'home.dart';
import 'info.dart';
import 'look.dart';
import 'menu.dart';
import 'pages.dart';
import 'pay.dart';
import 'reports.dart';
import 'affiliates.dart';
import 'rewards.dart';
import 'seasons.dart';
import 'ship.dart';
import 'team.dart';
import 'templates.dart';

/// this folder's screens on top of the bar (mTop from ../../ui/nav.dart)
final shopRoutes = <RouteBase>[
  mTop('/m/shop-home', (s) => const ShopHomeScreen()),
  mTop('/m/shop/bookings', bookingsRoute),   // «الحجوزات» of a clinic (ShopBooking.cs: its events open here)
  mTop('/m/shop-templates', (s) => TemplatesScreen(first: qp(s, 'first') == '1')),
  mTop('/m/shop-demo', (s) => DemoScreen(t: qp(s, 't'))),
  mTop('/m/shop-look', (s) => LookScreen(group: qp(s, 'g'))),
  mTop('/m/shop-info', (s) => const InfoScreen()),
  mTop('/m/shop-domain', (s) => const DomainScreen()),
  mTop('/m/shop-pages', (s) => const PagesScreen()),
  mTop('/m/shop-menu', (s) => const ShopMenuScreen()),   // a restaurant template's menu page, its link and QR
  mTop('/m/shop-blog', (s) => const BlogScreen()),
  mTop('/m/shop-seasons', (s) => const SeasonsScreen()),
  mTop('/m/shop-ads', (s) => const AdsScreen()),
  mTop('/m/ship', (s) => const ShipScreen()),
  mTop('/m/pay-settings', (s) => const PaySettingsScreen()),
  mTop('/m/team', (s) => const TeamScreen()),
  mTop('/m/rewards', (s) => const RewardsScreen()),
  mTop('/m/affiliates', (s) => const AffiliatesScreen()),
  mTop('/m/reports', (s) => ReportsScreen(part: qp(s, 'p'))),
];

// The merchant app: phases 6 (باقتي والدعم) + 13 (فكّر معانا). See ../../../../MERCHANT-PHASES.md.
//   /m/plan                          «باقتي» (plan_screen.dart)
//   /m/plan?kind=renew|upgrade|topup|wa|shop|plans   the same, with the request form (or the upgrades / the plans) open on that choice
//   /m/plan?plan=<id>                the request form on that plan;  /m/plan?kind=wa&add=1&count=2  more WhatsApp numbers
//   /m/support, /m/support/:id       «الدعم الفني» and one ticket (support_screen.dart)
//   /m/council                       «فكّر معانا» (council_screen.dart)
// For a dot or a banner elsewhere: PlanReply.I (a ValueNotifier<bool>) and PlanReplyBanner, exported here from common.dart.
import 'package:go_router/go_router.dart';

import '../../ui/nav.dart';
import 'council_screen.dart';
import 'plan_screen.dart';
import 'support_screen.dart';

export 'common.dart' show PlanReply, PlanReplyBanner;

/// this folder's screens on top of the bar (mTop from ../../ui/nav.dart)
final moneyRoutes = <RouteBase>[
  mTop('/m/plan', (s) => PlanScreen(kind: qp(s, 'kind'), planId: int.tryParse(qp(s, 'plan')) ?? 0, waAdd: qp(s, 'add') == '1', waCount: int.tryParse(qp(s, 'count')) ?? 0)),
  mTop('/m/support', (s) => const SupportScreen()),
  mTop('/m/support/:id', (s) => SupportTicketScreen(id: idOf(s))),
  mTop('/m/council', (s) => const MCouncilScreen()),
];

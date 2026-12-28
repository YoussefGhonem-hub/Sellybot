// The merchant app: phase 10 (زبايني وابعت عرض). See ../../../../MERCHANT-PHASES.md.
//   /m/crm?group=<g>          «👥 زبايني» on top (the same list as the tab, opened on a group: fresh vip lost cart ask wait back)
//   /m/crm?tab=<t>            that tab of «زبايني» (the web's #customers/<tab>): list, add, back (the returns), guide («معلومات»)
//   /m/crm/<phone>            a customer's file (the phone as the server writes it, 2010…)
//   /m/customer?phone=<digits> a customer by phone (from a chat or an order): their file, or «مفيش زبون بالرقم ده عندك.»
//   /m/needs?id=<handoff id>  «🙋 زباين محتاجينك» (Needs.cs): the customers the assistant handed to the store, that one on top
//   /m/serials                «🔢 السيريالات والضمان» (Serials.cs): optional, each piece with its supplier and warranty
//   /m/offers?tab=<t>         «📣 ابعت عرض» in tabs: new (the offer going out, write one), list (the number list, asking Messenger/Instagram), sent (the past offers)
//   /m/offers/new?group=<g>   write an offer (from a group of «زبايني»: that group and its ready first lines)
//   /m/offers/<id>            one offer: its progress while it goes out (every 15 s), pause / resume / cancel, the failed ones
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/nav.dart';
import 'crm_screen.dart';
import 'customer_screen.dart';
import 'offer_new_screen.dart';
import 'offer_screen.dart';
import 'offers_screen.dart';
import 'needs_screen.dart';
import 'serials_screen.dart';

/// this folder's screens on top of the bar (mTop from ../../ui/nav.dart)
final crmRoutes = <RouteBase>[
  mTop('/m/crm', (s) => CrmScreen(group: qp(s, 'group'), pane: qp(s, 'tab'))),
  mTop('/m/crm/:id', (s) => CustomerScreen(key: ValueKey(s.pathParameters['id']), phone: s.pathParameters['id'] ?? '')),
  mTop('/m/customer', (s) => CustomerScreen(key: ValueKey('p${qp(s, 'phone')}'), phone: qp(s, 'phone'))),
  mTop('/m/serials', (s) => const SerialsScreen()),   // «🔢 السيريالات والضمان»
  mTop('/m/needs', (s) => NeedsScreen(key: ValueKey('needs${qp(s, 'id')}'), focus: int.tryParse(qp(s, 'id')) ?? 0)),   // «🙋 زباين محتاجينك»
  mTop('/m/offers', (s) => OffersScreen(tab: qp(s, 'tab'))),   // ?tab=list / sent: that tab (the web's #offers/<tab>)
  // extra: the customers ticked in «زبايني» (their numbers, "fb:<id>" for Messenger)
  mTop('/m/offers/new', (s) => OfferNewScreen(group: qp(s, 'group'), keys: s.extra is List ? (s.extra as List).map((e) => '$e').toList() : const [])),
  mTop('/m/offers/:id', (s) => OfferScreen(id: idOf(s))),
];

/// the bottom bar's tab (when the plan has no «محادثاتي»)
class MCrmScreen extends StatelessWidget {
  const MCrmScreen({super.key});
  @override
  Widget build(BuildContext context) => const CrmScreen(tab: true);
}

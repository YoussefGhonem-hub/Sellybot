// «🎬 فيديو الشرح»: the how-to reels (deploy/site/reels.html) inside the app, like the dashboard's PAGE_VID and «متجري»'s VID
// (shop-admin/app.js): a screen that has a reel gets 🎬 in its bar (SbPage does it by the route), «المزيد» lists them all.
// reels.html?app=1 is the app's copy of the page: no reel about prices, plans or discounts (the phone sells nothing,
// ../core/sales.dart), and no buttons to the web dashboard.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../core/me.dart';
import '../core/session.dart';
import 'web_screen.dart';

/// a screen's route (as GoRouter writes it) → its reel in «خطوة بخطوة»
const _steps = {
  '/m/data': 'files', '/m/data/:id': 'files', '/m/chat-look': 'look', '/m/install': 'install',
  '/m/shopify': 'shopify', '/m/easyorders': 'easyorders', '/m/meta': 'link-facebook', '/m/tg': 'telegram',
  '/m/stats': 'stats', '/m/stats/costs': 'stats', '/m/calc': 'calc',
  // (2026-12-01) the five how-tos added on the web after this map: «الرئيسية», «المساعد», «زبايني», «محادثاتي», «ابعت عرض»
  // («فكّر معانا» sells tokens, so the app's copy of reels.html leaves it out)
  '/m/home': 'home', '/m/assistant': 'assistant',
  '/m/crm': 'customers', '/m/crm/:id': 'customers', '/m/customer': 'customers',
  '/m/chat': 'inbox', '/m/inbox-team': 'inbox',
  '/m/offers': 'offers', '/m/offers/new': 'offers', '/m/offers/:id': 'offers',
};

/// … or in «شرح متجري» (reels.html?list=matjari)
const _matjari = {
  '/m/shop-home': 'mj-home',
  '/m/orders': 'mj-orders', '/m/orders/:id': 'mj-orders', '/m/orders/new': 'mj-orders', '/m/prep': 'mj-orders',
  '/m/products': 'mj-products', '/m/products/:id': 'mj-products', '/m/products/excel': 'mj-products', '/m/products/move': 'mj-products',
  '/m/reviews': 'mj-reviews', '/m/returns': 'mj-reviews', '/m/rewards': 'mj-reviews',
  '/m/shop-look': 'mj-look', '/m/shop-templates': 'mj-look',
  '/m/categories': 'mj-pages', '/m/categories/:id': 'mj-pages', '/m/shop-pages': 'mj-pages', '/m/shop-blog': 'mj-pages',
  '/m/ship': 'mj-ship', '/m/pay-settings': 'mj-pay', '/m/shop-info': 'mj-pay', '/m/team': 'mj-team', '/m/reports': 'mj-customers',
};

/// the page to open for [route] (null = no reel)
String? reelFor(String route) {
  if (!Session.I.isMerchant) return null;
  // the bar's third place: «متجري»'s orders, or «علّم مساعدك» when «متجري» isn't open to the store
  if (route == '/m/shop') route = Me.I.hasShop ? '/m/orders' : '/m/data';
  // … and the second place: «محادثاتي», or «زبايني» when the plan has no inbox
  if (route == '/m/chats') route = Me.I.can('inbox') ? '/m/chat' : '/m/crm';
  final step = _steps[route];
  if (step != null) return 'reels.html?app=1#$step';
  final mj = _matjari[route];
  if (mj != null && Me.I.hasShop) return 'reels.html?app=1&list=matjari#$mj';
  return null;
}

void openReels(BuildContext context, [String page = 'reels.html?app=1', String title = 'فيديوهات الشرح']) => openWeb(context, page, title);

/// 🎬 in a screen's bar when its route has a reel; nothing otherwise
class ReelButton extends StatelessWidget {
  const ReelButton({super.key});
  @override
  Widget build(BuildContext context) {
    String? route;
    try {
      route = GoRouterState.of(context).fullPath;
    } catch (_) {}
    final page = route == null ? null : reelFor(route);
    if (page == null) return const SizedBox.shrink();
    return IconButton(
      tooltip: 'فيديو الشرح: الصفحة دي خطوة بخطوة',
      onPressed: () => openReels(context, page, 'فيديو الشرح'),
      icon: const Text('🎬', style: TextStyle(fontSize: 20)),
    );
  }
}

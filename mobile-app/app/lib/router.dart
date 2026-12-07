// Every screen and its address. The four tabs (الرئيسية / الطلبات / المتاجر / المزيد) keep their place; everything else opens on
// top with a back button. A notification's route (/requests/12, /tickets/5, /shops/7, /council, /meta, /wa) opens the same way.
// A store owner's part lives under /m/ (lib/merchant, MERCHANT-PHASES.md): its own four tabs (/m/home, /m/chats, /m/shop,
// /m/more) and each feature folder's own screens (lib/merchant/*/routes.dart). The admin never sees /m/, an owner only sees /m/.
import 'dart:async';

import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import 'core/live.dart';
import 'core/me.dart';
import 'core/notify.dart';
import 'core/session.dart';
import 'features/auth/login_screen.dart';
import 'features/auth/update_screen.dart';
import 'features/council/council_screen.dart';
import 'features/home/home_screen.dart';
import 'features/inbox/inbox_screen.dart';
import 'features/merchants/activity_screen.dart';
import 'features/merchants/calls_screen.dart';
import 'features/merchants/funnel_screen.dart';
import 'features/merchants/phones_screen.dart';
import 'features/merchants/reviews_screen.dart';
import 'features/merchants/welcome_screen.dart';
import 'features/merchants/hellos_screen.dart';
import 'features/meta/meta_screen.dart';
import 'features/meta/tg_screen.dart';
import 'features/money/money_screen.dart';
import 'features/money/subs_screen.dart';
import 'features/more/more_screen.dart';
import 'features/plans/locks_screen.dart';
import 'features/plans/plan_edit_screen.dart';
import 'features/plans/plans_screen.dart';
import 'features/requests/request_screen.dart';
import 'features/sellychat/sellychat_screen.dart';
import 'features/settings/apns_screen.dart';
import 'features/settings/devices_screen.dart';
import 'features/settings/jobs_screen.dart';
import 'features/settings/notify_settings_screen.dart';
import 'features/settings/password_screen.dart';
import 'features/settings/settings_screen.dart';
import 'features/shops/shop_screen.dart';
import 'features/shops/shops_screen.dart';
import 'features/shops/shops_setup_screen.dart';
import 'features/stores/store_new_screen.dart';
import 'features/stores/store_screen.dart';
import 'features/stores/stores_screen.dart';
import 'features/tickets/ticket_screen.dart';
import 'features/wa/wa_screen.dart';
import 'merchant/base/home_screen.dart';
import 'merchant/base/more_screen.dart';
import 'merchant/base/routes.dart';
import 'merchant/catalog/routes.dart';
import 'merchant/channels/routes.dart';
import 'merchant/crm/routes.dart';
import 'merchant/inbox/routes.dart';
import 'merchant/money/routes.dart';
import 'merchant/orders/routes.dart';
import 'merchant/shop/routes.dart';
import 'merchant/stats/routes.dart';
import 'ui/logo.dart';
import 'ui/nav.dart';
import 'ui/shell.dart';
import 'ui/kit.dart' show EmptyState;
import 'ui/web_screen.dart';
import 'ui/bell.dart' show NotificationsScreen;

int _id(GoRouterState s) => int.tryParse(s.pathParameters['id'] ?? '') ?? 0;

GoRoute _top(String path, Widget Function(GoRouterState s) b) => GoRoute(path: path, parentNavigatorKey: rootKey, builder: (_, s) => b(s));

final router = GoRouter(
  navigatorKey: rootKey,
  initialLocation: '/home',
  refreshListenable: Session.I,
  redirect: (context, st) {
    final s = Session.I;
    final at = st.matchedLocation;
    if (s.state == SessionState.starting) return at == '/splash' ? null : '/splash';
    if (s.state == SessionState.signedOut) return signedOutRoutes.contains(at) ? null : '/login';
    if (s.needsUpdate) return at == '/update' ? null : '/update';
    final home = s.isStaff ? '/s/home' : s.isMerchant ? '/m/home' : '/home';
    if (at == '/splash' || at == '/update' || signedOutRoutes.contains(at)) return home;
    // a store's employee: their home and the screens of their part only (the server checks every call too)
    if (s.isStaff) return at.startsWith('/s/') || at == '/web' || staffRoutes.any((p) => at == p || at.startsWith('$p/')) ? null : home;
    // each part only sees its own screens (a notification or a link from the other one goes home)
    final mine = at.startsWith('/m/');
    if (s.isMerchant && !mine && at != '/web') return home;
    if (!s.isMerchant && mine) return home;
    return null;
  },
  errorBuilder: (context, st) => const NotFoundScreen(),
  routes: [
    GoRoute(path: '/splash', builder: (_, _) => const SplashScreen()),
    GoRoute(path: '/login', builder: (_, _) => const LoginScreen()),
    GoRoute(path: '/update', builder: (_, _) => const UpdateScreen()),
    StatefulShellRoute.indexedStack(
      builder: (context, state, shell) => AppShell(shell: shell),
      branches: [
        StatefulShellBranch(routes: [GoRoute(path: '/home', builder: (_, _) => const HomeScreen())]),
        StatefulShellBranch(routes: [GoRoute(path: '/inbox', builder: (_, s) => InboxScreen(tab: s.uri.queryParameters['tab'] ?? 'requests'))]),
        StatefulShellBranch(routes: [GoRoute(path: '/stores', builder: (_, _) => const StoresScreen())]),
        StatefulShellBranch(routes: [GoRoute(path: '/more', builder: (_, _) => const MoreScreen())]),
      ],
    ),
    // ---------------- the store owner (lib/merchant) ----------------
    ...signedOutMerchantRoutes,
    StatefulShellRoute.indexedStack(
      builder: (context, state, shell) => AppShell(shell: shell),
      branches: [
        StatefulShellBranch(routes: [GoRoute(path: '/m/home', builder: (_, _) => const MHomeScreen())]),
        // «المحادثات», or «زبايني» when the plan has no «محادثاتي»
        StatefulShellBranch(routes: [GoRoute(path: '/m/chats', builder: (_, _) => const _ByPlan(inbox: true))]),
        // «متجري» (its orders), or «علّم مساعدك» when «متجري» isn't open to this store
        StatefulShellBranch(routes: [GoRoute(path: '/m/shop', builder: (_, _) => const _ByPlan(inbox: false))]),
        StatefulShellBranch(routes: [GoRoute(path: '/m/more', builder: (_, _) => const MMoreScreen())]),
      ],
    ),
    ...baseRoutes,
    ...inboxRoutes,
    ...ordersRoutes,
    ...catalogRoutes,
    ...shopRoutes,
    ...moneyRoutes,
    ...crmRoutes,
    ...statsRoutes,
    ...channelsRoutes,
    // ---------------- the admin ----------------
    // phase 2 + 3: a plan request, a ticket
    _top('/requests/:id', (s) => RequestScreen(id: _id(s))),
    _top('/tickets/:id', (s) => TicketScreen(id: _id(s))),
    // phase 4: stores
    _top('/stores/new', (s) => const StoreNewScreen()),
    _top('/stores/:id', (s) => StoreScreen(id: _id(s), tab: s.uri.queryParameters['tab'] ?? 'plan')),
    // phase 6: rented stores (SellyStore)
    _top('/shops', (s) => const ShopsScreen()),
    _top('/shops/setup', (s) => const ShopsSetupScreen()),
    _top('/shops/:id', (s) => ShopScreen(storeId: _id(s))),
    // phase 7: the WhatsApp server
    _top('/wa', (s) => const WaScreen()),
    // phase 8: money
    _top('/money', (s) => const MoneyScreen()),
    _top('/subs', (s) => SubsScreen(store: s.uri.queryParameters['store'] ?? '')),
    // phase 9: plans
    _top('/plans', (s) => const PlansScreen()),
    _top('/plans/:id', (s) => PlanEditScreen(id: _id(s))),
    _top('/locks', (s) => const LocksScreen()),
    // phase 10: Messenger/Instagram, Telegram
    _top('/meta', (s) => const MetaScreen()),
    _top('/tg', (s) => const TgScreen()),
    // phase 11: SellyChat, «فكّر معانا»
    _top('/sellychat', (s) => const SellyChatScreen()),
    _top('/council', (s) => const CouncilScreen()),
    // phase 12: settings
    _top('/settings', (s) => const SettingsScreen()),
    _top('/settings/notify', (s) => const NotifySettingsScreen()),
    _top('/settings/devices', (s) => const DevicesScreen()),
    _top('/settings/apns', (s) => const ApnsScreen()),
    _top('/settings/jobs', (s) => const JobsScreen()),
    _top('/settings/password', (s) => const PasswordScreen()),
    // the 🔔 in the header (ui/bell.dart)
    _top('/notifications', (s) => const NotificationsScreen()),
    // «👥 التجار»: their numbers + a message from Sellybot's WhatsApp, their activity, the welcome message (MerchantReach.cs)
    _top('/merchants/phones', (s) => MerchantsPhonesScreen(preset: (s.uri.queryParameters['ids'] ?? '').split(',').map(int.tryParse).whereType<int>().toList(), idea: s.uri.queryParameters['idea'] ?? '')),
    _top('/merchants/reviews', (s) => const MerchantReviewsScreen()),   // «⭐ آراء التجار» (SellyReviews.cs)
    _top('/merchants/activity', (s) => const MerchantsActivityScreen()),
    _top('/merchants/calls', (s) => const TrialCallsScreen()),   // «📞 تجارب محتاجة مكالمة» (TrialCalls.cs, admin-calls.js)
    _top('/merchants/cro', (s) => const FunnelScreen()),   // «🎯 من الإعلان للاشتراك» (Funnel.cs, admin-funnel.js)
    _top('/settings/welcome', (s) => const WelcomeScreen()),
    _top('/settings/hellos', (s) => const HellosScreen()),   // «رسايل الترحيب بعد الربط» (MerchantHello.cs)
    // a web page inside the app (Facebook linking, «ادخل كصاحب المتجر»)
    _top('/web', (s) => WebScreen(url: s.uri.queryParameters['url'] ?? '', title: s.uri.queryParameters['title'] ?? 'Sellybot')),
  ],
);

/// a merchant tab whose screen depends on the plan: the bar's second and third places
class _ByPlan extends StatelessWidget {
  final bool inbox;
  const _ByPlan({required this.inbox});
  @override
  Widget build(BuildContext context) => ValueListenableBuilder(
        valueListenable: Me.I,
        builder: (_, _, _) => inbox
            ? (Me.I.can('inbox') ? const MChatsScreen() : const MCrmScreen())
            : (Me.I.hasShop ? const MOrdersScreen() : const MDataScreen()),
      );
}

/// an address the app doesn't have (an old notification, a link from a newer version)
class NotFoundScreen extends StatelessWidget {
  const NotFoundScreen({super.key});
  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(),
        body: EmptyState('الصفحة دي مش موجودة.', icon: '🧭', action: FilledButton(onPressed: () => context.go(Session.I.isMerchant ? '/m/home' : '/home'), child: const Text('الرئيسية'))),
      );
}

/// opens a notification's route on top of whatever is shown
void openRoute(String route) {
  if (!Session.I.signedIn || Session.I.isStaff) return;
  final home = Session.I.isMerchant ? '/m/home' : '/home';
  if (route.isEmpty || route == '/' || route == home) {
    router.go(home);
    return;
  }
  // a tab of the bar: go to it rather than open it on top
  if (const ['/m/chats', '/m/shop', '/m/more', '/inbox', '/stores', '/more'].contains(route.split('?').first)) {
    router.go(route);
    Badges.I.refresh();
    return;
  }
  router.push(route);
  Badges.I.refresh();
}

StreamSubscription<String>? _taps;
void listenToTaps() {
  _taps ??= Notify.I.taps.stream.listen(openRoute);
  final first = Notify.I.launchRoute;
  if (first != null && first.isNotEmpty) {
    Notify.I.launchRoute = null;
    // after the first frame and the sign-in check
    Future.delayed(const Duration(milliseconds: 600), () => openRoute(first));
  }
}

/// while the sign-in is checked: the «S» writing itself
class SplashScreen extends StatelessWidget {
  const SplashScreen({super.key});
  @override
  Widget build(BuildContext context) => const Scaffold(body: Center(child: SbLogoDraw(size: 84, duration: Duration(milliseconds: 900))));
}

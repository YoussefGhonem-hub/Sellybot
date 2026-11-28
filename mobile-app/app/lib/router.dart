// Every screen and its address. The four tabs (الرئيسية / الطلبات / المتاجر / المزيد) keep their place; everything else opens on
// top with a back button. A notification's route (/requests/12, /tickets/5, /shops/7, /council, /meta, /wa) opens the same way.
import 'dart:async';

import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import 'core/live.dart';
import 'core/notify.dart';
import 'core/session.dart';
import 'features/auth/login_screen.dart';
import 'features/auth/update_screen.dart';
import 'features/council/council_screen.dart';
import 'features/home/home_screen.dart';
import 'features/inbox/inbox_screen.dart';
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
import 'ui/logo.dart';
import 'ui/shell.dart';
import 'ui/web_screen.dart';

final rootKey = GlobalKey<NavigatorState>();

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
    if (s.state == SessionState.signedOut) return at == '/login' ? null : '/login';
    if (s.needsUpdate) return at == '/update' ? null : '/update';
    if (at == '/login' || at == '/splash' || at == '/update') return '/home';
    return null;
  },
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
    // a web page inside the app (Facebook linking, «ادخل كصاحب المتجر»)
    _top('/web', (s) => WebScreen(url: s.uri.queryParameters['url'] ?? '', title: s.uri.queryParameters['title'] ?? 'Sellybot')),
  ],
);

/// opens a notification's route on top of whatever is shown
void openRoute(String route) {
  if (Session.I.state != SessionState.admin) return;
  if (route.isEmpty || route == '/') {
    router.go('/home');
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

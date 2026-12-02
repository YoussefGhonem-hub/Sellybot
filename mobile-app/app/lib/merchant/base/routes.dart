// The merchant app's own base (main session): the sign-up and forgotten password before signing in, and the owner's account
// after it (phases 1 and 3 of MERCHANT-PHASES.md). The home and «المزيد» tabs are home_screen.dart / more_screen.dart.
import 'package:go_router/go_router.dart';

import '../../features/settings/notify_settings_screen.dart';
import '../../ui/bell.dart' show NotificationsScreen;
import '../../ui/nav.dart';
import 'account_screen.dart';
import 'brands_screen.dart';
import 'delete_screen.dart';
import 'devices_screen.dart';
import 'forgot_screen.dart';
import 'news_screen.dart';
import 'password_screen.dart';
import 'rate_screen.dart';
import 'signup_screen.dart';
import 'staff_screens.dart';
import '../inbox/routes.dart' show MChatsScreen;

/// the addresses open while nobody is signed in
const signedOutRoutes = {'/login', '/signup', '/forgot', '/staff-login'};

/// what a store's employee may open besides their home (/s/...): the owner's screens of their part
const staffRoutes = ['/m/chat', '/m/orders', '/m/prep', '/m/products', '/m/categories', '/m/returns', '/m/reviews', '/m/reports'];

final signedOutMerchantRoutes = <RouteBase>[
  GoRoute(path: '/signup', builder: (_, s) => SignupScreen(ref: qp(s, 'ref'))),
  GoRoute(path: '/forgot', builder: (_, s) => ForgotScreen(email: qp(s, 'email'))),
  GoRoute(path: '/staff-login', builder: (_, s) => const StaffLoginScreen()),
];

final baseRoutes = <RouteBase>[
  GoRoute(path: '/s/home', builder: (_, s) => const StaffHomeScreen()),
  mTop('/s/chats', (s) => const MChatsScreen()),
  mTop('/m/account', (s) => const AccountScreen()),
  mTop('/m/devices', (s) => const MDevicesScreen()),
  mTop('/m/password', (s) => const MPasswordScreen()),
  mTop('/m/delete', (s) => const DeleteAccountScreen()),
  mTop('/m/news', (s) => const NewsScreen()),
  mTop('/m/notify', (s) => const NotifySettingsScreen()),
  mTop('/m/notifications', (s) => const NotificationsScreen()),
  mTop('/m/brands', (s) => const BrandsScreen()),
  mTop('/m/rate', (s) => const RateScreen()),   // «⭐ قيّم Sellybot» (not «متجري»'s store reviews, /m/reviews)
];

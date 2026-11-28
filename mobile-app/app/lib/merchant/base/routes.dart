// The merchant app's own base (main session): the sign-up and forgotten password before signing in, and the owner's account
// after it (phases 1 and 3 of MERCHANT-PHASES.md). The home and «المزيد» tabs are home_screen.dart / more_screen.dart.
import 'package:go_router/go_router.dart';

import '../../features/settings/notify_settings_screen.dart';
import '../../ui/nav.dart';
import 'account_screen.dart';
import 'brands_screen.dart';
import 'delete_screen.dart';
import 'devices_screen.dart';
import 'forgot_screen.dart';
import 'news_screen.dart';
import 'password_screen.dart';
import 'signup_screen.dart';

/// the addresses open while nobody is signed in
const signedOutRoutes = {'/login', '/signup', '/forgot'};

final signedOutMerchantRoutes = <RouteBase>[
  GoRoute(path: '/signup', builder: (_, s) => SignupScreen(ref: qp(s, 'ref'))),
  GoRoute(path: '/forgot', builder: (_, s) => ForgotScreen(email: qp(s, 'email'))),
];

final baseRoutes = <RouteBase>[
  mTop('/m/account', (s) => const AccountScreen()),
  mTop('/m/devices', (s) => const MDevicesScreen()),
  mTop('/m/password', (s) => const MPasswordScreen()),
  mTop('/m/delete', (s) => const DeleteAccountScreen()),
  mTop('/m/news', (s) => const NewsScreen()),
  mTop('/m/notify', (s) => const NotifySettingsScreen()),
  mTop('/m/brands', (s) => const BrandsScreen()),
];

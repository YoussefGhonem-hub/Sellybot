// Sellybot: one app for the admin and (later) the merchant. It opens on the login, then on the admin's home.
import 'dart:async';
import 'dart:ui';

import 'package:flutter/foundation.dart';
import 'package:cupertino_ui/cupertino_ui.dart' show GlobalCupertinoLocalizations;
import 'package:flutter_localizations/flutter_localizations.dart' show GlobalWidgetsLocalizations;
import 'package:material_ui/material_ui.dart';

import 'core/api.dart';
import 'core/lock.dart';
import 'core/notify.dart';
import 'core/push.dart';
import 'core/session.dart';
import 'core/theme.dart';
import 'merchant/base/rate_ask.dart';
import 'merchant/money/offer_ask.dart';
import 'router.dart';
import 'ui/new_year.dart';
import 'ui/update.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  // the errors the app hits go to the site's error log (it has no other crash reports)
  FlutterError.onError = (d) {
    FlutterError.presentError(d);
    if (!kDebugMode) Api.I.report('flutter', '${d.exception}\n${d.stack.toString().split('\n').take(6).join('\n')}');
  };
  PlatformDispatcher.instance.onError = (e, st) {
    if (!kDebugMode) Api.I.report('dart', '$e\n${st.toString().split('\n').take(6).join('\n')}');
    return true;
  };
  await Future.wait([Api.I.init(), ThemeChoice.I.load(), Notify.I.init(), AppLock.I.load()]);
  await Push.init();
  runApp(const SellybotApp());
  RateAsk.I.start();   // «⭐ قيّم Sellybot» as a window for an owner with no review yet (merchant/base/rate_ask.dart); before the session starts
  OfferAsk.I.start();   // «عرض الشهرين» as a window for an owner who isn't paying (merchant/money/offer_ask.dart); waits for the rate window
  unawaited(Session.I.start());
  AppUpdate.I.start();   // «فيه نسخة جديدة»: on every launch, not forced (ui/update.dart)
  listenToTaps();
  // «2027»: a main page's show the first time a day it opens (ui/new_year.dart)
  void ny() => newYearOpened(router.routerDelegate.currentConfiguration.uri.path);
  router.routerDelegate.addListener(ny);
  ny();
}

class SellybotApp extends StatelessWidget {
  const SellybotApp({super.key});
  @override
  Widget build(BuildContext context) {
    return ValueListenableBuilder(
      valueListenable: ThemeChoice.I,
      builder: (context, mode, _) => MaterialApp.router(
        title: 'Sellybot',
        debugShowCheckedModeBanner: false,
        routerConfig: router,
        themeMode: mode,
        theme: sbTheme(Brightness.light),
        darkTheme: sbTheme(Brightness.dark),
        locale: const Locale('ar', 'EG'),
        supportedLocales: const [Locale('ar', 'EG'), Locale('ar'), Locale('en')],
        localizationsDelegates: const [GlobalMaterialLocalizations.delegate, GlobalWidgetsLocalizations.delegate, GlobalCupertinoLocalizations.delegate],
        builder: (context, child) => Directionality(textDirection: TextDirection.rtl, child: NewYearLayer(child: LockGate(child: child ?? const SizedBox()))),
      ),
    );
  }
}

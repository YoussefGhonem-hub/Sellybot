// iPhone: Apple's push token for this app (ios/Runner/AppDelegate.swift, channel "sellybot/push") goes to the server with the
// admin's choice of kinds, so the server can push while the app is closed (Apns.cs). Tapping such a push opens its route.
// Android: only the choice of kinds is sent (the phone checks by itself, background.dart).
import 'dart:io';

import 'package:flutter/foundation.dart';
import 'package:flutter/services.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'api.dart';
import 'notify.dart';

class Push {
  static const _ch = MethodChannel('sellybot/push');
  static bool get _ios => !kIsWeb && Platform.isIOS;

  static Future<void> init() async {
    if (!_ios) return;
    _ch.setMethodCallHandler((call) async {
      if (call.method == 'token' && call.arguments is String) {
        final p = await SharedPreferences.getInstance();
        await p.setString('sb.apns', call.arguments as String);
        await sync();
      } else if (call.method == 'tap' && call.arguments is String) {
        Notify.I.taps.add(call.arguments as String);
      }
    });
    try {
      final r = await _ch.invokeMethod<String>('launchRoute');
      if (r != null && r.isNotEmpty) Notify.I.launchRoute ??= r;
    } catch (_) {}
  }

  /// after sign-in: ask Apple for this phone's token (it comes back through "token")
  static Future<void> register() async {
    if (Api.I.staff) return;
    if (_ios) {
      try {
        await _ch.invokeMethod('register');
      } catch (e) {
        debugPrint('push register: $e');
      }
    }
    await sync();
  }

  /// the token (iPhone) and the kinds the admin wants, to the server
  static Future<void> sync() async {
    if (!Api.I.hasDevice) return;
    final p = await SharedPreferences.getInstance();
    final token = _ios ? (p.getString('sb.apns') ?? '') : '';
    final body = {
      'device': Api.I.deviceToken,
      'token': token,
      'env': kReleaseMode ? 'production' : 'sandbox',
      'prefs': (await Notify.I.kinds()).toList(),
    };
    try {
      if (Api.I.merchant) {
        await Api.I.app('device-push', body: body);
      } else {
        await Api.I.sa('device-push', body: body);
      }
    } catch (e) {
      debugPrint('push sync: $e');
    }
  }
}

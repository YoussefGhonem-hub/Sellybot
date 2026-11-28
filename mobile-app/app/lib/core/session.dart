// Who is signed in. One login screen for everyone, like the web:
//   - a user name (no "@") -> superadmin.ashx login with this device's name: the admin app, and a device token for 30 days
//   - an email -> the merchant's login (auth.ashx): «تطبيق التاجر قريب» for now, and that sign-in is closed again
// On start the app asks "me"; a 401 there already tried the device token (Api.renew).
import 'dart:io';

import 'package:device_info_plus/device_info_plus.dart';
import 'package:flutter/foundation.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'api.dart';
import 'background.dart';
import 'json.dart';
import 'live.dart';
import 'notify.dart';
import 'push.dart';

enum SessionState { starting, signedOut, admin }

class Session extends ChangeNotifier {
  Session._();
  static final I = Session._();

  SessionState state = SessionState.starting;
  String username = '';
  bool defaultPassword = false;
  String appMin = '';
  /// shown on the login screen (e.g. the sign-in ended)
  String? notice;

  bool get needsUpdate => appMin.isNotEmpty && _older(Api.I.version, appMin);

  static bool _older(String a, String b) {
    List<int> p(String v) => v.split(RegExp(r'[.+]')).map((x) => int.tryParse(x) ?? 0).toList();
    final x = p(a), y = p(b);
    for (var i = 0; i < 3; i++) {
      final u = i < x.length ? x[i] : 0, v = i < y.length ? y[i] : 0;
      if (u != v) return u < v;
    }
    return false;
  }

  Future<void> start() async {
    await Api.I.init();
    // "the sign-in ended" only for someone who was in (not on the very first start, and not when they signed out themselves)
    Api.I.onSignedOut = () => _out(state == SessionState.admin ? 'الدخول خلص، ادخل تاني باسم المستخدم والباسورد.' : null);
    final p = await SharedPreferences.getInstance();
    try {
      final me = await Api.I.sa('me');
      await _in(me);
    } on ApiError catch (e) {
      if (e.isOffline && Api.I.hasDevice) {
        // no network now: open the app with the last name; every screen says it can't reach the server and retries
        username = p.getString('sb.user') ?? '';
        state = SessionState.admin;
        notifyListeners();
        Live.I.start();
      } else {
        _out(null);
      }
    }
  }

  Future<void> _in(Json me) async {
    username = me.s('username', username);
    defaultPassword = me.b('defaultPassword');
    appMin = me.s('appMin');
    notice = null;
    state = SessionState.admin;
    (await SharedPreferences.getInstance()).setString('sb.user', username);
    notifyListeners();
    Live.I.start();
    Badges.I.refresh();
    Background.start();
    Notify.I.ask().then((_) => Push.register());
  }

  static Future<String> deviceName() async {
    try {
      final d = DeviceInfoPlugin();
      if (Platform.isAndroid) {
        final a = await d.androidInfo;
        return '${a.manufacturer} ${a.model}'.trim();
      }
      if (Platform.isIOS) {
        final i = await d.iosInfo;
        return i.name.isNotEmpty ? i.name : i.utsname.machine;
      }
    } catch (_) {}
    return Platform.operatingSystem;
  }

  /// null = the admin is in; otherwise what to tell the user (wrong password, a merchant's account, ...)
  Future<String?> login(String user, String password) async {
    await Api.I.init();
    final u = user.trim();
    if (u.contains('@')) {
      // a merchant: the same login as the dashboard; their part of the app comes later
      await Api.I.post('auth.ashx', {'email': u, 'password': password}, q: {'action': 'login'});
      try {
        await Api.I.post('auth.ashx', {}, q: {'action': 'logout'});
      } catch (_) {}
      await Api.I.clearCookies();
      return 'merchant';
    }
    final r = await Api.I.sa('login', body: {
      'username': u,
      'password': password,
      'device': await deviceName(),
      'platform': Platform.isIOS ? 'ios' : Platform.isAndroid ? 'android' : 'windows',
      'version': Api.I.version,
    });
    await Api.I.setDevice(r.s('deviceToken'));
    await _in(r);
    return null;
  }

  Future<void> logout() async {
    try {
      await Api.I.sa('logout', body: {'device': Api.I.deviceToken ?? ''});
    } catch (_) {}
    await _clear();
    _out(null);
  }

  Future<void> _clear() async {
    await Live.I.stop();
    await Background.stop();
    await Api.I.setDevice(null);
    await Api.I.clearCookies();
    final p = await SharedPreferences.getInstance();
    for (final k in ['sb.cursor', 'sb.bgcursor', 'sb.user']) {
      await p.remove(k);
    }
    Badges.I.value = {};
  }

  void _out(String? why) {
    if (state == SessionState.signedOut && why == null) return;
    final wasIn = state == SessionState.admin;
    state = SessionState.signedOut;
    notice = why;
    if (wasIn) _clear();
    notifyListeners();
  }

  void passwordChanged() {
    defaultPassword = false;
    notifyListeners();
  }
}

// «قفل التطبيق»: if the admin turns it on (الإعدادات), the app asks for the fingerprint / face / phone's PIN when it opens and when
// it comes back after a minute away. And «إخفاء الشاشة»: the money screens can't be screenshotted or shown in the app switcher
// (Android FLAG_SECURE through the "sellybot/secure" channel in MainActivity.kt; iOS can't block screenshots).
import 'dart:io';

import 'package:flutter/foundation.dart';
import 'package:flutter/services.dart';
import 'package:local_auth/local_auth.dart';
import 'package:material_ui/material_ui.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'session.dart';

class AppLock extends ChangeNotifier {
  AppLock._();
  static final I = AppLock._();
  final auth = LocalAuthentication();

  bool on = false, hideMoney = true, locked = false;
  DateTime? _away;

  Future<void> load() async {
    final p = await SharedPreferences.getInstance();
    on = p.getBool('sb.lock') ?? false;
    hideMoney = p.getBool('sb.hideMoney') ?? true;
    locked = on;
  }

  Future<bool> available() async {
    try {
      return await auth.isDeviceSupported();
    } catch (_) {
      return false;
    }
  }

  /// turning it on asks once, so the admin knows it works on this phone
  Future<bool> setOn(bool v) async {
    if (v && !await unlock(reason: 'أكّد إنك انت علشان نشغّل القفل')) return false;
    on = v;
    (await SharedPreferences.getInstance()).setBool('sb.lock', v);
    notifyListeners();
    return true;
  }

  Future<void> setHideMoney(bool v) async {
    hideMoney = v;
    (await SharedPreferences.getInstance()).setBool('sb.hideMoney', v);
    notifyListeners();
  }

  Future<bool> unlock({String reason = 'افتح Sellybot'}) async {
    try {
      final ok = await auth.authenticate(localizedReason: reason, persistAcrossBackgrounding: true);
      if (ok) {
        locked = false;
        notifyListeners();
      }
      return ok;
    } catch (_) {
      return false;
    }
  }

  void paused() => _away = DateTime.now();
  void resumed() {
    if (on && _away != null && DateTime.now().difference(_away!) > const Duration(minutes: 1)) {
      locked = true;
      notifyListeners();
    }
    _away = null;
  }

  // ---------- no screenshots on the money screens (Android) ----------
  static const _secure = MethodChannel('sellybot/secure');
  static int _secureCount = 0;
  static Future<void> secure(bool v) async {
    if (kIsWeb || !Platform.isAndroid || !I.hideMoney) return;
    _secureCount += v ? 1 : -1;
    try {
      await _secure.invokeMethod('set', _secureCount > 0);
    } catch (_) {}
  }
}

/// covers the app with «افتح بالبصمة» while it is locked
class LockGate extends StatefulWidget {
  final Widget child;
  const LockGate({super.key, required this.child});
  @override
  State<LockGate> createState() => _LockGateState();
}

class _LockGateState extends State<LockGate> with WidgetsBindingObserver {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    AppLock.I.addListener(_changed);
    Session.I.addListener(_changed);
    WidgetsBinding.instance.addPostFrameCallback((_) => _ask());
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    AppLock.I.removeListener(_changed);
    Session.I.removeListener(_changed);
    super.dispose();
  }

  void _changed() => mounted ? setState(() {}) : null;
  bool get _show => AppLock.I.on && AppLock.I.locked && Session.I.state == SessionState.admin;

  Future<void> _ask() async {
    if (_show) await AppLock.I.unlock();
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState s) {
    if (s == AppLifecycleState.paused || s == AppLifecycleState.hidden) AppLock.I.paused();
    if (s == AppLifecycleState.resumed) {
      AppLock.I.resumed();
      _ask();
    }
  }

  @override
  Widget build(BuildContext context) {
    return Stack(children: [
      widget.child,
      if (_show)
        Positioned.fill(
          child: Material(
            color: Theme.of(context).scaffoldBackgroundColor,
            child: SafeArea(
              child: Center(
                child: Column(mainAxisSize: MainAxisSize.min, children: [
                  const Text('🔒', style: TextStyle(fontSize: 48)),
                  const SizedBox(height: 12),
                  const Text('Sellybot مقفول', style: TextStyle(fontSize: 20, fontWeight: FontWeight.w700)),
                  const SizedBox(height: 18),
                  FilledButton.icon(onPressed: _ask, icon: const Icon(Icons.fingerprint_rounded), label: const Text('افتح')),
                ]),
              ),
            ),
          ),
        ),
    ]);
  }
}

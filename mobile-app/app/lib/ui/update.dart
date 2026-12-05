// «فيه نسخة جديدة» (the user, 2026-12-02): on every launch the app asks the site for the latest version of its platform
// (app.ashx?action=version, deploy/src/RiwaqChat/AppVersion.cs). When this one is older it shows a window: «حدّث دلوقتي» opens
// TestFlight / Google Play, «بعدين» closes it. Not forced (a version below AppMin still gets UpdateScreen); it comes back on the next
// launch, and when the app comes back after 30 minutes in the background (on a phone that's opening it again).
import 'dart:async';
import 'dart:io';

import 'package:flutter/foundation.dart';
import 'package:material_ui/material_ui.dart';
import 'package:url_launcher/url_launcher.dart';

import '../core/lock.dart';
import '../core/session.dart';
import 'kit.dart';
import 'nav.dart' show rootKey;

class AppUpdate with WidgetsBindingObserver {
  AppUpdate._();
  static final I = AppUpdate._();

  static const away = Duration(minutes: 30);
  DateTime? _left;
  bool _open = false, _started = false;
  /// how many times the window came up (the tests read it)
  int shown = 0;

  String? get platform => kIsWeb ? null : Platform.isIOS ? 'ios' : Platform.isAndroid ? 'android' : null;

  void start() {
    if (_started) return;
    _started = true;
    WidgetsBinding.instance.addObserver(this);
    unawaited(check());
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.paused) _left = DateTime.now();
    if (state == AppLifecycleState.resumed) {
      final l = _left;
      _left = null;
      if (l != null && DateTime.now().difference(l) >= away) unawaited(check());
    }
  }

  /// "1.1.2+1080" newer than this app (its version, then its build when both have one)?
  static bool newer(String latest, String version, String build) {
    if (latest.isEmpty) return false;
    final parts = latest.split('+');
    List<int> p(String v) => v.split('.').map((x) => int.tryParse(x) ?? 0).toList();
    final a = p(parts[0]), b = p(version);
    for (var i = 0; i < 3; i++) {
      final x = i < a.length ? a[i] : 0, y = i < b.length ? b[i] : 0;
      if (x != y) return x > y;
    }
    if (parts.length < 2) return false;
    final lb = int.tryParse(parts[1]) ?? 0, mb = int.tryParse(build) ?? 0;
    return mb > 0 && lb > mb;
  }

  /// the first check is over (its window closed, or there was nothing to show): «قيّم Sellybot»'s window waits for it (rate_ask.dart)
  bool settled = false;
  bool get open => _open;

  /// asks the site, and shows the window when this app is older (once at a time)
  Future<void> check() async {
    try {
      await _check();
    } finally {
      settled = true;
    }
  }

  Future<void> _check() async {
    final p = platform;
    if (p == null || _open) return;
    Json v;
    try {
      v = await Api.I.app('version');
    } catch (_) {
      return;
    }
    final it = v.m(p), latest = it.s('latest');
    if (!newer(latest, Api.I.version, Api.I.build)) return;
    // a moment for the first screen, the app's own lock and the forced update screen
    for (var i = 0; i < 60; i++) {
      final ready = Session.I.state != SessionState.starting && rootKey.currentContext != null && !AppLock.I.locked && !Session.I.needsUpdate;
      if (ready) break;
      if (i == 59 || Session.I.needsUpdate) return;
      await Future.delayed(const Duration(milliseconds: 500));
    }
    final ctx = rootKey.currentContext;
    if (ctx == null || !ctx.mounted || _open) return;
    _open = true;
    shown++;
    try {
      await showDialog<void>(context: ctx, builder: (_) => _UpdateWindow(latest: latest, url: it.s('url'), notes: v.s('notes')));
    } finally {
      _open = false;
    }
  }
}

class _UpdateWindow extends StatelessWidget {
  final String latest, url, notes;
  const _UpdateWindow({required this.latest, required this.url, required this.notes});

  Future<void> _go(BuildContext context) async {
    Navigator.of(context).pop();
    var ok = await launchUrl(Uri.parse(url), mode: LaunchMode.externalApplication).catchError((_) => false);
    // TestFlight's own link opens the app; without it, its page
    if (!ok && url.startsWith('itms-beta')) ok = await launchUrl(Uri.parse('https://testflight.apple.com'), mode: LaunchMode.externalApplication).catchError((_) => false);
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context), v = latest.split('+').first;
    return Dialog(
      insetPadding: const EdgeInsets.symmetric(horizontal: 24),
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(24)),
      clipBehavior: Clip.antiAlias,
      child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Container(
          padding: const EdgeInsets.fromLTRB(20, 22, 20, 18),
          decoration: BoxDecoration(gradient: s.grad),
          child: Column(children: [
            const Text('🚀', style: TextStyle(fontSize: 40)),
            const SizedBox(height: 6),
            const Text('فيه نسخة جديدة من Sellybot', textAlign: TextAlign.center, style: TextStyle(color: Colors.white, fontSize: 19, fontWeight: FontWeight.w700)),
            const SizedBox(height: 4),
            Text('نسختك ${arDigits(Api.I.version)} والجديدة ${arDigits(v)}', textAlign: TextAlign.center, style: const TextStyle(color: Colors.white, fontSize: 13)),
          ]),
        ),
        Padding(
          padding: const EdgeInsets.fromLTRB(20, 16, 20, 4),
          child: Text(notes.isNotEmpty ? notes : 'حدّث الأبلكيشن علشان توصلك آخر المميزات والتحسينات.', textAlign: TextAlign.center, style: TextStyle(color: s.muted, height: 1.7)),
        ),
        Padding(
          padding: const EdgeInsets.fromLTRB(20, 12, 20, 6),
          child: FilledButton(onPressed: () => _go(context), child: const Text('حدّث دلوقتي')),
        ),
        Padding(
          padding: const EdgeInsets.fromLTRB(20, 0, 20, 14),
          child: TextButton(onPressed: () => Navigator.of(context).pop(), child: const Text('بعدين')),
        ),
      ]),
    );
  }
}

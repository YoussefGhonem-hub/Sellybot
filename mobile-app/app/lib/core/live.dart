// The badge counts and the live connection (SignalR, the server's /signalr hub "admin" for the admin, "store" for a store owner).
//   - Badges.I: the admin's requests / tickets / shops / meta / council / wa / reviews / total (superadmin.ashx badges), or the store
//     owner's orders / pay / returns / reviews / chats / unread / support / reply / total (app.ashx badges), and every live message
//   - Live.I: connects while the admin is signed in and the app is open; each new event becomes a notification and refreshes
//     the badges. On every (re)connection hello(cursor) brings what was missed: the badges, and on Android the notifications
//     the 15-minute check hasn't shown (on iPhone Apple already showed them).
import 'dart:async';
import 'dart:io';

import 'package:flutter/foundation.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'api.dart';
import 'config.dart';
import 'json.dart';
import 'me.dart';
import 'notify.dart';
import 'signalr.dart';

class Badges extends ValueNotifier<Json> {
  Badges._() : super(<String, dynamic>{});
  static final I = Badges._();

  /// (2026-12-01) the rented stores waiting for review moved to «طلبات الاشتراك» (shopRev, AdminApp.Now): they count there, and
  /// «المتاجر المؤجرة» keeps the new reports. A server without shopRev gives 0, so nothing moves.
  int n(String k) => switch (k) {
        'requests' => value.i('requests') + value.i('shopRev'),
        'shops' => value.i('shops') - value.i('shopRev'),
        _ => value.i(k),
      };
  int get inbox => n('requests') + n('tickets');
  /// «المزيد»: + «⭐ آراء التجار» waiting for the admin (reviews, 2026-12-02; a store owner's «reviews» is «متجري»'s, counted in [shop])
  /// + «📞 تجارب محتاجة مكالمة» (calls: new trials with no channel + «ظبطهولي» not called yet, TrialCalls.cs)
  int get more => n('shops') + n('meta') + n('council') + n('wa') + n('reviews') + n('calls');

  // ---- a store owner's ----
  /// «المحادثات»: conversations waiting (or «زبايني» when the plan has no inbox: nothing to count)
  int get chats => n('chats');
  /// «متجري»: new orders, transfers to review, returns and reviews waiting
  int get shop => n('orders') + n('pay') + n('returns') + n('reviews');
  /// «المزيد»: support's replies + «🙋 زباين محتاجينك» still waiting
  int get mMore => n('support') + n('needs');

  void set(Json b) {
    if (b.isEmpty) return;
    value = b;
  }

  Future<void> refresh() async {
    if (Api.I.staff) return;
    if (Api.I.merchant) {
      try {
        set(await Api.I.app('badges'));
      } catch (_) {
        // a server without app.ashx badges yet: what "me" already says (new orders, support's replies)
        final me = Me.I.value;
        if (me.isNotEmpty) set({'orders': me.m('shop').i('n'), 'support': me.i('supportAnswered'), 'total': me.m('shop').i('n') + me.i('supportAnswered')});
      }
      return;
    }
    try {
      set(await Api.I.sa('badges'));
    } catch (_) {}
  }
}

class Live {
  Live._();
  static final I = Live._();

  HubConnection? _hub;
  String? _cursor;
  final events = StreamController<Json>.broadcast();
  final state = ValueNotifier<LiveState>(LiveState.off);
  String get transport => _hub?.transport ?? '';
  String? get lastError => _hub?.lastError;

  Future<void> start() async {
    if (_hub != null) return;
    await Api.I.init();
    if (Api.I.staff) return;
    final p = await SharedPreferences.getInstance();
    _cursor = p.getString('sb.cursor');
    final hub = HubConnection(
      base: Config.base,
      hub: Api.I.merchant ? 'store' : 'admin',
      dio: Api.I.dio,
      cookies: Api.I.cookieHeader,
      onMessage: _message,
      onAuthFailed: Api.I.renew,
      onConnected: () async {
        final r = asJson(await _hub!.invoke('Hello', [_cursor]));
        await _take(r, missed: true);
      },
    );
    hub.state.addListener(() => state.value = hub.state.value);
    _hub = hub;
    hub.start();
  }

  Future<void> stop() async {
    final h = _hub;
    _hub = null;
    state.value = LiveState.off;
    await h?.stop();
  }

  /// the app is in front again
  void resume() {
    _hub?.kick();
    Badges.I.refresh();
  }

  void _message(String method, List args) {
    final a = args.isNotEmpty ? asJson(args[0]) : <String, dynamic>{};
    if (method == 'events') {
      _take(a);
    } else if (method == 'badges') {
      Badges.I.set(a);
    }
  }

  Future<void> _take(Json r, {bool missed = false}) async {
    final c = r.s('cursor');
    if (c.isNotEmpty) {
      _cursor = c;
      try {
        (await SharedPreferences.getInstance()).setString('sb.cursor', c);
      } catch (_) {}
    }
    Badges.I.set(r.m('badges'));
    for (final e in r.ls('events')) {
      events.add(e);
      // missed while away: on iPhone Apple's push showed it already
      if (missed && !kIsWeb && Platform.isIOS) {
        await Notify.I.markSeen(e.s('key'));
        continue;
      }
      await Notify.I.show(e);
    }
  }
}

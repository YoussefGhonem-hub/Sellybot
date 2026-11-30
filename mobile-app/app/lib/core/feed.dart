// The 🔔 in the header: every notification lately, read or not, for the admin and for a store owner.
//   - the admin's: superadmin.ashx feed (AdminApp.Recent: the last 30 days, worked out from the tables, done = handled)
//   - a store owner's: app.ashx feed (StoreEvents.Feed: the newest 40 stored events, the same list as the web dashboard's bell)
// Each live event (Live.events) goes on top as it comes. "Unread" = newer than the last time the list was opened, kept on the phone
// per account; the first time, everything already there counts as seen.
import 'dart:async';

import 'package:flutter/foundation.dart' show ChangeNotifier;
import 'package:shared_preferences/shared_preferences.dart';

import 'api.dart';
import 'json.dart';
import 'live.dart';
import 'me.dart';
import 'session.dart';

class Feed extends ChangeNotifier {
  Feed._();
  static final I = Feed._();

  List<Json> items = [];
  bool loaded = false, loading = false;
  Object? error;
  DateTime? _seen;
  String _who = '';
  StreamSubscription<Json>? _live;

  /// the account the list belongs to (another sign-in on the same phone starts its own)
  String get _account => Session.I.isMerchant ? 'm.${Me.I.id}' : 'a.${Session.I.username}';
  String get _key => 'sb.bell.seen.$_account';

  static DateTime _at(Json e) => DateTime.tryParse(e.s('at'))?.toUtc() ?? DateTime.fromMillisecondsSinceEpoch(0, isUtc: true);

  bool isNew(Json e) => _seen != null && _at(e).isAfter(_seen!);
  /// signed in again as someone else: the list is the last account's
  bool get stale => _who != _account;
  int get unread => stale ? 0 : items.where(isNew).length;

  Future<void> load() async {
    if (!Session.I.signedIn || Session.I.isStaff || loading) return;
    _live ??= Live.I.events.stream.listen(_add);
    if (_who != _account) {
      _who = _account;
      items = [];
      loaded = false;
      _seen = null;
    }
    loading = true;
    notifyListeners();
    try {
      final r = Session.I.isMerchant ? await Api.I.app('feed') : await Api.I.sa('feed');
      final l = r.ls('events').toList()..sort((a, b) => _at(b).compareTo(_at(a)));
      // what came live while loading stays too
      final keys = l.map((e) => e.s('key')).toSet();
      items = [...items.where((e) => !keys.contains(e.s('key')) && _at(e).isAfter(l.isEmpty ? DateTime(0) : _at(l.first))), ...l];
      error = null;
      loaded = true;
      if (_seen == null) {
        final p = await SharedPreferences.getInstance();
        final s = DateTime.tryParse(p.getString(_key) ?? '');
        if (s != null) {
          _seen = s;
        } else {
          _seen = items.isEmpty ? DateTime.now().toUtc() : _at(items.first);
          await p.setString(_key, _seen!.toIso8601String());
        }
      }
    } catch (e) {
      error = e;
    }
    loading = false;
    notifyListeners();
  }

  void _add(Json e) {
    if (!Session.I.signedIn || Session.I.isStaff || e.s('key').isEmpty) return;
    if (items.any((x) => x.s('key') == e.s('key'))) return;
    items = [e, ...items];
    notifyListeners();
  }

  /// the list was opened: everything in it is read
  Future<void> seeAll() async {
    if (items.isEmpty) return;
    final top = _at(items.first);
    if (_seen != null && !top.isAfter(_seen!)) return;
    _seen = top;
    notifyListeners();
    try {
      (await SharedPreferences.getInstance()).setString(_key, top.toIso8601String());
    } catch (_) {}
  }

  /// signed out: nothing of the last account stays on screen
  void clear() {
    items = [];
    loaded = false;
    _seen = null;
    _who = '';
    error = null;
    notifyListeners();
  }
}

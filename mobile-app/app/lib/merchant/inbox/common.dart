// «💬 محادثاتي» (SellyChat), the pieces its three screens share. The server is api/inbox.ashx (Inbox.cs, InboxHandler), the web
// page is inbox.html, and the team is the dashboard's «💬 محادثاتي» tab:
//   GET  ?action=me -> {id, name, owner, store, slug, people:[{id, name}]} (id 0 = the owner)
//   a 403 when the store doesn't have it: plan_locked (the plan) or closed, with the server's own words
//   pictures: a message's `image` is "api/inbox.ashx?action=media&chan=&id=" (the customer's, needs the cookie) or
//   "api/inbox-file.ashx?k=" (the team's); both come through Api.I.bytes and are kept in memory (InboxMedia)
// Polling (InboxPolling): the web asks every 3 s (a chat) / 6 s (the list) while the page is open. The app does the same only while
// the screen is the one in front: not in the background, not on another tab, not under another screen.
import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../ui/kit.dart';

// ---------------------------------------------------------------- the server

Future<Json> inboxGet(String action, [Map<String, String>? q]) async => asJson(await Api.I.get('inbox.ashx', q: {'action': action, ...?q}));

Future<Json> inboxPost(String action, Object body) async => asJson(await Api.I.post('inbox.ashx', body, q: {'action': action}));

/// who is answering (?action=me): the owner (id 0) or an employee, and the people a chat can be with.
/// Kept for one store: another store (brands.ashx switch) or another sign-in asks again (Me.I.id).
class InboxWho {
  InboxWho._();
  static Json? _me;
  static int _for = -1;
  static Future<Json>? _loading;

  static Json? get _mine => _for == Me.I.id ? _me : null;
  static Json? get cached => _mine;
  static int get id => _mine?.i('id') ?? 0;
  static String get name => _mine?.s('name') ?? 'صاحب المتجر';
  static bool get owner => _mine?.b('owner', true) ?? true;
  /// «✗ الرد ده غلط؟» under the assistant's replies (Gaps.Fix): a merchant's store, not Sellybot's own
  static bool get fix => _mine?.b('fix') ?? false;
  static List<Json> get people => _mine?.ls('people') ?? const [];

  static Future<Json> load({bool fresh = false}) {
    final have = _mine;
    if (!fresh && have != null) return Future.value(have);
    final store = Me.I.id;
    return _loading ??= inboxGet('me').then((m) {
      _me = m;
      _for = store;
      return m;
    }).whenComplete(() => _loading = null);
  }

  /// after the team changed (a new or removed employee): the assign list follows
  static void forget() => _me = null;
}

// ---------------------------------------------------------------- channels and faces
// a chat's chan is "wa<line>" (wa0 = the main number), "fb", "ig" or "tg"; its kind is the same without the line

const _colors = [Color(0xFFE8774A), Color(0xFF2E9D5B), Color(0xFF5B5BD6), Color(0xFFD64545), Color(0xFF0EA5A4), Color(0xFF9B5DE5), Color(0xFFE84A8A), Color(0xFF1A73E8), Color(0xFF6B8E23), Color(0xFFC97B1E)];

/// the web's color(s): the same name gets the same colour
Color faceColor(String s) {
  var h = 0;
  for (final u in s.codeUnits) {
    h = (h * 31 + u).toSigned(32);
  }
  return _colors[h.abs() % _colors.length];
}

/// the web's initials(n): the first letter of the first two words
String faceLetters(String n) {
  final t = n.replaceAll(RegExp(r'[^\p{L}\p{N} ]', unicode: true), '').trim();
  if (t.isEmpty) return '؟';
  final p = t.split(RegExp(r'\s+'));
  return (String.fromCharCode(p[0].runes.first) + (p.length > 1 && p[1].isNotEmpty ? String.fromCharCode(p[1].runes.first) : '')).toUpperCase();
}

/// a customer's round face with their channel's mark at its corner
class ChatFace extends StatelessWidget {
  final String name, kind;
  final double size;
  const ChatFace(this.name, this.kind, {super.key, this.size = 44});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final mark = size * .46;
    return SizedBox(
      width: size,
      height: size,
      child: Stack(clipBehavior: Clip.none, children: [
        Container(
          width: size,
          height: size,
          alignment: Alignment.center,
          decoration: BoxDecoration(color: faceColor(name), shape: BoxShape.circle),
          child: Text(faceLetters(name), style: TextStyle(color: Colors.white, fontWeight: FontWeight.w700, fontSize: size * .34)),
        ),
        if (kind.isNotEmpty)
          PositionedDirectional(
            bottom: -2,
            end: -2,
            child: Container(
              width: mark,
              height: mark,
              decoration: BoxDecoration(shape: BoxShape.circle, border: Border.all(color: s.card, width: 2), color: _markColor(kind), gradient: _markGrad(kind)),
              child: Icon(_markIcon(kind), size: mark * .55, color: Colors.white),
            ),
          ),
      ]),
    );
  }
}

Color? _markColor(String k) => switch (k) {
      'wa' => const Color(0xFF25D366),
      'tg' => const Color(0xFF2AA3E0),
      _ => null,
    };

Gradient? _markGrad(String k) => switch (k) {
      'fb' => const LinearGradient(colors: [Color(0xFF0A7CFF), Color(0xFFA334FA)], begin: Alignment.topLeft, end: Alignment.bottomRight),
      'ig' => const LinearGradient(colors: [Color(0xFFF9A03F), Color(0xFFE1306C), Color(0xFF833AB4)], begin: Alignment.topLeft, end: Alignment.bottomRight),
      _ => null,
    };

IconData _markIcon(String k) => switch (k) {
      'fb' => Icons.facebook,
      'ig' => Icons.photo_camera_rounded,
      'tg' => Icons.telegram,
      _ => Icons.chat_rounded,
    };

// ---------------------------------------------------------------- times, the way inbox.html says them

/// the list's time: «دلوقتي», «من ٥ د», today's hour, «امبارح», or the day and month
String chatAgo(String iso) {
  final d = parseIso(iso);
  if (d == null) return '';
  final now = DateTime.now();
  final s = now.difference(d).inSeconds;
  if (s < 60) return 'دلوقتي';
  if (s < 3600) return 'من ${fmt(s ~/ 60)} د';
  if (s < 86400 && now.day == d.day) return clock(iso);
  if (s < 172800) return 'امبارح';
  return arDigits('${d.day} ${months[d.month - 1]}');
}

/// the line between days in a chat: «النهارده», «امبارح», or the weekday and date
String chatDay(DateTime d) {
  final now = DateTime.now();
  bool same(DateTime a, DateTime b) => a.year == b.year && a.month == b.month && a.day == b.day;
  if (same(d, now)) return 'النهارده';
  if (same(d, now.subtract(const Duration(days: 1)))) return 'امبارح';
  return '${weekdays[d.weekday - 1]} ${arDigits('${d.day}')} ${months[d.month - 1]}';
}

// ---------------------------------------------------------------- pictures with the cookie

/// the chat's pictures, fetched once each and kept while the app is open (the newest 80)
class InboxMedia {
  InboxMedia._();
  static final _kept = <String, Uint8List>{};
  static final _failed = <String>{};
  static final _loading = <String, Future<Uint8List?>>{};

  static Uint8List? cached(String url) => _kept[url];

  static Future<Uint8List?> load(String url) {
    final have = _kept[url];
    if (have != null) return Future.value(have);
    if (_failed.contains(url)) return Future.value(null);
    return _loading[url] ??= _fetch(url).whenComplete(() => _loading.remove(url));
  }

  static Future<Uint8List?> _fetch(String url) async {
    try {
      // "api/inbox.ashx?action=media&chan=wa0&id=12" -> Api.I.bytes('inbox.ashx', q: {...})
      final u = Uri.parse(url);
      final path = u.path.startsWith('api/') ? u.path.substring(4) : u.path.startsWith('/api/') ? u.path.substring(5) : u.path;
      final r = await Api.I.bytes(path, q: u.queryParameters);
      if (r.bytes.isEmpty || !r.type.startsWith('image/')) {
        _failed.add(url);
        return null;
      }
      final b = Uint8List.fromList(r.bytes);
      _kept[url] = b;
      if (_kept.length > 80) _kept.remove(_kept.keys.first);
      return b;
    } catch (e) {
      // a 404: the picture isn't there any more (WhatsApp's links end, ours are kept 30 days)
      if (e is ApiError && !e.isOffline) _failed.add(url);
      return null;
    }
  }
}

/// a picture in a chat bubble: loading, «📷 الصورة مش متاحة», or the picture (a tap opens it on the whole screen)
class InboxPicture extends StatefulWidget {
  final String url;
  const InboxPicture(this.url, {super.key});
  @override
  State<InboxPicture> createState() => _InboxPictureState();
}

class _InboxPictureState extends State<InboxPicture> {
  Uint8List? bytes;
  bool done = false;

  @override
  void initState() {
    super.initState();
    bytes = InboxMedia.cached(widget.url);
    done = bytes != null;
    if (!done) {
      InboxMedia.load(widget.url).then((b) {
        if (mounted) {
          setState(() {
            bytes = b;
            done = true;
          });
        }
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final b = bytes;
    if (!done) {
      return Container(
        width: 200,
        height: 150,
        margin: const EdgeInsets.only(top: 2, bottom: 4),
        alignment: Alignment.center,
        decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(10)),
        child: const SizedBox(width: 22, height: 22, child: CircularProgressIndicator(strokeWidth: 2.2)),
      );
    }
    if (b == null) return Padding(padding: const EdgeInsets.symmetric(vertical: 2), child: Text('📷 الصورة مش متاحة', style: TextStyle(color: s.muted, fontSize: 13.5)));
    final dpr = MediaQuery.devicePixelRatioOf(context);
    return Padding(
      padding: const EdgeInsets.only(top: 2, bottom: 4),
      child: GestureDetector(
        onTap: () => Navigator.of(context).push(PageRouteBuilder(
          opaque: true,
          pageBuilder: (_, _, _) => _PictureView(b),
          transitionsBuilder: (_, a, _, child) => FadeTransition(opacity: a, child: child),
        )),
        child: ClipRRect(
          borderRadius: BorderRadius.circular(10),
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxHeight: 320, maxWidth: 280),
            child: Image.memory(b, fit: BoxFit.contain, cacheWidth: (280 * dpr).round(), gaplessPlayback: true,
                errorBuilder: (_, _, _) => Text('📷 الصورة مش متاحة', style: TextStyle(color: s.muted, fontSize: 13.5))),
          ),
        ),
      ),
    );
  }
}

class _PictureView extends StatelessWidget {
  final Uint8List bytes;
  const _PictureView(this.bytes);
  @override
  Widget build(BuildContext context) => Scaffold(
        backgroundColor: Colors.black,
        appBar: AppBar(backgroundColor: Colors.black, foregroundColor: Colors.white, title: const Text('صورة')),
        body: Center(child: InteractiveViewer(maxScale: 5, child: Image.memory(bytes, fit: BoxFit.contain))),
      );
}

// ---------------------------------------------------------------- asking for news while the screen is in front

/// Runs [poll] every [every] while this screen is the one in front: the app in the foreground, its tab the open one and
/// no other screen over it (TickerMode is off for a hidden tab and for a screen under another). Coming back to the front asks at once.
mixin InboxPolling<T extends StatefulWidget> on State<T> {
  Duration get every;
  Future<void> poll();

  Timer? _timer;
  ValueListenable<TickerModeData>? _ticker;
  AppLifecycleListener? _life;
  bool _foreground = true, _busy = false, _started = false;

  bool get inFront => _foreground && (_ticker?.value.enabled ?? true);

  /// call once the first load is done
  void startPolling() {
    if (_started) return;
    _started = true;
    _life = AppLifecycleListener(onStateChange: (st) {
      _foreground = st == AppLifecycleState.resumed;
      _sync(now: _foreground);
    });
    _sync(now: false);
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    final t = TickerMode.getValuesNotifier(context);
    if (!identical(t, _ticker)) {
      _ticker?.removeListener(_tickerChanged);
      _ticker = t..addListener(_tickerChanged);
      _sync(now: false);
    }
  }

  void _tickerChanged() => _sync(now: true);

  void _sync({required bool now}) {
    if (!_started || !mounted) return;
    if (inFront) {
      if (_timer == null) {
        _timer = Timer.periodic(every, (_) => _run());
        if (now) _run();
      }
    } else {
      _timer?.cancel();
      _timer = null;
    }
  }

  /// ask now (after sending, after an action), unless a question is already on its way
  Future<void> pollNow() => _run();

  Future<void> _run() async {
    if (_busy || !mounted) return;
    _busy = true;
    try {
      await poll();
    } catch (_) {
      // a missed tick: the next one asks again
    } finally {
      _busy = false;
    }
  }

  @override
  void dispose() {
    _timer?.cancel();
    _ticker?.removeListener(_tickerChanged);
    _life?.dispose();
    super.dispose();
  }
}

// ---------------------------------------------------------------- not in the plan

/// The whole of «محادثاتي» when the store doesn't have it: what the server says about it (inbox.html's closed box), and «💎 باقتي»
/// when it's the plan. [error] is the answer the screen already got; without it the server is asked (?action=me).
class InboxClosed extends StatefulWidget {
  final ApiError? error;
  const InboxClosed({super.key, this.error});
  @override
  State<InboxClosed> createState() => _InboxClosedState();
}

class _InboxClosedState extends State<InboxClosed> {
  ApiError? e;
  bool asking = false;

  @override
  void initState() {
    super.initState();
    e = widget.error;
    if (e == null) _ask();
  }

  Future<void> _ask() async {
    setState(() => asking = true);
    try {
      await inboxGet('me');
    } catch (x) {
      if (x is ApiError) e = x;
    }
    if (mounted) setState(() => asking = false);
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final err = e;
    final plan = err == null || err.code == 'plan_locked';
    return ListView(padding: const EdgeInsets.fromLTRB(24, 48, 24, 96), children: [
      const Text('💬', textAlign: TextAlign.center, style: TextStyle(fontSize: 46)),
      const SizedBox(height: 12),
      const Text('SellyChat مش متاح لمتجرك دلوقتي', textAlign: TextAlign.center, style: TextStyle(fontSize: 18, fontWeight: FontWeight.w700)),
      const SizedBox(height: 8),
      if (asking)
        const Center(child: Padding(padding: EdgeInsets.all(12), child: SizedBox(width: 22, height: 22, child: CircularProgressIndicator(strokeWidth: 2.2))))
      else if (err != null)
        Text(err.message, textAlign: TextAlign.center, style: TextStyle(color: s.muted, fontSize: 15, height: 1.6)),
      const SizedBox(height: 20),
      if (plan) Center(child: FilledButton(onPressed: () => context.push('/m/plan'), child: const Text('💎 باقتي'))),
      if (err != null && err.status != 403) Center(child: TextButton(onPressed: _ask, child: const Text('جرّب تاني'))),
    ]);
  }
}

/// [child] when the plan has «محادثاتي» (me.hide hasn't "inbox"), the closed box otherwise; follows "me" as it changes
class InboxGate extends StatelessWidget {
  final String title;
  final Widget? leading;
  final Widget Function() child;
  const InboxGate({super.key, required this.title, required this.child, this.leading});
  @override
  Widget build(BuildContext context) => ValueListenableBuilder<Json>(
        valueListenable: Me.I,
        builder: (context, _, _) => Me.I.can('inbox') ? child() : SbPage(title: title, leading: leading, body: const InboxClosed()),
      );
}

/// a 403 from inbox.ashx: the store doesn't have «محادثاتي» (any more)
bool inboxClosedError(Object? e) => e is ApiError && e.status == 403 && (e.code == 'plan_locked' || e.code == 'closed');

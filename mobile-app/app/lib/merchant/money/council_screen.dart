// Phase 13: «🧠 فكّر معانا» (dashboard.html data-panel="council"), api/council.ashx:
//   GET → {on, balance, free, everPaid, per1k, avg, avgAsk, minEgp, packs[{egp, tokens}], minIdea, maxIdea, sessions[], asking, topups[], ledger[], pay{number, info, qr, methods}}
//   GET ?id= → one idea {id, idea, status, tokens, charged, at, answer, useData, asks[{id, q, a, status, charged}]}
//   POST ?action=ask {idea, useData} / follow {id, q}: Server-Sent Events (Council.cs Ask): "event: start" {id}, many "event: text" {t},
//        "event: end" {status done|no|failed, id, tokens, charged, balance}. Read with Api.I.lines as it comes and written on the screen
//        (a redraw at most every 140 ms); if the connection drops after start, ?id= is asked every 4 s (a follow-up: every 3 s).
//   POST ?action=topup {amount, method, ref, refNo, note} | cancel {id}: both answer with the whole state again.
// The answer is split into cards (the 7 advisors, the opinion, confidence, risks, steps, the strongest other view) by cnParse,
// ported exactly in council_parse.dart. Words: «المستشارين» / «الرأي» / «فكرة». Hidden when the plan hides it (me.hide "council").
import 'dart:async';
import 'dart:convert';

import 'package:material_ui/material_ui.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../../core/lock.dart';
import '../../core/me.dart';
import '../../core/sales.dart';
import '../../ui/kit.dart';
import 'common.dart';
import 'council_parse.dart';
import '../crm/paged_rows.dart';

const _cnEx = [
  ('عرض جديد', 'عندي 80 تيشيرت صيفي واقفين من شهرين، وعايز أخلّصهم قبل آخر الشهر. القطعة بتكلّفني 180 وببيعها بـ 350، والشحن 60 على الزبون. محتار بين خصم 30% و«اشتري 2 والتالتة هدية»، وخايف من المرتجع لأن أوردر من كل 5 بيرجع.'),
  ('منتج جديد', 'عايز أنزّل هودي بـ 600 جنيه، وأغلى حاجة عندي دلوقتي بـ 350. المورد أقل كمية عنده 50 قطعة، القطعة بـ 320. ببيع حوالي 100 أوردر في الشهر. محتار آخد الـ 50 ولا أدوّر على مورد بكمية أقل. عايز أزوّد متوسط الأوردر من غير ما فلوسي تقف في المخزون.'),
  ('شحن مجاني', 'محتار أخلّي الشحن مجاني لأي أوردر فوق 500 جنيه، ولا أسيبه 60 على الزبون وأصرف الفرق إعلانات. متوسط الأوردر عندي 420، ومكسبي فيه حوالي 130، وببيع 150 أوردر في الشهر. عايز أزوّد متوسط الأوردر في خلال شهرين.'),
];
const _cnQ = ['ابدأ إزاي لو ميزانيتي صغيرة؟', 'اشرحلي أول خطوة بالتفصيل', 'إيه اللي يخليكم تغيّروا رأيكم؟'];
const _cnTpl = ['عايز أعمل:', 'أرقامي (سعر البيع، التكلفة، الشحن، ببيع كام):', 'محتار في:', 'عايز أوصل لـ:'];
const _ledgerKind = {'free': '🎁 هدية للتجربة', 'topup': '➕ شحن', 'session': '🧠 فكرة', 'follow': '💬 رسالة في نفس الفكرة', 'gift': '🎁 من إدارة Sellybot'};
final _notA = RegExp(r'^NOT A', caseSensitive: false);

/// what the owner wrote, without the form's labels
String _bare(String t) {
  for (final x in _cnTpl) {
    t = t.split(x).join(' ');
  }
  return t.replaceAll(RegExp(r'\s+'), ' ').trim();
}

/// a line of the form left empty isn't sent
String _filled(String t) => t.split('\n').where((l) => !_cnTpl.contains(l.trim())).join('\n').trim();

class MCouncilScreen extends StatefulWidget {
  const MCouncilScreen({super.key});
  @override
  State<MCouncilScreen> createState() => _MCouncilScreenState();
}

class _MCouncilScreenState extends State<MCouncilScreen> with WidgetsBindingObserver {
  final key = GlobalKey<LoadViewState<Json>>();
  final scroll = ScrollController();
  final outKey = GlobalKey(), formKey = GlobalKey(), topKey = GlobalKey(), noteKey = GlobalKey(), talkKey = GlobalKey();
  Json? cn;
  bool busy = false, _firstDone = false;

  // the idea
  final ideaC = TextEditingController();
  final ideaF = FocusNode();
  bool useData = true;
  String msg = '';

  // what is drawn: '' = «مين بيفكّر معاك؟», 'wait' = the advisors at the table, 'draw' = an answer (live while it streams)
  String outMode = '', waitText = '';
  String drawText = '';
  bool drawLive = false;
  Json? meta;
  String full = '';
  Timer? _drawT;

  // «اسأل عن الرأي ده»
  Json? curTalk;   // {id, asks: [{q, a, status, charged}]}
  final qC = TextEditingController();
  String qMsg = '';

  // polling ?id= after the connection dropped (or the page was left while they talked)
  Timer? _pollT;
  ({bool talk, int id, int n})? _polling;

  // top-up
  bool topOpen = false, topSending = false, _secured = false;
  int amount = 0;
  final amtC = TextEditingController(), refNoC = TextEditingController(), fromC = TextEditingController(), noteC = TextEditingController();
  String method = '', topMsg = '';

  // the guide
  int gAt = 0;
  bool? guideOpen;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    _pollT?.cancel();
    _drawT?.cancel();
    if (_secured) AppLock.secure(false);
    for (final c in [ideaC, qC, amtC, refNoC, fromC, noteC]) {
      c.dispose();
    }
    ideaF.dispose();
    scroll.dispose();
    super.dispose();
  }

  // the app in the background: no asking; back in front: on from where it was
  @override
  void didChangeAppLifecycleState(AppLifecycleState s) {
    if (s == AppLifecycleState.paused || s == AppLifecycleState.hidden) {
      _pollT?.cancel();
    } else if (s == AppLifecycleState.resumed) {
      final p = _polling;
      if (p != null && !(_pollT?.isActive ?? false)) p.talk ? _talkPoll(p.id, p.n) : _poll(p.id, p.n);
    }
  }

  // ---------- numbers and words ----------
  String _tok(num n) => '${fmt(n)} توكن';
  int get _avg => (cn?.i('avg') ?? 1) < 1 ? 1 : cn!.i('avg');
  String _ideas(num tokens) {
    var n = (tokens / _avg).floor();
    if (tokens > 0 && n < 1) n = 1;
    return n == 1 ? 'فكرة واحدة' : n == 2 ? 'فكرتين' : n >= 3 && n <= 10 ? '${fmt(n)} أفكار' : '${fmt(n)} فكرة';
  }

  String _msgsN(int n) => n == 1 ? 'رسالة واحدة' : n == 2 ? 'رسالتين' : n <= 10 ? '${fmt(n)} رسايل' : '${fmt(n)} رسالة';
  int _tokensFor(int egp) => (egp / (cn?.n('per1k') ?? .5) * 1000).floor();
  String _egp(num t) => '${money2((t * (cn?.n('per1k') ?? .5) / 10).round() / 100)} جنيه';

  void _to(GlobalKey k, {double at = 0}) => WidgetsBinding.instance.addPostFrameCallback((_) {
        final c = k.currentContext;
        if (c != null && c.mounted) Scrollable.ensureVisible(c, duration: const Duration(milliseconds: 350), alignment: at);
      });

  // ---------- loading (loadCouncil / cnReload) ----------
  Future<Json> _load() async {
    final r = asJson(await Api.I.get('council.ashx'));
    _take(r);
    if (!_firstDone) {
      _firstDone = true;
      try {
        final g = (await SharedPreferences.getInstance()).getString('sb-cn-guide');
        guideOpen ??= r.ls('sessions').isEmpty && g != '0';
      } catch (_) {
        guideOpen ??= r.ls('sessions').isEmpty;
      }
      WidgetsBinding.instance.addPostFrameCallback((_) => _resume(r));
    }
    return r;
  }

  /// left while the advisors were talking: wait for it, or show the idea that has a reply being written
  Future<void> _resume(Json r) async {
    if (!mounted) return;
    final run = r.ls('sessions').where((x) => x.s('status') == 'running').firstOrNull;
    if (run != null && !busy) {
      _wait('المستشارين لسه بيتناقشوا في فكرتك. هنعرض الرأي أول ما يخلصوا…');
      _poll(run.i('id'));
    } else if (r['asking'] != null && !busy && curTalk == null) {
      try {
        _show(asJson(await Api.I.get('council.ashx', q: {'id': r.s('asking')})));
      } catch (_) {}
    }
  }

  Future<void> _reloadQuiet() async {
    try {
      final r = asJson(await Api.I.get('council.ashx'));
      if (mounted) setState(() => _take(r));
    } catch (_) {}
  }

  /// cnRender's side of it: the top-up form opens by itself when the balance is empty (and no top-up is waiting)
  void _take(Json r) {
    cn = r;
    final t = r.ls('topups').firstOrNull;
    if (t != null && t.s('status') == 'pending') {
      _topClose();
    } else if (r.n('balance') <= 0 && !busy && !topOpen) {
      _topOpen();
    }
  }

  // ---------- the output ----------
  void _wait(String text) => setState(() {
        outMode = 'wait';
        waitText = text;
        curTalk = null;
      });

  void _outClose() => setState(() {
        outMode = '';
        curTalk = null;
      });

  void _draw(String text, bool live, Json? m) => setState(() {
        outMode = 'draw';
        drawText = text;
        drawLive = live;
        meta = m;
        if (!live) _talkSet(m != null && m.i('id') > 0 ? m : null);
      });

  void _talkSet(Json? s) {
    final other = curTalk == null || s == null || curTalk!.i('id') != s.i('id');
    curTalk = s == null ? null : {'id': s.i('id'), 'asks': [for (final a in s.ls('asks')) Map<String, dynamic>.of(a)]};
    if (other) {
      qC.clear();
      qMsg = '';
    }
  }

  void _show(Json s) {
    if (s.s('status') == 'running') {
      _wait('المستشارين لسه بيتناقشوا في فكرتك…');
      _poll(s.i('id'));
      return;
    }
    _draw(s.s('answer'), false, s);
    if (s.ls('asks').any((a) => a.s('status') == 'running')) {
      setState(() => busy = true);
      _talkPoll(s.i('id'));
    }
  }

  Future<void> _open(int id) async {
    if (busy) {
      toast(context, 'استنى المستشارين يخلصوا الأول.');
      return;
    }
    try {
      _show(asJson(await Api.I.get('council.ashx', q: {'id': '$id'})));
      _to(outKey);
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  /// the page was left or the connection dropped while the advisors talked: it finished on the server, so ask for it
  void _poll(int id, [int n = 0]) {
    _pollT?.cancel();
    _polling = (talk: false, id: id, n: n);
    _pollT = Timer(const Duration(seconds: 4), () async {
      try {
        final s = asJson(await Api.I.get('council.ashx', q: {'id': '$id'}));
        if (!mounted) return;
        if (s.s('status') == 'running') {
          if (n < 75) {
            _poll(id, n + 1);
            return;
          }
        } else if (s.s('status') == 'done') {
          _draw(s.s('answer'), false, s);
        } else {
          _outClose();
          _end(s.s('status'), s.s('answer'));
        }
      } catch (_) {
        if (n < 75) {
          _poll(id, n + 1);
          return;
        }
      }
      _polling = null;
      if (mounted) setState(() => busy = false);
      _reloadQuiet();
    });
  }

  /// no opinion: nothing was charged, and the idea stays in the box
  void _end(String status, String answer) => setState(() {
        if (status == 'no') {
          final rest = answer.split('\n').skip(1).join(' ').trim();
          msg = '${rest.isNotEmpty ? rest : '«فكّر معانا» للأفكار والقرارات.'} (ماتخصمش منك حاجة)';
        } else {
          msg = 'المستشارين ماطلعوش برأي المرة دي، وماتخصمش منك حاجة. جرّب تاني، أو اكتب الفكرة بطريقة تانية.';
        }
      });

  /// posts, and hands over the answer as Claude writes it: (id, end, err); end stays null when the connection dropped on the way
  Future<({int id, Json? end, String err})> _stream(String action, Json body, void Function(String) onText, {bool again = true}) async {
    var id = 0, ev = '';
    Json? end;
    var err = '';
    try {
      await for (final l in Api.I.lines('council.ashx', q: {'action': action}, body: body)) {
        if (l.startsWith('event:')) {
          ev = l.substring(6);
          continue;
        }
        if (ev.isEmpty) continue;
        Json d;
        try {
          d = asJson(jsonDecode(l));
        } catch (_) {
          continue;
        }
        if (ev == 'start') {
          id = d.i('id');
        } else if (ev == 'text') {
          onText(d.s('t'));
        } else if (ev == 'end') {
          end = d;
        }
        ev = '';
      }
    } on ApiError catch (e) {
      if (e.signedOut && again && id == 0 && await Api.I.renew()) return _stream(action, body, onText, again: false);
      if (id == 0) err = e.isOffline ? 'النت قطع قبل ما كلامك يوصل. جرّب تاني.' : e.message;
    } catch (_) {
      if (id == 0) err = 'النت قطع قبل ما كلامك يوصل. جرّب تاني.';
    }
    return (id: id, end: end, err: err);
  }

  Future<void> _ask() async {
    final c = cn;
    if (busy || c == null) return;
    final idea = _filled(ideaC.text);
    setState(() => msg = '');
    if (_bare(idea).length < c.i('minIdea')) {
      setState(() => msg = 'اكتب فكرتك بتفاصيل أكتر شوية، عشان المستشارين يفهموها.');
      return;
    }
    FocusScope.of(context).unfocus();
    setState(() {
      busy = true;
      full = '';
    });
    _wait('المستشارين بيقروا فكرتك… بياخدوا لحد دقيقة.');
    _to(outKey);
    void draw() {
      _drawT = null;
      if (!_notA.hasMatch(full.trim()) && full.trim().length > 8 && mounted) _draw(full, true, null);
    }

    final s = await _stream('ask', {'idea': idea, 'useData': useData}, (t) {
      full += t;
      _drawT ??= Timer(const Duration(milliseconds: 140), draw);
    });
    _drawT?.cancel();
    _drawT = null;
    if (!mounted) return;
    if (s.err.isNotEmpty) {
      setState(() => busy = false);
      _outClose();
      setState(() => msg = s.err);
      // loadCouncil again: the balance, and an idea that may still be running
      final r = await Api.I.get('council.ashx').then(asJson).catchError((_) => <String, dynamic>{});
      if (mounted && r.isNotEmpty) {
        setState(() => _take(r));
        _resume(r);
      }
      return;
    }
    if (s.end == null) {
      _wait('الاتصال قطع، بس المستشارين مكمّلين عندنا. هنعرض الرأي أول ما يخلصوا…');
      _poll(s.id);
      return;
    }
    setState(() => busy = false);
    if (s.end!.s('status') == 'done') {
      _draw(full, false, {'id': s.id, 'idea': idea, 'charged': s.end!.i('charged'), 'asks': <Json>[]});
      ideaC.clear();
    } else {
      _outClose();
      _end(s.end!.s('status'), full);
      _to(formKey, at: .5);
    }
    _reloadQuiet();
  }

  // ---------- «اسأل عن الرأي ده» ----------
  List<Json> get _asks => curTalk == null ? <Json>[] : (curTalk!['asks'] as List).cast<Json>();

  void _talkFail(Json cur, String q) {
    if (!identical(curTalk, cur)) return;
    setState(() {
      (cur['asks'] as List).removeWhere((m) => (m as Json).s('status') == 'running');
      if (q.isNotEmpty && qC.text.isEmpty) qC.text = q;
      qMsg = 'المستشارين ماردّوش المرة دي، وماتخصمش منك حاجة. جرّب تاني.';
    });
  }

  void _talkPoll(int id, [int n = 0]) {
    _pollT?.cancel();
    _polling = (talk: true, id: id, n: n);
    _pollT = Timer(const Duration(seconds: 3), () async {
      Json? s;
      try {
        s = asJson(await Api.I.get('council.ashx', q: {'id': '$id'}));
      } catch (_) {}
      if (!mounted) return;
      final run = s != null && s.ls('asks').any((a) => a.s('status') == 'running');
      if ((s == null || run) && n < 100) {
        _talkPoll(id, n + 1);
        return;
      }
      _polling = null;
      setState(() => busy = false);
      final cur = curTalk;
      if (s != null && cur != null && cur.i('id') == id) {
        final was = _asks.where((m) => m.s('status') == 'running').firstOrNull;
        final asks = s.ls('asks');
        final last = asks.isEmpty ? null : asks.last;
        if (was != null && !(last != null && last.s('q') == was.s('q'))) {
          _talkFail(cur, was.s('q'));
        } else {
          setState(() => cur['asks'] = [for (final a in asks) Map<String, dynamic>.of(a)]);
        }
      }
      _reloadQuiet();
    });
  }

  Future<void> _follow() async {
    final cur = curTalk;
    if (busy || cn == null || cur == null) return;
    final q = qC.text.trim();
    setState(() => qMsg = '');
    if (q.length < 2) {
      setState(() => qMsg = 'اكتب سؤالك للمستشارين.');
      return;
    }
    final m = <String, dynamic>{'q': q, 'a': '', 'status': 'running', 'charged': 0};
    setState(() {
      busy = true;
      (cur['asks'] as List).add(m);
      qC.clear();
    });
    _to(talkKey, at: 1);
    Timer? t;
    final s = await _stream('follow', {'id': cur.i('id'), 'q': q}, (x) {
      m['a'] = (m['a'] as String) + x;
      t ??= Timer(const Duration(milliseconds: 120), () {
        t = null;
        if (mounted) setState(() {});
      });
    });
    t?.cancel();
    if (!mounted) return;
    if (s.err.isNotEmpty) {
      setState(() {
        (cur['asks'] as List).remove(m);
        qC.text = q;
        qMsg = s.err;
      });
    } else if (s.end == null) {
      _talkPoll(cur.i('id'));
      return;
    } else if (s.end!.s('status') == 'failed') {
      _talkFail(cur, q);
    } else {
      setState(() {
        m['status'] = s.end!.s('status');
        m['charged'] = s.end!.i('charged');
      });
    }
    setState(() => busy = false);
    _reloadQuiet();
  }

  // ---------- top-up ----------
  void _topOpen({bool scrollTo = false}) {
    final c = cn;
    if (c == null || noSales) return;   // the phone: no top-up (../../core/sales.dart)
    if (!topOpen) {
      final packs = c.ls('packs');
      final best = packs.isEmpty ? null : (packs.length > 2 ? packs[1] : packs.last);
      amtC.clear();
      refNoC.clear();
      fromC.clear();
      noteC.clear();
      method = '';
      topMsg = '';
      amount = best?.i('egp') ?? 0;
      topOpen = true;
      if (!_secured) {
        _secured = true;
        AppLock.secure(true);
      }
    }
    if (scrollTo) _to(topKey);
  }

  void _topClose() {
    topOpen = false;
    if (_secured) {
      _secured = false;
      AppLock.secure(false);
    }
  }

  Future<void> _topSend() async {
    final c = cn;
    if (c == null) return;
    setState(() => topMsg = '');
    final min = c.n('minEgp');
    final ref = normRef(refNoC.text);
    String? bad;
    if (!(amount >= min)) {
      bad = 'اختار مبلغ، أو اكتب مبلغ من ${nf(min)} جنيه.';
    } else if (ref.length < 6 || ref.length > 30) {
      bad = 'اكتب الرقم المرجعي اللي ظهرلك بعد التحويل (من 6 لـ 30 حرف أو رقم).';
    } else if (refPhoneWhy(ref, c.m('pay').s('number')) case final ph?) {
      bad = ph;   // a mobile number (or our own transfer number) isn't the reference (Billing.RefPhoneWhy)
    } else if (method.isEmpty) {
      bad = 'اختار دفعت بإيه.';
    }
    if (bad != null) {
      setState(() => topMsg = bad!);
      return;
    }
    setState(() => topSending = true);
    try {
      final r = asJson(await Api.I.post('council.ashx', {'amount': amount, 'method': method, 'ref': fromC.text.trim(), 'refNo': ref, 'note': noteC.text.trim()}, q: {'action': 'topup'}));
      if (!mounted) return;
      setState(() {
        _topClose();
        _take(r);
      });
      toast(context, 'اتبعت الطلب ✅ هنضيف التوكنز أول ما نتأكد من الدفع');
      _to(noteKey, at: .5);
    } catch (e) {
      if (mounted) setState(() => topMsg = errText(e));
    } finally {
      if (mounted) setState(() => topSending = false);
    }
  }

  Future<void> _topCancel(Json t) async {
    if (!await confirm(context, title: 'تلغي طلب الشحن؟', body: 'لو حوّلت الفلوس فعلًا، ماتلغيهوش.', ok: 'الغيه', cancel: 'سيبه', danger: true)) return;
    try {
      final r = asJson(await Api.I.post('council.ashx', {'id': t.i('id')}, q: {'action': 'cancel'}));
      if (!mounted) return;
      setState(() => _take(r));
      toast(context, 'اتلغى الطلب');
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  // ---------- the form's helpers ----------
  /// cnPut: the text in the box, the cursor at its end, the box focused
  void _put(String text) {
    ideaC.text = text;
    ideaC.selection = TextSelection.collapsed(offset: text.length);
    ideaF.requestFocus();
    setState(() {});
  }

  /// «✍️ نموذج فاضي»: the form takes in what's already written, as its first line
  void _template() {
    var was = ideaC.text.trim();
    if (_cnEx.any((x) => x.$2 == was)) was = '';
    if (!was.contains(_cnTpl[1])) ideaC.text = '${_cnTpl[0]} $was\n${_cnTpl.sublist(1).join(' \n')} ';
    final at = was.isNotEmpty ? ideaC.text.indexOf(_cnTpl[1]) + _cnTpl[1].length + 1 : _cnTpl[0].length + 1;
    ideaC.selection = TextSelection.collapsed(offset: at.clamp(0, ideaC.text.length));
    ideaF.requestFocus();
    setState(() {});
  }

  ({String text, bool ok}) get _tip {
    final t = _bare(ideaC.text), num = RegExp(r'[\d٠-٩]|جنيه').hasMatch(t), ok = num && t.length >= 100;
    return (
      text: t.isEmpty
          ? 'اكتب 4 حاجات: عايز تعمل إيه، وأرقامك، ومحتار في إيه، وعايز توصل لإيه.'
          : !num
              ? '💡 ضيف أرقامك (السعر، التكلفة، الشحن، بتبيع كام): الرأي بيتبني عليها.'
              : !ok
                  ? '💡 كويس. زوّد محتار في إيه، وعايز توصل لإيه.'
                  : '✅ تمام، فيها أرقام وتفاصيل.',
      ok: ok
    );
  }

  // ---------- the screen ----------
  @override
  Widget build(BuildContext context) {
    if (!Me.I.can('council')) return const SbPage(title: 'فكّر معانا', body: EmptyState('«فكّر معانا» لسه مش متاحة.', icon: '🧠'));
    return SbPage(
      title: 'فكّر معانا',
      body: LoadView<Json>(
        key: key,
        load: _load,
        builder: (context, data, reload) {
          final c = cn ?? data;
          final s = Sb.of(context);
          return ListView(
            controller: scroll,
            physics: const AlwaysScrollableScrollPhysics(),
            padding: const EdgeInsets.fromLTRB(16, 4, 16, 96),
            children: [
              Row(children: [
                const Text('🧠 فكّر معانا', style: TextStyle(fontSize: 20, fontWeight: FontWeight.w800)),
                const SizedBox(width: 6),
                Pill('جديد', color: s.brand, solid: true),
              ]),
              const SizedBox(height: 4),
              Text('محتار في قرار؟ اكتبه، و7 مستشارين بالذكاء الاصطناعي يتناقشوا فيه قدامك ويختلفوا، وتطلع برأي واضح وخطوات.', style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.55)),
              if (!c.b('on')) ...[
                const SizedBox(height: 10),
                Note('👀 الصفحة دي ظاهرة لحسابات الإدارة بس دلوقتي. عشان تظهر للتجار شغّلها من لوحة الإدارة ← «فكّر معانا».', color: s.warn),
              ],
              const SizedBox(height: 12),
              _wallet(context, c),
              KeyedSubtree(key: noteKey, child: _note(context, c)),
              const SizedBox(height: 12),
              _guide(context, c),
              const SizedBox(height: 12),
              KeyedSubtree(key: formKey, child: _form(context, c)),
              const SizedBox(height: 12),
              KeyedSubtree(key: outKey, child: outMode.isEmpty ? _who(context) : _out(context, c)),
              if (curTalk != null) ...[const SizedBox(height: 12), KeyedSubtree(key: talkKey, child: _talk(context, c))],
              if (topOpen && !noSales) ...[const SizedBox(height: 12), KeyedSubtree(key: topKey, child: _top(context, c))],
              const SizedBox(height: 12),
              _ideasList(context, c),
              const SizedBox(height: 12),
              _moves(context, c),
              const SizedBox(height: 12),
              Text.rich(
                TextSpan(children: [
                  const TextSpan(text: '«فكّر معانا» شغالة بـ '),
                  WidgetSpan(
                    alignment: PlaceholderAlignment.baseline,
                    baseline: TextBaseline.alphabetic,
                    child: GestureDetector(
                      onTap: () => openUrl(context, 'https://github.com/itshussainsprojects/Claude-Council-Skill'),
                      child: Text('Claude Council', style: TextStyle(color: s.brand, decoration: TextDecoration.underline, fontSize: 12.5)),
                    ),
                  ),
                  const TextSpan(text: ' (مفتوح المصدر، رخصة MIT). الرأي بيساعدك تفكّر، والقرار في الآخر ليك.'),
                ]),
                style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.6),
              ),
            ],
          );
        },
      ),
    );
  }

  // the wallet: balance, what it's worth, the facts, «➕ اشحن توكنز»
  Widget _wallet(BuildContext context, Json c) {
    final s = Sb.of(context), empty = c.n('balance') <= 0;
    final t = c.ls('topups').firstOrNull, pending = t != null && t.s('status') == 'pending';
    return CardBox(
      color: empty ? s.err.withValues(alpha: .06) : null,
      border: empty ? s.err.withValues(alpha: .4) : null,
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text('رصيدك', style: TextStyle(color: s.muted, fontSize: 13)),
        Row(crossAxisAlignment: CrossAxisAlignment.end, children: [
          Text(empty ? 'صفر' : fmt(c.n('balance')), style: TextStyle(fontSize: 28, fontWeight: FontWeight.w800, color: empty ? s.err : s.brand)),
          const SizedBox(width: 6),
          Padding(padding: const EdgeInsets.only(bottom: 6), child: Text('توكن', style: TextStyle(color: s.muted))),
        ]),
        Text(empty ? 'الرصيد خلص' : 'يكفي حوالي ${_ideas(c.n('balance'))}', style: TextStyle(color: empty ? s.err : s.muted, fontSize: 13)),
        const SizedBox(height: 8),
        IconLine('♾️', Text(noSales ? 'التوكنز مابتخلصش بوقت.' : 'التوكنز مابتخلصش بوقت، وكل شحنة بتزيد على الباقي.')),
        const IconLine('🧾', Text('رصيد لوحده: مالهوش علاقة برسايل باقتك.')),
        const IconLine('💬', Text('بعد الرأي تقدر تكمّل كلام معاهم في نفس الفكرة.')),
        if (c.n('free') > 0) IconLine('🎁', Text(empty && !c.b('everPaid') ? 'خلّصت الهدية (${_tok(c.n('free'))}).${noSales ? '' : ' اشحن وكمّل.'}' : 'هدية للتجربة: ${_tok(c.n('free'))}.')),
        if (!pending && !noSales) ...[
          const SizedBox(height: 8),
          FilledButton(onPressed: () => setState(() => _topOpen(scrollTo: true)), child: const Text('➕ اشحن توكنز')),
        ],
      ]),
    );
  }

  // the last top-up: waiting, refused, or just added (3 days)
  Widget _note(BuildContext context, Json c) {
    final s = Sb.of(context), t = c.ls('topups').firstOrNull;
    if (t == null) return const SizedBox.shrink();
    final dec = parseIso(t.s('decidedAt'));
    final recent = dec != null && DateTime.now().difference(dec).inMilliseconds < 3 * 86400000;
    Widget box(Widget child) => Padding(padding: const EdgeInsets.only(top: 10), child: child);
    if (t.s('status') == 'pending') {
      return box(Note(noSales ? '⏳ في ${_tok(t.n('tokens'))} هيتضافوا لرصيدك قريب.' : '⏳ طلب شحن ${egp(t.n('amount'))} (${_tok(t.n('tokens'))}) بيتراجع. التوكنز هتتضاف أول ما نتأكد من التحويل.',
          color: s.warn, action: noSales ? null : TextButton(onPressed: () => _topCancel(t), child: const Text('إلغاء الطلب'))));
    }
    if (t.s('status') == 'rejected' && recent && !noSales) return box(Note('❌ طلب الشحن (${egp(t.n('amount'))}) اترفض${t.s('adminNote').isNotEmpty ? ': ${t.s('adminNote')}' : '.'}', color: s.err));
    if (t.s('status') == 'approved' && recent) return box(Note('✅ اتضاف ${_tok(t.n('tokens'))} لرصيدك.', color: s.ok));
    return const SizedBox.shrink();
  }

  // ---------- the guide: open until the store's first idea (or until it's closed), with the store's own prices in it ----------
  Widget _guide(BuildContext context, Json c) {
    final s = Sb.of(context), open = guideOpen ?? false;
    final b = c.n('balance'), avg = _avg, ask = c.i('avgAsk') < 1 ? 1 : c.i('avgAsk');
    final n = (b / avg).floor(), m = ((b - avg) / ask).floor(), p = avg + 3 * ask;
    final path = 'فكرة + 3 رسايل = حوالي ${_tok(p)}${noSales ? '' : '، يعني ${_egp(p)}'}. ${b <= 0 ? (noSales ? 'رصيدك خلص.' : 'رصيدك خلص، اشحن وابدأ.') : 'رصيدك (${_tok(b)}) يكفي حوالي ${_ideas(b)}${n >= 2 && m > 0 ? '، أو فكرة واحدة و${_msgsN(m)}' : n == 1 && m > 0 ? ' و${_msgsN(m)}' : ''}.'}';
    const tabs = ['🎯 بتفيدك في إيه', '✍️ اكتبها صح', '⚖️ افهم الرأي', '💬 كمّل ووفّر'];
    TextStyle lead = const TextStyle(fontSize: 14, height: 1.65);
    Widget card(String ic, String t, String sub) => Container(
          margin: const EdgeInsets.only(top: 8),
          padding: const EdgeInsets.all(10),
          decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(12)),
          child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(ic, style: const TextStyle(fontSize: 18)),
            const SizedBox(width: 8),
            Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text(t, style: const TextStyle(fontWeight: FontWeight.w700)), richText(context, sub, style: TextStyle(color: s.muted, fontSize: 13, height: 1.5))])),
          ]),
        );
    final List<Widget> body = switch (gAt) {
      0 => [
          richText(context, 'عرض أو سعر غلط ممكن يخسّرك كتير، وغالبًا بتعرف بعد ما تكون صرفت. هنا بتعرض الفكرة **قبل ما تصرف عليها**: 7 مستشارين، كل واحد بيبصّلها من زاوية، يدوّروا على عيوبها ومميزاتها.${noSales ? '' : ' وده كله بحوالي **${_egp(avg)}**.'}', style: lead),
          card('🛡️', 'تشوف المشكلة قبل ما تحصل', 'أخطر 3 حاجات ممكن توقّع الفكرة، مكتوبين قدامك.'),
          card('🧭', 'رأي واحد، مش «على حسب»', 'اعملها، أو ماتعملهاش، أو عدّلها كده. ومعاه نسبة الثقة وأقوى رأي ضده.'),
          card('👣', 'تعرف تبدأ منين', '5 خطوات بالترتيب، على قد متجر صغير.'),
          const SizedBox(height: 10),
          const Text('اسألهم في أي قرار زي دول', style: TextStyle(fontWeight: FontWeight.w700)),
          for (final (h, t) in const [
            ('🏷️ سعر أو خصم', 'أنزّل السعر، ولا أعمل «اشتري 2»؟'),
            ('📦 منتج جديد', 'أجيب 100 قطعة، ولا أجرّب بـ 20؟'),
            ('🚚 شحن ومرتجعات', 'أخلّي الشحن مجاني من كام؟'),
            ('📣 إعلانات', 'أحط الـ 3000 في إعلانات ولا في تصوير؟'),
            ('🤝 مورد أو شريك', 'المورد عايز نص المبلغ مقدم، أوافق؟'),
            ('👥 توسّع', 'أوظّف حد يغلّف ويرد، ولا لسه بدري؟'),
          ])
            Padding(padding: const EdgeInsets.only(top: 4), child: Text.rich(TextSpan(children: [TextSpan(text: '$h  ', style: const TextStyle(fontWeight: FontWeight.w700)), TextSpan(text: t)]), style: const TextStyle(fontSize: 13.5))),
          const SizedBox(height: 10),
          richText(context, '**مش ليها:** سؤال عادي أو شرح («إزاي أعمل إعلان؟») أو كتابة بوست. لو كتبت حاجة مش قرار، هتلاقي رد بكده ومش هيتخصم منك. والضرايب والقانون اسأل فيهم محاسب أو محامي.',
              style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
        ],
      1 => [
          richText(context, 'الرأي على قد اللي بتكتبه. اكتب **4 حاجات**، كل واحدة في سطر أو اتنين، وخلّي **قرار واحد في كل فكرة**:', style: lead),
          card('١', 'عايز تعمل إيه؟', 'بالظبط، ولمدة قد إيه.'),
          card('٢', 'أرقامك', 'سعر البيع، التكلفة، الشحن، بتبيع كام، والمرتجع.'),
          card('٣', 'محتار في إيه؟', 'البدايل اللي في دماغك، وإيه اللي مخوّفك.'),
          card('٤', 'عايز توصل لإيه؟', 'مكسب؟ تصفية مخزون؟ زباين جداد؟ وإمتى.'),
          const SizedBox(height: 8),
          Note('❌ كده ناقصة: «أعمل عرض على التيشيرتات ولا لأ؟»\nمفيش أرقام ولا هدف، فهيفترضوا من عندهم.', color: s.err),
          const SizedBox(height: 8),
          Note('✅ كده صح: «${_cnEx[0].$2}»', color: s.ok),
          Align(
            alignment: AlignmentDirectional.centerStart,
            child: TextButton(
                onPressed: () {
                  _put(_cnEx[0].$2);
                  _to(formKey, at: .5);
                },
                child: const Text('💡 حطّ المثال ده في الفورمة وعدّل عليه')),
          ),
          richText(context, '👀 لو سايب «خلّي المستشارين يشوفوا متجرك» متعلّم عليها، بيشوفوا منتجاتك وأسعارك وسياساتك وآخر أسئلة زباينك. بس **مابيشوفوش مبيعاتك ولا التكلفة ولا المكسب**، فاكتبهم إنت.',
              style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
        ],
      2 => [
          richText(context, 'اقرا النقاش لو عندك وقت. ولو مستعجل، انزل على **الرأي النهائي** واقراه بالترتيب ده:', style: lead),
          card('⚖️', 'الرأي', 'جملة واحدة: اعملها، أو ماتعملهاش، أو عدّلها كده.'),
          card('🎯', 'نسبة الثقة', 'ثقتهم في الرأي بالمعلومات اللي معاهم، **مش نسبة نجاح الفكرة**. جنبها مكتوب إيه اللي يرفعها: لو المعلومة دي عندك، ابعتها لهم.'),
          card('⚠️', 'الـ 3 مخاطر', 'اسأل نفسك على كل واحدة: عامل حسابي فيها؟ لو لأ، اسألهم تقلّلها إزاي.'),
          card('✅', 'الـ 5 خطوات', 'ابدأ بأول خطوة بس. لو طلعت كويسة كمّل، ولو لأ تبقى خسرت قليل.'),
          card('🗣️', 'أقوى رأي مخالف', 'اقراه قبل ما تقرر. لو حاسس إنه صح، ناقشهم فيه.'),
          const SizedBox(height: 10),
          richText(context, '**خلّي بالك:** ده رأي من ذكاء اصطناعي وممكن يغلط. راجع الحسابات بنفسك، والرقم اللي مكتوب عليه «تقدير» جرّبه الأول بمبلغ صغير. القرار في الآخر ليك.',
              style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
        ],
      _ => [
          card('💬', 'رسالة في نفس الفكرة', 'حوالي ${_tok(ask)}${noSales ? '' : ' (${_egp(ask)})'}\nغيّرت رقم، أو عايز تفهم خطوة، أو مش مقتنع بحاجة.'),
          card('💡', 'فكرة جديدة', 'حوالي ${_tok(avg)}${noSales ? '' : ' (${_egp(avg)})'}\nقرار تاني خالص، أو عايز النقاش كله من الأول.'),
          const SizedBox(height: 10),
          const Text('أحسن طريقة تمشي بيها', style: TextStyle(fontWeight: FontWeight.w700)),
          for (final (i, t) in const [
            ('١', 'اكتب الفكرة بأرقامها **مرة واحدة**، بدل ما تبعت الناقص رسالة ورا رسالة.'),
            ('٢', 'اقرا الرأي، واسأل على اللي مش واضح في **نفس الفكرة**.'),
            ('٣', 'نفّذ **أول خطوة** أسبوع واحد.'),
            ('٤', 'ارجع لنفس الفكرة من «أفكارك» تحت، واكتب اللي حصل: **«جرّبنا أسبوع، بعنا 25 ورجع 3»**. يقولولك تكمّل، ولا تعدّل، ولا توقف.'),
          ])
            IconLine(i, richText(context, t)),
          const SizedBox(height: 8),
          richText(context, '🧮 **مثال:** $path', style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
        ],
    };
    return CardBox(
      padding: EdgeInsets.zero,
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        InkWell(
          onTap: () {
            setState(() => guideOpen = !open);
            SharedPreferences.getInstance().then((p) => p.setString('sb-cn-guide', !open ? '1' : '0')).catchError((_) => false);
          },
          child: Padding(
            padding: const EdgeInsets.fromLTRB(14, 12, 10, 12),
            child: Row(children: [
              const Text('📖', style: TextStyle(fontSize: 20)),
              const SizedBox(width: 10),
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  const Text('بتفيدك في إيه، وتستخدمها صح إزاي؟', style: TextStyle(fontWeight: FontWeight.w700)),
                  Text('4 نقط سريعة، اقراهم قبل أول فكرة.', style: TextStyle(color: s.muted, fontSize: 12.5)),
                ]),
              ),
              AnimatedRotation(turns: open ? .5 : 0, duration: const Duration(milliseconds: 200), child: Icon(Icons.expand_more_rounded, color: s.muted)),
            ]),
          ),
        ),
        if (open) ...[
          Chips<int>(values: const [0, 1, 2, 3], selected: gAt, label: (i) => tabs[i], onSelect: (i) => setState(() => gAt = i)),
          Padding(padding: const EdgeInsets.fromLTRB(14, 10, 14, 0), child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: body)),
          Padding(
            padding: const EdgeInsets.fromLTRB(14, 8, 14, 12),
            child: Row(children: [
              Text('${fmt(gAt + 1)} من ${fmt(4)}', style: TextStyle(color: s.muted, fontSize: 13)),
              const Spacer(),
              FilledButton(
                onPressed: () {
                  if (gAt < 3) {
                    setState(() => gAt++);
                  } else {
                    _to(formKey, at: .3);
                  }
                },
                child: Text(gAt < 3 ? 'التالي ←' : '💡 اكتب فكرتك'),
              ),
            ]),
          ),
        ],
      ]),
    );
  }

  // ---------- the idea ----------
  Widget _form(BuildContext context, Json c) {
    final s = Sb.of(context), empty = c.n('balance') <= 0, tip = _tip, off = busy || empty;
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        const Text('إيه الفكرة أو القرار؟', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 15.5)),
        const SizedBox(height: 8),
        TextField(
          controller: ideaC,
          focusNode: ideaF,
          minLines: 5,
          maxLines: 12,
          maxLength: 3000,
          keyboardType: TextInputType.multiline,
          onChanged: (_) => setState(() {}),
          buildCounter: (context, {required currentLength, required isFocused, maxLength}) => Text('${fmt(currentLength)} / ${fmt(maxLength ?? 3000)}', style: TextStyle(color: s.muted, fontSize: 11.5)),
          decoration: const InputDecoration(hintText: 'احكيها زي ما بتحكيها لواحد صاحبك: عايز تعمل إيه، بكام، وليه محتار.'),
        ),
        Text(tip.text, style: TextStyle(color: tip.ok ? s.ok : s.muted, fontSize: 13, height: 1.5)),
        const SizedBox(height: 8),
        Wrap(spacing: 6, runSpacing: 6, children: [
          for (final x in _cnEx) ActionChip(label: Text('💡 ${x.$1}'), onPressed: () => _put(x.$2)),
          ActionChip(label: const Text('✍️ نموذج فاضي'), onPressed: _template),
        ]),
        const SizedBox(height: 6),
        CheckboxListTile(
          contentPadding: EdgeInsets.zero,
          controlAffinity: ListTileControlAffinity.leading,
          value: useData,
          onChanged: (v) => setState(() => useData = v ?? true),
          title: const Text('خلّي المستشارين يشوفوا متجرك', style: TextStyle(fontWeight: FontWeight.w600)),
          subtitle: Text('داتا متجرك (منتجات وأسعار وسياسات) وآخر أسئلة زباينك، من غير أرقامهم. كده الرأي يبقى على متجرك إنت، مش كلام عام.', style: TextStyle(color: s.muted, fontSize: 12.5)),
        ),
        const SizedBox(height: 6),
        FilledButton(
          onPressed: off ? null : _ask,
          child: busy ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2.4, color: Colors.white)) : const Text('🧠 فكّروا معايا'),
        ),
        const SizedBox(height: 6),
        Text(empty ? (noSales ? 'رصيدك خلص.' : 'اشحن الأول عشان تعرض فكرة جديدة.') : 'الفكرة بتاخد حوالي ${_tok(c.n('avg'))}، ولو ماطلعوش برأي مابتتحسبش.', style: TextStyle(color: s.muted, fontSize: 12.5)),
        FormMsg(msg),
      ]),
    );
  }

  // who sits at the table, until there's an idea's talk to show
  Widget _who(BuildContext context) {
    final s = Sb.of(context);
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        const Text('مين بيفكّر معاك؟', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 15.5)),
        const SizedBox(height: 6),
        for (final e in cnPersonas.entries)
          Padding(
            padding: const EdgeInsets.symmetric(vertical: 4),
            child: Row(children: [
              _Av(e.value.e, Color(e.value.c)),
              const SizedBox(width: 10),
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(e.value.n, style: const TextStyle(fontWeight: FontWeight.w700)),
                  Text(e.value.d, style: TextStyle(color: s.muted, fontSize: 12.5)),
                ]),
              ),
            ]),
          ),
      ]),
    );
  }

  /// the seven at the table: the one speaking now, the ones who spoke
  Widget _stage(BuildContext context, CnParsed? o, bool live) {
    final now = live && o != null && o.deb.isNotEmpty && o.v == null ? o.deb.last.k : '';
    final spoke = {for (final d in o?.deb ?? <CnSpeech>[]) d.k};
    final think = live && (o == null || o.deb.isEmpty);
    return Wrap(alignment: WrapAlignment.center, spacing: 6, runSpacing: 6, children: [
      for (final (i, e) in cnPersonas.entries.indexed)
        think
            ? _Thinking(delay: i * 140, child: _Av(e.value.e, Color(e.value.c)))
            : AnimatedScale(
                scale: e.key == now ? 1.18 : 1,
                duration: const Duration(milliseconds: 250),
                child: Opacity(opacity: e.key == now || spoke.contains(e.key) || !live ? 1 : .4, child: _Av(e.value.e, Color(e.value.c), ring: e.key == now)),
              ),
    ]);
  }

  Widget _out(BuildContext context, Json c) {
    final s = Sb.of(context);
    if (outMode == 'wait') {
      return CardBox(
        child: Column(children: [
          _stage(context, null, true),
          const SizedBox(height: 12),
          Text(waitText, textAlign: TextAlign.center, style: TextStyle(color: s.muted, height: 1.6)),
        ]),
      );
    }
    final o = cnParse(drawText, live: drawLive), v = o.v, live = drawLive, m = meta;
    final kids = <Widget>[
      if (m != null && m.s('idea').isNotEmpty)
        CardBox(
          color: s.soft,
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text('فكرتك', style: TextStyle(color: s.muted, fontSize: 12.5, fontWeight: FontWeight.w700)),
            const SizedBox(height: 2),
            SelectableText(m.s('idea'), style: const TextStyle(fontSize: 14, height: 1.55)),
          ]),
        ),
      _stage(context, o, live),
      if (live && o.deb.isEmpty) Text('المستشارين بيقروا فكرتك… بياخدوا لحد دقيقة.', textAlign: TextAlign.center, style: TextStyle(color: s.muted)),
      if (o.q.isNotEmpty)
        CardBox(
          border: s.brand.withValues(alpha: .4),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text('السؤال اللي بيتناقشوا فيه', style: TextStyle(color: s.muted, fontSize: 12.5)),
            richText(context, o.q.trim(), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
          ]),
        ),
      for (final (i, d) in o.deb.indexed) _speech(context, d, live && v == null && i == o.deb.length - 1),
      if (v != null && v.pos.isNotEmpty) _verdict(context, o, live, m),
      if (!live && o.deb.isEmpty && (v == null || v.pos.isEmpty) && drawText.isNotEmpty) CardBox(child: SelectableText(drawText, style: const TextStyle(height: 1.6))),
    ];
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [for (var i = 0; i < kids.length; i++) ...[if (i > 0) const SizedBox(height: 10), kids[i]]]);
  }

  Widget _speech(BuildContext context, CnSpeech d, bool now) {
    final s = Sb.of(context), p = cnPersonas[d.k];
    final col = p == null ? s.muted : Color(p.c);
    return Container(
      padding: const EdgeInsets.all(12),
      decoration: BoxDecoration(
        color: s.card,
        borderRadius: BorderRadius.circular(14),
        border: BorderDirectional(start: BorderSide(color: col, width: 4), top: BorderSide(color: now ? col : s.line), end: BorderSide(color: now ? col : s.line), bottom: BorderSide(color: now ? col : s.line)),
      ),
      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        _Av(p?.e ?? '💬', col),
        const SizedBox(width: 10),
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text.rich(TextSpan(children: [
              TextSpan(text: p?.n ?? '', style: const TextStyle(fontWeight: FontWeight.w800)),
              if (p != null) TextSpan(text: '  ${p.d}', style: TextStyle(color: s.muted, fontSize: 12)),
            ])),
            const SizedBox(height: 4),
            richText(context, d.t.trim(), style: const TextStyle(fontSize: 14, height: 1.65)),
          ]),
        ),
      ]),
    );
  }

  Widget _verdict(BuildContext context, CnParsed o, bool live, Json? m) {
    final s = Sb.of(context), v = o.v!;
    final mp = cnPersonas[v.mk];
    return Container(
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(color: s.brand.withValues(alpha: .06), borderRadius: BorderRadius.circular(16), border: Border.all(color: s.brand.withValues(alpha: .45), width: 1.4)),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              const Text('⚖️ الرأي النهائي', style: TextStyle(fontWeight: FontWeight.w800, fontSize: 17)),
              const SizedBox(height: 4),
              richText(context, v.pos.trim(), style: const TextStyle(fontSize: 15.5, fontWeight: FontWeight.w600, height: 1.6)),
            ]),
          ),
          if (v.pct != null) ...[
            const SizedBox(width: 10),
            Column(children: [
              SizedBox(
                width: 64,
                height: 64,
                child: Stack(alignment: Alignment.center, children: [
                  SizedBox.expand(child: CircularProgressIndicator(value: v.pct! / 100, strokeWidth: 6, color: s.brand, backgroundColor: s.line, strokeCap: StrokeCap.round)),
                  Text('${fmt(v.pct)}٪', style: const TextStyle(fontWeight: FontWeight.w800)),
                ]),
              ),
              const SizedBox(height: 4),
              Text('ثقتهم في الرأي ده', style: TextStyle(color: s.muted, fontSize: 11)),
            ]),
          ],
        ]),
        if (v.why.trim().isNotEmpty) Padding(padding: const EdgeInsets.only(top: 8), child: richText(context, v.why.trim(), style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.6))),
        if (v.risks.isNotEmpty) ...[
          const SizedBox(height: 12),
          const Text('⚠️ 3 حاجات ممكن توقّع الفكرة', style: TextStyle(fontWeight: FontWeight.w700)),
          for (final r in v.risks)
            Container(
              margin: const EdgeInsets.only(top: 6),
              padding: const EdgeInsets.all(10),
              decoration: BoxDecoration(color: s.err.withValues(alpha: .06), borderRadius: BorderRadius.circular(12)),
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                if (r.n.isNotEmpty) richText(context, r.n, style: const TextStyle(fontWeight: FontWeight.w700)),
                richText(context, r.t.trim(), style: const TextStyle(fontSize: 13.5, height: 1.55)),
              ]),
            ),
        ],
        if (v.steps.isNotEmpty) ...[
          const SizedBox(height: 12),
          const Text('✅ اعمل إيه من بكرة', style: TextStyle(fontWeight: FontWeight.w700)),
          for (final (i, st) in v.steps.indexed)
            Padding(
              padding: const EdgeInsets.only(top: 6),
              child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Container(
                  width: 24,
                  height: 24,
                  alignment: Alignment.center,
                  decoration: BoxDecoration(color: s.ok, shape: BoxShape.circle),
                  child: Text(fmt(i + 1), style: const TextStyle(color: Colors.white, fontWeight: FontWeight.w700, fontSize: 12.5)),
                ),
                const SizedBox(width: 8),
                Expanded(child: richText(context, st.t.trim(), style: const TextStyle(fontSize: 14, height: 1.55))),
              ]),
            ),
        ],
        if (v.min.isNotEmpty) ...[
          const SizedBox(height: 12),
          Container(
            padding: const EdgeInsets.all(10),
            decoration: BoxDecoration(color: (mp == null ? s.muted : Color(mp.c)).withValues(alpha: .08), borderRadius: BorderRadius.circular(12)),
            child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
              _Av(mp?.e ?? '💬', mp == null ? s.muted : Color(mp.c)),
              const SizedBox(width: 10),
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text('أقوى رأي مخالف${mp != null ? ' · ${mp.n}' : ''}', style: const TextStyle(fontWeight: FontWeight.w700)),
                  richText(context, v.min.trim(), style: const TextStyle(fontSize: 13.5, height: 1.55)),
                ]),
              ),
            ]),
          ),
        ],
        if (!live) ...[
          const SizedBox(height: 12),
          Wrap(spacing: 8, runSpacing: 8, crossAxisAlignment: WrapCrossAlignment.center, children: [
            OutlinedButton(onPressed: () => copyText(context, cnCopyText(o, m?.s('idea') ?? ''), 'اتنسخ ✓'), child: const Text('📋 انسخ الرأي')),
            OutlinedButton(
              onPressed: () {
                if (busy) {
                  toast(context, 'استنى المستشارين يردّوا عليك الأول.');
                  return;
                }
                _outClose();
                ideaC.clear();
                _to(formKey, at: .3);
              },
              child: const Text('💡 اعرض فكرة تانية'),
            ),
            if (m != null && m.has('charged')) Text('الفكرة دي: ${_tok(m.n('charged'))}', style: TextStyle(color: s.muted, fontSize: 12.5)),
          ]),
        ],
      ]),
    );
  }

  // ---------- «💬 اسأل عن الرأي ده» ----------
  Widget _talk(BuildContext context, Json c) {
    final s = Sb.of(context), empty = c.n('balance') <= 0, asks = _asks;
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        const Text('💬 اسأل عن الرأي ده', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 15.5)),
        for (final m in asks) ..._talkMsg(context, m),
        if (asks.isEmpty) ...[
          const SizedBox(height: 8),
          Wrap(spacing: 6, runSpacing: 6, children: [for (final q in _cnQ) ActionChip(label: Text(q), onPressed: () => setState(() => qC.text = q))]),
        ],
        const SizedBox(height: 10),
        Row(crossAxisAlignment: CrossAxisAlignment.end, children: [
          Expanded(
            child: TextField(
              controller: qC,
              minLines: 1,
              maxLines: 5,
              maxLength: 1000,
              keyboardType: TextInputType.multiline,
              decoration: const InputDecoration(hintText: 'مثلًا: طب لو خليتها فوق 700 بدل 500؟', counterText: ''),
            ),
          ),
          const SizedBox(width: 8),
          FilledButton(onPressed: busy || empty ? null : _follow, style: FilledButton.styleFrom(minimumSize: const Size(0, 46)), child: const Text('ابعت')),
        ]),
        const SizedBox(height: 6),
        if (empty)
          Row(children: [
            Expanded(child: Text(noSales ? 'رصيدك خلص.' : 'رصيدك خلص. اشحن توكنز وكمّل كلامك.', style: TextStyle(color: s.muted, fontSize: 12.5))),
            if (!noSales) TextButton(onPressed: () => setState(() => _topOpen(scrollTo: true)), child: const Text('اشحن توكنز')),
          ])
        else
          Text('المستشارين فاكرين الفكرة ورأيهم. الرسالة بتاخد حوالي ${_tok(c.n('avgAsk'))}، وبتزيد شوية كل ما الكلام يطول. لو عندك فكرة تانية، اكتبها فوق.',
              style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
        FormMsg(qMsg),
      ]),
    );
  }

  List<Widget> _talkMsg(BuildContext context, Json m) {
    final s = Sb.of(context);
    final a = m.s('a').trim(), off = _notA.hasMatch(a), wait = m.s('status') == 'running';
    final text = off ? a.replaceFirst(RegExp(r'^NOT A[A-Z ]*[^؀-ۿ]*', caseSensitive: false), '') : a;
    return [
      const SizedBox(height: 10),
      Align(
        alignment: AlignmentDirectional.centerStart,
        child: Container(
          constraints: BoxConstraints(maxWidth: MediaQuery.sizeOf(context).width * .75),
          padding: const EdgeInsets.fromLTRB(12, 8, 12, 8),
          decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(14), border: Border.all(color: s.line)),
          child: SelectableText(m.s('q'), style: const TextStyle(height: 1.55)),
        ),
      ),
      const SizedBox(height: 6),
      Align(
        alignment: AlignmentDirectional.centerEnd,
        child: Row(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.start, children: [
          Flexible(
            child: Container(
              constraints: BoxConstraints(maxWidth: MediaQuery.sizeOf(context).width * .75),
              padding: const EdgeInsets.fromLTRB(12, 8, 12, 8),
              decoration: BoxDecoration(color: s.brand.withValues(alpha: .08), borderRadius: BorderRadius.circular(14), border: Border.all(color: s.brand.withValues(alpha: .3))),
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                if (wait && (off || text.length < 9))
                  const _Dots()
                else
                  richText(context, text.isNotEmpty ? text : 'ده مش عن الفكرة دي. لو عندك فكرة جديدة، اكتبها فوق.', style: const TextStyle(height: 1.6)),
                if (!wait) Text(m.s('status') == 'no' ? 'ماتخصمش منك حاجة' : _tok(m.n('charged')), style: TextStyle(color: s.muted, fontSize: 11.5)),
              ]),
            ),
          ),
          const SizedBox(width: 6),
          const Text('🧠', style: TextStyle(fontSize: 20)),
        ]),
      ),
    ];
  }

  // ---------- «➕ اشحن توكنز» ----------
  Widget _top(BuildContext context, Json c) {
    final s = Sb.of(context), pay = c.m('pay'), packs = c.ls('packs');
    final best = packs.isEmpty ? null : (packs.length > 2 ? packs[1] : packs.last);
    final min = c.n('minEgp'), ok = amount >= min, tok = ok ? _tokensFor(amount) : 0;
    final typed = amtC.text.isNotEmpty;
    final empty = c.n('balance') <= 0;
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          const Expanded(child: Text('➕ اشحن توكنز', style: TextStyle(fontWeight: FontWeight.w800, fontSize: 16.5))),
          TextButton(onPressed: () => setState(_topClose), child: const Text('إلغاء')),
        ]),
        Text('كل ${fmt(1000)} توكن بـ ${money2(c.n('per1k'))} ج.م. التوكنز مابتخلصش بوقت، وبتزيد على اللي باقي عندك${empty ? '.' : ' (${_tok(c.n('balance'))}).'}',
            style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
        const SizedBox(height: 10),
        Wrap(spacing: 8, runSpacing: 8, children: [
          for (final p in packs)
            _Pack(
              on: p.i('egp') == amount && !typed,
              best: identical(p, best) || (best != null && p.i('egp') == best.i('egp')),
              egp: egp(p.n('egp')),
              tokens: _tok(p.n('tokens')),
              ideas: 'حوالي ${_ideas(p.n('tokens'))}',
              onTap: () => setState(() {
                amtC.clear();
                amount = p.i('egp');
              }),
            ),
        ]),
        const SizedBox(height: 12),
        TextField(
          controller: amtC,
          keyboardType: TextInputType.number,
          decoration: InputDecoration(
            labelText: 'أو اكتب المبلغ اللي يناسبك (بالجنيه)',
            hintText: 'مثلًا 150',
            helperText: !typed ? null : ok ? '= ${_tok(tok)}، حوالي ${_ideas(tok)}' : 'أقل شحنة ${nf(min)} جنيه',
            helperStyle: TextStyle(color: typed && !ok ? s.err : s.muted),
          ),
          onChanged: (v) => setState(() => amount = v.isEmpty ? (best?.i('egp') ?? 0) : (readNumber(v) ?? 0).floor()),
        ),
        const SizedBox(height: 12),
        PayBox(
          amount: ok ? egp(amount) : '—',
          under: [if (ok) UnderAmount('${_tok(tok)} · حوالي ${_ideas(tok)}')],
          number: pay.s('number'),
          info: pay.s('info'),
          qr: pay.s('qr'),
        ),
        const SizedBox(height: 14),
        RefBox(refNoC, hint: 'الرقم اللي بيظهرلك بعد ما التحويل يتم، جنب «الرقم المرجعي». كل دفعة ليها رقم واحد، ومينفعش يتبعت في طلبين.'),
        const SizedBox(height: 12),
        MethodField(methods: pay.ss('methods'), value: method, onChanged: (v) => setState(() => method = v)),
        const SizedBox(height: 12),
        FromField(fromC),
        const SizedBox(height: 12),
        TextField(controller: noteC, maxLength: 500, decoration: const InputDecoration(labelText: 'ملاحظة (اختياري)', hintText: 'أي حاجة عايز الإدارة تعرفها', counterText: '')),
        FormMsg(topMsg),
        const SizedBox(height: 12),
        FilledButton(
          onPressed: topSending ? null : _topSend,
          child: topSending ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2.4, color: Colors.white)) : const Text('📨 ابعت طلب الشحن'),
        ),
      ]),
    );
  }

  // ---------- «أفكارك» and «حركة الرصيد»: the last 30 of each, 10 a page (a new idea or move on top goes back to page 1) ----------
  Widget _ideasList(BuildContext context, Json c) {
    final s = Sb.of(context), list = c.ls('sessions');
    return Section(title: 'أفكارك', children: [
      if (list.isEmpty) Text('لسه ماعرضتش أي فكرة.', style: TextStyle(color: s.muted)),
      if (list.isNotEmpty)
        PagedRows<Json>(
          key: const ValueKey('ideas'),
          items: list,
          idOf: (x) => x.i('id'),
          sep: const SizedBox(height: 10),
          say: (n) => '${fmt(n)} فكرة',
          row: (context, x) => CardBox(
          onTap: () => _open(x.i('id')),
          child: Row(children: [
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(x.s('idea'), maxLines: 3, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w600, height: 1.5)),
                Text('${dateAr(x.s('at'))}${x.s('status') == 'running' ? ' · ⏳ بيتناقشوا' : ' · ${_tok(x.n('total'))}${x.i('asks') > 0 ? ' · 💬 ${_msgsN(x.i('asks'))}' : ''}'}',
                    style: TextStyle(color: s.muted, fontSize: 12.5)),
              ]),
            ),
            Icon(Icons.chevron_left_rounded, color: s.muted),
          ]),
          ),
        ),
    ]);
  }

  Widget _moves(BuildContext context, Json c) {
    final s = Sb.of(context), list = c.ls('ledger');
    return Section(title: 'حركة الرصيد', children: [
      if (list.isEmpty) Text('مفيش حركة لسه.', style: TextStyle(color: s.muted)),
      if (list.isNotEmpty)
        CardBox(
          padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 6),
          child: PagedRows<Json>(
            key: const ValueKey('moves'),
            items: list,
            idOf: (m) => '${m.s('kind')}${m.s('at')}${m.n('tokens')}',
            sep: const Divider(height: 1),
            say: (n) => '${fmt(n)} حركة',
            row: (context, m) => Padding(
                padding: const EdgeInsets.symmetric(vertical: 8),
                child: Row(children: [
                  Expanded(
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Text(m.s('kind') == 'gift' && m.n('tokens') < 0 ? '✏️ تعديل من الإدارة' : _ledgerKind[m.s('kind')] ?? m.s('kind'), style: const TextStyle(fontWeight: FontWeight.w600)),
                      Text('${dateAr(m.s('at'))}${m.s('note').isNotEmpty ? ' · ${m.s('note')}' : ''}', style: TextStyle(color: s.muted, fontSize: 12.5)),
                    ]),
                  ),
                  Text('${m.n('tokens') > 0 ? '+' : '−'}${fmt(m.n('tokens').abs())}',
                      textDirection: TextDirection.ltr, style: TextStyle(fontWeight: FontWeight.w700, color: m.n('tokens') > 0 ? s.ok : s.ink)),
                ]),
              ),
          ),
        ),
    ]);
  }
}

/// an advisor's face: their emoji on their colour
class _Av extends StatelessWidget {
  final String e;
  final Color c;
  final bool ring;
  const _Av(this.e, this.c, {this.ring = false});
  @override
  Widget build(BuildContext context) => Container(
        width: 38,
        height: 38,
        alignment: Alignment.center,
        decoration: BoxDecoration(color: c.withValues(alpha: .15), shape: BoxShape.circle, border: Border.all(color: ring ? c : c.withValues(alpha: .35), width: ring ? 2.4 : 1.2)),
        child: Text(e, style: const TextStyle(fontSize: 18)),
      );
}

/// the advisors reading the idea: each face rises in turn
class _Thinking extends StatefulWidget {
  final Widget child;
  final int delay;
  const _Thinking({required this.child, required this.delay});
  @override
  State<_Thinking> createState() => _ThinkingState();
}

class _ThinkingState extends State<_Thinking> with SingleTickerProviderStateMixin {
  late final a = AnimationController(vsync: this, duration: const Duration(milliseconds: 1400));
  Timer? t;
  @override
  void initState() {
    super.initState();
    t = Timer(Duration(milliseconds: widget.delay), () {
      if (mounted) a.repeat();
    });
  }

  @override
  void dispose() {
    t?.cancel();
    a.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => AnimatedBuilder(
        animation: a,
        builder: (context, child) {
          final v = a.value < .5 ? a.value * 2 : (1 - a.value) * 2;
          return Transform.translate(offset: Offset(0, -6 * Curves.easeInOut.transform(v)), child: child);
        },
        child: widget.child,
      );
}

/// «المستشارين بيردّوا»: three dots
class _Dots extends StatefulWidget {
  const _Dots();
  @override
  State<_Dots> createState() => _DotsState();
}

class _DotsState extends State<_Dots> with SingleTickerProviderStateMixin {
  late final a = AnimationController(vsync: this, duration: const Duration(milliseconds: 1100))..repeat();
  @override
  void dispose() {
    a.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Semantics(
      label: 'المستشارين بيردّوا',
      child: AnimatedBuilder(
        animation: a,
        builder: (context, _) => Row(mainAxisSize: MainAxisSize.min, children: [
          for (var i = 0; i < 3; i++)
            Padding(
              padding: const EdgeInsets.symmetric(horizontal: 2, vertical: 6),
              child: Opacity(
                opacity: .3 + .7 * (((a.value * 3 - i) % 3) < 1 ? 1 - ((a.value * 3 - i) % 3) : 0),
                child: Container(width: 7, height: 7, decoration: BoxDecoration(color: s.muted, shape: BoxShape.circle)),
              ),
            ),
        ]),
      ),
    );
  }
}

/// one top-up amount (the web's .cn-pack)
class _Pack extends StatelessWidget {
  final bool on, best;
  final String egp, tokens, ideas;
  final VoidCallback onTap;
  const _Pack({required this.on, required this.best, required this.egp, required this.tokens, required this.ideas, required this.onTap});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final w = (MediaQuery.sizeOf(context).width - 32 - 28 - 8) / 2;
    return SizedBox(
      width: w,
      child: Material(
        color: on ? s.brand.withValues(alpha: .09) : s.card,
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14), side: BorderSide(color: on ? s.brand : s.line, width: on ? 1.6 : 1)),
        clipBehavior: Clip.antiAlias,
        child: InkWell(
          onTap: onTap,
          child: Padding(
            padding: const EdgeInsets.all(10),
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              if (best) Padding(padding: const EdgeInsets.only(bottom: 4), child: Pill('الأنسب', color: s.ok)),
              Text(egp, style: TextStyle(fontWeight: FontWeight.w800, fontSize: 16, color: on ? s.brand : s.ink)),
              Text(tokens, style: const TextStyle(fontSize: 13)),
              Text(ideas, style: TextStyle(color: s.muted, fontSize: 12)),
            ]),
          ),
        ),
      ),
    );
  }
}

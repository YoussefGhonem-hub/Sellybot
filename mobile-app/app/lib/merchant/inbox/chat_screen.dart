// /m/chat?chan=&chat=: one SellyChat conversation (inbox.html's thread), the same chan/chat as the web.
//   GET ?action=chat&chan=&chat=&seen=1 -> {chat, messages:[{id, at, who: customer|team|phone|bot, by, text, image}], notes:[{id, at, by, byId, text}], more}
//       the last 60 first; &before=<the oldest id> the 60 before them; &after=<the newest id>&note=<the newest note> what's new
//       (every 3 s while this screen is in front, seen=1 so the chat counts as read)
//   POST send {chan, chat, text} (3000 letters), or multipart chan/chat/text + "image" (a picture up to 5MB; the web sends the file
//        itself, the app a JPEG made smaller on the phone); a "not_sent" 400 says why it didn't go (the 24 hours, not linked...)
//   POST note {chan, chat, text} (1000) · assign {to: -1 nobody, 0 the owner, or an employee's id} · status {status: done|open}
//        · bot {off} («المساعد ساكت هنا»); each answers {chat} (the header again)
//   Messenger / Instagram: `window` = 24 hours after the customer's last message, the last moment an answer can go.
//   The first load also has `orders` (InboxStart.Orders; null on the polls and on a chat that isn't WhatsApp): the customer's orders from
//   every place the store sells, {list: [{src, id, name, total, cur, st, at, items, link?}], all, got, back, paid, file}, shown as a strip
//   under the head (inbox.html ords). A «متجري» one (src "shop") opens /m/orders/<id>; link and file are the web dashboard's own.
//   [draft] (the route's &text=) goes in the reply box when it's empty (inbox.html #new/<number>/<text>).
import 'dart:math' as math;

import 'package:flutter/gestures.dart';
import 'package:flutter/services.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../core/me.dart';
import '../../ui/files.dart';
import '../../ui/kit.dart';
import '../crm/common.dart' show crTime;
import 'common.dart';
import 'snippets.dart';

class ChatScreen extends StatelessWidget {
  final String chan, chat, draft;
  const ChatScreen({super.key, required this.chan, required this.chat, this.draft = ''});
  @override
  Widget build(BuildContext context) => InboxGate(title: 'محادثة', child: () => _Chat(chan: chan, chat: chat, draft: draft));
}

class _Chat extends StatefulWidget {
  final String chan, chat, draft;
  const _Chat({required this.chan, required this.chat, this.draft = ''});
  @override
  State<_Chat> createState() => _ChatState();
}

class _ChatState extends State<_Chat> with InboxPolling {
  @override
  Duration get every => const Duration(seconds: 3);

  Json? info;
  // the customer's orders (the first load only)
  Json? orders;
  Json? crm;   // «زبايني» (CrmPlus.ChatBox): the customer's stage and open follow-ups
  bool crmBusy = false;
  Object? fail;
  bool loading = true, hasMore = false, loadingOlder = false;
  final _items = <String, Json>{};
  List<Json> _sorted = [];
  int lastId = 0, lastNote = 0, firstId = 0;

  final text = TextEditingController();
  final scroll = ScrollController();
  bool note = false, sending = false, showDown = false;
  // why the last answer didn't go (not_sent and the rest), shown over the box until the next try: a toast would cover the send button
  String? sendError;
  String? acting;
  PickedImage? img;
  double? progress;

  @override
  void initState() {
    super.initState();
    text.addListener(_typed);
    scroll.addListener(() {
      final d = scroll.hasClients && scroll.offset > 400;
      if (d != showDown) setState(() => showDown = d);
    });
    _first();
  }

  @override
  void dispose() {
    text.dispose();
    scroll.dispose();
    super.dispose();
  }

  Json get _id => {'chan': widget.chan, 'chat': widget.chat};
  Map<String, String> get _q => {'chan': widget.chan, 'chat': widget.chat};

  Future<void> _first() async {
    setState(() {
      loading = true;
      fail = null;
    });
    try {
      final who = InboxWho.load().catchError((_) => <String, dynamic>{});
      final d = await inboxGet('chat', {..._q, 'seen': '1'});
      await who;
      if (!mounted) return;
      setState(() {
        info = d.m('chat');
        orders = d.mOrNull('orders');
        crm = d.mOrNull('crm');
        _add(d.ls('messages'), d.ls('notes'), first: true, more: d.b('more'));
        loading = false;
      });
      // «💬 كلّمه في محادثاتي»: the order's first line, for the owner to send or change
      final dr = widget.draft.trim();
      if (dr.isNotEmpty && text.text.isEmpty) text.text = dr.length > 1000 ? dr.substring(0, 1000) : dr;
      Badges.I.refresh();
      startPolling();
    } catch (e) {
      if (mounted) {
        setState(() {
          fail = e;
          loading = false;
        });
      }
    }
  }

  /// messages and notes together, by time (the web's add); true when a new customer message came
  bool _add(List<Json> msgs, List<Json> notes, {bool first = false, bool older = false, bool? more}) {
    var customer = false;
    for (final m in msgs) {
      final id = m.i('id');
      if (id > lastId) lastId = id;
      if (firstId == 0 || id < firstId) firstId = id;
      final k = 'm$id';
      if (!first && !older && !_items.containsKey(k) && m.s('who') == 'customer') customer = true;
      _items[k] = m;
    }
    for (final n in notes) {
      final id = n.i('id');
      if (id > lastNote) lastNote = id;
      _items['n$id'] = {...n, 'who': 'note', '_k': 'n$id'};
    }
    if (more != null && (first || older)) hasMore = more;
    _sorted = _items.values.toList()
      ..sort((a, b) {
        final c = (parseIso(a.s('at')) ?? DateTime(0)).compareTo(parseIso(b.s('at')) ?? DateTime(0));
        return c != 0 ? c : a.i('id').compareTo(b.i('id'));
      });
    return customer;
  }

  @override
  Future<void> poll() async {
    final d = await inboxGet('chat', {..._q, 'after': '$lastId', 'note': '$lastNote', 'seen': inFront ? '1' : '0'});
    if (!mounted) return;
    var fresh = false;
    setState(() {
      info = d.m('chat');
      fresh = _add(d.ls('messages'), d.ls('notes'));
    });
    if (fresh) {
      HapticFeedback.mediumImpact();
      SystemSound.play(SystemSoundType.click);
      Badges.I.refresh();
    }
  }

  Future<void> _older() async {
    if (loadingOlder || firstId == 0) return;
    setState(() => loadingOlder = true);
    try {
      final d = await inboxGet('chat', {..._q, 'before': '$firstId'});
      if (mounted) setState(() => _add(d.ls('messages'), const [], older: true, more: d.b('more')));
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    } finally {
      if (mounted) setState(() => loadingOlder = false);
    }
  }

  void _bottom() {
    if (scroll.hasClients) scroll.animateTo(0, duration: const Duration(milliseconds: 250), curve: Curves.easeOut);
  }

  // ---------------------------------------------------------------- actions on the chat

  Future<void> _act(String action, Json body, String ok) async {
    setState(() => acting = action);
    try {
      final d = await inboxPost(action, {..._id, ...body});
      if (!mounted) return;
      setState(() => info = d.m('chat'));
      toast(context, ok);
      Badges.I.refresh();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    } finally {
      if (mounted) setState(() => acting = null);
    }
  }

  Future<void> _assign() async {
    if (InboxWho.people.isEmpty) {
      try {
        await InboxWho.load(fresh: true);
      } catch (e) {
        if (mounted) toast(context, errText(e), error: true);
        return;
      }
    }
    if (!mounted) return;
    final c = info ?? {};
    final now = c['assigned'] is num ? c.i('assigned') : -1;
    final names = {for (final p in InboxWho.people) p.i('id'): p.s('name')};
    final items = [-1, ...names.keys, if (InboxWho.owner) -2];
    final v = await pickFrom<int>(context,
        title: 'المحادثة مع مين',
        items: items,
        selected: now,
        label: (v) => v == -2 ? '👥 فريقك' : v < 0 ? '👤 مع محدش' : v == InboxWho.id ? '👤 معايا' : '👤 مع ${names[v]}');
    if (v == null || !mounted || v == now) return;
    if (v == -2) {
      await context.push('/m/inbox-team');
      InboxWho.load(fresh: true).catchError((_) => <String, dynamic>{});
      return;
    }
    await _act('assign', {'to': v}, v < 0 ? 'المحادثة مش مع حد' : 'اتنقلت ✓');
  }

  Future<void> _bot() {
    final off = !(info?.b('botOff') ?? false);
    return _act('bot', {'off': off}, off ? '🤖 المساعد مش هيرد في المحادثة دي لحد ما ترجّعه' : '🤖 المساعد رجع يرد هنا');
  }

  /// «✗ الرد ده غلط؟» (Gaps.Fix, the web's fixReply): the right answer for one of the assistant's replies. The owner's goes into
  /// «✅ تصحيحات صاحب المتجر» at once; a team member's waits for the owner on «أسئلة مستنية ردّك».
  final fixed = <int>{};
  Future<void> _fix(Json m) async {
    final said = m.s('text');
    final v = await prompt(context,
        title: '✏️ صحّح رد المساعد',
        body: 'المساعد قال: «${said.length > 160 ? '${said.substring(0, 160)}…' : said}»\n\nاكتب الرد الصح زي ما تحب المساعد يقوله لأي زبون يسأل نفس السؤال.',
        hint: 'مثلًا: الشحن لإسكندرية 60 جنيه ويوصل في يومين',
        ok: InboxWho.owner ? 'احفظ للمساعد' : 'ابعته لصاحب المتجر',
        multiline: true,
        required: true,
        maxLength: 1500);
    if (v == null || v.trim().length < 2 || !mounted) return;
    try {
      final r = await inboxPost('fix', {..._id, 'id': m.i('id'), 'answer': v.trim()});
      if (!mounted) return;
      setState(() => fixed.add(m.i('id')));
      toast(context, r.b('saved') ? '✓ اتحفظ في «✅ تصحيحات صاحب المتجر»، والمساعد هيقول الصح من دلوقتي' : '✓ اتبعت لصاحب المتجر في «أسئلة مستنية ردّك»، ويتحفظ أول ما يوافق');
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  /// «خلّي المساعد يرد دلوقتي»: the pause after an answer by hand ends now, and the assistant answers what the customer wrote last
  Future<void> _resume() => _act('resume', {}, '🤖 تمام، المساعد هيرد على الزبون ده خلال ثواني');

  Future<void> _status() {
    final done = info?.s('status') != 'done';
    return _act('status', {'status': done ? 'done' : 'open'}, done ? '✓ اتنقلت لـ «خلصت»' : 'رجعت مفتوحة');
  }

  // ---------------------------------------------------------------- writing

  void _typed() {
    sendError = null;
    // «/» opens the saved replies; they're asked the first time
    if (!note && text.text.startsWith('/') && InboxSnippets.cached == null) {
      InboxSnippets.load().then((_) {
        if (mounted) setState(() {});
      }, onError: (_) {});
    }
    setState(() {});
  }

  void _mode(bool toNote) => setState(() {
        note = toNote;
        sendError = null;
        if (toNote) img = null;
      });

  Future<void> _attach() async {
    try {
      final p = await pickImage(context, maxSide: 1600, quality: 85);
      if (p == null || !mounted) return;
      if (p.bytes.length > 5 * 1024 * 1024) {
        toast(context, 'الصورة أكبر من 5 ميجا.', error: true);
        return;
      }
      setState(() => img = p);
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  Future<void> _send() async {
    final t = text.text.trim();
    if (sending || (t.isEmpty && img == null)) return;
    setState(() {
      sending = true;
      progress = null;
      sendError = null;
    });
    try {
      if (note) {
        await inboxPost('note', {..._id, 'text': t});
      } else if (img != null) {
        final p = img!;
        await Api.I.multipart('inbox.ashx',
            q: {'action': 'send'},
            fields: {..._q, 'text': t},
            files: {'image': (bytes: p.bytes, name: p.mime == 'image/png' ? 'photo.png' : 'photo.jpg', mime: p.mime)},
            onProgress: (a, b) {
              if (b > 0 && mounted) setState(() => progress = a / b);
            });
      } else {
        await inboxPost('send', {..._id, 'text': t});
      }
      if (!mounted) return;
      text.clear();
      setState(() => img = null);
      try {
        await poll();
      } catch (_) {}
      _bottom();
    } catch (e) {
      // not_sent: the server's own words («فات أكتر من 24 ساعة…», «رقم الواتساب مش مربوط دلوقتي.»)
      if (mounted) {
        HapticFeedback.heavyImpact();
        setState(() => sendError = errText(e));
      }
    } finally {
      if (mounted) {
        setState(() {
          sending = false;
          progress = null;
        });
      }
    }
  }

  // ---------------------------------------------------------------- the screen

  @override
  Widget build(BuildContext context) {
    final c = info;
    final err = fail;
    if (c == null) {
      return Scaffold(
        appBar: AppBar(title: const Text('محادثة')),
        body: SafeArea(
          top: false,
          child: loading
              ? const Center(child: CircularProgressIndicator())
              : inboxClosedError(err)
                  ? InboxClosed(error: err as ApiError)
                  : err is ApiError && err.status == 404
                      ? EmptyState(err.message, icon: '💬')
                      : ErrorState(message: errText(err ?? ''), onRetry: _first),
        ),
      );
    }
    return Scaffold(
      appBar: AppBar(
        titleSpacing: 0,
        title: Row(children: [
          ChatFace(c.s('name'), c.s('kind'), size: 36),
          const SizedBox(width: 10),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, mainAxisSize: MainAxisSize.min, children: [
              Text(c.s('name'), maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w700)),
              Text(c.s('sub'), maxLines: 1, textDirection: c.s('phone').isNotEmpty ? TextDirection.ltr : null, style: TextStyle(fontSize: 12.5, color: Sb.of(context).muted, fontWeight: FontWeight.w400)),
            ]),
          ),
        ]),
        actions: [
          // «👤 ملف الزبون»: the customer in «زبايني» by their number (WhatsApp chats; the crm folder opens it)
          // a Messenger customer has no number: his file is «fb:<psid>» (the web's #customers/fb:<psid>)
          if ((c.s('phone').isNotEmpty || _fbKey(c) != null) && Me.I.can('crm'))
            IconButton(tooltip: '👤 ملف الزبون', onPressed: () => context.push('/m/customer?phone=${Uri.encodeQueryComponent(c.s('phone').isNotEmpty ? c.s('phone') : _fbKey(c)!)}'), icon: const Icon(Icons.account_circle_outlined)),
          IconButton(tooltip: '⚡ الردود الجاهزة', onPressed: () => openSnippets(context), icon: const Icon(Icons.bolt_rounded)),
          const SizedBox(width: 4),
        ],
        bottom: PreferredSize(preferredSize: const Size.fromHeight(50), child: _acts(context, c)),
      ),
      body: SafeArea(
        top: false,
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          ?_ords(context),
          ?_crm(context),
          ?_pause(context, c),
          Expanded(child: _thread(context)),
          _composer(context, c),
        ]),
      ),
    );
  }

  /// the head's buttons (inbox.html's .acts): who it's with, the assistant, done / open (the customer's file is in the bar above)
  Widget _acts(BuildContext context, Json c) {
    final s = Sb.of(context);
    final assigned = c['assigned'];
    final with_ = assigned is! num ? '👤 مع محدش' : assigned.toInt() == InboxWho.id ? '👤 معايا' : '👤 مع ${c.s('assignedName', 'حد من الفريق')}';
    final off = c.b('botOff'), done = c.s('status') == 'done';
    return Container(
      decoration: BoxDecoration(border: Border(bottom: BorderSide(color: s.line))),
      height: 50,
      child: ListView(scrollDirection: Axis.horizontal, padding: const EdgeInsets.fromLTRB(12, 7, 12, 9), children: [
        _ActPill(with_, busy: acting == 'assign', onTap: _assign, trailing: Icons.keyboard_arrow_down_rounded),
        _ActPill(off ? '🤖 المساعد ساكت هنا' : '🤖 المساعد بيرد', busy: acting == 'bot', tone: off ? s.warn : null, onTap: _bot,
            tip: off ? 'دوس عشان المساعد يرجع يرد في المحادثة دي' : 'دوس عشان المساعد يسكت في المحادثة دي لحد ما ترجّعه'),
        _ActPill(done ? '↩️ افتحها تاني' : '✓ خلصت', busy: acting == 'status', tone: done ? null : s.ok, onTap: _status),
      ]),
    );
  }

  /// the customer wrote last and the owner answered by hand a moment ago: the assistant is staying out until then (inbox.html pauseBar)
  Widget? _pause(BuildContext context, Json c) {
    if (c.b('botOff') || c.s('pausedUntil').isEmpty) return null;
    final dark = Theme.of(context).brightness == Brightness.dark;
    final ink = dark ? const Color(0xFFF3C977) : const Color(0xFF8A5200);
    return Container(
      color: dark ? const Color(0xFF3A2C12) : const Color(0xFFFFF1D6),
      padding: const EdgeInsets.fromLTRB(14, 8, 14, 8),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text('🤫 المساعد ساكت في المحادثة دي لحد ${clockTill(c.s('pausedUntil'))} لأنك (أو حد من الفريق) رديت على الزبون بنفسك، وهو كاتب ومستنّي. لو محدش رد عليه لحد الميعاد ده، المساعد هيرد لوحده.', style: TextStyle(fontSize: 13, height: 1.5, color: ink)),
        const SizedBox(height: 6),
        Align(
          alignment: AlignmentDirectional.centerStart,
          child: FilledButton.tonal(onPressed: acting == 'resume' ? null : _resume, child: const Text('🤖 خلّي المساعد يرد دلوقتي')),
        ),
      ]),
    );
  }

  /// a Messenger chat's key in «زبايني» (`fb:` and his id), or null
  String? _fbKey(Json c) => c.s('chan') == 'fb' && RegExp(r'^\d{5,25}$').hasMatch(c.s('chat')) ? 'fb:${c.s('chat')}' : null;

  /// inbox.html crmBox(): «📍 المرحلة» (anyone answering can move it) and the open follow-ups, ✓ on the ones that are theirs
  Future<void> _crmDo(String action, Json body, String ok) async {
    if (crmBusy) return;
    setState(() => crmBusy = true);
    try {
      final r = await inboxPost(action, {..._id, ...body});
      if (!mounted) return;
      setState(() => crm = r.mOrNull('crm'));
      toast(context, ok);
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
    if (mounted) setState(() => crmBusy = false);
  }

  Future<void> _crmStage() async {
    final b = crm;
    if (b == null) return;
    final ids = b.ls('stages').map((x) => x.s('id')).toList();
    final names = {for (final x in b.ls('stages')) x.s('id'): x.s('name')};
    final v = await pickFrom<String>(context, title: '📍 مرحلة الزبون', items: ids, selected: b.s('stage'), label: (k) => names[k] ?? k);
    if (v == null || v == b.s('stage')) return;
    await _crmDo('crm-stage', {'stage': v}, 'اتنقل لـ «${names[v]}» ✓');
  }

  Widget? _crm(BuildContext context) {
    final b = crm;
    if (b == null) return null;
    final s = Sb.of(context);
    return Container(
      height: 44,
      decoration: BoxDecoration(color: s.soft, border: Border(bottom: BorderSide(color: s.line))),
      child: ListView(scrollDirection: Axis.horizontal, padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 6), children: [
        _ActPill('📍 ${b.s('stageName')}', busy: crmBusy, onTap: _crmStage, trailing: Icons.keyboard_arrow_down_rounded),
        for (final t in b.ls('tasks'))
          Padding(
            padding: const EdgeInsetsDirectional.only(start: 6),
            child: InputChip(
              visualDensity: VisualDensity.compact,
              side: BorderSide(color: t.b('late') ? s.err : s.line),
              label: ConstrainedBox(
                constraints: const BoxConstraints(maxWidth: 240),
                child: Text('⏰ ${t.s('text')} · ${t.b('late') ? 'فات: ' : ''}${crTime(t.s('due'))}', maxLines: 1, overflow: TextOverflow.ellipsis,
                    style: TextStyle(fontSize: 12.5, color: t.b('late') ? s.err : s.ink)),
              ),
              onPressed: () => showDialog<void>(
                context: context,
                builder: (dc) => AlertDialog(
                  title: const Text('⏰ متابعة'),
                  content: Text('${t.s('text')}\n\n${crTime(t.s('due'))}${t.s('staffName').isNotEmpty ? ' · 👤 ${t.s('staffName')}' : ''}'),
                  actions: [
                    TextButton(onPressed: () => Navigator.pop(dc), child: const Text('رجوع')),
                    if (t.b('mine'))
                      FilledButton(
                          onPressed: () {
                            Navigator.pop(dc);
                            _crmDo('crm-done', {'id': t.i('id')}, 'برافو ✓');
                          },
                          child: const Text('✓ خلصت')),
                  ],
                ),
              ),
            ),
          ),
      ]),
    );
  }

  /// inbox.html ords(): «🧾 ٣ أوردرات · استلم ٢ · رجّع ١», then each order, newest first (6 at most)
  Widget? _ords(BuildContext context) {
    final o = orders;
    final all = o?.i('all') ?? 0;
    // «زبايني» beside the chat (inbox.html ords()): the owner's mark and note, and the returns warning
    final mark = o?.s('mark') ?? '', note = o?.s('note') ?? '', risk = o?.s('risk') ?? '';
    if (o == null || (all <= 0 && mark.isEmpty && note.isEmpty && risk.isEmpty)) return null;
    final s = Sb.of(context);
    final got = o.i('got'), back = o.i('back');
    final sum = '🧾 ${all == 1 ? 'أوردر واحد' : all == 2 ? 'أوردرين' : '${fmt(all)}${all <= 10 ? ' أوردرات' : ' أوردر'}'}'
        '${got > 0 ? ' · استلم ${fmt(got)}' : ''}${back > 0 ? ' · رجّع ${fmt(back)}' : ''}';
    final phone = info?.s('phone') ?? '';
    const marks = {'star': '⭐ مهم', 'follow': '📌 محتاج متابعة', 'whole': '📦 جملة', 'block': '⛔ ماتشحنلوش'};
    Widget tag(String t, Color? tone) => Padding(
          padding: const EdgeInsetsDirectional.only(end: 6),
          child: Center(
            child: Container(
              padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
              decoration: BoxDecoration(color: (tone ?? s.muted).withValues(alpha: .14), borderRadius: BorderRadius.circular(999)),
              child: Text(t, style: TextStyle(fontSize: 12.5, fontWeight: FontWeight.w700, color: tone ?? s.ink)),
            ),
          ),
        );
    return Container(
      height: 46,
      decoration: BoxDecoration(color: s.card, border: Border(bottom: BorderSide(color: s.line))),
      child: ListView(scrollDirection: Axis.horizontal, padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 7), children: [
        if (marks.containsKey(mark)) tag(marks[mark]!, mark == 'block' ? s.err : mark == 'star' ? s.warn : mark == 'whole' ? s.info : null),
        if (risk.isNotEmpty && mark != 'block') tag('⚠️ $risk', s.err),
        if (note.isNotEmpty)
          Padding(
            padding: const EdgeInsetsDirectional.only(end: 8),
            child: Center(
              child: InkWell(
                onTap: () => showDialog<void>(context: context, builder: (dc) => AlertDialog(title: const Text('📝 ملاحظتك على الزبون'), content: Text(note), actions: [TextButton(onPressed: () => Navigator.pop(dc), child: const Text('تمام'))])),
                child: ConstrainedBox(constraints: const BoxConstraints(maxWidth: 220), child: Text('📝 $note', maxLines: 1, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 13))),
              ),
            ),
          ),
        if (all > 0) Center(child: Text(sum, style: TextStyle(color: s.muted, fontSize: 13))),
        for (final x in o.ls('list'))
          Padding(
            padding: const EdgeInsetsDirectional.only(start: 6),
            child: _OrderChip(
              x,
              // a «متجري» order opens here; one from Shopify, EasyOrders or Excel opens the customer's file (the web's links)
              onTap: x.s('src') == 'shop' && Me.I.hasShop
                  ? () => context.push('/m/orders/${x.s('id')}')
                  : phone.isNotEmpty && Me.I.can('crm') && InboxWho.owner
                      ? () => context.push('/m/customer?phone=$phone')
                      : null,
            ),
          ),
      ]),
    );
  }

  Widget _thread(BuildContext context) {
    final rows = <Widget>[];
    var day = '';
    for (final m in _sorted) {
      final d = parseIso(m.s('at'));
      final label = d == null ? '' : chatDay(d);
      if (label != day && label.isNotEmpty) {
        rows.add(_DayChip(label, key: ValueKey('d$label')));
        day = label;
      }
      final k = m.s('_k').isNotEmpty ? m.s('_k') : 'm${m.i('id')}';
      final canFix = m.s('who') == 'bot' && m.s('text').isNotEmpty && m['id'] is num && InboxWho.fix;
      rows.add(_Bubble(m, key: ValueKey(k), onFix: canFix ? () => _fix(m) : null, fixed: fixed.contains(m.i('id'))));
    }
    final list = ListView(
      controller: scroll,
      reverse: true,
      physics: const AlwaysScrollableScrollPhysics(),
      padding: const EdgeInsets.fromLTRB(12, 10, 12, 10),
      children: [
        ...rows.reversed,
        if (hasMore)
          Padding(
            key: const ValueKey('older'),
            padding: const EdgeInsets.only(bottom: 8),
            child: Center(
              child: loadingOlder
                  ? const SizedBox(width: 22, height: 22, child: CircularProgressIndicator(strokeWidth: 2.2))
                  : OutlinedButton(onPressed: _older, style: OutlinedButton.styleFrom(minimumSize: const Size(0, 36)), child: const Text('رسايل أقدم')),
            ),
          ),
      ],
    );
    return Stack(children: [
      Positioned.fill(child: list),
      if (showDown)
        PositionedDirectional(
          end: 14,
          bottom: 12,
          child: FloatingActionButton.small(heroTag: null, onPressed: _bottom, child: const Icon(Icons.keyboard_arrow_down_rounded)),
        ),
    ]);
  }

  /// Messenger / Instagram: how long an answer can still go (the web's winWarn, and a quiet line while there's time)
  Widget? _window(BuildContext context, Json c) {
    if (!c.containsKey('window')) return null;
    final s = Sb.of(context);
    final w = parseIso(c.s('window'));
    final left = w == null ? -1.0 : w.difference(DateTime.now()).inSeconds / 3600;
    if (left <= 0) {
      return _WarnBar('⏳ فات أكتر من 24 ساعة من آخر رسالة من الزبون، وفيسبوك مش بيسمح بالرد بعدها. لما الزبون يكتب تاني تقدر ترد. (الملاحظات للفريق شغالة عادي)');
    }
    if (left < 3) {
      return _WarnBar('⏳ فاضل حوالي ${fmt(math.max(1, (left * 60).round()))} دقيقة على قفل باب الرد (فيسبوك بيسمح بالرد في خلال 24 ساعة من آخر رسالة من الزبون).');
    }
    return Padding(
      padding: const EdgeInsets.only(bottom: 6),
      child: Text('⏳ فاضل حوالي ${fmt(left.floor())} ساعة على قفل باب الرد', style: TextStyle(color: s.muted, fontSize: 12.5)),
    );
  }

  Widget _composer(BuildContext context, Json c) {
    final s = Sb.of(context);
    final dark = Theme.of(context).brightness == Brightness.dark;
    final noteBg = dark ? const Color(0xFF3B3214) : const Color(0xFFFFF5CF);
    final noteLine = dark ? const Color(0xFF7D6A24) : const Color(0xFFE9CF6B);
    final win = _window(context, c);
    final slash = !note && text.text.startsWith('/');
    final max = note ? 1000 : 3000;
    return Container(
      decoration: BoxDecoration(color: note ? noteBg : s.card, border: Border(top: BorderSide(color: s.line))),
      padding: const EdgeInsets.fromLTRB(12, 8, 12, 8),
      child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          Flexible(child: _ModeTab('💬 رد للزبون', on: !note, onTap: () => _mode(false), onColor: s.brand.withValues(alpha: .14))),
          const SizedBox(width: 4),
          Flexible(child: _ModeTab('📝 ملاحظة للفريق', on: note, onTap: () => _mode(true), onColor: noteLine)),
        ]),
        const SizedBox(height: 8),
        ?win,
        if (sendError != null) _WarnBar(sendError!, error: true),
        if (slash) _snips(context),
        if (img != null)
          Padding(
            padding: const EdgeInsets.only(bottom: 8),
            child: Row(children: [
              ClipRRect(borderRadius: BorderRadius.circular(8), child: Image.memory(img!.bytes, height: 56, fit: BoxFit.cover)),
              const SizedBox(width: 10),
              Expanded(child: Text('الصورة هتتبعت مع الرسالة', style: TextStyle(color: s.muted, fontSize: 13))),
              TextButton(onPressed: sending ? null : () => setState(() => img = null), child: const Text('شيلها')),
            ]),
          ),
        if (sending && progress != null) Padding(padding: const EdgeInsets.only(bottom: 6), child: LinearProgressIndicator(value: progress)),
        Row(crossAxisAlignment: CrossAxisAlignment.end, children: [
          if (!note)
            Padding(
              padding: const EdgeInsetsDirectional.only(end: 6, bottom: 2),
              child: IconButton.outlined(tooltip: 'ابعت صورة', onPressed: sending ? null : _attach, icon: const Icon(Icons.add_photo_alternate_outlined)),
            ),
          Expanded(
            child: TextField(
              controller: text,
              minLines: 1,
              maxLines: 6,
              maxLength: max,
              keyboardType: TextInputType.multiline,
              textCapitalization: TextCapitalization.sentences,
              buildCounter: (context, {required currentLength, required isFocused, maxLength}) =>
                  currentLength > max * .85 ? Text('${fmt(currentLength)} / ${fmt(max)}', style: TextStyle(color: s.muted, fontSize: 11.5)) : null,
              decoration: InputDecoration(hintText: note ? 'ملاحظة للفريق، الزبون مش هيشوفها...' : 'اكتب ردك... (/ للردود الجاهزة)'),
            ),
          ),
          const SizedBox(width: 6),
          Padding(
            padding: const EdgeInsets.only(bottom: 2),
            child: IconButton.filled(
              tooltip: 'ابعت',
              onPressed: sending || (text.text.trim().isEmpty && img == null) ? null : _send,
              icon: sending
                  ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2.4, color: Colors.white))
                  : const Icon(Icons.send_rounded),
            ),
          ),
        ]),
      ]),
    );
  }

  /// «/» in the reply box: the saved replies that match what's typed after it
  Widget _snips(BuildContext context) {
    final s = Sb.of(context);
    final all = InboxSnippets.cached;
    Widget box(List<Widget> kids) => Container(
          margin: const EdgeInsets.only(bottom: 8),
          constraints: const BoxConstraints(maxHeight: 220),
          decoration: BoxDecoration(color: s.card, border: Border.all(color: s.line), borderRadius: BorderRadius.circular(12)),
          clipBehavior: Clip.antiAlias,
          child: ListView(shrinkWrap: true, padding: EdgeInsets.zero, children: kids),
        );
    Widget row(String title, String sub, VoidCallback onTap) => InkWell(
          onTap: onTap,
          child: Container(
            padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
            decoration: BoxDecoration(border: Border(bottom: BorderSide(color: s.line))),
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(title, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 13.5)),
              Text(sub, maxLines: 1, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 12.5)),
            ]),
          ),
        );
    if (all == null) return box([const Padding(padding: EdgeInsets.all(12), child: Center(child: SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2.2))))]);
    final hits = InboxSnippets.match(all, text.text.substring(1).trim());
    if (hits.isEmpty) {
      return box([
        row(all.isEmpty ? 'لسه مفيش ردود جاهزة' : 'مفيش رد بالاسم ده', 'دوس هنا عشان تضيف ردود', () async {
          await openSnippets(context);
          if (mounted) setState(() {});
        }),
      ]);
    }
    return box([
      for (final x in hits)
        row(x.s('title'), x.s('body'), () {
          text.value = TextEditingValue(text: x.s('body'), selection: TextSelection.collapsed(offset: x.s('body').length));
        }),
    ]);
  }
}

// ---------------------------------------------------------------- pieces

/// inbox.html ST: an order's status in the strip, and its tone (y / "" / ok / bad)
const _st = <String, (String, String)>{
  'new': ('جديد', 'y'),
  'noreply': ('مردّش', 'y'),
  'confirmed': ('متأكد', ''),
  'shipped': ('اتشحن', ''),
  'out': ('مع المندوب', ''),
  'delivered': ('اتسلّم', 'ok'),
  'returned': ('رجع', 'bad'),
  'cancelled': ('اتلغى', 'bad'),
  'open': ('مفتوح', ''),
};

/// one order in the strip: its name, status, total and day; [items] when held
class _OrderChip extends StatelessWidget {
  final Json x;
  final VoidCallback? onTap;
  const _OrderChip(this.x, {this.onTap});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final st = _st[x.s('st')] ?? (x.s('st'), '');
    final tone = switch (st.$2) { 'ok' => s.ok, 'bad' => s.err, 'y' => s.warn, _ => s.muted };
    final cur = x.s('cur');
    final d = parseIso(x.s('at'));
    final chip = Material(
      color: s.soft,
      shape: StadiumBorder(side: BorderSide(color: onTap != null ? s.brand.withValues(alpha: .45) : s.line)),
      clipBehavior: Clip.antiAlias,
      child: InkWell(
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.symmetric(horizontal: 10),
          child: Row(mainAxisSize: MainAxisSize.min, children: [
            Text(x.s('name'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 13)),
            const SizedBox(width: 6),
            Container(
              padding: const EdgeInsets.symmetric(horizontal: 7),
              decoration: BoxDecoration(color: tone.withValues(alpha: .14), borderRadius: BorderRadius.circular(999)),
              child: Text(st.$1, style: TextStyle(fontSize: 11.5, height: 1.5, color: tone)),
            ),
            if (x['total'] != null) ...[const SizedBox(width: 6), Text('${fmt(x.n('total').round())}${cur.isNotEmpty && cur != 'EGP' ? ' $cur' : ' ج.م'}', style: const TextStyle(fontSize: 13))],
            if (d != null) ...[const SizedBox(width: 6), Text(arDigits('${d.day} ${months[d.month - 1]}'), style: TextStyle(color: s.muted, fontSize: 12))],
          ]),
        ),
      ),
    );
    return x.s('items').isEmpty ? chip : Tooltip(message: x.s('items'), child: chip);
  }
}

class _ActPill extends StatelessWidget {
  final String text;
  final VoidCallback onTap;
  final bool busy;
  final Color? tone;
  final String? tip;
  final IconData? trailing;
  const _ActPill(this.text, {required this.onTap, this.busy = false, this.tone, this.tip, this.trailing});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final c = tone;
    final pill = Material(
      color: c == null ? s.card : c.withValues(alpha: .12),
      shape: StadiumBorder(side: BorderSide(color: c == null ? s.line : c.withValues(alpha: .45))),
      clipBehavior: Clip.antiAlias,
      child: InkWell(
        onTap: busy ? null : onTap,
        child: Padding(
          padding: const EdgeInsets.symmetric(horizontal: 12),
          child: Row(mainAxisSize: MainAxisSize.min, children: [
            if (busy) ...[const SizedBox(width: 14, height: 14, child: CircularProgressIndicator(strokeWidth: 2)), const SizedBox(width: 6)],
            Text(text, style: TextStyle(fontSize: 13, fontWeight: FontWeight.w500, color: c ?? s.ink)),
            if (trailing != null) Icon(trailing, size: 18, color: s.muted),
          ]),
        ),
      ),
    );
    return Padding(padding: const EdgeInsetsDirectional.only(end: 6), child: tip == null ? pill : Tooltip(message: tip!, child: pill));
  }
}

class _ModeTab extends StatelessWidget {
  final String text;
  final bool on;
  final VoidCallback onTap;
  final Color onColor;
  const _ModeTab(this.text, {required this.on, required this.onTap, required this.onColor});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Material(
      color: on ? onColor : Colors.transparent,
      shape: const StadiumBorder(),
      clipBehavior: Clip.antiAlias,
      child: InkWell(
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 4),
          child: FittedBox(fit: BoxFit.scaleDown, child: Text(text, maxLines: 1, style: TextStyle(fontSize: 13, fontWeight: on ? FontWeight.w700 : FontWeight.w500, color: on ? s.ink : s.muted))),
        ),
      ),
    );
  }
}

class _WarnBar extends StatelessWidget {
  final String text;
  final bool error;
  const _WarnBar(this.text, {this.error = false});
  @override
  Widget build(BuildContext context) {
    final dark = Theme.of(context).brightness == Brightness.dark;
    return Container(
      margin: const EdgeInsets.only(bottom: 8),
      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
      decoration: BoxDecoration(color: error ? (dark ? const Color(0xFF3A1C18) : const Color(0xFFFDE8E6)) : (dark ? const Color(0xFF3A2C12) : const Color(0xFFFFF1D6)), borderRadius: BorderRadius.circular(10)),
      child: Text(text, style: TextStyle(fontSize: 13, height: 1.5, color: error ? (dark ? const Color(0xFFFFB3A8) : const Color(0xFF9B2C1F)) : (dark ? const Color(0xFFF3C977) : const Color(0xFF8A5200)))),
    );
  }
}

class _DayChip extends StatelessWidget {
  final String text;
  const _DayChip(this.text, {super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Center(
      child: Container(
        margin: const EdgeInsets.symmetric(vertical: 8),
        padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 2),
        decoration: BoxDecoration(color: s.card, border: Border.all(color: s.line), borderRadius: BorderRadius.circular(999)),
        child: Text(text, style: TextStyle(color: s.muted, fontSize: 12)),
      ),
    );
  }
}

/// one message (the web's .b): the customer at the start, the store at the end (the assistant, the team, the phone), a team note in
/// the middle in yellow
class _Bubble extends StatelessWidget {
  final Json m;
  final VoidCallback? onFix;
  final bool fixed;
  const _Bubble(this.m, {super.key, this.onFix, this.fixed = false});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final dark = Theme.of(context).brightness == Brightness.dark;
    final who = m.s('who');
    final isNote = who == 'note', customer = who == 'customer';
    final bg = isNote
        ? (dark ? const Color(0xFF3B3214) : const Color(0xFFFFF5CF))
        : customer
            ? s.card
            : who == 'bot'
                ? (dark ? const Color(0xFF2C241D) : const Color(0xFFF3EEE8))
                : (dark ? const Color(0xFF4A2A1B) : const Color(0xFFFDE7DA));
    final label = switch (who) {
      'note' => '📝 ملاحظة من ${m['byId'] is num && m.i('byId') == InboxWho.id ? 'انت' : m.s('by')} (الزبون مش بيشوفها)',
      'team' => '👤 ${m.s('by') == InboxWho.name ? 'انت' : m.s('by')}',
      'bot' => '🤖 المساعد',
      'phone' => '📱 من موبايلك أو صفحتك',
      _ => '',
    };
    final width = MediaQuery.sizeOf(context).width;
    final words = m.s('text');
    final bubble = GestureDetector(
      onLongPress: words.isEmpty
          ? null
          : () {
              HapticFeedback.selectionClick();
              copyText(context, words);
            },
      child: Container(
        constraints: BoxConstraints(maxWidth: math.min(isNote ? width * .9 : width * .82, 560)),
        padding: const EdgeInsets.fromLTRB(12, 7, 12, 5),
        decoration: BoxDecoration(
          color: bg,
          border: isNote
              ? Border.all(color: dark ? const Color(0xFF7D6A24) : const Color(0xFFE9CF6B))
              : customer
                  ? Border.all(color: s.line)
                  : null,
          borderRadius: isNote
              ? BorderRadius.circular(12)
              : BorderRadiusDirectional.only(
                  topStart: Radius.circular(customer ? 4 : 16),
                  topEnd: Radius.circular(customer ? 16 : 4),
                  bottomStart: const Radius.circular(16),
                  bottomEnd: const Radius.circular(16),
                ),
        ),
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, mainAxisSize: MainAxisSize.min, children: [
          if (label.isNotEmpty)
            Padding(
              padding: const EdgeInsets.only(bottom: 2),
              child: Text(label, style: TextStyle(fontSize: 11.5, fontWeight: FontWeight.w600, color: isNote ? (dark ? const Color(0xFFF3D36B) : const Color(0xFF8A6A00)) : s.brand)),
            ),
          if (m.s('image').isNotEmpty) InboxPicture(m.s('image')),
          if (words.isNotEmpty) _Words(words),
          if (onFix != null)
            Padding(
              padding: const EdgeInsets.only(top: 4),
              child: OutlinedButton(
                onPressed: fixed ? null : onFix,
                style: OutlinedButton.styleFrom(
                    visualDensity: VisualDensity.compact, padding: const EdgeInsets.symmetric(horizontal: 10), minimumSize: const Size(0, 30), shape: const StadiumBorder(), side: BorderSide(color: s.line)),
                child: Text(fixed ? '✓ اتصحّح' : '✗ الرد ده غلط؟', style: TextStyle(fontSize: 12, color: s.muted)),
              ),
            ),
          Align(alignment: AlignmentDirectional.centerEnd, child: Text(clock(m.s('at')), style: TextStyle(fontSize: 10.5, color: s.muted))),
        ]),
      ),
    );
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 3),
      child: Align(alignment: isNote ? Alignment.center : customer ? AlignmentDirectional.centerStart : AlignmentDirectional.centerEnd, child: bubble),
    );
  }
}

/// a message's words: links open, WhatsApp's *bold* is bold (the web's text())
class _Words extends StatefulWidget {
  final String text;
  const _Words(this.text);
  @override
  State<_Words> createState() => _WordsState();
}

class _WordsState extends State<_Words> {
  // 0 plain, 1 bold, 2 a link
  List<(int, String)> parts = [];
  List<TapGestureRecognizer?> taps = [];

  @override
  void initState() {
    super.initState();
    _parse();
  }

  @override
  void didUpdateWidget(covariant _Words old) {
    super.didUpdateWidget(old);
    if (old.text != widget.text) _parse();
  }

  @override
  void dispose() {
    for (final t in taps) {
      t?.dispose();
    }
    super.dispose();
  }

  static final _link = RegExp(r'https?://[^\s]+'), _bold = RegExp(r'\*[^*\n]+\*');
  // a link keeps its own left-to-right order inside Arabic words
  static final _lri = String.fromCharCode(0x2066), _pdi = String.fromCharCode(0x2069);

  void _parse() {
    for (final t in taps) {
      t?.dispose();
    }
    final out = <(int, String)>[];
    void plain(String p) {
      var at = 0;
      for (final b in _bold.allMatches(p)) {
        if (b.start > at) out.add((0, p.substring(at, b.start)));
        out.add((1, p.substring(b.start + 1, b.end - 1)));
        at = b.end;
      }
      if (at < p.length) out.add((0, p.substring(at)));
    }

    var at = 0;
    for (final l in _link.allMatches(widget.text)) {
      if (l.start > at) plain(widget.text.substring(at, l.start));
      out.add((2, l.group(0)!));
      at = l.end;
    }
    if (at < widget.text.length) plain(widget.text.substring(at));
    parts = out;
    taps = [
      for (final p in out)
        p.$1 == 2
            ? (TapGestureRecognizer()
              ..onTap = () {
                if (mounted) openUrl(context, p.$2);
              })
            : null,
    ];
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Text.rich(
      TextSpan(children: [
        for (var i = 0; i < parts.length; i++)
          switch (parts[i].$1) {
            1 => TextSpan(text: parts[i].$2, style: const TextStyle(fontWeight: FontWeight.w700)),
            2 => TextSpan(text: '$_lri${parts[i].$2}$_pdi', style: TextStyle(color: s.brand, decoration: TextDecoration.underline, decorationColor: s.brand), recognizer: taps[i]),
            _ => TextSpan(text: parts[i].$2),
          },
      ]),
      style: TextStyle(fontSize: 14.5, height: 1.55, color: s.ink),
    );
  }
}

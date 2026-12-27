// The bar's «المحادثات» tab: SellyChat's list (inbox.html's side list).
//   GET ?action=list&view=waiting|mine|all|done&chan=&q=&before=<the last chat's at> -> {chats, counts:{waiting, mine, all, unread}, more}
//   40 a page; chan "" (all), "wa" (every WhatsApp number), "wa<line>" (one number: wa0 the main one, wa<WaLines.Id> an extra
//   one), "fb", "ig", "tg". The card: the channel, the name, the last message and who sent it («المساعد:» / «ردّكم:», the web's
//   «محادثاتي» table, the user 2026-12-27: formal, no emoji), the unread count, who it's with, «محتاج حد منكم», «المساعد ساكت هنا».
//   Asked again every 6 s while this tab is in front (InboxPolling); a new customer message buzzes like the web's beep.
//   «محادثة جديدة» (InboxStart.cs, inbox.html startCard / startChat / newBtn): a number typed in the search answers `start`
//   {phone, local, name, orders, can} (null otherwise), shown at the top while no chat in the list has that phone; the ＋ beside the
//   search asks for a number. Both POST ?action=start {phone} -> {ok, chan, chat} (an old chat with that number comes back instead;
//   a 400 says why not), then «كلها» and the chat.
import 'package:flutter/services.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../core/me.dart';
import '../../ui/kit.dart';
import '../../ui/shell.dart' show TabBack;
import 'common.dart';
import 'snippets.dart';

class MChatsScreen extends StatelessWidget {
  const MChatsScreen({super.key});
  @override
  Widget build(BuildContext context) => InboxGate(title: 'المحادثات', leading: const TabBack(), child: () => const _Chats());
}

const _views = ['waiting', 'mine', 'all', 'done'];
const _viewNames = {'waiting': 'مستنية رد', 'mine': 'بتاعتي', 'all': 'كلها', 'done': 'خلصت'};

class _Chan {
  final String value, label;
  const _Chan(this.value, this.label);
}

const _baseChans = [_Chan('', 'كل القنوات'), _Chan('wa', 'واتساب'), _Chan('fb', 'مسنجر'), _Chan('ig', 'إنستجرام'), _Chan('tg', 'تيليجرام')];

class _Chats extends StatefulWidget {
  const _Chats();
  @override
  State<_Chats> createState() => _ChatsState();
}

class _ChatsState extends State<_Chats> with InboxPolling {
  @override
  Duration get every => const Duration(seconds: 6);

  String view = 'waiting', chan = '', q = '';
  List<Json> chats = [];
  Json counts = {};
  bool more = false, loading = true, loadingOlder = false, firstList = true, autoAll = true, starting = false;
  // the number typed in the search, when it is one (the list's `start`)
  Json? start;
  // a new one empties the search box (after a chat started from it)
  int _searchGen = 0;
  Object? error;
  int _ask = 0;
  final _seenAt = <String, String>{};
  int _waiting = -1;
  // the store's WhatsApp numbers (wa-lines.ashx), asked the first time the channel filter opens
  List<_Chan>? _lines;

  @override
  void initState() {
    super.initState();
    InboxWho.load().then((_) {
      if (mounted) setState(() {});
    }).catchError((_) {});
    _load().whenComplete(startPolling);
  }

  @override
  Future<void> poll() => _load(quiet: true);

  Map<String, String> get _query => {'view': view, 'chan': chan, 'q': q};

  Future<void> _load({bool quiet = false}) async {
    final ask = ++_ask;
    if (!quiet && mounted) setState(() => loading = chats.isEmpty);
    try {
      final d = await inboxGet('list', _query);
      if (!mounted || ask != _ask) return;
      final fresh = d.ls('chats');
      _buzz(fresh, alert: quiet);
      setState(() {
        // asked again while older pages are open: the first page is new, the older ones stay under it
        if (quiet && chats.length > fresh.length && fresh.isNotEmpty) {
          final keys = {for (final c in fresh) _key(c)};
          final last = fresh.last.s('at');
          chats = [...fresh, ...chats.where((c) => !keys.contains(_key(c)) && c.s('at').compareTo(last) < 0)];
        } else {
          chats = fresh;
          more = d.b('more');
        }
        counts = d.m('counts');
        start = d.mOrNull('start');
        error = null;
        loading = false;
      });
      _badges();
      // the web: nobody waiting but chats open -> «كلها»
      if (autoAll) {
        autoAll = false;
        if (view == 'waiting' && fresh.isEmpty && counts.i('all') > 0) _setView('all');
      }
    } catch (e) {
      if (!mounted || ask != _ask) return;
      if (quiet && !inboxClosedError(e)) return;
      setState(() {
        error = e;
        loading = false;
      });
    }
  }

  Future<void> _older() async {
    if (loadingOlder || chats.isEmpty) return;
    setState(() => loadingOlder = true);
    final ask = _ask;
    try {
      final d = await inboxGet('list', {..._query, 'before': chats.last.s('at')});
      if (!mounted || ask != _ask) return;
      final keys = {for (final c in chats) _key(c)};
      setState(() {
        chats = [...chats, ...d.ls('chats').where((c) => !keys.contains(_key(c)))];
        more = d.b('more');
        counts = d.m('counts');
      });
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    } finally {
      if (mounted) setState(() => loadingOlder = false);
    }
  }

  String _key(Json c) => '${c.s('chan')}|${c.s('chat')}';

  // the web's notifyNew: a customer's new message since the last look buzzes once (on the 6-second look only, not when a filter changes)
  void _buzz(List<Json> list, {required bool alert}) {
    var fresh = false;
    for (final c in list) {
      final k = _key(c);
      if (alert && !firstList && c.i('lastFrom') == 1 && _seenAt[k] != c.s('at')) fresh = true;
      _seenAt[k] = c.s('at');
    }
    firstList = false;
    if (fresh) {
      HapticFeedback.mediumImpact();
      SystemSound.play(SystemSoundType.click);
    }
  }

  // the bar's count follows when the waiting number changes
  void _badges() {
    final w = counts.i('waiting');
    if (w != _waiting) {
      if (_waiting >= 0) Badges.I.refresh();
      _waiting = w;
    }
  }

  void _setView(String v) {
    setState(() {
      view = v;
      chats = [];
      more = false;
    });
    _load();
  }

  Future<void> _pickChan() async {
    if (_lines == null) {
      try {
        final d = asJson(await Api.I.get('wa-lines.ashx'));
        final l = d.ls('lines');
        _lines = l.length > 1 ? [for (final x in l) _Chan('wa${x.i('id')}', 'واتساب: ${x.s('label')}')] : const [];
      } catch (_) {
        // no numbers to name (no WhatsApp service): the channels alone
      }
    }
    if (!mounted) return;
    final all = [..._baseChans, ...?_lines];
    final pick = await pickFrom<_Chan>(context, title: 'القناة', items: all, label: (c) => c.label, selected: all.where((c) => c.value == chan).firstOrNull);
    if (pick == null || pick.value == chan) return;
    setState(() {
      chan = pick.value;
      chats = [];
      more = false;
    });
    _load();
  }

  String get _chanLabel => [..._baseChans, ...?_lines].where((c) => c.value == chan).firstOrNull?.label ?? 'كل القنوات';

  Future<void> _open(Json c) async {
    setState(() {
      c['unread'] = 0;
    });
    await context.push(Uri(path: '/m/chat', queryParameters: {'chan': c.s('chan'), 'chat': c.s('chat')}).toString());
  }

  // ---------- «محادثة جديدة» ----------
  /// inbox.html startChat: the chat with [phone] (started when there's none), the search emptied, «كلها», then the chat
  Future<void> _startChat(String phone) async {
    if (starting) return;
    setState(() => starting = true);
    Json r;
    try {
      r = await inboxPost('start', {'phone': phone});
    } catch (e) {
      if (mounted) {
        setState(() => starting = false);
        toast(context, errText(e), error: true);
      }
      return;
    }
    if (!mounted) return;
    setState(() {
      starting = false;
      if (q.isNotEmpty) {
        q = '';
        _searchGen++;
      }
      start = null;
    });
    if (view != 'all') {
      _setView('all');
    } else {
      _load();
    }
    await context.push(Uri(path: '/m/chat', queryParameters: {'chan': r.s('chan'), 'chat': r.s('chat')}).toString());
  }

  /// the ＋ beside the search (inbox.html newBtn)
  Future<void> _newChat() async {
    final v = await prompt(context,
        title: 'محادثة جديدة', body: 'اكتب موبايل الزبون، وهتبدأ محادثة واتساب معاه من رقم المتجر.', hint: '01001234567', ok: 'ابدأ', required: true, keyboard: TextInputType.phone, maxLength: 20);
    if (v == null || v.trim().isEmpty || !mounted) return;
    await _startChat(v.trim());
  }

  /// the start card shows while the search is a number no chat in the list has (inbox.html renderList)
  Json? get _startShown {
    final st = start;
    if (st == null || q.isEmpty || chats.any((c) => c.s('phone') == st.s('phone'))) return null;
    return st;
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    if (inboxClosedError(error)) return SbPage(title: 'المحادثات', leading: const TabBack(), body: InboxClosed(error: error as ApiError));
    return SbPage(
      title: 'المحادثات',
      leading: const TabBack(),
      actions: [
        IconButton(tooltip: 'الردود الجاهزة', onPressed: () => openSnippets(context), icon: const Icon(Icons.bolt_rounded)),
        if (InboxWho.owner) IconButton(tooltip: 'فريقك', onPressed: () => context.push('/m/inbox-team'), icon: const Icon(Icons.group_outlined)),
        const SizedBox(width: 4),
      ],
      body: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Padding(
          padding: const EdgeInsets.only(top: 4, bottom: 8),
          child: _ViewChips(view: view, counts: counts, onSelect: _setView),
        ),
        Padding(
          padding: const EdgeInsets.fromLTRB(16, 0, 16, 8),
          child: Row(children: [
            Expanded(
              child: SearchBox(
                key: ValueKey(_searchGen),
                hint: 'دوّر باسم أو رقم',
                delay: const Duration(milliseconds: 350),
                onChanged: (v) {
                  q = v;
                  _load();
                },
              ),
            ),
            const SizedBox(width: 6),
            IconButton.outlined(tooltip: 'محادثة واتساب جديدة برقم الزبون', onPressed: starting ? null : _newChat, icon: const Icon(Icons.add_rounded)),
            const SizedBox(width: 6),
            OutlinedButton(
              onPressed: _pickChan,
              style: OutlinedButton.styleFrom(padding: const EdgeInsets.symmetric(horizontal: 12), foregroundColor: chan.isEmpty ? s.ink : s.brand, side: BorderSide(color: chan.isEmpty ? s.line : s.brand)),
              child: Row(mainAxisSize: MainAxisSize.min, children: [
                ConstrainedBox(constraints: const BoxConstraints(maxWidth: 110), child: Text(_chanLabel, overflow: TextOverflow.ellipsis, style: const TextStyle(fontSize: 13.5))),
                const Icon(Icons.keyboard_arrow_down_rounded, size: 20),
              ]),
            ),
          ]),
        ),
        Expanded(child: _list(context)),
      ]),
    );
  }

  Widget _list(BuildContext context) {
    final s = Sb.of(context);
    if (loading && chats.isEmpty) return const Center(child: CircularProgressIndicator());
    if (error != null && chats.isEmpty) return ErrorState(message: errText(error!), onRetry: _load);
    final st = _startShown;
    final head = st == null ? null : _StartCard(st, busy: starting, onTap: () => _startChat(st.s('phone')));
    final h = head == null ? 0 : 1;
    return RefreshIndicator(
      onRefresh: _load,
      child: chats.isEmpty
          ? ListView(physics: const AlwaysScrollableScrollPhysics(), children: [head ?? _empty(context)])
          : ListView.separated(
              physics: const AlwaysScrollableScrollPhysics(),
              padding: const EdgeInsets.only(bottom: 96),
              itemCount: h + chats.length + (more ? 1 : 0),
              separatorBuilder: (_, i) => i < h ? const SizedBox.shrink() : Divider(height: 1, color: s.line),
              itemBuilder: (context, j) {
                if (j < h) return head!;
                final i = j - h;
                if (i == chats.length) {
                  return Padding(
                    padding: const EdgeInsets.all(14),
                    child: Center(
                      child: loadingOlder
                          ? const SizedBox(width: 22, height: 22, child: CircularProgressIndicator(strokeWidth: 2.2))
                          : OutlinedButton(onPressed: _older, child: const Text('محادثات أقدم')),
                    ),
                  );
                }
                final c = chats[i];
                return _ChatCard(c, onTap: () => _open(c));
              },
            ),
    );
  }

  Widget _empty(BuildContext context) {
    final s = Sb.of(context);
    // no channel linked at all (the owner's me): nothing can come in, so «مفيش زباين مستنيين رد» would read as all's well (the CRO review)
    final me = Me.I.value, lk = me.m('linked');
    if (me.has('orderConfirm') && q.isEmpty && !me.m('orderConfirm').b('whatsapp') && !lk.b('fb') && !lk.b('ig') && !lk.b('tg')) {
      return Padding(
        padding: const EdgeInsets.fromLTRB(24, 48, 24, 24),
        child: Column(children: [
          Icon(Icons.link_rounded, size: 38, color: s.muted),
          const SizedBox(height: 10),
          const Text('لسه مفيش قناة مربوطة', textAlign: TextAlign.center, style: TextStyle(fontSize: 16, fontWeight: FontWeight.w700)),
          const SizedBox(height: 4),
          Text('فمفيش رسايل هتوصل هنا. اربط واتساب المتجر أو صفحتك على فيسبوك وإنستجرام، ورسايل زباينك هتظهر هنا.',
              textAlign: TextAlign.center, style: TextStyle(color: s.muted, fontSize: 14, height: 1.5)),
          const SizedBox(height: 14),
          FilledButton(onPressed: () => context.push('/m/wa'), child: const Text('اربط حساباتك')),
        ]),
      );
    }
    final title = switch (view) {
      'waiting' => 'مفيش زباين مستنيين رد دلوقتي',
      'mine' => 'مفيش محادثات معاك',
      'done' => 'مفيش محادثات خلصت',
      _ => 'لسه مفيش محادثات',
    };
    final sub = view == 'waiting'
        ? 'أول ما زبون يكتب، المحادثة بتظهر هنا.'
        : q.isNotEmpty
            ? 'جرّب كلمة تانية.'
            : 'المحادثات بتبدأ لما زبون يبعت رسالة على أي قناة مربوطة.';
    return Padding(
      padding: const EdgeInsets.fromLTRB(24, 48, 24, 24),
      child: Column(children: [
        Icon(Icons.inbox_outlined, size: 38, color: s.muted),
        const SizedBox(height: 10),
        Text(title, textAlign: TextAlign.center, style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w700)),
        const SizedBox(height: 4),
        Text(sub, textAlign: TextAlign.center, style: TextStyle(color: s.muted, fontSize: 14, height: 1.5)),
      ]),
    );
  }
}

/// «مستنية رد ٣ · بتاعتي ١ · كلها ٨ · خلصت», each with its count like the web (خلصت has none)
class _ViewChips extends StatelessWidget {
  final String view;
  final Json counts;
  final ValueChanged<String> onSelect;
  const _ViewChips({required this.view, required this.counts, required this.onSelect});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    // the four fit side by side on a phone (a segmented row): nothing hides off the edge
    return Container(
      height: 42,
      margin: const EdgeInsets.symmetric(horizontal: 16),
      padding: const EdgeInsets.all(3),
      decoration: BoxDecoration(color: s.soft, border: Border.all(color: s.line), borderRadius: BorderRadius.circular(999)),
      child: Row(children: [
        for (final v in _views)
          Expanded(
            child: Semantics(
              selected: v == view,
              button: true,
              child: Material(
                color: v == view ? s.card : Colors.transparent,
                elevation: v == view ? 1 : 0,
                shadowColor: Colors.black26,
                shape: const StadiumBorder(),
                clipBehavior: Clip.antiAlias,
                child: InkWell(
                  onTap: () => onSelect(v),
                  child: Center(
                    child: Padding(
                      padding: const EdgeInsets.symmetric(horizontal: 4),
                      child: FittedBox(
                        fit: BoxFit.scaleDown,
                        child: Row(mainAxisSize: MainAxisSize.min, children: [
                          Text(_viewNames[v]!, style: TextStyle(fontSize: 13.5, fontWeight: v == view ? FontWeight.w700 : FontWeight.w500, color: v == view ? s.ink : s.muted)),
                          if (v != 'done') ...[
                            const SizedBox(width: 5),
                            Container(
                              constraints: const BoxConstraints(minWidth: 20),
                              padding: const EdgeInsets.symmetric(horizontal: 6),
                              decoration: BoxDecoration(color: v == view ? s.brand : s.line, borderRadius: BorderRadius.circular(999)),
                              child: Text(fmt(counts.i(v)), textAlign: TextAlign.center, style: TextStyle(fontSize: 11.5, height: 1.6, color: v == view ? Colors.white : s.ink)),
                            ),
                          ],
                        ]),
                      ),
                    ),
                  ),
                ),
              ),
            ),
          ),
      ]),
    );
  }
}

/// inbox.html startCard: «ابدأ محادثة واتساب مع 0100…» with who it is (from their orders), or why it can't
class _StartCard extends StatelessWidget {
  final Json st;
  final bool busy;
  final VoidCallback onTap;
  const _StartCard(this.st, {required this.busy, required this.onTap});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final can = st.b('can');
    final n = st.i('orders');
    final orders = n == 1 ? 'أوردر واحد' : n == 2 ? 'أوردرين' : n > 0 ? '${fmt(n)}${n <= 10 ? ' أوردرات' : ' أوردر'}' : '';
    final who = [st.s('name'), orders].where((x) => x.isNotEmpty).join(' · ');
    // the number keeps its own left-to-right order inside the Arabic line
    final local = '${String.fromCharCode(0x2066)}${st.s('local')}${String.fromCharCode(0x2069)}';
    return Padding(
      padding: const EdgeInsets.all(10),
      child: Material(
        color: s.soft,
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14), side: BorderSide(color: can ? s.brand : s.line)),
        clipBehavior: Clip.antiAlias,
        child: InkWell(
          onTap: can && !busy ? onTap : null,
          child: Padding(
            padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 11),
            child: Row(children: [
              Container(
                width: 44,
                height: 44,
                alignment: Alignment.center,
                decoration: BoxDecoration(shape: BoxShape.circle, color: can ? s.brand : s.line),
                child: busy ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2.4, color: Colors.white)) : const Icon(Icons.chat_outlined, size: 20, color: Colors.white),
              ),
              const SizedBox(width: 10),
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(can ? 'ابدأ محادثة واتساب مع $local' : 'مفيش محادثة مع $local', style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14)),
                  const SizedBox(height: 2),
                  Text(can ? (who.isEmpty ? 'من رقم واتساب المتجر' : who) : 'اربط واتساب المتجر الأول عشان تقدر تبعتله.', style: TextStyle(color: s.muted, fontSize: 12.5)),
                ]),
              ),
              if (can) Icon(Icons.chevron_left_rounded, color: s.muted),
            ]),
          ),
        ),
      ),
    );
  }
}

/// one chat in the list (the web's .item)
class _ChatCard extends StatelessWidget {
  final Json c;
  final VoidCallback onTap;
  const _ChatCard(this.c, {required this.onTap});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final unread = c.i('unread');
    final strong = unread > 0;
    final from = c.i('lastFrom');
    final assigned = c['assigned'];
    final tags = <Widget>[
      if (c.b('needs')) Pill('محتاج حد منكم', color: s.warn),
      if (c.b('botOff')) const Pill('المساعد ساكت هنا') else if (c.s('pausedUntil').isNotEmpty) Pill('المساعد ساكت لحد ${clockTill(c.s('pausedUntil'))}', color: s.warn),
      if (c.s('assignedName').isNotEmpty) Pill(assigned is num && assigned.toInt() == InboxWho.id ? 'معاك' : 'مع ${c.s('assignedName')}'),
    ];
    return InkWell(
      onTap: onTap,
      child: Padding(
        padding: const EdgeInsets.fromLTRB(16, 11, 16, 11),
        child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          ChatFace(c.s('name'), c.s('kind')),
          const SizedBox(width: 12),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Row(crossAxisAlignment: CrossAxisAlignment.baseline, textBaseline: TextBaseline.alphabetic, children: [
                Expanded(child: Text(c.s('name'), maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15))),
                const SizedBox(width: 6),
                Text(chatAgo(c.s('at')), style: TextStyle(color: strong ? s.brand : s.muted, fontSize: 12)),
              ]),
              const SizedBox(height: 1),
              Row(children: [
                Expanded(
                  child: Text.rich(
                      TextSpan(children: [
                        if (from == 2 || from == 3) TextSpan(text: from == 2 ? 'المساعد: ' : 'ردّكم: ', style: TextStyle(color: s.ink, fontWeight: FontWeight.w500)),
                        TextSpan(text: c.s('last')),
                      ]),
                      maxLines: 1, overflow: TextOverflow.ellipsis, style: TextStyle(color: strong ? s.ink : s.muted, fontWeight: strong ? FontWeight.w600 : FontWeight.w400, fontSize: 13.5)),
                ),
                if (unread > 0) ...[
                  const SizedBox(width: 8),
                  Container(
                    constraints: const BoxConstraints(minWidth: 22),
                    padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 1),
                    decoration: BoxDecoration(color: s.brand, borderRadius: BorderRadius.circular(999)),
                    child: Text(unread > 99 ? '٩٩+' : fmt(unread), textAlign: TextAlign.center, style: const TextStyle(color: Colors.white, fontSize: 12, fontWeight: FontWeight.w700)),
                  ),
                ],
              ]),
              if (tags.isNotEmpty) ...[const SizedBox(height: 5), Wrap(spacing: 5, runSpacing: 4, children: tags)],
            ]),
          ),
        ]),
      ),
    );
  }
}

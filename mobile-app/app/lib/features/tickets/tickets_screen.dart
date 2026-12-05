// Phase 3: «الدعم الفني», the list (admin.html's data-page="support": loadTickets, renderTickets, tkPill).
//   GET superadmin.ashx?action=tickets&status=open|answered|closed|all&page=&q=  (SuperAdmin.TicketsPage: 10 a page, the counts per
//   status follow the search, `open` = every open one for the badge). A ticket سيلّي opened on Sellybot's WhatsApp is marked «📱 واتساب».
// It sits inside the «الطلبات» tab (inbox_screen.dart), so no app bar of its own. One ticket opens as a chat (ticket_screen.dart).
import 'dart:async';

import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../ui/kit.dart';
import '../wa/widgets.dart' show PageNav;

/// the ticket's kind, in the owner's words (the web's CAT)
const ticketCats = {'technical': 'مشكلة تقنية', 'billing': 'اشتراك ودفع', 'data': 'علّم مساعدك', 'suggestion': 'اقتراح', 'other': 'حاجة تانية'};

String ticketCat(String c) => ticketCats[c] ?? c;

/// a ticket from Sellybot's WhatsApp (WaTicket.cs): the web's .tk-wa
Widget tkWa(BuildContext context) => const Pill('📱 واتساب', color: Color(0xFF16A34A));

/// the ticket's state like the web's tkPill
Widget tkPill(BuildContext context, String status) {
  final s = Sb.of(context);
  return status == 'open' ? Pill('محتاجة رد', color: s.warn) : status == 'answered' ? Pill('اترد عليها', color: s.ok) : const Pill('مقفولة');
}

const _statuses = ['open', 'answered', 'closed', 'all'];
const _statusLabel = {'open': 'محتاجة رد', 'answered': 'اترد عليها', 'closed': 'مقفولة', 'all': 'الكل'};

class TicketsScreen extends StatefulWidget {
  const TicketsScreen({super.key});
  @override
  State<TicketsScreen> createState() => _TicketsScreenState();
}

class _TicketsScreenState extends State<TicketsScreen> with AutomaticKeepAliveClientMixin {
  String st = 'open', q = '';
  int page = 1;
  Json? data;
  Object? error;
  bool loading = false;
  int seq = 0;
  StreamSubscription<Json>? sub;
  final scroll = ScrollController();

  @override
  bool get wantKeepAlive => true;

  @override
  void initState() {
    super.initState();
    load();
    // a new ticket or a new message from an owner arrives live: the list follows
    sub = Live.I.events.stream.listen((e) {
      if (e.s('type') == 'ticket') load();
    });
  }

  @override
  void dispose() {
    sub?.cancel();
    scroll.dispose();
    super.dispose();
  }

  /// this kind, this search, this page; the old page stays on screen while the next one loads
  Future<void> load({bool fresh = false, bool top = false}) async {
    final my = ++seq;
    setState(() {
      loading = true;
      if (fresh) data = null;
    });
    try {
      final d = await Api.I.sa('tickets', q: {'status': st, 'page': '$page', if (q.trim().isNotEmpty) 'q': q.trim()});
      if (!mounted || my != seq) return;
      setState(() {
        data = d;
        page = d.i('page', 1);
        error = null;
        loading = false;
      });
      if (top && scroll.hasClients) scroll.animateTo(0, duration: const Duration(milliseconds: 250), curve: Curves.easeOut);
      // the tab's count is every open ticket (like the web's badge after loadTickets)
      if (d.i('open') != Badges.I.n('tickets')) Badges.I.refresh();
    } catch (e) {
      if (!mounted || my != seq) return;
      setState(() {
        error = e;
        loading = false;
      });
      if (data != null) toast(context, errText(e), error: true);
    }
  }

  Future<void> _open(Json t) async {
    await context.push('/tickets/${t.i('id')}');
    if (mounted) load();
  }

  @override
  Widget build(BuildContext context) {
    super.build(context);
    final n = data?.m('counts');
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      const SizedBox(height: 12),
      Padding(
        padding: const EdgeInsets.symmetric(horizontal: 16),
        child: SearchBox(
          hint: 'الموضوع، المتجر، رقم الواتساب، أو #رقم التذكرة',
          initial: q,
          delay: const Duration(milliseconds: 350),
          onChanged: (v) {
            q = v;
            page = 1;
            load(top: true);
          },
        ),
      ),
      const SizedBox(height: 8),
      Chips<String>(
        values: _statuses,
        selected: st,
        label: (v) => _statusLabel[v]!,
        count: n == null ? null : (v) => n.i(v),
        onSelect: (v) {
          if (v == st) return;
          st = v;
          page = 1;
          load(fresh: true);
        },
      ),
      SizedBox(height: 6, child: loading && data != null ? const Align(alignment: Alignment.bottomCenter, child: LinearProgressIndicator(minHeight: 2)) : null),
      Expanded(child: _body(context)),
    ]);
  }

  Widget _body(BuildContext context) {
    final d = data;
    if (d == null) {
      if (error != null && !loading) return ErrorState(message: errText(error!), onRetry: load);
      return const Center(child: Padding(padding: EdgeInsets.all(40), child: CircularProgressIndicator()));
    }
    final l = d.ls('tickets');
    final kids = <Widget>[
      if (l.isEmpty)
        CardBox(child: q.trim().isNotEmpty ? const EmptyState('مفيش تذاكر مطابقة للبحث', icon: '🔍') : const EmptyState('مفيش تذاكر هنا', icon: '🎉'))
      else
        for (final t in l) _card(context, t),
      PageNav(
        page: d.i('page', 1),
        pages: d.i('pages', 1),
        total: d.i('total'),
        say: (k) => '${fmt(k)} تذكرة',
        onGo: (p) {
          page = p;
          load(top: true);
        },
      ),
    ];
    // Items' list, with a controller: a new page goes back up
    return RefreshIndicator(
      onRefresh: load,
      child: ListView.separated(
        controller: scroll,
        physics: const AlwaysScrollableScrollPhysics(),
        padding: const EdgeInsets.fromLTRB(16, 8, 16, 96),
        itemCount: kids.length,
        separatorBuilder: (_, _) => const SizedBox(height: 12),
        itemBuilder: (_, i) => kids[i],
      ),
    );
  }

  Widget _card(BuildContext context, Json t) {
    final s = Sb.of(context);
    final open = t.s('status') == 'open';
    return CardBox(
      key: ValueKey('tk-${t.i('id')}'),
      onTap: () => _open(t),
      border: open ? s.warn.withValues(alpha: .45) : null,
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Expanded(child: Text(t.s('subject'), maxLines: 2, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15))),
          const SizedBox(width: 8),
          tkPill(context, t.s('status')),
        ]),
        const SizedBox(height: 4),
        Row(children: [
          if (t.s('via') == 'wa') ...[tkWa(context), const SizedBox(width: 6)],
          Expanded(child: Text('${t.s('store')} · ${ticketCat(t.s('category'))} · ${ago(t.s('updated'))}', maxLines: 1, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 12.5))),
        ]),
        if (t.s('last').isNotEmpty) ...[
          const SizedBox(height: 6),
          Row(crossAxisAlignment: CrossAxisAlignment.end, children: [
            Expanded(child: Text(t.s('last'), maxLines: 2, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.ink.withValues(alpha: .8), fontSize: 13.5, height: 1.5))),
            if (t.i('messages') > 1) ...[
              const SizedBox(width: 8),
              Text('💬 ${fmt(t.i('messages'))}', style: TextStyle(color: s.muted, fontSize: 12.5)),
            ],
          ]),
        ],
      ]),
    );
  }
}

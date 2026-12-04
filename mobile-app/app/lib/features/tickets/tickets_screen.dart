// Phase 3: «الدعم الفني», the list (admin.html's data-page="support": loadTickets, renderTickets, tkPill).
//   GET superadmin.ashx?action=tickets&status=open|answered|closed|all
// It sits inside the «الطلبات» tab (inbox_screen.dart), so no app bar of its own. One ticket opens as a chat (ticket_screen.dart).
import 'dart:async';

import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../ui/kit.dart';

/// the ticket's kind, in the owner's words (the web's CAT)
const ticketCats = {'technical': 'مشكلة تقنية', 'billing': 'اشتراك ودفع', 'data': 'علّم مساعدك', 'suggestion': 'اقتراح', 'other': 'حاجة تانية'};

String ticketCat(String c) => ticketCats[c] ?? c;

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
  String st = 'open';
  List<Json>? list;
  Object? error;
  bool loading = false;
  int seq = 0;
  StreamSubscription<Json>? sub;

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
    super.dispose();
  }

  Future<void> load({bool fresh = false}) async {
    final my = ++seq;
    setState(() {
      loading = true;
      if (fresh) list = null;
    });
    try {
      final d = await Api.I.sa('tickets', q: {'status': st});
      if (!mounted || my != seq) return;
      final l = d.ls('tickets');
      setState(() {
        list = l;
        error = null;
        loading = false;
      });
      // the tab's count is the open tickets (like the web's badge after loadTickets)
      if (st != 'open' || l.length != Badges.I.n('tickets')) Badges.I.refresh();
    } catch (e) {
      if (!mounted || my != seq) return;
      setState(() {
        error = e;
        loading = false;
      });
      if (list != null) toast(context, errText(e), error: true);
    }
  }

  Future<void> _open(Json t) async {
    await context.push('/tickets/${t.i('id')}');
    if (mounted) load();
  }

  @override
  Widget build(BuildContext context) {
    super.build(context);
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      const SizedBox(height: 12),
      Chips<String>(
        values: _statuses,
        selected: st,
        label: (v) => _statusLabel[v]!,
        onSelect: (v) {
          if (v == st) return;
          st = v;
          load(fresh: true);
        },
      ),
      SizedBox(height: 6, child: loading && list != null ? const Align(alignment: Alignment.bottomCenter, child: LinearProgressIndicator(minHeight: 2)) : null),
      Expanded(child: _body(context)),
    ]);
  }

  Widget _body(BuildContext context) {
    final l = list;
    if (l == null) {
      if (error != null && !loading) return ErrorState(message: errText(error!), onRetry: load);
      return const Center(child: Padding(padding: EdgeInsets.all(40), child: CircularProgressIndicator()));
    }
    return RefreshIndicator(
      onRefresh: load,
      child: l.isEmpty ? Items([const CardBox(child: EmptyState('مفيش تذاكر هنا', icon: '🎉'))]) : Items([for (final t in l) _card(context, t)]),
    );
  }

  Widget _card(BuildContext context, Json t) {
    final s = Sb.of(context);
    final open = t.s('status') == 'open';
    return CardBox(
      onTap: () => _open(t),
      border: open ? s.warn.withValues(alpha: .45) : null,
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Expanded(child: Text(t.s('subject'), maxLines: 2, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15))),
          const SizedBox(width: 8),
          tkPill(context, t.s('status')),
        ]),
        const SizedBox(height: 4),
        Text('${t.s('store')} · ${ticketCat(t.s('category'))} · ${ago(t.s('updated'))}', maxLines: 1, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 12.5)),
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

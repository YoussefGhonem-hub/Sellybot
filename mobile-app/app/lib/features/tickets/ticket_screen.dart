// Phase 3: one ticket as a chat (admin.html's openTicket): the owner's messages on one side, the support's on the other, a reply box.
//   GET superadmin.ashx?action=ticket&id=   -> subject, store, email, category, plan, status, messages [{fromAdmin, body, at}]
//   POST ticket-reply {id, body} (up to 4000 characters; the ticket becomes «اترد عليها») -> wa: sent | failed (waWhy) | ""   POST ticket-status {id, status}
// A ticket سيلّي opened on Sellybot's WhatsApp (via "wa", WaTicket.cs): the merchant's number (maybe no account: storeId 0), and the
// reply goes to him there from Sellybot's number.
import 'dart:async';

import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../ui/kit.dart';
import 'tickets_screen.dart';

class TicketScreen extends StatefulWidget {
  final int id;
  const TicketScreen({super.key, required this.id});
  @override
  State<TicketScreen> createState() => _TicketScreenState();
}

class _TicketScreenState extends State<TicketScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  final body = TextEditingController();
  Json? t;
  bool sending = false, switching = false;
  StreamSubscription<Json>? sub;

  @override
  void initState() {
    super.initState();
    // the owner writes again while this is open: the conversation follows
    sub = Live.I.events.stream.listen((e) {
      if (e.s('type') == 'ticket' && e.s('route') == '/tickets/${widget.id}') key.currentState?.reload();
    });
  }

  @override
  void dispose() {
    sub?.cancel();
    body.dispose();
    super.dispose();
  }

  Future<Json> _load() async {
    final d = await Api.I.sa('ticket', q: {'id': '${widget.id}'});
    if (mounted) setState(() => t = d);
    return d;
  }

  Future<void> _send() async {
    final text = body.text.trim();
    if (text.isEmpty || sending) return;
    setState(() => sending = true);
    try {
      final r = await Api.I.sa('ticket-reply', body: {'id': widget.id, 'body': text});
      if (!mounted) return;
      body.clear();
      if (r.s('wa') == 'failed') {
        toast(context, r.s('waWhy'), error: true);
      } else {
        toast(context, r.s('wa') == 'sent' ? 'اتبعت الرد ✓ ووصله على الواتساب' : 'اتبعت الرد ✓');
      }
      Badges.I.refresh();
      await key.currentState?.reload();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    } finally {
      if (mounted) setState(() => sending = false);
    }
  }

  Future<void> _status(String status) async {
    setState(() => switching = true);
    try {
      await Api.I.sa('ticket-status', body: {'id': widget.id, 'status': status});
      if (!mounted) return;
      toast(context, status == 'closed' ? 'اتقفلت التذكرة' : 'اتفتحت تاني');
      Badges.I.refresh();
      await key.currentState?.reload();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    } finally {
      if (mounted) setState(() => switching = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final tk = t;
    return SbPage(
      title: 'تذكرة',
      actions: [
        if (tk != null && tk.i('storeId') > 0) TextButton(onPressed: () => context.push('/stores/${tk.i('storeId')}?tab=tickets'), child: const Text('المتجر')),
        if (tk != null)
          switching
              ? const Padding(padding: EdgeInsets.symmetric(horizontal: 18), child: SizedBox(width: 18, height: 18, child: CircularProgressIndicator(strokeWidth: 2.2)))
              : tk.s('status') == 'closed'
                  ? TextButton(onPressed: () => _status('open'), child: const Text('إعادة فتح'))
                  : TextButton(onPressed: () => _status('closed'), style: TextButton.styleFrom(foregroundColor: s.err), child: const Text('قفل التذكرة')),
        const SizedBox(width: 4),
      ],
      body: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Expanded(
          child: LoadView<Json>(
            key: key,
            load: _load,
            builder: (context, t, reload) {
              final msgs = t.ls('messages');
              // reversed, so it opens on the newest message at the bottom; the ticket's head is the oldest item (at the top)
              return ListView(
                reverse: true,
                physics: const AlwaysScrollableScrollPhysics(),
                padding: const EdgeInsets.fromLTRB(14, 12, 14, 12),
                children: [
                  for (final m in msgs.reversed) _Bubble(m, store: t.s('store')),
                  if (msgs.isEmpty) const EmptyState('لسه مفيش رسايل في التذكرة دي', icon: '💬'),
                  _head(context, t),
                ],
              );
            },
          ),
        ),
        if (tk != null) _reply(context),
      ]),
    );
  }

  Widget _head(BuildContext context, Json t) {
    final s = Sb.of(context);
    final meta = [t.s('store'), if (t.s('email').isNotEmpty) '${String.fromCharCode(0x2066)}${t.s('email')}${String.fromCharCode(0x2069)}', ticketCat(t.s('category')), if (t.s('plan').isNotEmpty) t.s('plan')].join(' · ');
    return Padding(
      padding: const EdgeInsets.only(bottom: 14),
      child: CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Expanded(child: Text(t.s('subject'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16.5))),
            const SizedBox(width: 8),
            tkPill(context, t.s('status')),
          ]),
          const SizedBox(height: 4),
          Text(meta, style: TextStyle(color: s.muted, fontSize: 13, height: 1.5)),
          if (t.s('created').isNotEmpty) Text('اتفتحت ${dateTime(t.s('created'))}', style: TextStyle(color: s.muted, fontSize: 12.5)),
          if (t.s('via') == 'wa') _wa(context, t),
        ]),
      ),
    );
  }

  /// from Sellybot's WhatsApp: his number (copy), whether an account has it, and where the reply goes (the web's .tk-num)
  Widget _wa(BuildContext context, Json t) {
    final s = Sb.of(context);
    final phone = t.s('phone');
    return Container(
      key: const ValueKey('tk-wa'),
      margin: const EdgeInsets.only(top: 10),
      padding: const EdgeInsets.fromLTRB(12, 8, 6, 8),
      decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(12), border: Border.all(color: s.line)),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Row(children: [
          tkWa(context),
          const SizedBox(width: 8),
          Expanded(
            child: phone.isEmpty
                ? Text('رقمه مخفي على واتساب', style: TextStyle(color: s.ink, fontSize: 13.5))
                : Text('${String.fromCharCode(0x2066)}+$phone${String.fromCharCode(0x2069)}', style: TextStyle(color: s.ink, fontSize: 14.5, fontWeight: FontWeight.w700)),
          ),
          if (phone.isNotEmpty) IconButton(tooltip: 'انسخ الرقم', icon: const Icon(Icons.copy_rounded, size: 20), onPressed: () => copyText(context, '+$phone', 'اتنسخ الرقم ✅')),
        ]),
        Text('${t.i('storeId') > 0 ? '' : 'مفيش حساب على الرقم ده · '}ردك هنا بيوصله على واتساب من رقم Sellybot', style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
      ]),
    );
  }

  Widget _reply(BuildContext context) {
    final s = Sb.of(context);
    return Container(
      padding: const EdgeInsets.fromLTRB(12, 8, 12, 8),
      decoration: BoxDecoration(color: s.card, border: Border(top: BorderSide(color: s.line))),
      child: Row(crossAxisAlignment: CrossAxisAlignment.end, children: [
        Expanded(
          child: TextField(
            controller: body,
            minLines: 1,
            maxLines: 5,
            maxLength: 4000,
            keyboardType: TextInputType.multiline,
            textCapitalization: TextCapitalization.sentences,
            onChanged: (_) => setState(() {}),
            buildCounter: (context, {required currentLength, required isFocused, maxLength}) =>
                currentLength > 3500 ? Text('${fmt(currentLength)} / ${fmt(maxLength ?? 4000)}', style: TextStyle(color: s.muted, fontSize: 11.5)) : null,
            decoration: InputDecoration(hintText: t?.s('via') == 'wa' ? 'اكتب ردك… هيوصله على الواتساب' : 'اكتب ردك هنا…'),
          ),
        ),
        const SizedBox(width: 8),
        Padding(
          padding: const EdgeInsets.only(bottom: 2),
          child: FilledButton(
            onPressed: sending || body.text.trim().isEmpty ? null : _send,
            style: FilledButton.styleFrom(minimumSize: const Size(0, 44), padding: const EdgeInsets.symmetric(horizontal: 16)),
            child: sending ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2.4, color: Colors.white)) : const Text('إرسال ➤'),
          ),
        ),
      ]),
    );
  }
}

/// one message: the owner's at the start (right), the support's at the end in the brand colours (the web's .bub.them / .bub.us)
class _Bubble extends StatelessWidget {
  final Json m;
  final String store;
  const _Bubble(this.m, {required this.store});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final us = m.b('fromAdmin');
    final fg = us ? Colors.white : s.ink;
    return Padding(
      padding: const EdgeInsets.only(bottom: 10),
      child: Align(
        alignment: us ? AlignmentDirectional.centerEnd : AlignmentDirectional.centerStart,
        child: ConstrainedBox(
          constraints: BoxConstraints(maxWidth: MediaQuery.sizeOf(context).width * .8),
          child: Container(
            padding: const EdgeInsets.fromLTRB(14, 10, 14, 8),
            decoration: BoxDecoration(
              gradient: us ? s.grad : null,
              color: us ? null : s.soft,
              border: us ? null : Border.all(color: s.line),
              borderRadius: BorderRadiusDirectional.only(
                topStart: const Radius.circular(16),
                topEnd: const Radius.circular(16),
                bottomStart: Radius.circular(us ? 16 : 5),
                bottomEnd: Radius.circular(us ? 5 : 16),
              ),
            ),
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              SelectableText(m.s('body'), style: TextStyle(color: fg, fontSize: 14.5, height: 1.55)),
              const SizedBox(height: 4),
              Text('${us ? 'الدعم الفني' : store} · ${ago(m.s('at'))}', style: TextStyle(color: fg.withValues(alpha: .75), fontSize: 11.5)),
            ]),
          ),
        ),
      ),
    );
  }
}

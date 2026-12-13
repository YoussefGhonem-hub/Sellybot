// Phase 6: «الدعم الفني» (dashboard.html data-panel="support"), api/support.ashx:
//   GET → {tickets:[{id, subject, category, status, messages, updated}]}   GET ?id= → {id, subject, category, status, created, messages[{fromAdmin, body, at}]}
//   POST ?action=create {category, subject, body} (6 a day) | reply {id, body} (opens it again) | close {id}
// Text only, no attachments (the web has none either). «🟢 واتساب مباشر» on top, like the web.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../core/me.dart';
import '../../ui/kit.dart';
import '../crm/paged_rows.dart';
import 'common.dart';

/// the web's CATS (the list) and the form's longer names
const supportCats = {'technical': 'مشكلة تقنية', 'data': 'علّم مساعدك', 'billing': 'الاشتراك والدفع', 'suggestion': 'اقتراح', 'other': 'حاجة تانية'};
const _formCats = {'technical': 'مشكلة تقنية في الشات', 'data': 'علّم مساعدك', 'billing': 'الاشتراك والدفع', 'suggestion': 'اقتراح', 'other': 'حاجة تانية'};

/// the web's stPill
Widget ticketPill(BuildContext context, String st) {
  final s = Sb.of(context);
  return st == 'answered' ? Pill('اترد عليك ✓', color: s.ok) : st == 'open' ? Pill('مستنية رد', color: s.warn) : const Pill('مقفولة');
}

Future<void> _waSupport(BuildContext context) => waUs(context, 'أهلاً 👋 محتاج مساعدة في متجر ${storeTag()}');

class SupportScreen extends StatefulWidget {
  const SupportScreen({super.key});
  @override
  State<SupportScreen> createState() => _SupportScreenState();
}

class _SupportScreenState extends State<SupportScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  final subject = TextEditingController(), body = TextEditingController();
  String cat = 'technical', msg = '';
  bool sending = false;

  @override
  void dispose() {
    subject.dispose();
    body.dispose();
    super.dispose();
  }

  Future<Json> _load() async => asJson(await Api.I.get('support.ashx'));

  Future<void> _create() async {
    setState(() {
      msg = '';
      sending = true;
    });
    try {
      final r = asJson(await Api.I.post('support.ashx', {'category': cat, 'subject': subject.text, 'body': body.text}, q: {'action': 'create'}));
      if (!mounted) return;
      subject.clear();
      body.clear();
      setState(() => cat = 'technical');
      toast(context, 'اتبعتت التذكرة ✓ هنرد عليك في أقرب وقت');
      await context.push('/m/support/${r.i('id')}');
      key.currentState?.reload();
    } catch (e) {
      if (mounted) setState(() => msg = errText(e));
    } finally {
      if (mounted) setState(() => sending = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    return SbPage(
      title: 'الدعم الفني',
      actions: [
        TextButton.icon(onPressed: () => _waSupport(context), icon: const Icon(Icons.chat_rounded, color: Color(0xFF1FAE55), size: 19), label: const Text('واتساب مباشر')),
      ],
      body: LoadView<Json>(
        key: key,
        load: _load,
        builder: (context, d, reload) {
          final s = Sb.of(context);
          final list = d.ls('tickets');
          return Items([
            Text('ابعتلنا أي مشكلة أو سؤال، وهنرد عليك هنا. ولو مستعجل كلّمنا واتساب.', style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.55)),
            Expand(
              title: 'تذكرة جديدة',
              sub: 'اكتب المشكلة بالتفصيل، وهيوصلك الرد هنا.',
              open: list.isEmpty,
              child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                DropdownButtonFormField<String>(
                  initialValue: cat,
                  isExpanded: true,
                  decoration: const InputDecoration(labelText: 'النوع'),
                  items: [for (final e in _formCats.entries) DropdownMenuItem(value: e.key, child: Text(e.value))],
                  onChanged: (v) => setState(() => cat = v ?? 'other'),
                ),
                const SizedBox(height: 12),
                TextField(controller: subject, maxLength: 150, decoration: const InputDecoration(labelText: 'العنوان', hintText: 'مثلًا: الشات مش ظاهر على موقعي', counterText: '')),
                const SizedBox(height: 12),
                TextField(
                  controller: body,
                  maxLength: 4000,
                  minLines: 4,
                  maxLines: 10,
                  keyboardType: TextInputType.multiline,
                  decoration: const InputDecoration(labelText: 'التفاصيل', hintText: 'إيه اللي حصل؟ وعلى أنهي صفحة؟', alignLabelWithHint: true),
                ),
                FormMsg(msg),
                const SizedBox(height: 12),
                FilledButton(
                  onPressed: sending ? null : _create,
                  child: sending ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2.4, color: Colors.white)) : const Text('إرسال التذكرة'),
                ),
              ]),
            ),
            const Text('تذاكري', style: TextStyle(fontSize: 16.5, fontWeight: FontWeight.w700)),
            if (list.isEmpty) const EmptyState('لسه مفيش تذاكر. لو عندك أي مشكلة، ابعتها من الفورم. 👋', icon: '🎧'),
            // 10 a page; back from a ticket, the list reloads on the same page
            if (list.isNotEmpty)
              PagedRows<Json>(
                items: list,
                sep: const SizedBox(height: 12),
                say: (n) => '${fmt(n)} تذكرة',
                row: (context, t) => CardBox(
                  onTap: () async {
                    await context.push('/m/support/${t.i('id')}');
                    key.currentState?.reload();
                  },
                  child: Row(children: [
                    Text(t.s('status') == 'answered' ? '📬' : t.s('status') == 'open' ? '⏳' : '📁', style: const TextStyle(fontSize: 22)),
                    const SizedBox(width: 10),
                    Expanded(
                      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        Text(t.s('subject'), style: const TextStyle(fontWeight: FontWeight.w700)),
                        Text('${supportCats[t.s('category')] ?? ''} · ${ago(t.s('updated'))} · ${fmt(t.i('messages'))} رسالة', style: TextStyle(color: s.muted, fontSize: 12.5)),
                      ]),
                    ),
                    const SizedBox(width: 6),
                    ticketPill(context, t.s('status')),
                  ]),
                ),
              ),
          ]);
        },
      ),
    );
  }
}

/// one ticket as a conversation: the owner's messages («انت») and the support's («فريق الدعم»), a reply box, and «اقفل التذكرة»
class SupportTicketScreen extends StatefulWidget {
  final int id;
  const SupportTicketScreen({super.key, required this.id});
  @override
  State<SupportTicketScreen> createState() => _SupportTicketScreenState();
}

class _SupportTicketScreenState extends State<SupportTicketScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  final body = TextEditingController();
  Json? t;
  bool sending = false, closing = false;

  @override
  void dispose() {
    body.dispose();
    // reading the support's answer: the counts on «المزيد» and «me» follow
    Me.I.reload().then((_) => Badges.I.refresh(), onError: (_) {});
    super.dispose();
  }

  Future<Json> _load() async {
    final d = asJson(await Api.I.get('support.ashx', q: {'id': '${widget.id}'}));
    if (mounted) setState(() => t = d);
    return d;
  }

  Future<void> _send() async {
    final text = body.text.trim();
    if (sending) return;
    if (text.isEmpty) {
      toast(context, 'اكتب ردك.', error: true);
      return;
    }
    setState(() => sending = true);
    try {
      await Api.I.post('support.ashx', {'id': widget.id, 'body': text}, q: {'action': 'reply'});
      if (!mounted) return;
      body.clear();
      toast(context, 'اتبعت ✓');
      await key.currentState?.reload();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    } finally {
      if (mounted) setState(() => sending = false);
    }
  }

  Future<void> _close() async {
    setState(() => closing = true);
    try {
      await Api.I.post('support.ashx', {'id': widget.id}, q: {'action': 'close'});
      if (!mounted) return;
      toast(context, 'اتقفلت التذكرة 👍');
      await key.currentState?.reload();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    } finally {
      if (mounted) setState(() => closing = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final tk = t;
    return SbPage(
      title: 'تذكرة',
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
                  if (t.s('status') == 'closed')
                    Padding(padding: const EdgeInsets.only(top: 4, bottom: 6), child: Note('التذكرة دي مقفولة. لو المشكلة رجعت، ابعت رد هنا وهتتفتح تاني.', color: s.muted)),
                  for (final m in msgs.reversed) _Bubble(m),
                  if (msgs.isEmpty) const EmptyState('لسه مفيش رسايل في التذكرة دي', icon: '💬'),
                  _head(context, t),
                ],
              );
            },
          ),
        ),
        if (tk != null) _reply(context, tk),
      ]),
    );
  }

  Widget _head(BuildContext context, Json t) {
    final s = Sb.of(context);
    return Padding(
      padding: const EdgeInsets.only(bottom: 14),
      child: CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Expanded(child: Text(t.s('subject'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16.5))),
            const SizedBox(width: 8),
            ticketPill(context, t.s('status')),
          ]),
          const SizedBox(height: 4),
          Text([supportCats[t.s('category')] ?? '', if (t.s('created').isNotEmpty) 'اتفتحت ${dateTime(t.s('created'))}'].where((x) => x.isNotEmpty).join(' · '),
              style: TextStyle(color: s.muted, fontSize: 13)),
        ]),
      ),
    );
  }

  Widget _reply(BuildContext context, Json tk) {
    final s = Sb.of(context);
    return Container(
      padding: const EdgeInsets.fromLTRB(12, 8, 12, 8),
      decoration: BoxDecoration(color: s.card, border: Border(top: BorderSide(color: s.line))),
      child: SafeArea(
        top: false,
        child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          if (tk.s('status') != 'closed')
            Align(
              alignment: AlignmentDirectional.centerStart,
              child: TextButton(
                onPressed: closing ? null : _close,
                child: closing ? const SizedBox(width: 18, height: 18, child: CircularProgressIndicator(strokeWidth: 2.2)) : const Text('✓ المشكلة اتحلت، اقفل التذكرة'),
              ),
            ),
          Row(crossAxisAlignment: CrossAxisAlignment.end, children: [
            Expanded(
              child: TextField(
                controller: body,
                minLines: 1,
                maxLines: 5,
                maxLength: 4000,
                keyboardType: TextInputType.multiline,
                onChanged: (_) => setState(() {}),
                buildCounter: (context, {required currentLength, required isFocused, maxLength}) =>
                    currentLength > 3500 ? Text('${fmt(currentLength)} / ${fmt(maxLength ?? 4000)}', style: TextStyle(color: s.muted, fontSize: 11.5)) : null,
                decoration: const InputDecoration(hintText: 'اكتب ردك…'),
              ),
            ),
            const SizedBox(width: 8),
            Padding(
              padding: const EdgeInsets.only(bottom: 2),
              child: FilledButton(
                onPressed: sending || body.text.trim().isEmpty ? null : _send,
                style: FilledButton.styleFrom(minimumSize: const Size(0, 44), padding: const EdgeInsets.symmetric(horizontal: 16)),
                child: sending ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2.4, color: Colors.white)) : const Text('إرسال'),
              ),
            ),
          ]),
        ]),
      ),
    );
  }
}

/// one message: the owner's at the start (right, «انت»), the support's at the end in the brand colours («فريق الدعم»)
class _Bubble extends StatelessWidget {
  final Json m;
  const _Bubble(this.m);
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final them = m.b('fromAdmin');
    final fg = them ? Colors.white : s.ink;
    return Padding(
      padding: const EdgeInsets.only(bottom: 10),
      child: Align(
        alignment: them ? AlignmentDirectional.centerEnd : AlignmentDirectional.centerStart,
        child: ConstrainedBox(
          constraints: BoxConstraints(maxWidth: MediaQuery.sizeOf(context).width * .8),
          child: Container(
            padding: const EdgeInsets.fromLTRB(14, 10, 14, 8),
            decoration: BoxDecoration(
              gradient: them ? s.grad : null,
              color: them ? null : s.soft,
              border: them ? null : Border.all(color: s.line),
              borderRadius: BorderRadiusDirectional.only(
                topStart: const Radius.circular(16),
                topEnd: const Radius.circular(16),
                bottomStart: Radius.circular(them ? 16 : 5),
                bottomEnd: Radius.circular(them ? 5 : 16),
              ),
            ),
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              SelectableText(m.s('body'), style: TextStyle(color: fg, fontSize: 14.5, height: 1.55)),
              const SizedBox(height: 4),
              Text('${them ? 'فريق الدعم' : 'انت'} · ${ago(m.s('at'))}', style: TextStyle(color: fg.withValues(alpha: .75), fontSize: 11.5)),
            ]),
          ),
        ),
      ),
    );
  }
}

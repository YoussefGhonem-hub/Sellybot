// Phase 2: one plan request, full screen: everything admin.html's request card shows (rqCard), split into parts that open and close,
// and the approve / reject modals (approveReq / rejectReq).
//   GET superadmin.ashx?action=requests&status=all&id=<id>: that one request, however old (the server filters by id).
//   POST request-approve {id, paidEgp, note}   POST request-reject {id, reason}
import 'dart:math' as math;

import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../ui/kit.dart';
import 'requests_screen.dart';

class RequestScreen extends StatefulWidget {
  final int id;
  const RequestScreen({super.key, required this.id});
  @override
  State<RequestScreen> createState() => _RequestScreenState();
}

class _RequestScreenState extends State<RequestScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  Json? req;

  Future<Json> _load() async {
    final d = await Api.I.sa('requests', q: {'status': 'all', 'id': '${widget.id}'});
    final r = d.ls('requests').where((x) => x.i('id') == widget.id).firstOrNull ?? <String, dynamic>{};
    if (mounted) setState(() => req = r.isEmpty ? null : r);
    return r;
  }

  /// after a decision: the counts follow, and back to the list
  void _done() {
    Badges.I.refresh();
    if (!mounted) return;
    if (context.canPop()) {
      context.pop(true);
    } else {
      context.go('/inbox?tab=requests');
    }
  }

  Future<void> _approve(Json r) async {
    final res = await showModalBottomSheet<Json>(context: context, isScrollControlled: true, useSafeArea: true, showDragHandle: true, builder: (_) => _ApproveSheet(r: r));
    if (res == null || !mounted) return;
    final k = res.s('kind');
    final starts = parseIso(res.s('startsAt'));
    waToast(
        context,
        k == 'wa'
            ? 'اتفعّلت الأرقام الزيادة لحد ${date(res.s('endsAt'))} ✅'
            : k == 'topup'
                ? 'اتضاف الرصيد ✅'
                : k == 'shop'
                    ? 'اتجدد إيجار المتجر لحد ${date(res.s('endsAt'))} ✅'
                    : k == 'upgrade'
                        ? 'اترقّت الباقة ✅ لحد ${date(res.s('endsAt'))}'
                        : starts != null && starts.isAfter(DateTime.now().add(const Duration(minutes: 1)))
                            ? 'اتسجلت ✅ هتبدأ يوم ${date(res.s('startsAt'))} لحد ${date(res.s('endsAt'))}'
                            : 'اتفعّلت الباقة لحد ${date(res.s('endsAt'))} ✅',
        res.s('waWhy'));
    _done();
  }

  Future<void> _reject(Json r) async {
    final why = await prompt(context,
        title: 'رفض طلب ${r.s('store')}',
        body: 'السبب بيوصل لصاحب المتجر في رسالة واتساب من رقم Sellybot، وفي لوحته وتطبيقه، عشان يعرف يعمل إيه.',
        label: 'سبب الرفض',
        hint: 'مثلًا: المبلغ لسه ماوصلش، ابعت صورة التحويل على واتساب',
        ok: 'رفض الطلب',
        danger: true,
        required: true,
        maxLength: 500);
    if (why == null || !mounted) return;
    try {
      final res = await Api.I.sa('request-reject', body: {'id': r.i('id'), 'reason': why});
      if (!mounted) return;
      waToast(context, 'اترفض الطلب', res.s('waWhy'));
      _done();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    final r = req;
    return SbPage(
      title: 'طلب اشتراك',
      actions: [
        if (r != null) TextButton(onPressed: () => context.push('/stores/${r.i('storeId')}?tab=history'), child: const Text('📜 سجل المتجر')),
        const SizedBox(width: 4),
      ],
      body: LoadView<Json>(
        key: key,
        load: _load,
        builder: (context, r, reload) {
          if (r.isEmpty) {
            return Items([
              CardBox(
                child: EmptyState('الطلب ده مش موجود في آخر طلبات الاشتراك. يمكن اتمسح مع متجره، أو قديم أوي.',
                    icon: '🔎', action: OutlinedButton(onPressed: () => context.go('/inbox?tab=requests'), child: const Text('كل الطلبات'))),
              ),
            ]);
          }
          final pend = r.s('status') == 'pending';
          return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Expanded(child: Items(_parts(context, r))),
            if (pend) _actions(context, r),
          ]);
        },
      ),
    );
  }

  Widget _actions(BuildContext context, Json r) {
    final s = Sb.of(context);
    return Container(
      padding: const EdgeInsets.fromLTRB(16, 10, 16, 10),
      decoration: BoxDecoration(color: s.card, border: Border(top: BorderSide(color: s.line))),
      child: Row(children: [
        Expanded(flex: 3, child: FilledButton(onPressed: () => _approve(r), child: const Text('✓ وافق'))),
        const SizedBox(width: 10),
        Expanded(
          flex: 2,
          child: OutlinedButton(
            onPressed: () => _reject(r),
            style: OutlinedButton.styleFrom(foregroundColor: s.err, side: BorderSide(color: s.err.withValues(alpha: .5))),
            child: const Text('رفض'),
          ),
        ),
      ]),
    );
  }

  List<Widget> _parts(BuildContext context, Json r) {
    final s = Sb.of(context);
    final pend = r.s('status') == 'pending';
    final t = rqType(r);
    final when = pend ? _Timeline.entries(r) : const <_Seg>[];
    final adminNote = r.s('adminNote');
    final hasOld = r.n('oldPrice') > 0, hasRef = r.i('refMonths') > 0, inv = r.mOrNull('invitedBy');
    return [
      // what the store asks for
      CardBox(
        border: t.c.withValues(alpha: .4),
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            RqIcon(r, size: 46),
            const SizedBox(width: 10),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(rqTitle(r), style: TextStyle(fontWeight: FontWeight.w700, fontSize: 15.5, color: t.c)),
                const SizedBox(height: 4),
                Wrap(spacing: 8, runSpacing: 4, crossAxisAlignment: WrapCrossAlignment.center, children: [
                  rqStatusPill(context, r.s('status')),
                  Text(ago(r.s('at')), style: TextStyle(color: s.muted, fontSize: 12.5)),
                ]),
              ]),
            ),
          ]),
          const SizedBox(height: 10),
          Text(r.s('store'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 17)),
          Text(r.s('slug'), textDirection: TextDirection.ltr, style: TextStyle(color: s.muted, fontSize: 12.5)),
          const SizedBox(height: 8),
          RqText(rqSay(r)),
          const SizedBox(height: 4),
          Text(dateTime(r.s('at')), style: TextStyle(color: s.muted, fontSize: 12.5)),
        ]),
      ),
      if (pend && r.s('blocked').isNotEmpty) Note(r.s('blocked'), color: s.err, icon: '⛔'),
      if (adminNote.isNotEmpty)
        Note('${r.s('status') == 'rejected' ? 'سبب الرفض: ' : 'ملاحظتك: '}$adminNote${r.s('decidedAt').isNotEmpty ? ' · ${date(r.s('decidedAt'))}' : ''}',
            color: r.s('status') == 'rejected' ? s.err : s.ok, icon: r.s('status') == 'rejected' ? '✕' : '✓'),
      if (r.n('couponAmount') > 0 && r.s('couponApp').isNotEmpty)
        Note('كود خصم صحيح ✅ عشان نزّل الأبلكيشن: ${r.s('couponCode')} قيمته ${money(r.n('couponAmount'))}. الكود ده اتعمله لوحده لما دخل من أبلكيشن Sellybot على ${appPhone(r.s('couponApp'))}${r.s('couponAppAt').isNotEmpty ? ' يوم ${date(r.s('couponAppAt'))}' : ''}، وبيتستخدم مرة واحدة بس لحسابه. الإجمالي في الفاتورة بعد الخصم.',
            color: s.ok, icon: '📱')
      else if (r.n('couponAmount') > 0)
        Note('بعت كوبون خصم ${r.s('couponCode')} قيمته ${money(r.n('couponAmount'))}، والإجمالي في الفاتورة بعد الخصم.', color: s.ok, icon: '🎟️'),
      Expand(title: '🧾 الفاتورة', sub: money(r.n('amount')), open: true, child: _Bill(r)),
      Expand(title: '💳 الدفع${r.s('method').isNotEmpty ? ' · ${r.s('method')}' : ''}', open: true, child: _Pay(r)),
      if (when.isNotEmpty) Expand(title: '📅 لو وافقت', sub: 'مواعيد كل حاجة من النهارده', open: true, child: _Timeline(r, when)),
      if (r.s('calc').isNotEmpty) Expand(title: '📊 حسبناها له إزاي', child: Text(r.s('calc'), style: const TextStyle(height: 1.7))),
      if (hasOld || hasRef || inv != null)
        Expand(
          title: [if (hasOld) '🔒 السعر القديم', if (hasRef || inv != null) '🎁 «دعوة تاجر»'].join(' · '),
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            if (hasOld) _Calc(_oldText(r), color: s.info),
            if (hasRef) _Calc(_refText(r), color: s.ok),
            if (inv != null) _Calc(_invText(r, inv), color: s.brand),
          ]),
        ),
      if (pend && r.mOrNull('now') != null) Expand(title: '📍 المتجر دلوقتي', sub: 'الباقة والواتساب والاستهلاك', open: true, child: _Now(r)),
    ];
  }

  String _oldText(Json r) {
    final left = r.i('oldLeft');
    return '🔒 ${rqBold('مشترك بالسعر القديم:')} ${money(r.n('oldPrice'))} في الشهر · ${left > 0 ? 'فاضله بعد الطلب ده ${rqBold(left == 1 ? 'شهر واحد' : left == 2 ? 'شهرين' : '${fmt(left)} شهور')} بالسعر ده' : '${rqBold('ده آخر شهر بالسعر القديم')}، وبعده سعر الباقة العادي'}';
  }

  String _refText(Json r) {
    final m = r.i('refMonths');
    final st = r.ls('refStores');
    return '🎁 ${rqBold('عليه خصم «دعوة تاجر»:')} −${money(r.n('refAmount'))} من ${m == 1 ? 'دعوة واحدة' : '${fmt(m)} دعوات'}، والإجمالي اللي فوق بعد الخصم. '
        '${st.isNotEmpty ? 'بسبب ${st.length == 1 ? 'تاجر اشترك' : 'تجار اشتركوا'} فعلًا من لينك الدعوة بتاعه: ${st.map((x) => '${rqBold(x.s('name'))} ${rqLtr(x.s('slug'))} (دفع ${date(x.s('paidAt'))})').join('، ')}' : ''}';
  }

  /// this store signed up from another store's link; approving its first paid plan gives that store its pounds off
  String _invText(Json r, Json inv) {
    final pend = r.s('status') == 'pending', k = r.s('kind');
    final head = '🤝 ${rqBold('المتجر ده سجّل من «دعوة تاجر»:')} دعاه ${rqBold(inv.s('name'))} ${rqLtr(inv.s('slug'))}';
    if (inv.s('paidAt').isNotEmpty) return '$head. ودفع أول باقة يوم ${date(inv.s('paidAt'))}، فاللي دعاه خد خصمه خلاص.';
    if (pend && (k == 'plan' || k == 'upgrade')) {
      return '$head. ${rqBold('لو وافقت')} على الطلب ده بمبلغ مدفوع، دي أول باقة ليه، فـ ${inv.s('name')} هياخد ${money(inv.n('egp'))} خصم يتخصم في تجديده الجاي.';
    }
    return '$head. لسه مدفعش أول باقة، فاللي دعاه لسه ماخدش خصم.';
  }
}

/// a dashed note in the card (the web's .rq-calc)
class _Calc extends StatelessWidget {
  final String text;
  final Color color;
  const _Calc(this.text, {required this.color});
  @override
  Widget build(BuildContext context) => Container(
        margin: const EdgeInsets.only(bottom: 8),
        padding: const EdgeInsets.all(12),
        decoration: BoxDecoration(color: color.withValues(alpha: .07), borderRadius: BorderRadius.circular(14), border: Border.all(color: color.withValues(alpha: .35))),
        child: RqText(text, style: const TextStyle(fontSize: 14, height: 1.7)),
      );
}

/// «🧾 الفاتورة»
class _Bill extends StatelessWidget {
  final Json r;
  const _Bill(this.r);
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final lines = rqBill(r);
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      for (final (label, value, kind) in lines) ...[
        if (kind == 2) Divider(height: 14, color: s.line),
        Padding(
          padding: const EdgeInsets.symmetric(vertical: 3),
          child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Expanded(child: Text(label, style: TextStyle(color: kind == 1 ? s.ok : kind == 2 ? s.ink : s.muted, fontWeight: kind == 2 ? FontWeight.w700 : FontWeight.w400))),
            const SizedBox(width: 10),
            Text(value, style: TextStyle(fontWeight: FontWeight.w700, color: kind == 1 ? s.ok : s.ink, fontSize: kind == 2 ? 16.5 : 14.5)),
          ]),
        ),
      ],
    ]);
  }
}

/// «💳 الدفع»: the reference number, the number it came from (or the transaction number), the WhatsApp number, the owner's note
class _Pay extends StatelessWidget {
  final Json r;
  const _Pay(this.r);

  Widget _row(BuildContext context, String label, String value, {bool big = false}) {
    final s = Sb.of(context);
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 2),
      child: Row(children: [
        Text(label, style: TextStyle(color: s.muted)),
        const SizedBox(width: 6),
        Expanded(
          child: Align(
            alignment: AlignmentDirectional.centerStart,
            child: SelectableText(value.isEmpty ? '—' : value, textDirection: TextDirection.ltr, style: TextStyle(fontWeight: FontWeight.w700, fontSize: big ? 18 : 14.5)),
          ),
        ),
        if (value.isNotEmpty) IconButton(tooltip: 'انسخ', visualDensity: VisualDensity.compact, icon: Icon(Icons.copy_rounded, size: 18, color: s.muted), onPressed: () => copyText(context, value)),
      ]),
    );
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final refNo = r.s('refNo'), wa = r.s('waPhone');
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      if (refNo.isNotEmpty) _row(context, '🔖 الرقم المرجعي', refNo, big: true),
      if (refNo.isNotEmpty) rqRefPhoneWarn(context, r),
      _row(context, refNo.isNotEmpty ? 'حوّل من' : 'رقم العملية:', r.s('ref')),
      if (wa.isNotEmpty)
        Padding(
          padding: const EdgeInsets.symmetric(vertical: 2),
          child: Row(children: [
            Text('📱 رقم الواتساب:', style: TextStyle(color: s.muted)),
            const SizedBox(width: 2),
            TextButton(
              onPressed: () => openWhatsApp(context, wa),
              child: Text('+$wa', textDirection: TextDirection.ltr, style: const TextStyle(fontWeight: FontWeight.w700)),
            ),
          ]),
        ),
      if (r.s('note').isNotEmpty) Padding(padding: const EdgeInsets.only(top: 4), child: Text('💬 ${r.s('note')}', style: const TextStyle(height: 1.6))),
      const SizedBox(height: 8),
      // the owner's own WhatsApp (OwnerPhone) comes with the store, not with the request: read it when asked
      BusyButton('كلّم صاحب المتجر على واتساب', ghost: true, icon: Icons.chat_rounded, onPressed: () async {
        final d = await Api.I.sa('store', q: {'id': '${r.i('storeId')}'});
        final phone = d.m('store').s('phone');
        if (!context.mounted) return;
        if (phone.isEmpty) {
          toast(context, 'صاحب المتجر مكتبش رقم واتساب في حسابه.', error: true);
          return;
        }
        await openWhatsApp(context, phone);
      }),
    ]);
  }
}

/// one line of «📅 لو وافقت»: a label, its dates in words, and where it sits between today and the last date
class _Seg {
  final String label, line;
  final Color? color;
  final DateTime? a, b; // null b = a line with no bar
  const _Seg(this.label, this.line, this.color, this.a, this.b);
}

/// «📅 لو وافقت» as a vertical timeline: the plan running now, the new period, the WhatsApp month, the store's rent, the extra messages (rqWhen)
class _Timeline extends StatelessWidget {
  final Json r;
  final List<_Seg> segs;
  const _Timeline(this.r, this.segs);

  static List<_Seg> entries(Json r) {
    final o = r.mOrNull('outcome'), n = r.m('now');
    if (o == null) return const [];
    final now = DateTime.now(), k = r.s('kind');
    bool soon(String iso) => (parseIso(iso) ?? now).isAfter(now.add(const Duration(minutes: 1)));
    final out = <_Seg>[];
    void add(String label, String line, Color? c, String? a, String b) {
      final bb = parseIso(b);
      final aa = parseIso(a) ?? now;
      final bar = bb != null && bb.isAfter(now);
      out.add(_Seg(label, line, c, bar ? (aa.isAfter(now) ? aa : now) : null, bar ? bb : null));
    }

    if (n.s('planEnds').isNotEmpty && !n.b('planExpired') && (k == 'plan' || k == 'upgrade')) {
      add('الحالية${n.s('plan').isNotEmpty ? ' · ${n.s('plan')}' : ''}', 'لحد ${date(n.s('planEnds'))}', null, null, n.s('planEnds'));
    }
    if (o.s('planStarts').isNotEmpty) {
      add('💎 ${r.s('plan')}', '${soon(o.s('planStarts')) ? 'بتبدأ ${date(o.s('planStarts'))}' : 'من النهارده'} لحد ${date(o.s('planEnds'))}', rqType(r).c, o.s('planStarts'), o.s('planEnds'));
    }
    if (o.s('waStarts').isNotEmpty) {
      add(o.b('waInPlan') ? '📱 واتساب (جوه الباقة)' : '📱 واتساب',
          'الواتساب ${o.b('waInPlan') ? 'مع الباقة ' : ''}${soon(o.s('waStarts')) ? 'من ${date(o.s('waStarts'))}' : 'من النهارده'} لحد ${date(o.s('waEnds'))}', const Color(0xFF1FAE55), o.s('waStarts'), o.s('waEnds'));
    }
    if (o.s('shopStarts').isNotEmpty) {
      add('🛍️ المتجر', 'المتجر ${soon(o.s('shopStarts')) ? 'من ${date(o.s('shopStarts'))}' : 'من النهارده'} لحد ${date(o.s('shopEnds'))}', const Color(0xFF7A4E2F), o.s('shopStarts'), o.s('shopEnds'));
    }
    if (o.s('waKeptUntil').isNotEmpty) {
      out.add(_Seg('📱 الواتساب اللي في الباقة الحالية', 'الواتساب اللي كان جوه باقته الحالية بيكمّل لحد ${date(o.s('waKeptUntil'))}، وبعدها باشتراك لوحده', const Color(0xFF1FAE55), null, null));
    }
    if (o.s('topupUntil').isNotEmpty) {
      add('➕ ${r.i('msgs') > 0 ? '${fmt(r.i('msgs'))} رسالة' : 'رصيد'}', 'الرسايل للشهر ده بس، لحد ${date(o.s('topupUntil'))}', const Color(0xFFC0392B), null, o.s('topupUntil'));
    }
    // like the web: nothing still ahead on the calendar, no part at all
    return out.any((x) => x.b != null) ? out : const [];
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final now = DateTime.now();
    final ends = segs.where((x) => x.b != null).map((x) => x.b!).toList();
    final last = ends.isEmpty ? now : ends.reduce((a, b) => a.isAfter(b) ? a : b);
    final span = math.max(1, last.difference(now).inMinutes);

    Widget dot(Color c, {bool hollow = false}) => Container(
          width: 12,
          height: 12,
          decoration: BoxDecoration(color: hollow ? s.card : c, shape: BoxShape.circle, border: Border.all(color: c, width: 2.5)),
        );

    Widget item(Widget d, Widget child) => Stack(clipBehavior: Clip.none, children: [
          PositionedDirectional(start: -23, top: 5, child: d),
          Padding(padding: const EdgeInsets.only(bottom: 14), child: child),
        ]);

    return Container(
      margin: const EdgeInsetsDirectional.only(start: 6, top: 4),
      padding: const EdgeInsetsDirectional.only(start: 16),
      decoration: BoxDecoration(border: BorderDirectional(start: BorderSide(color: s.line, width: 2))),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        item(dot(s.muted, hollow: true), Text('النهارده · ${date(now.toUtc().toIso8601String())}', style: TextStyle(color: s.muted, fontWeight: FontWeight.w600, fontSize: 13))),
        for (final x in segs)
          item(
            dot(x.color ?? s.muted),
            Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              Text(x.label, style: TextStyle(fontWeight: FontWeight.w700, color: x.color ?? s.muted)),
              Text(x.line, style: TextStyle(color: s.ink, fontSize: 13.5, height: 1.5)),
              if (x.a != null && x.b != null) ...[
                const SizedBox(height: 6),
                _bar(context, x, now, span),
              ],
            ]),
          ),
        if (ends.isNotEmpty)
          Stack(clipBehavior: Clip.none, children: [
            PositionedDirectional(start: -23, top: 5, child: dot(s.muted, hollow: true)),
            Text(date(last.toUtc().toIso8601String()), style: TextStyle(color: s.muted, fontWeight: FontWeight.w600, fontSize: 13)),
          ]),
      ]),
    );
  }

  /// where this part sits between today and the last date (the web's horizontal bars, kept small under each line)
  Widget _bar(BuildContext context, _Seg x, DateTime now, int span) {
    final s = Sb.of(context);
    final st = (x.a!.difference(now).inMinutes / span).clamp(0.0, 1.0);
    final w = math.max(.06, x.b!.difference(x.a!).inMinutes / span).clamp(0.0, 1.0 - st);
    return LayoutBuilder(builder: (context, box) {
      return Container(
        height: 8,
        decoration: BoxDecoration(color: s.line, borderRadius: BorderRadius.circular(99)),
        child: Stack(children: [
          PositionedDirectional(
            start: box.maxWidth * st,
            top: 0,
            bottom: 0,
            width: box.maxWidth * w,
            child: Container(decoration: BoxDecoration(color: x.color ?? s.muted, borderRadius: BorderRadius.circular(99))),
          ),
        ]),
      );
    });
  }
}

/// «📍 المتجر دلوقتي»: its plan, the WhatsApp service, this month's use, «دعوة تاجر» (rqNow)
class _Now extends StatelessWidget {
  final Json r;
  const _Now(this.r);
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final n = r.m('now');
    final use = n.n('usagePct');
    final inv = r.mOrNull('invitedBy');
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      Wrap(spacing: 8, runSpacing: 8, children: [
        n.b('trial')
            ? const Pill('🎁 تجربة مجانية')
            : n.s('plan').isNotEmpty
                ? Pill('💎 ${n.s('plan')}${n.b('planExpired') ? ' · خلصت ' : ' · لحد '}${date(n.s('planEnds'))}', color: n.b('planExpired') ? s.err : null)
                : const Pill('من غير باقة'),
        n.b('waOn')
            ? Pill('📱 واتساب لحد ${date(n.s('waUntil'))}', color: s.ok)
            : n.s('waUntil').isNotEmpty
                ? Pill('📱 الواتساب خلص ${date(n.s('waUntil'))}', color: s.err)
                : const Pill('📱 مش مشترك في الواتساب'),
        Pill('📊 ${n.b('pool') ? 'استهلاك الباقة من أولها' : 'استهلاك الشهر'} ${pct(use)} · ${fmt(n.n('messages'))} رسالة', color: use >= 100 ? s.err : use >= 80 ? s.warn : null),
        inv != null ? Pill('🤝 سجّل من دعوة ${inv.s('name')}', color: s.brand) : const Pill('🤝 مش من «دعوة تاجر»'),
      ]),
      const SizedBox(height: 10),
      UsageBar(use),
    ]);
  }
}

/// «✓ وافق»: what approving does, the amount that really came in (filled with the request's), a note for the owner (approveReq)
class _ApproveSheet extends StatefulWidget {
  final Json r;
  const _ApproveSheet({required this.r});
  @override
  State<_ApproveSheet> createState() => _ApproveSheetState();
}

class _ApproveSheetState extends State<_ApproveSheet> {
  late final paid = TextEditingController(text: _plain(widget.r.n('amount')));
  final note = TextEditingController();
  bool busy = false;
  String? err;

  static String _plain(double v) => v == v.roundToDouble() ? v.round().toString() : v.toString();

  @override
  void dispose() {
    paid.dispose();
    note.dispose();
    super.dispose();
  }

  Json get r => widget.r;
  String get kind => r.s('kind');

  String get _title {
    final st = r.s('store'), pl = r.s('plan');
    if (kind == 'wa') return 'تفعيل أرقام واتساب زيادة لـ $st';
    if (kind == 'topup') return 'رصيد إضافي لـ $st';
    if (kind == 'upgrade') return 'ترقية $st لباقة $pl';
    if (kind == 'shop') return 'تفعيل إيجار المتجر لـ $st';
    return 'تفعيل باقة $pl لـ $st';
  }

  String get _button => kind == 'topup' ? '✓ ضيف الرسايل' : kind == 'wa' ? '✓ فعّل الواتساب' : kind == 'shop' ? '✓ فعّل الإيجار' : '✓ فعّل الباقة';

  /// what approving does now (the server worked it out from the store's current plan)
  String get _what {
    final months = r.i('months'), plan = r.s('plan'), ch = r.s('change');
    final units = fmt(r.n('units') / 1e6, 1);
    var w = kind == 'topup'
        ? 'هيتضاف ${r.i('msgs') > 0 ? '${fmt(r.i('msgs'))} رسالة ($units مليون وحدة)' : '$units مليون وحدة'} ${r.m('now').b('pool') ? 'لرصيد باقته لحد آخرها' : 'لرصيد الشهر ده بس'}.'
        : kind == 'upgrade'
            ? 'المتجر هيتنقل لباقة $plan من دلوقتي، ونهاية الاشتراك تفضل زي ما هي (${date(r.s('currentEnds'))}). المبلغ ده فرق السعر عن الأيام الباقية.'
            : kind == 'shop'
                // the web says the plan's sentence here; the store's rent runs from today, or after the month still running (Outcome)
                ? 'إيجار المتجر هيشتغل ${monthsAr(math.max(1, months))} من النهارده، أو بعد ميعاده الحالي لو لسه شغال.'
                : ch == 'downgrade'
                    ? 'باقة $plan أقل من الحالية، فهتبدأ لوحدها يوم ${date(r.s('changeStarts'))} بعد ما ${r.s('currentPlan')} تخلص، لمدة ${monthsAr(months)}.'
                    : ch == 'renew'
                        ? 'الباقة هتتجدد ${monthsAr(months)} بعد ما الاشتراك الحالي يخلص.'
                        : ch == 'upgrade'
                            ? 'الباقة هتشتغل ${monthsAr(months)} من النهارده (طلب قديم بسعر الباقة كامل).'
                            : 'الباقة هتشتغل ${monthsAr(months)} من النهارده.';
    // the numbers themselves: Sellybot makes each one on our WhatsApp server when the owner presses «اربط» (nothing to prepare here)
    const waSelf = ' الرقم بيتعمل على سيرفر الواتساب لوحده أول ما صاحب المتجر يدوس «اربط واتساب المتجر»، وبيمسح الـ QR من لوحته.';
    final k = r.i('waCount');
    final phone = rqLtr('+${r.s('waPhone')}');
    if (kind == 'wa' && r.s('what') == 'wa-add') {
      w = 'هيتضاف ${fmt(k > 0 ? k : 1)} رقم واتساب على خدمته الشغالة من النهارده لحد ميعاد تجديدها، والميعاد مش هيتغيّر.$waSelf';
    } else if (kind == 'wa') {
      w = 'أرقام الواتساب الزيادة هتشتغل ${monthsAr(months)} من النهارده، أو بعد ميعادها الحالي لو لسه شغالة${k > 1 ? '، لـ ${fmt(k)} رقم واتساب' : ''}.';
    } else if (r.b('wa')) {
      w += ' و${rqBold('الواتساب')} (${money(r.n('waAmount'))}) هتشتغل من النهارده لمدة ${monthsAr(math.max(1, months))}.';
    }
    if (r.b('wa')) {
      w += ' رقم الواتساب اللي هيربطه: $phone.$waSelf';
    } else if (r.b('waInPlan') && kind != 'topup') {
      w += ' ${rqBold('الواتساب جوه الباقة دي')}، فبيشتغل معاها من غير طلب لوحده${r.s('waPhone').isNotEmpty ? '. رقم الواتساب اللي هيربطه: $phone.' : '.'}$waSelf';
    }
    final ref = r.s('refNo').isNotEmpty ? ' بنفس الرقم المرجعي ده' : ' (رقم العملية: ${rqLtr(r.s('ref'))})';
    return 'اتأكد إن المبلغ وصلك على ${r.s('method')}$ref. $w';
  }

  Future<void> _go() async {
    final t = paid.text.trim();
    final v = readNumber(t);
    if (t.isNotEmpty && v == null) {
      setState(() => err = 'اكتب المبلغ بالأرقام.');
      return;
    }
    setState(() {
      busy = true;
      err = null;
    });
    try {
      final res = await Api.I.sa('request-approve', body: {'id': r.i('id'), 'paidEgp': v, 'note': note.text.trim()});
      if (mounted) Navigator.pop(context, res);
    } catch (e) {
      if (mounted) {
        setState(() {
          busy = false;
          err = errText(e);
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final when = _Timeline.entries(r);
    return Padding(
      padding: EdgeInsets.only(bottom: MediaQuery.viewInsetsOf(context).bottom),
      child: SingleChildScrollView(
        padding: const EdgeInsets.fromLTRB(20, 4, 20, 20),
        child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Text(_title, style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w700)),
          const SizedBox(height: 12),
          if (r.s('refNo').isNotEmpty)
            Container(
              padding: const EdgeInsets.all(12),
              margin: const EdgeInsets.only(bottom: 10),
              decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(14), border: Border.all(color: s.line)),
              child: Column(children: [
                Row(children: [
                  Expanded(child: Text('🔖 الرقم المرجعي', style: TextStyle(color: s.muted))),
                  SelectableText(r.s('refNo'), textDirection: TextDirection.ltr, style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w700)),
                ]),
                const SizedBox(height: 4),
                Row(children: [
                  Expanded(child: Text('حوّل من', style: TextStyle(color: s.muted))),
                  SelectableText(r.s('ref'), textDirection: TextDirection.ltr, style: const TextStyle(fontWeight: FontWeight.w700)),
                ]),
                rqRefPhoneWarn(context, r),
              ]),
            ),
          RqText(_what, style: TextStyle(color: s.ink, fontSize: 14, height: 1.7)),
          if (r.s('blocked').isNotEmpty) ...[const SizedBox(height: 10), Note(r.s('blocked'), color: s.err, icon: '⛔')],
          const SizedBox(height: 12),
          // the same bill and calendar as on the screen
          Expand(title: '🧾 الفاتورة', sub: money(r.n('amount')), child: _Bill(r)),
          if (when.isNotEmpty) ...[const SizedBox(height: 10), Expand(title: '📅 لو وافقت', child: _Timeline(r, when))],
          const SizedBox(height: 16),
          Field(paid, 'المبلغ اللي وصلك فعلًا (ج.م)', keyboard: const TextInputType.numberWithOptions(decimal: true), dir: TextDirection.ltr),
          const SizedBox(height: 12),
          Field(note, 'ملاحظة لصاحب المتجر (اختياري، بتوصله مع رسالة الترحيب على الواتساب)', hint: 'مثلًا: شكرًا لاشتراكك 🙏', maxLength: 500),
          if (err != null) Padding(padding: const EdgeInsets.only(top: 4), child: Text(err!, style: TextStyle(color: s.err, fontWeight: FontWeight.w600, height: 1.6))),
          const SizedBox(height: 12),
          Row(children: [
            Expanded(
              child: FilledButton(
                onPressed: busy ? null : _go,
                child: busy ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2.4, color: Colors.white)) : Text(_button),
              ),
            ),
            const SizedBox(width: 10),
            TextButton(onPressed: busy ? null : () => Navigator.pop(context), child: Text('إلغاء', style: TextStyle(color: s.muted))),
          ]),
        ]),
      ),
    );
  }
}

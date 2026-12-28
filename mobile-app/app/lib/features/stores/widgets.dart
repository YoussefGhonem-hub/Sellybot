// Pieces the stores screens share, the same as admin.html's helpers: usePct, planPill, grpPill / grpLine, tkPill,
// the request types (RT, rqType, rqTitle) and subLen for «🧾 السجل».
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';

/// a store's share of this month: the free trial counts messages (msgLimit), a plan counts units (the web's usePct)
int usePct(Json s) => s.b('unlimited') ? 0 : s.i('msgLimit') > 0 ? pctOf(s.n('messages'), s.n('msgLimit')) : pctOf(s.n('used'), s.n('limit'));

bool hasPlan(Json s) => s.s('plan').isNotEmpty;

/// the free trial running now: no plan, «المجانية» picked, its days not over (the web's onFree)
bool onFreeTrial(Json s) {
  if (hasPlan(s) || !s.b('trial') || !s.b('trialStarted')) return false;
  final e = DateTime.tryParse(s.s('trialEnds'));
  return e != null && e.isAfter(DateTime.now());
}

/// the web's planPill: «🎁 المجانية · ٥ يوم», «بدون باقة» («حساب أدمن» on an admin account), «الباقة · خلص», «الباقة · ١٢ يوم» (orange from 7 days;
/// no end date = the plan's name only). The «المتاجر» filters follow it (stores_screen _is).
Widget planPill(BuildContext context, Json s) {
  final c = Sb.of(context);
  if (onFreeTrial(s)) return Pill(s.b('trialWaits') ? '🎁 المجانية · مستنية أول ربط' : '🎁 المجانية · ${fmt(daysLeft(s.s('trialEnds')) ?? 0)} يوم', color: c.ok);
  if (!hasPlan(s)) return Pill(s.b('isAdmin') ? 'حساب أدمن' : 'بدون باقة');
  if (s.b('planExpired')) return Pill('${s.s('plan')} · خلص', color: c.err);
  final d = daysLeft(s.s('planEndsAt'));
  if (d == null) return Pill(s.s('plan'), color: c.ok);
  return Pill('${s.s('plan')} · ${fmt(d)} يوم', color: d <= 7 ? c.warn : c.ok);
}

Widget statusPill(BuildContext context, Json s) {
  final c = Sb.of(context);
  if (s.s('status') == 'active') return Pill('شغال', color: c.ok);
  return s.m('paused').isNotEmpty ? Pill('⏸️ واقف مؤقتًا', color: c.warn) : Pill('موقوف', color: c.err);   // «⏸️ إيقاف مؤقت» (Pause.cs)
}

/// a merchant's stores that belong together (ShopBrands.cs): «تبع» the main one, or how many it has
Json? groupParent(Json s, List<Json> all) {
  final p = s.i('parentId');
  if (p == 0) return null;
  for (final x in all) {
    if (x.i('id') == p) return x;
  }
  return null;
}

List<Json> groupKids(Json s, List<Json> all) => all.where((x) => x.i('parentId') != 0 && x.i('parentId') == s.i('id')).toList();

/// «🔗 تبع …» / «🔗 معاه ٢ متاجر تانية» (nothing when the store is alone)
Widget? groupPill(BuildContext context, Json s, List<Json> all) {
  final c = Sb.of(context);
  if (s.i('parentId') != 0) {
    final name = s.s('parentName').isNotEmpty ? s.s('parentName') : (groupParent(s, all)?.s('name') ?? '');
    return Pill('🔗 تبع $name', color: c.info);
  }
  final k = groupKids(s, all).length;
  if (k == 0) return null;
  return Pill('🔗 معاه ${fmt(k)}${k == 1 ? ' متجر تاني' : ' متاجر تانية'}', color: c.info);
}

/// the line under the store's name in its page (the web's grpLine)
String? groupLine(Json s, List<Json> all) {
  if (s.i('parentId') != 0) {
    final m = groupParent(s, all);
    return '🔗 متجر تاني لصاحب «${s.s('parentName')}»${m != null ? ' (${m.s('email')})' : ''}. بيشتغل على تجربة وباقة متجره الأساسي ورصيده، وصاحبه بيدخله من حساب متجره الأساسي.';
  }
  final kids = groupKids(s, all);
  if (kids.isEmpty) return null;
  return '🔗 متاجره التانية: ${kids.map((x) => '${x.s('name')} (${x.s('slug')})').join('، ')}';
}

/// a ticket's state (the web's tkPill)
Widget ticketPill(BuildContext context, String status) {
  final c = Sb.of(context);
  if (status == 'open') return Pill('محتاجة رد', color: c.warn);
  if (status == 'answered') return Pill('اترد عليها', color: c.ok);
  return const Pill('مقفولة');
}

/// a request's state on the store's timeline (the web's RQ)
Widget requestPill(BuildContext context, String status) {
  final c = Sb.of(context);
  switch (status) {
    case 'pending':
      return Pill('محتاج مراجعة', color: c.warn);
    case 'approved':
      return Pill('اتوافق', color: c.ok);
    case 'rejected':
      return Pill('اترفض', color: c.err);
    case 'cancelled':
      return const Pill('اتلغى');
  }
  return Pill(status);
}

class ReqType {
  final String ic, t;
  final Color c;
  const ReqType(this.ic, this.t, this.c);
}

/// what the store asks for, in the admin's words (r.what is kept from when the request was sent)
const reqTypes = <String, ReqType>{
  'new': ReqType('✨', 'اشتراك جديد', Color(0xFF3B7DD8)),
  'renew': ReqType('🔁', 'تجديد الباقة', Color(0xFFE8774A)),
  'upgrade': ReqType('⬆️', 'ترقية لباقة أعلى', Color(0xFF8E5BD8)),
  'downgrade': ReqType('⬇️', 'نزول لباقة أقل', Color(0xFFD48A1C)),
  'wa-new': ReqType('📱', 'إضافة باقة الواتساب', Color(0xFF1FAE55)),
  'wa-renew': ReqType('📱', 'تجديد باقة الواتساب', Color(0xFF1A8A47)),
  'wa-add': ReqType('📱', 'أرقام واتساب زيادة', Color(0xFF1FAE55)),
  'shop-new': ReqType('🛍️', 'إيجار متجر', Color(0xFF7A4E2F)),
  'shop-renew': ReqType('🛍️', 'تجديد إيجار متجر', Color(0xFF7A4E2F)),
  'topup': ReqType('➕', 'رسايل إضافية للشهر', Color(0xFFC0392B)),
};

ReqType reqType(Json r) {
  final k = r.s('kind');
  return reqTypes[r.s('what')] ??
      reqTypes[k == 'topup'
          ? 'topup'
          : k == 'shop'
              ? 'shop-new'
              : k == 'wa'
                  ? 'wa-new'
                  : k == 'upgrade'
                      ? 'upgrade'
                      : 'new']!;
}

String reqTitle(Json r) {
  final t = reqType(r);
  return '${t.ic} ${t.t}${r.b('wa') && r.s('kind') != 'wa' ? ' + 📱 الواتساب' : r.b('waInPlan') ? ' · 📱 الواتساب جوه الباقة' : ''}';
}

/// a payment row: a period, extra quota for one month, or the price difference of an upgrade
String subLen(Json x) {
  switch (x.s('kind')) {
    case 'council':
      return 'شحن «فكّر معانا»';
    case 'topup':
      return 'رصيد إضافي';
    case 'upgrade':
      return 'ترقية (فرق السعر)';
  }
  return x.i('months') == 1 ? 'شهر' : '${fmt(x.i('months'))} شهور';
}

String subIcon(Json x) {
  switch (x.s('kind')) {
    case 'council':
      return '🧠';
    case 'wa':
      return '📱';
    case 'topup':
      return '➕';
    case 'upgrade':
      return '⬆️';
  }
  return '💳';
}

/// "نوفمبر ٢٠٢٦" (the web's toLocaleDateString month long + year)
String monthYear(String? iso) {
  final d = parseIso(iso);
  if (d == null) return '—';
  return arDigits('${months[d.month - 1]} ${d.year}');
}

/// "2026-11" (UsageMonthly.Month) -> "نوفمبر ٢٠٢٦"
String ymName(String ym) {
  final p = ym.split('-');
  final m = p.length > 1 ? int.tryParse(p[1]) ?? 0 : 0;
  return m >= 1 && m <= 12 ? arDigits('${months[m - 1]} ${p[0]}') : ym;
}

/// an English bit (a slug, a phone, a reference) inside an Arabic sentence, kept in one piece left to right
String ltr(String t) => '\u2066$t\u2069';

/// a whole number without ".0" (for a field's first value)
String plainNum(double v) => v == v.roundToDouble() ? v.round().toString() : v.toString();

/// the web's .calc box: a soft block of "label …… value" rows
class CalcBox extends StatelessWidget {
  final List<Widget> rows;
  const CalcBox(this.rows, {super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
      decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(14), border: Border.all(color: s.line)),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: rows),
    );
  }
}

/// an English bit (slug, email, phone, URL) inside Arabic text, kept left to right
class Ltr extends StatelessWidget {
  final String text;
  final TextStyle? style;
  final TextAlign? align;
  const Ltr(this.text, {super.key, this.style, this.align});
  @override
  Widget build(BuildContext context) => Text(text, textDirection: TextDirection.ltr, textAlign: align, style: style);
}

/// a small outlined button for a row of actions (the web's .btn.ghost.sm); red when [danger]
class SmallAction extends StatelessWidget {
  final String label;
  final VoidCallback? onPressed;
  final bool danger, busy;
  const SmallAction(this.label, {super.key, required this.onPressed, this.danger = false, this.busy = false});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return OutlinedButton(
      onPressed: busy ? null : onPressed,
      style: OutlinedButton.styleFrom(
        minimumSize: const Size(0, 38),
        padding: const EdgeInsets.symmetric(horizontal: 12),
        foregroundColor: danger ? s.err : s.ink,
        side: BorderSide(color: danger ? s.err.withValues(alpha: .45) : s.line),
        textStyle: const TextStyle(fontFamily: 'Plex', fontWeight: FontWeight.w600, fontSize: 13.5),
      ),
      child: busy ? SizedBox(width: 18, height: 18, child: CircularProgressIndicator(strokeWidth: 2.2, color: s.brand)) : Text(label),
    );
  }
}

/// SmallAction that runs something on the server: a spinner while it runs, the server's message as a toast if it fails
class SmallBusy extends StatefulWidget {
  final String label;
  final Future<void> Function() onPressed;
  final bool danger;
  const SmallBusy(this.label, {super.key, required this.onPressed, this.danger = false});
  @override
  State<SmallBusy> createState() => _SmallBusyState();
}

class _SmallBusyState extends State<SmallBusy> {
  bool busy = false;
  Future<void> run() async {
    setState(() => busy = true);
    try {
      await widget.onPressed();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  @override
  Widget build(BuildContext context) => SmallAction(widget.label, onPressed: run, danger: widget.danger, busy: busy);
}

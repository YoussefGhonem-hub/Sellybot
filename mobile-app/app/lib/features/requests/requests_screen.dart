// Phase 2: «طلبات الاشتراك», the list (admin.html's data-page="reqs": loadReqs, renderReqs, the RG chips, rqCard's head).
//   GET superadmin.ashx?action=requests&status=pending|approved|rejected|all&f=<group>&page=[&q=الرقم المرجعي أو اسم المتجر]; a search
//   looks in every status. 10 a page from the server (the user's rule for admin lists, 2026-12-13); counts = how many of each group.
// Above the requests: the rented stores waiting for review (../shops/review_box.dart, moved here 2026-12-01 like the web).
// It sits inside the «الطلبات» tab (inbox_screen.dart), so no app bar of its own. One request opens full screen (request_screen.dart).
// The request types (RT), their groups (RG), the status pills (RQ) and the sentences live here, for both screens.
import 'dart:async';

import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../merchant/money/common.dart' show nearPhone;
import '../../ui/kit.dart';
import '../shops/review_box.dart';
import '../wa/widgets.dart' show PageNav;

// ---------- what a request is, in the admin's words (admin.html's RT / RG / RQ / rqType / rqTitle / rqSay / rqBill) ----------
/// «🎁 كود هدية الأبلكيشن» (AppGift.cs): "ios 1.1.1" → «آيفون · نسخة 1.1.1»
String appPhone(String info) {
  final p = info.split(' ');
  final os = p[0] == 'ios' ? 'آيفون' : p[0] == 'android' ? 'أندرويد' : 'الموبايل';
  return p.length > 1 && p[1].isNotEmpty ? '$os · نسخة ${p[1]}' : os;
}

class RqType {
  final String ic, t;
  final Color c;
  const RqType(this.ic, this.t, this.c);
}

const rqTypes = <String, RqType>{
  'new': RqType('✨', 'اشتراك جديد', Color(0xFF3B7DD8)),
  'renew': RqType('🔁', 'تجديد الباقة', Color(0xFFE8774A)),
  'upgrade': RqType('⬆️', 'ترقية لباقة أعلى', Color(0xFF8E5BD8)),
  'downgrade': RqType('⬇️', 'نزول لباقة أقل', Color(0xFFD48A1C)),
  'wa-new': RqType('📱', 'إضافة باقة الواتساب', Color(0xFF1FAE55)),
  'wa-renew': RqType('📱', 'تجديد باقة الواتساب', Color(0xFF1A8A47)),
  'wa-add': RqType('📱', 'أرقام واتساب زيادة', Color(0xFF1FAE55)),
  'shop-new': RqType('🛍️', 'إيجار متجر', Color(0xFF7A4E2F)),
  'shop-renew': RqType('🛍️', 'تجديد إيجار متجر', Color(0xFF7A4E2F)),
  'topup': RqType('➕', 'رسايل إضافية للشهر', Color(0xFFC0392B)),
};

/// r.what is kept from when the request was sent; older ones are worked out from kind
RqType rqType(Json r) {
  final k = r.s('kind');
  return rqTypes[r.s('what')] ?? rqTypes[k == 'topup' ? 'topup' : k == 'shop' ? 'shop-new' : k == 'wa' ? 'wa-new' : k == 'upgrade' ? 'upgrade' : 'new']!;
}

String rqTitle(Json r) {
  final t = rqType(r);
  return '${t.ic} ${t.t}${r.b('wa') && r.s('kind') != 'wa' ? ' + 📱 باقة الواتساب' : r.b('waInPlan') ? ' · 📱 الواتساب جوه الباقة' : ''}';
}

/// the chips above the list: the groups the admin thinks in, with how many of each (the server picks them: SuperAdmin.RqIn)
class RqGroup {
  final String k, t, ic;
  final Color c;
  const RqGroup(this.k, this.t, this.ic, this.c);
}

const rqGroups = <RqGroup>[
  RqGroup('all', 'الكل', '📥', Color(0xFF8A6A55)),
  RqGroup('renew', 'تجديد', '🔁', Color(0xFFE8774A)),
  RqGroup('new', 'اشتراك جديد', '✨', Color(0xFF3B7DD8)),
  RqGroup('wa', 'واتساب', '📱', Color(0xFF1FAE55)),
  RqGroup('shop', 'إيجار متجر', '🛍️', Color(0xFF7A4E2F)),
  RqGroup('topup', 'رسايل إضافية', '➕', Color(0xFFC0392B)),
  RqGroup('change', 'ترقية ونزول', '↕️', Color(0xFF8E5BD8)),
];

/// the request's state like the web's RQ pills
Widget rqStatusPill(BuildContext context, String status) {
  final s = Sb.of(context);
  switch (status) {
    case 'pending':
      return Pill('محتاج مراجعة', color: s.warn);
    case 'approved':
      return Pill('اتوافق', color: s.ok);
    case 'rejected':
      return Pill('اترفض', color: s.err);
    default:
      return const Pill('اتلغى');
  }
}

/// bold marks inside a sentence (the web's <b>): text between two of these is bold
const rqB = '\u0002';
String rqBold(String x) => '$rqB$x$rqB';

/// a mobile number typed as «الرقم المرجعي» (2026-11-30: requests came with our own transfer number in it, nothing paid). New
/// requests are refused (Billing.RefPhoneWhy); this marks the ones sent before, like admin.html's refPhoneWarn. null = fine.
String? rqRefPhone(Json r) {
  final d = r.s('refNo');
  final ours = nearPhone(d, '01229391155');
  if (!ours && !RegExp(r'^01[0125]\d{8}$').hasMatch(d)) return null;
  return '⚠️ ده رقم موبايل مش رقم مرجعي${ours ? ' (ده رقم التحويل بتاعنا)' : ''}، يعني غالبًا مفيش تحويل. اتأكد قبل ما تفعّل.';
}

Widget rqRefPhoneWarn(BuildContext context, Json r) {
  final w = rqRefPhone(r);
  if (w == null) return const SizedBox.shrink();
  return Padding(padding: const EdgeInsets.only(top: 4), child: Text(w, style: TextStyle(color: Sb.of(context).err, fontWeight: FontWeight.w600, fontSize: 13, height: 1.5)));
}

/// a phone number or a reference kept left to right inside an Arabic sentence
String rqLtr(String x) => '${String.fromCharCode(0x2066)}$x${String.fromCharCode(0x2069)}';

/// a sentence with rqB marks, as rich text
class RqText extends StatelessWidget {
  final String text;
  final TextStyle? style;
  const RqText(this.text, {super.key, this.style});
  @override
  Widget build(BuildContext context) {
    final parts = text.split(rqB);
    final base = style ?? const TextStyle(fontSize: 14.5, height: 1.65);
    return Text.rich(TextSpan(style: base, children: [
      for (var i = 0; i < parts.length; i++)
        if (parts[i].isNotEmpty) TextSpan(text: parts[i], style: i.isOdd ? const TextStyle(fontWeight: FontWeight.w700) : null),
    ]));
  }
}

/// one sentence: what the store wants (rqSay)
String rqSay(Json r) {
  final n = r.m('now');
  final s = '${rqBold(r.s('store'))} ';
  final pl = rqBold(r.s('plan'));
  final months = monthsAr(r.i('months'));
  final wa = r.b('wa') && r.s('kind') != 'wa' ? '، ومعاها ${rqBold('باقة الواتساب')} شهر' : r.b('waInPlan') ? ' (الواتساب جوه الباقة)' : '';
  final waN = r.i('waCount') > 1 ? '، لـ ${rqBold('${fmt(r.i('waCount'))} رقم واتساب')}' : '';
  final cur = r.s('currentPlan');
  switch (r.s('what')) {
    case 'renew':
      return '$sعايز يجدد باقة $pl $months كمان$wa.';
    case 'upgrade':
      return '$sعايز يرقّي ${cur.isNotEmpty ? 'من $cur ' : ''}لباقة $pl من دلوقتي، ويدفع فرق السعر للأيام الباقية$wa.';
    case 'downgrade':
      return '$sعايز ينزل لباقة $pl بعد ما باقته الحالية تخلص$wa.';
    case 'wa-new':
      return '$s${r.s('plan').isNotEmpty ? 'عنده باقة $pl وعايز يضيف عليها ${rqBold('باقة الواتساب')}' : 'عايز ${rqBold('باقة الواتساب')} لوحدها، من غير باقة'}$waN.';
    case 'shop-new':
      return '$sعايز يفعّل ${rqBold('إيجار متجره')} على SellyStore لمدة شهر.';
    case 'shop-renew':
      return '$sعايز يجدد ${rqBold('إيجار متجره')} شهر كمان.';
    case 'wa-renew':
      return '$sعايز يجدد ${rqBold('باقة الواتساب')} شهر كمان$waN.';
    case 'wa-add':
      return '$sعايز يضيف ${rqBold('${fmt(r.i('waCount') > 0 ? r.i('waCount') : 1)} رقم واتساب')} على خدمته الشغالة، لحد ميعاد تجديدها (${r.s('calc')}).';
    case 'topup':
      return '$sرسايل ${n.b('pool') ? 'الباقة' : 'الشهر'} ${n.n('usagePct') >= 100 ? 'خلصت عنده' : 'قربت تخلص عنده'}، وعايز ${r.i('msgs') > 0 ? rqBold('${fmt(r.i('msgs'))} رسالة') : 'رصيد'} زيادة يكمّل بيهم ${n.b('pool') ? 'باقته' : 'الشهر'}.';
    default:
      return '$s${cur.isNotEmpty ? '' : 'مشترك جديد، '}عايز باقة $pl لمدة $months$wa.';
  }
}

/// one line of the bill: 0 = plain, 1 = a discount (green), 2 = the total
typedef RqLine = (String label, String value, int kind);

/// the bill: the plan's share, the discount, «دعوة تاجر», the WhatsApp month, the total (rqBill)
List<RqLine> rqBill(Json r) {
  final out = <RqLine>[];
  final kind = r.s('kind');
  if (kind == 'shop') {
    out.add(('🛍️ إيجار المتجر · ${monthsAr(r.i('months'))}', money(r.n('amount')), 0));
  } else if (kind == 'wa') {
    final k = r.i('waCount');
    out.add((r.s('what') == 'wa-add' ? '📱 ${fmt(k > 0 ? k : 1)} رقم زيادة · لحد التجديد' : '📱 باقة الواتساب · شهر${k > 1 ? ' · ${fmt(k)} رقم' : ''}', money(r.n('amount')), 0));
  } else if (kind == 'topup') {
    out.add(('➕ ${r.i('msgs') > 0 ? '${fmt(r.i('msgs'))} رسالة' : '${fmt(r.n('units') / 1e6, 1)} مليون وحدة'}', money(r.n('amount')), 0));
  } else {
    out.add(('💎 ${r.s('plan')}${kind == 'upgrade' ? ' · فرق السعر' : ' · ${monthsAr(r.i('months'))}'}', money(r.n('price') - r.n('waAmount')), 0));
    final other = r.n('discount') - r.n('refAmount') - r.n('couponAmount'); // «دعوة تاجر» and the coupon are shown on their own lines
    if (other > 0) out.add(('🏷️ خصم', '− ${money(other)}', 1));
    if (r.n('refAmount') > 0) out.add(('🎁 خصم دعوة تاجر · ${monthsAr(r.i('refMonths'))}', '− ${money(r.n('refAmount'))}', 1));
    if (r.n('couponAmount') > 0) out.add(('${r.s('couponApp').isNotEmpty ? '🎁 كود هدية الأبلكيشن' : '🎟️ كوبون'} ${r.s('couponCode')}', '− ${money(r.n('couponAmount'))}', 1));
    if (r.b('wa')) {
      out.add(('📱 باقة الواتساب · شهر', money(r.n('waAmount')), 0));
    } else if (r.b('waInPlan')) {
      out.add(('📱 الواتساب', 'جوه الباقة', 0));
    }
  }
  out.add(('الإجمالي', money(r.n('amount')), 2));
  return out;
}

/// the type's emoji in a soft circle of its colour (+ 📱 when the WhatsApp service comes with it)
class RqIcon extends StatelessWidget {
  final Json r;
  final double size;
  const RqIcon(this.r, {super.key, this.size = 42});
  @override
  Widget build(BuildContext context) {
    final t = rqType(r);
    return SizedBox(
      width: size + 6,
      height: size + 6,
      child: Stack(children: [
        Container(
          width: size,
          height: size,
          alignment: Alignment.center,
          decoration: BoxDecoration(color: t.c.withValues(alpha: .14), shape: BoxShape.circle, border: Border.all(color: t.c.withValues(alpha: .35))),
          child: Text(t.ic, style: TextStyle(fontSize: size * .45)),
        ),
        if (r.b('wa') && r.s('kind') != 'wa') PositionedDirectional(end: 0, bottom: 0, child: Text('📱', style: TextStyle(fontSize: size * .32))),
      ]),
    );
  }
}

// ---------- the list ----------
const _statuses = ['pending', 'approved', 'rejected', 'all'];
const _statusLabel = {'pending': 'محتاجة مراجعة', 'approved': 'اتوافق عليها', 'rejected': 'اترفضت', 'all': 'الكل'};

class RequestsScreen extends StatefulWidget {
  const RequestsScreen({super.key});
  @override
  State<RequestsScreen> createState() => _RequestsScreenState();
}

class _RequestsScreenState extends State<RequestsScreen> with AutomaticKeepAliveClientMixin {
  String st = 'pending', q = '', group = 'all';
  int page = 1;
  List<Json>? list;
  Json? data;
  Object? error;
  bool loading = false;
  int seq = 0, searchGen = 0, reviewGen = 0;
  StreamSubscription<Json>? sub;
  final scroll = ScrollController();

  @override
  bool get wantKeepAlive => true;

  @override
  void initState() {
    super.initState();
    load();
    // a new request arrives live: the list follows
    sub = Live.I.events.stream.listen((e) {
      if (e.s('type') == 'request') load();
    });
  }

  @override
  void dispose() {
    sub?.cancel();
    scroll.dispose();
    super.dispose();
  }

  /// [fresh]: the filter or the search changed, so the old list goes away while the new one loads; [top]: a new page goes back up
  Future<void> load({bool fresh = false, bool top = false}) async {
    final my = ++seq;
    setState(() {
      loading = true;
      if (fresh) list = null;
    });
    try {
      final d = await Api.I.sa('requests', q: {'status': st, 'f': group, 'page': '$page', if (q.isNotEmpty) 'q': q});
      if (!mounted || my != seq) return; // typed more, or changed the filter, while this was loading
      setState(() {
        data = d;
        list = d.ls('requests');
        page = d.i('page', 1);
        error = null;
        loading = false;
      });
      if (top && scroll.hasClients) scroll.animateTo(0, duration: const Duration(milliseconds: 250), curve: Curves.easeOut);
      reviewGen++;   // the rented stores waiting for review load again with the list
      if (d.i('pending') != Badges.I.value.i('requests')) Badges.I.refresh();
    } catch (e) {
      if (!mounted || my != seq) return;
      setState(() {
        error = e;
        loading = false;
      });
      if (list != null) toast(context, errText(e), error: true);
    }
  }

  RqGroup _g(String k) => rqGroups.firstWhere((x) => x.k == k, orElse: () => rqGroups.first);

  Future<void> _open(Json r) async {
    await context.push('/requests/${r.i('id')}');
    if (mounted) load();
  }

  @override
  Widget build(BuildContext context) {
    super.build(context);
    final g = _g(group);
    final counts = data?.m('counts');
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      Padding(
        padding: const EdgeInsets.fromLTRB(16, 12, 16, 8),
        child: SearchBox(
          key: ValueKey(searchGen),
          hint: '🔎 دوّر بالرقم المرجعي أو اسم المتجر',
          onChanged: (v) {
            if (v == q) return;
            q = v;
            page = 1;
            load(fresh: true);
          },
        ),
      ),
      // a search looks in every status, so no status is picked while it's on
      Chips<String>(
        values: _statuses,
        selected: q.isEmpty ? st : '',
        label: (v) => _statusLabel[v]!,
        onSelect: (v) {
          st = v;
          page = 1;
          if (q.isNotEmpty) {
            q = '';
            searchGen++;
          }
          load(fresh: true);
        },
      ),
      const SizedBox(height: 4),
      if (counts != null)
        Chips<String>(
          values: [for (final x in rqGroups) x.k],
          selected: g.k,
          label: (k) => '${_g(k).ic} ${_g(k).t}',
          count: (k) => counts.i(k),
          onSelect: (k) {
            if (k == group) return;
            group = k;
            page = 1;
            load(top: true);
          },
        ),
      SizedBox(height: 3, child: loading && list != null ? const LinearProgressIndicator(minHeight: 2) : null),
      Expanded(child: _body(context, list ?? const <Json>[])),
    ]);
  }

  Widget _body(BuildContext context, List<Json> shown) {
    final d = data;
    if (list == null || d == null) {
      if (error != null && !loading) return ErrorState(message: errText(error!), onRetry: load);
      return const Center(child: Padding(padding: EdgeInsets.all(40), child: CircularProgressIndicator()));
    }
    // (2026-12-01) the rented stores waiting for review sit here, above the requests: in «محتاجة مراجعة», not while searching,
    // and under «الكل» or «إيجار متجر» (admin.html #rqShops)
    final shops = st == 'pending' && q.isEmpty && (group == 'all' || group == 'shop');
    final kids = <Widget>[
      if (shops) ShopReviewBox(gen: reviewGen),
      if (shown.isEmpty)
        CardBox(
          child: EmptyState(
            q.isNotEmpty
                ? 'مفيش طلب بالرقم أو الاسم ده'
                : group != 'all'
                    ? 'مفيش طلبات من النوع ده هنا'
                    : st == 'pending'
                        ? 'مفيش طلبات اشتراك مستنية مراجعة 🎉'
                        : 'مفيش طلبات',
            icon: q.isNotEmpty ? '🔎' : '📥',
          ),
        ),
      for (final r in shown) _card(context, r),
      PageNav(
        page: d.i('page', 1),
        pages: d.i('pages', 1),
        total: d.i('total'),
        say: (k) => '${fmt(k)} طلب',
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

  Widget _card(BuildContext context, Json r) {
    final s = Sb.of(context);
    final pend = r.s('status') == 'pending';
    final blocked = r.s('blocked');
    return CardBox(
      onTap: () => _open(r),
      color: pend ? null : s.soft,
      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        RqIcon(r),
        const SizedBox(width: 10),
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(rqTitle(r), maxLines: 2, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
            const SizedBox(height: 4),
            Wrap(spacing: 8, runSpacing: 4, crossAxisAlignment: WrapCrossAlignment.center, children: [
              rqStatusPill(context, r.s('status')),
              Text(ago(r.s('at')), style: TextStyle(color: s.muted, fontSize: 12.5)),
            ]),
            const SizedBox(height: 6),
            Text(r.s('store'), maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w600)),
            Text(r.s('slug'), textDirection: TextDirection.ltr, maxLines: 1, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 12.5)),
            if (r.s('refNo').isNotEmpty) Text('🔖 ${rqLtr(r.s('refNo'))}', style: TextStyle(color: s.muted, fontSize: 12.5)),
            if (pend) rqRefPhoneWarn(context, r),
            if (pend && blocked.isNotEmpty) ...[
              const SizedBox(height: 4),
              Text('⚠️ $blocked', maxLines: 2, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.err, fontSize: 12.5)),
            ],
          ]),
        ),
        const SizedBox(width: 8),
        Column(crossAxisAlignment: CrossAxisAlignment.end, children: [
          Text(money(r.n('amount')), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
          const SizedBox(height: 18),
          Icon(Icons.chevron_left_rounded, color: s.muted),
        ]),
      ]),
    );
  }
}

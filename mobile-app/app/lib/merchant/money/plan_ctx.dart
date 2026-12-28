// «باقتي»'s data and the dashboard's sums, ported one to one so the app shows the same numbers as the web:
//   me (auth.ashx?action=me), GET plans.ashx (the plans, the payment details, the units), GET plans.ashx?mine=1 (requests,
//   subscriptions, methods, changes, topupNeed, priceLock, oldOffer, referral), and «متجري»'s rent (shop.ashx?a=state → service)
//   when «متجري» is open to the store.
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import 'common.dart';

/// what one reply counts on the store's data: «رسالة واحدة» / «رسالتين» / «7 رسايل» (the web's perReply). A plan's number is always its
/// small-data one (the user, 2026-12-28: «رقم 3000 دا مهم يظهر»); on bigger data one reply counts more of it (Billing.Weight)
String perReply(num n) {
  final r = n.round();
  return r <= 1 ? 'رسالة واحدة' : r == 2 ? 'رسالتين' : r <= 10 ? '${fmt(r)} رسايل' : '${fmt(r)} رسالة';
}

/// what the replies took of the balance (usage.msgUsed; the replies themselves from an older server)
int msgUsedOf(Json u) => u.has('msgUsed') ? u.i('msgUsed') : u.i('messages');

/// the web's weightNote: why the balance goes down faster than the replies
String weightNote(Json u) => 'داتا مساعدك ${u.s('dataSize') == 'medium' ? 'متوسطة' : 'كبيرة'}، فكل رد بيتحسب ${perReply(u.n('weight'))} (المساعد رد ${fmt(u.i('messages'))} رد). صغّر داتا مساعدك لحد 40 ألف حرف من «علّم مساعدك»، وكل رد يتحسب رسالة واحدة.';

class PlanCtx {
  final Json me, pd, mine;
  final Json? shop;
  PlanCtx(this.me, this.pd, this.mine, this.shop);

  Json get plan => me.m('plan');
  bool get hasPlan => plan.s('name').isNotEmpty;

  /// a plan running now (not the trial, not an ended one): WhatsApp numbers are only sold on top of it (the server refuses the rest, need_plan)
  bool get planOn => (hasPlan && !plan.b('expired')) || waSvc().b('always');
  Json get usage => me.m('usage');
  List<Json> get plans => pd.ls('plans');
  Json get units => pd.m('units');
  List<String> get methods => mine.ss('methods');
  Json? get topupNeed => mine.mOrNull('topupNeed');
  Json? get referral => mine.mOrNull('referral');
  Json? get priceLock => mine.mOrNull('priceLock');
  Json? get oldOffer => pd.mOrNull('oldOffer');
  List<Json> get requests => mine.ls('requests');
  List<Json> get subs => mine.ls('subscriptions');

  /// «متجري»'s rent (ShopRent.Json); null when «متجري» isn't open to this store
  Json? get shopSvc => shop?.mOrNull('service');

  /// «عرض الشهرين»: the once-only plans this merchant already asked for or got (me.onceUsed)
  Set<int> get onceUsed => {for (final v in (me['onceUsed'] is List ? me['onceUsed'] as List : const [])) if (v is num) v.toInt()};

  /// plan [p] is once-only and this merchant already had it: it can't be asked for again (nor renewed)
  bool onceTaken(Json p) => p.b('once') && onceUsed.contains(p.i('id'));

  /// the store's running plan is once-only: never offer to renew it
  bool get curOnce {
    final p = planById(plan.i('id'));
    return p != null ? p.b('once') : onceUsed.contains(plan.i('id'));
  }

  Json? planById(int id) {
    for (final p in plans) {
      if (p.i('id') == id) return p;
    }
    return null;
  }

  /// what picking plan [id] means for this store right now: new / renew / upgrade / downgrade, with the numbers
  Json? changeOf(int id) {
    for (final c in mine.ls('changes')) {
      if (c.i('planId') == id) return c;
    }
    return null;
  }

  /// «السعر القديم»: this store still pays its old price for plan [id]
  ({double price, double regular, int left})? oldPriceOf(int id) {
    final ch = changeOf(id);
    return ch != null && ch.i('oldLeft') > 0 && ch.n('regular') > ch.n('newPrice') ? (price: ch.n('newPrice'), regular: ch.n('regular'), left: ch.i('oldLeft')) : null;
  }

  /// N months of a plan for this store: its old price for the months it still has, the plan's price for the rest
  double storeTotal(Json q, int id) {
    final o = oldPriceOf(id);
    if (o == null) return q.n('total');
    final m = q.i('months');
    final k = m < o.left ? m : o.left;
    final v = ((o.price * k + o.regular * (m - k)) * (1 - q.n('pct') / 100)).round().toDouble();
    return v < 0 ? 0 : v;
  }

  /// «دعوة تاجر»: how many earned invites [plan]'s price takes, r.egp pounds each, as many as the price holds (Referral.Take on the server)
  int refTake(double total, Json? plan) {
    final r = referral;
    if (r == null || r.n('egp') <= 0 || r.i('available') <= 0 || total <= 0 || (plan != null && plan.b('noDiscounts'))) return 0;
    final fit = (total / r.n('egp')).floor();
    return fit < r.i('available') ? fit : r.i('available');
  }

  /// «دعوة تاجر»: the pounds those invites take off
  double refOff(double total, Json? plan) => refTake(total, plan) * (referral?.n('egp') ?? 0).toDouble();

  /// THIS store's data size, on the server's steps (Billing.UnitsPerMsg): small / medium / large
  String dataSize() {
    final ch = me.m('knowledge').n('chars');
    return ch <= 40000 ? 'small' : ch <= 150000 ? 'medium' : 'large';
  }

  /// a plan's messages = its card's number for small data, for every store (the web's planMsgs); bigger data counts more per reply (msgsSub)
  int planMsgs(Json x) {
    final n = x.m('messages').i('small');
    return x.b('pool') && !poolPlan(x) ? (n * 30 / (x.i('durationDays') > 0 ? x.i('durationDays') : 30)).round() : n;
  }

  /// «عرض الشهرين» (plan.pool, me.usage.pool; 2026-12-16): its messages are one balance for the plan's whole period, from the day it
  /// started. A store that took it before that day still has its balance a month (no usage.pool): its own card says a month's number
  bool get pool => usage.b('pool');
  bool poolPlan(Json x) => x.b('pool') && !(hasPlan && plan.i('id') == x.i('id') && !plan.b('expired') && !pool);
  /// under a plan's messages: the store's data size, and what one reply counts on it (the web's msgsSub)
  /// the ratio of the units one reply takes (plans.ashx units, as Billing.Weight), never of the cards' rounded numbers
  double get weight {
    final sz = dataSize();
    return sz == 'small' || units.n(sz) <= 0 || units.n('small') <= 0 ? 1 : units.n(sz) / units.n('small');
  }

  String msgsSub(Json x) => weight <= 1.05 ? 'لداتا متجرك (صغيرة)' : 'داتا متجرك ${dataSize() == 'medium' ? 'متوسطة' : 'كبيرة'}، فكل رد بيتحسب ${perReply(weight)}';

  String msgsPer(Json x) => poolPlan(x) ? 'رسالة رصيد واحد ${x.i('durationDays') == 60 ? 'لشهرين' : 'لـ ${planDur(x.i('durationDays'))}'}' : 'رسالة في الشهر';

  /// its one balance is used up: any plan starts now, whole
  bool get poolOut => pool && usage.n('pct') >= 100 && hasPlan && !plan.b('expired');

  /// the plans above this store's (each with what it costs now)
  List<Json> upgrades() => plans.where((x) {
        final ch = changeOf(x.i('id'));
        return ch != null && ch.s('kind') == 'upgrade' && ch['blocked'] == null && !onceTaken(x);
      }).toList();

  Json? pendingReq() {
    for (final r in requests) {
      if (r.s('status') == 'pending') return r;
    }
    return null;
  }

  Json? subOf(Json r) {
    final id = r.i('subscriptionId');
    if (id == 0) return null;
    for (final s in subs) {
      if (s.i('id') == id) return s;
    }
    return null;
  }

  /// me.waService, with coming = a request waiting for a plan that includes WhatsApp
  Json waSvc() {
    final s = Map<String, dynamic>.of(me.m('waService'));
    s['coming'] = !s.b('on') && !s.b('always') && me.s('waComing').isNotEmpty ? me.s('waComing') : '';
    return s;
  }


  /// on top of the page: the pending request, or the last answer (14 days, until «تمام» = [okId])
  Json? liveReq(String okId) {
    final p = pendingReq();
    if (p != null) return p;
    final done = requests.where((x) => x.s('status') == 'approved' || x.s('status') == 'rejected').toList()
      ..sort((a, b) => _at(b).compareTo(_at(a)));
    if (done.isEmpty) return null;
    final r = done.first;
    if (DateTime.now().difference(_at(r)).inMilliseconds > 14 * 86400000 || okId == r.s('id')) return null;
    return r;
  }

  static DateTime _at(Json r) => parseIso(r.s('decidedAt').isNotEmpty ? r.s('decidedAt') : r.s('at')) ?? DateTime(2000);

  /// what n more WhatsApp numbers cost, the same sum as the server (WaLines.Quote): each at the same price a month; add = some are
  /// paid for already, only the days left until their renewal date
  ({int n, double unit, int days, int total, bool add, double amount}) waQuote(int n, bool add) {
    final sv = waSvc();
    final unit = sv.n('multi') > 0 ? sv.n('multi') : 80.0;
    final a = add && sv.b('paidOn');
    final total = (sv.b('inPlan') ? 1 : 0) + (a ? (sv.i('count') > 0 ? sv.i('count') : 1) : 0) + n;
    final svDays = sv.i('days') > 0 ? sv.i('days') : 30;
    if (a) {
      final until = parseIso(sv.s('paidUntil'));
      var days = until == null ? 1 : (until.difference(DateTime.now()).inMilliseconds / 86400000).ceil();
      if (days < 1) days = 1;
      return (n: n, unit: unit, days: days, total: total, add: true, amount: (n * unit * days / svDays).ceilToDouble());
    }
    return (n: n, unit: unit, days: svDays, total: total, add: false, amount: n * unit);
  }
}

// ---------- extra messages (Billing.TopupNeed) ----------
/// rounded up to 5 EGP, at least 10 (Billing.TopupPrice)
double tpPrice(Json nd, int n) {
  final v = (nd.n('pricePerMsg') * n / 5).ceil() * 5.0;
  return v < 10 ? 10 : v;
}

/// how far n more messages carry the store at its pace
String tpCover(Json nd, int n, {bool pool = false}) {
  if (nd.n('rate') <= 0) return 'على أد استهلاكك دلوقتي';
  final d = DateTime.now().add(Duration(milliseconds: ((nd.n('left') + n) / nd.n('rate') * 86400000).round()));
  final until = parseIso(nd.s('until'));
  return until != null && !d.isBefore(until) ? (pool ? '✅ يكفيك لآخر الباقة' : '✅ يكفيك لآخر الشهر') : 'يكفيك لحد ${dayMonth(d.toIso8601String())}';
}

// ---------- a request's type and state ----------
class ReqKind {
  final String icon, name;
  final Color color;
  const ReqKind(this.icon, this.color, this.name);
}

const reqKinds = <String, ReqKind>{
  'new': ReqKind('💎', Color(0xFFE8774A), 'باقة جديدة'),
  'renew': ReqKind('🔁', Color(0xFF3B82F6), 'تجديد الباقة'),
  'upgrade': ReqKind('⬆️', Color(0xFF7C5CFF), 'ترقية'),
  'downgrade': ReqKind('⬇️', Color(0xFF64748B), 'نزول لباقة أقل'),
  'wa-new': ReqKind('📱', Color(0xFF1FAE55), 'أرقام واتساب زيادة'),
  'wa-renew': ReqKind('📱', Color(0xFF1FAE55), 'تجديد أرقام الواتساب الزيادة'),
  'wa-add': ReqKind('📱', Color(0xFF1FAE55), 'أرقام واتساب زيادة'),
  'shop-new': ReqKind('🏪', Color(0xFF7A4E2F), 'إيجار المتجر'),
  'shop-renew': ReqKind('🏪', Color(0xFF7A4E2F), 'تجديد إيجار المتجر'),
  'topup': ReqKind('➕', Color(0xFF0EA5A4), 'رسايل إضافية'),
};

ReqKind rqType(Json r) {
  final k = r.s('kind');
  return reqKinds[r.s('what')] ?? reqKinds[k == 'shop' ? 'shop-new' : k == 'wa' ? 'wa-new' : k == 'topup' ? 'topup' : k == 'upgrade' ? 'upgrade' : 'new']!;
}

/// a request's state pill: pending / approved / rejected / cancelled
Widget reqPill(BuildContext context, Json r) {
  final s = Sb.of(context);
  final st = r.s('status'), top = r.s('kind') == 'topup';
  return switch (st) {
    'pending' => Pill('⏳ بيتراجع', color: s.warn),
    'approved' => Pill(top ? '✅ اتضاف' : '✅ اتفعّلت', color: s.ok),
    'rejected' => Pill('✕ اترفض', color: s.err),
    'cancelled' => const Pill('اتلغى'),
    _ => Pill(st),
  };
}

/// what an approval did, in one line (the web's resultLine)
String resultLine(PlanCtx c, Json r) {
  final sub = c.subOf(r), sv = c.waSvc();
  final later = sub != null && (parseIso(sub.s('startsAt'))?.isAfter(DateTime.now()) ?? false);
  final wa = r.b('wa') || r.s('kind') == 'wa' ? (sv.b('on') && sv.s('until').isNotEmpty ? '📱 أرقام الواتساب الزيادة شغالة لحد يوم ${dateAr(sv.s('paidUntil').isNotEmpty ? sv.s('paidUntil') : sv.s('until'))}' : '📱 أرقام الواتساب الزيادة اتفعّلت') : '';
  final k = r.s('kind');
  if (k == 'wa') return '✅ $wa.';
  if (k == 'shop') return '✅ متجرك اتفعّل${sub != null ? ' لحد يوم ${dateAr(sub.s('endsAt'))}' : ''}. كمّل تجهيزه من «متجري».';
  if (k == 'topup') return '✅ ${r.i('msgs') > 0 ? '${fmt(r.i('msgs'))} رسالة' : 'الرصيد الإضافي'} اتضافت ${c.pool ? 'لرصيد باقتك' : 'لرصيد الشهر ده'}.';
  final plan = sub != null
      ? (later
          ? '⏭️ باقة ${sub.s('plan')} هتبدأ يوم ${dateAr(sub.s('startsAt'))} لحد يوم ${dateAr(sub.s('endsAt'))}'
          : '✅ باقة ${sub.s('plan')} شغالة من ${dateAr(sub.s('startsAt'))} لحد يوم ${dateAr(sub.s('endsAt'))}')
      : '✅ اتفعّل يوم ${dateAr(r.s('decidedAt'))}';
  return '$plan${wa.isNotEmpty ? '، و$wa' : ''}.';
}

/// a plan feature's icon, picked by its words like feat-icons.js (first match wins)
IconData featIcon(String t) {
  const rules = <(String, IconData)>[
    (r'واتس|whatsapp', Icons.chat_rounded),
    (r'أولوي|اولوي|سريع|فوري', Icons.bolt_rounded),
    (r'دعم|مساعدة فني|support', Icons.headset_mic_rounded),
    (r'كل مميزات|كل المميزات|زي باقة', Icons.layers_rounded),
    (r'رسا?يل|رسالة|رصيد|استهلاك', Icons.trending_up_rounded),
    (r'أوردر|اوردر|طلبات|طلب|شحن|تتبع', Icons.inventory_2_rounded),
    (r'shopify|شوبيفاي|متجر|woo|سلة|زد|zid', Icons.shopping_bag_rounded),
    (r'ملف|pdf|word|excel|رفع', Icons.description_rounded),
    (r'شكل|لون|ألوان|الوان|تصميم|ثيم', Icons.palette_rounded),
    (r'تقرير|تقارير|إحصائي|احصائي|تحليل', Icons.bar_chart_rounded),
    (r'أمان|امان|حماية|تشفير', Icons.lock_rounded),
    (r'لغات|لغة|دومين|نطاق', Icons.language_rounded),
    (r'مساعد|ذكي|ذكاء|24|بوت|\bai\b', Icons.auto_awesome_rounded),
  ];
  for (final (re, icon) in rules) {
    if (RegExp(re, caseSensitive: false).hasMatch(t)) return icon;
  }
  return Icons.check_rounded;
}

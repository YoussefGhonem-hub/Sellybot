// «باقتي»'s request form (dashboard.html #reqForm and «متجري»'s rent pane), POST plans.ashx?action=request:
//   plan     {planId, months}            a new plan / renewing it / a lower plan later (the server's changes[] say which)
//   upgrade  {planId}                    a higher plan now: the price difference for the days left
//   topup    {kind:"topup", msgs}        extra messages for this month, from the store's own pace (topupNeed)
//   wa       {kind:"wa", count, mode}    the WhatsApp service alone, or more numbers ("add")
//   shop     {kind:"shop"}               «متجري»'s rent, a month at a time
// + the WhatsApp service with a plan {wa:true, waPhone}, and {method, ref, refNo, note}. The amount is worked out here like the web
// (with the owner's own numbers in the explanations) and checked with the server on every change: the same body + dry:true.
// The server's errors (has_pending, ref_used, need_refno, …) are shown as it says them. No screenshots of this screen (Android).
import 'dart:async';

import 'package:material_ui/material_ui.dart';

import '../../core/lock.dart';
import '../../core/me.dart';
import '../../ui/kit.dart';
import 'common.dart';
import 'plan_ctx.dart';

class RequestScreen extends StatefulWidget {
  final PlanCtx c;

  /// plan / topup / wa / shop (a plan request becomes «upgrade» by itself when the plan is higher)
  final String kind;
  final Json? plan;
  final int months;

  /// the WhatsApp service: more numbers on the running service (opts.add) and how many (opts.count, 0 = as now)
  final bool waAdd;
  final int waCount;

  /// a rejected request sent again: its choices are filled in
  final Json? again;
  const RequestScreen({super.key, required this.c, required this.kind, this.plan, this.months = 1, this.waAdd = false, this.waCount = 0, this.again});
  @override
  State<RequestScreen> createState() => _RequestScreenState();
}

class _RequestScreenState extends State<RequestScreen> {
  PlanCtx get c => widget.c;
  late String kind = widget.kind;
  Json? plan;
  Json? ch;
  int months = 1;

  // extra messages
  Json nd = {};
  int msgs = 0;
  final tpC = TextEditingController();
  String tpHint = '';

  // the WhatsApp service
  bool waAdd = false, waMore = false, waOn = false;
  int waCount = 1;
  final phoneC = TextEditingController();

  // paying
  String method = '';
  final refNoC = TextEditingController(), fromC = TextEditingController(), noteC = TextEditingController();
  String msg = '';
  bool msgOk = false, sending = false;

  // the live price (dry:true)
  Json? dry;
  String dryErr = '';
  bool dryBusy = false;
  int _dryN = 0;
  Timer? _dryT;

  // «🎟️ عندك كوبون خصم؟»: checked with a dry request; once applied it goes with every dry and with the request
  final cpC = TextEditingController();
  String cpCode = '', cpMsg = '';
  double cpValue = 0;
  bool cpOk = false, cpBusy = false;

  Json get sv => c.waSvc();
  Json get shopSvc => c.shopSvc ?? {};

  @override
  void initState() {
    super.initState();
    AppLock.secure(true);
    if (kind == 'plan') {
      plan = widget.plan;
      ch = c.changeOf(plan!.i('id'));
      kind = ch?.s('kind') == 'upgrade' ? 'upgrade' : 'plan';
      final openQs = _openPeriods(plan!);
      final want = widget.months > 0 ? widget.months : 1;
      months = openQs.any((q) => q.i('months') == want) ? want : (openQs.isNotEmpty ? openQs.first.i('months') : 1);
    } else if (kind == 'topup') {
      nd = c.topupNeed ?? {};
      msgs = nd.i('suggest');
      tpC.text = '$msgs';
    } else if (kind == 'wa') {
      final s = sv;
      waAdd = widget.waAdd && s.b('paidOn');
      waMore = widget.waAdd || s.b('inPlan');
      final lines = s.i('lines') > 0 ? s.i('lines') : 1;
      var n = s.i('count') > 0 ? s.i('count') : 1;
      if (lines - (s.b('inPlan') ? 1 : 0) > n) n = lines - (s.b('inPlan') ? 1 : 0);
      waCount = widget.waCount > 0 ? widget.waCount : (waMore ? 1 : (n < 1 ? 1 : n));
    } else if (kind == 'shop') {
      method = 'InstaPay';
    }
    _waSetup();
    final a = widget.again;
    if (a != null) {
      if (a.b('wa') && _waShown && !_waLocked) waOn = true;
      if (a.s('waPhone').isNotEmpty && _waShown) phoneC.text = a.s('waPhone');
      if (c.methods.contains(a.s('method'))) method = a.s('method');
      if (a.s('ref').isNotEmpty) fromC.text = a.s('ref');
      msg = '✏️ ده نفس طلبك اللي اترفض. صلّح اللي الإدارة قالت عليه، واكتب الرقم المرجعي، وابعته تاني.';
      msgOk = true;
    }
    dryBusy = true;
    _askDry(first: true);
  }

  @override
  void dispose() {
    AppLock.secure(false);
    _dryT?.cancel();
    for (final x in [tpC, phoneC, refNoC, fromC, noteC, cpC]) {
      x.dispose();
    }
    super.dispose();
  }

  // ---------- the WhatsApp box (waAddSetup) ----------
  /// the plan picked includes WhatsApp («الاقتصادية»): no separate service, only the number to link
  bool get _waInPlanReq => plan != null && plan!.b('includesWa') && (kind == 'plan' || kind == 'upgrade');

  /// WhatsApp is on through the store's plan and the plan picked doesn't have it: it keeps the time already paid for
  bool get _keepNote => (kind == 'plan' || kind == 'upgrade') && !_waInPlanReq && sv.b('inPlan');
  bool get _only => kind == 'wa';
  bool get _running => sv.b('on') && !sv.b('always') && !_only;
  bool get _waShown {
    if (kind == 'shop') return false;
    if (_waInPlanReq) return true;
    if (_keepNote) return false;
    return sv.n('price') > 0 && !sv.b('always') && kind != 'topup' && !_running;
  }

  bool get _waLocked => _waInPlanReq || _only;
  bool get _waAddOn => _waShown && waOn;
  bool get _phoneOptional => kind == 'wa' && waMore;

  void _waSetup() {
    if (!_waShown) {
      waOn = false;
      return;
    }
    waOn = _waInPlanReq || _only;
    if (_phoneOptional) {
      phoneC.text = '';
    } else if (phoneC.text.isEmpty) {
      final last = c.requests.where((r) => r.s('waPhone').isNotEmpty).firstOrNull;
      phoneC.text = sv.s('number').isNotEmpty ? sv.s('number') : (last?.s('waPhone') ?? '');
    }
  }

  ({int n, double unit, int days, int total, bool add, double amount}) get _qq => kind == 'wa' ? c.waQuote(waCount, waAdd) : c.waQuote(1, false);

  /// the periods that can be picked; a once-only plan («عرض الشهرين») is one period, never more (the server sends months = 1)
  static List<Json> _openPeriods(Json p) => p.ls('periods').where((q) => !q.b('soon') && (!p.b('once') || q.i('months') == 1)).toList();

  /// a period's name: «شهر» / «٣ شهور» for a 30-day plan, the plan's own length otherwise («شهرين», «٤٥ يوم»)
  static String _perName(Json p, int m) {
    final d = p.i('durationDays');
    if (d <= 0 || d == 30) return monthsAr(m);
    return m == 1 ? planDur(d) : '${fmt(m)} × ${planDur(d)}';
  }

  // ---------- the amount, as the web works it out ----------
  Json? get _period => plan?.ls('periods').where((q) => q.i('months') == months).firstOrNull;

  /// the plan's months after the old price, before the invite discount
  double get _planTotal {
    final q = _period;
    return q == null ? 0 : c.storeTotal(q, plan!.i('id'));
  }

  double get _refOff => kind == 'plan' ? c.refOff(_planTotal, months, plan) : 0;

  double get _base => switch (kind) {
        'plan' => _planTotal - _refOff,
        'upgrade' => ch?.n('amount') ?? 0,
        'topup' => tpPrice(nd, msgs),
        'shop' => shopSvc.n('price'),
        _ => 0,
      };

  double get _waAmount => _waAddOn && !_waInPlanReq ? _qq.amount : 0;
  double get _local {
    final b = _base - (cpCode.isNotEmpty ? cpValue : 0);
    return (b < 0 ? 0 : b) + _waAmount;
  }

  /// the server's answer to the same choice (dry), while it's for what is on the screen
  double get _amount {
    final d = dry;
    return d != null && d.has('total') ? d.n('total') : _local;
  }

  bool get _nothingToPay => kind == 'upgrade' && (ch?.n('amount') ?? 0) <= 0 && (!_waAddOn || _waInPlanReq);

  // ---------- the body (the same for dry and for sending) ----------
  Json _body() {
    final Json b = kind == 'wa'
        ? {'kind': 'wa', 'count': waCount, 'mode': waAdd ? 'add' : ''}
        : kind == 'topup'
            ? {'kind': 'topup', 'msgs': msgs}
            : kind == 'shop'
                ? {'kind': 'shop'}
                : {'planId': plan!.i('id'), 'months': months};
    b['method'] = method;
    b['ref'] = fromC.text.trim();
    if (kind != 'shop') b['note'] = noteC.text.trim();
    if (_waInPlanReq) {
      if (phoneC.text.trim().isNotEmpty) b['waPhone'] = phoneC.text.trim();
    } else if (_waAddOn) {
      b['wa'] = true;
      b['waPhone'] = phoneC.text.trim();
    }
    b['refNo'] = normRef(refNoC.text);
    if (cpCode.isNotEmpty && _cpShown) b['coupon'] = cpCode;
    return b;
  }

  // ---------- the coupon ----------
  /// a plan request (new / renewal / lower / upgrade) on a plan with discounts, and something to pay
  bool get _cpShown => (kind == 'plan' || kind == 'upgrade') && plan != null && !plan!.b('noDiscounts') && !_nothingToPay;

  Future<void> _cpApply() async {
    final typed = cpC.text.trim();
    FocusScope.of(context).unfocus();
    if (typed.isEmpty) {
      setState(() {
        cpMsg = 'اكتب كود الكوبون الأول.';
        cpOk = false;
      });
      return;
    }
    setState(() {
      cpBusy = true;
      cpMsg = '';
    });
    try {
      final r = asJson(await Api.I.post('plans.ashx', {..._body(), 'coupon': typed, 'dry': true}, q: {'action': 'request'}));
      if (!mounted) return;
      setState(() {
        cpBusy = false;
        cpCode = r.s('couponCode');
        cpValue = r.n('couponValue');
        cpOk = cpCode.isNotEmpty;
        cpMsg = cpOk ? '✓ الكوبون اتطبق: خصم ${egp(cpValue)}' : 'الكوبون ده مش موجود أو اتوقف. اتأكد إنك كاتبه صح.';
        if (cpOk) cpC.text = cpCode;
      });
      _askDry();
    } catch (e) {
      if (!mounted) return;
      setState(() {
        cpBusy = false;
        cpOk = false;
        cpMsg = errText(e);
      });
    }
  }

  void _cpRemove() {
    setState(() {
      cpCode = '';
      cpValue = 0;
      cpMsg = '';
      cpC.text = '';
    });
    _askDry();
  }

  Widget _cpBox(BuildContext context) {
    final s = Sb.of(context);
    return Padding(
      padding: const EdgeInsets.only(bottom: 14),
      child: CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          const Text('🎟️ عندك كوبون خصم؟', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
          const SizedBox(height: 8),
          Row(children: [
            Expanded(
              child: TextField(
                controller: cpC,
                enabled: cpCode.isEmpty,
                textDirection: TextDirection.ltr,
                textCapitalization: TextCapitalization.characters,
                maxLength: 20,
                decoration: const InputDecoration(hintText: 'SB…', counterText: '', isDense: true),
                onSubmitted: (_) => _cpApply(),
              ),
            ),
            const SizedBox(width: 8),
            cpCode.isEmpty
                ? FilledButton(
                    onPressed: cpBusy ? null : _cpApply,
                    child: cpBusy ? const SizedBox(width: 18, height: 18, child: CircularProgressIndicator(strokeWidth: 2.2, color: Colors.white)) : const Text('طبّق'),
                  )
                : OutlinedButton(onPressed: _cpRemove, child: const Text('شيله')),
          ]),
          if (cpMsg.isNotEmpty) Padding(padding: const EdgeInsets.only(top: 6), child: Text(cpMsg, style: TextStyle(color: cpOk ? s.ok : s.err, fontSize: 13, height: 1.5))),
          // the plan refuses the «🎁 هدية الأبلكيشن» code (Plans.NoAppGift): the server says no to it too
          if (plan != null && plan!.b('noAppGift'))
            Padding(padding: const EdgeInsets.only(top: 6), child: Text('📲 كود هدية الأبلكيشن مابيتطبقش على الباقة دي.', style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5))),
        ]),
      ),
    );
  }

  /// the price the server works out for this choice, a moment after it changes
  void _askDry({bool first = false}) {
    _dryT?.cancel();
    final n = ++_dryN;
    if (!first) {
      setState(() {
        dry = null;
        dryErr = '';
        dryBusy = true;
      });
    }
    _dryT = Timer(const Duration(milliseconds: 350), () async {
      if (kind == 'topup' && (msgs < nd.i('min') || msgs > nd.i('max'))) {
        if (mounted && n == _dryN) setState(() => dryBusy = false);
        return;
      }
      try {
        final r = asJson(await Api.I.post('plans.ashx', {..._body(), 'dry': true}, q: {'action': 'request'}));
        if (!mounted || n != _dryN) return;
        setState(() {
          dry = r;
          dryBusy = false;
        });
      } catch (e) {
        if (!mounted || n != _dryN) return;
        setState(() {
          dryBusy = false;
          // too many questions in an hour: the sum here is the same one, so it carries on without the check
          dryErr = e is ApiError && e.status == 429 ? '' : errText(e);
        });
      }
    });
  }

  void _change(VoidCallback f) {
    setState(f);
    _askDry();
  }

  // ---------- sending ----------
  Future<void> _send() async {
    setState(() {
      msg = '';
      msgOk = false;
    });
    String? bad;
    final phN = RegExp('[0-9٠-٩]').allMatches(phoneC.text).length;
    final refNo = normRef(refNoC.text);
    final refPh = _nothingToPay && kind != 'shop' ? null : refPhoneWhy(refNo, c.pd.s('payNumber'));   // a mobile number isn't the reference
    if (kind == 'shop') {
      if (refNo.length < 6) {
        bad = 'اكتب الرقم المرجعي (من 6 لـ 30 حرف أو رقم).';
      } else if (refPh != null) {
        bad = refPh;
      } else if (fromC.text.trim().length < 3) {
        bad = 'اكتب الرقم أو الحساب اللي حوّلت منه.';
      }
    } else if (_waAddOn && (_waInPlanReq || _phoneOptional ? phN > 0 && phN < 8 : phN < 8)) {
      bad = 'اكتب رقم الواتساب اللي هتربطه بالمساعد.';
    } else if (!_nothingToPay && method.isEmpty) {
      bad = 'اختار دفعت بإيه.';
    } else if (!_nothingToPay && (refNo.length < 6 || refNo.length > 30)) {
      bad = 'اكتب الرقم المرجعي اللي ظهرلك في InstaPay بعد التحويل (من 6 لـ 30 حرف أو رقم).';
    } else if (refPh != null) {
      bad = refPh;
    } else if (!_nothingToPay && fromC.text.trim().length < 3) {
      bad = 'اكتب الرقم أو الحساب اللي حوّلت منه.';
    }
    if (bad != null) {
      setState(() => msg = bad!);
      return;
    }
    setState(() => sending = true);
    try {
      final body = _body();
      if (cpCode.isEmpty && _cpShown && cpC.text.trim().isNotEmpty) body['coupon'] = cpC.text.trim();   // typed but not applied: the server checks it
      await Api.I.post('plans.ashx', body, q: {'action': 'request'});
      unawaited(Me.I.reload().catchError((_) => <String, dynamic>{}));   // the banners and cards know a request is waiting
      if (!mounted) return;
      final down = ch?.s('kind') == 'downgrade';
      toast(
          context,
          kind == 'shop'
              ? 'اتبعت ✅ هنفعّل متجرك أول ما نتأكد من الدفع.'
              : kind == 'wa'
                  ? 'اتبعت الطلب ✅ هنفعّل خدمة الواتساب أول ما نتأكد من الدفع'
                  : kind == 'topup'
                      ? 'اتبعت الطلب ✅ هنضيف الرصيد أول ما نتأكد من الدفع'
                      : kind == 'upgrade'
                          ? 'اتبعت طلب الترقية ✅ الباقة الجديدة هتشتغل أول ما نتأكد من الدفع'
                          : down
                              ? 'اتبعت الطلب ✅ الباقة الجديدة هتبدأ بعد ما باقتك الحالية تخلص'
                              : 'اتبعت الطلب ✅ هنفعّل الباقة أول ما نتأكد من الدفع');
      Navigator.of(context).pop(true);
    } catch (e) {
      if (mounted) setState(() => msg = errText(e));
    } finally {
      if (mounted) setState(() => sending = false);
    }
  }

  // ---------- the words ----------
  String get _title => switch (kind) {
        'upgrade' => 'ترقية لباقة',
        'plan' => ch?.s('kind') == 'downgrade' ? 'النزول لباقة' : 'طلب باقة',
        'shop' => 'إيجار المتجر',
        _ => 'طلب',
      };

  String get _name => switch (kind) {
        'plan' || 'upgrade' => plan!.s('name'),
        'topup' => c.pool ? 'رسايل إضافية لباقتك' : 'رسايل إضافية للشهر ده',
        'wa' => waMore ? 'أرقام واتساب زيادة' : 'خدمة الواتساب',
        _ => '',
      };

  String get _hint {
    final s = sv;
    switch (kind) {
      case 'upgrade':
        return '١) اقرا الحساب تحت  ·  ٢) حوّل المبلغ  ·  ٣) اكتب الرقم المرجعي وابعت الطلب. الباقة الجديدة بتشتغل أول ما الإدارة تتأكد من الدفع.';
      case 'plan':
        return '١) اختار المدة  ·  ٢) حوّل المبلغ  ·  ٣) اكتب الرقم المرجعي وابعت الطلب. الإدارة بتفعّل الباقة بعد ما تتأكد من الدفع.${ch?.s('kind') == 'renew' ? ' بما إن باقتك لسه شغالة، المدة الجديدة هتبدأ بعد آخر يوم فيها، فمش هتخسر أي يوم.' : ch?.s('kind') == 'new' && c.poolOut ? ' رصيد باقتك الحالية خلص، فالباقة الجديدة بتبدأ من يوم الموافقة برصيدها كامل.' : ''}';
      case 'topup':
        if (c.pool) return 'الرسايل الإضافية بتتضاف لرصيد باقتك أول ما الإدارة توافق، وتستخدمها لحد آخر يوم في الباقة.';
        return 'الرسايل الإضافية بتتضاف للشهر ده بس، أول ما الإدارة توافق. الشهر الجاي رصيد باقتك بيتجدد عادي.';
      case 'wa':
        return '١) حوّل المبلغ  ·  ٢) اكتب رقم العملية وابعت الطلب. ${waAdd ? 'الأرقام الزيادة بتشتغل أول ما الإدارة تتأكد من الدفع، لحد ميعاد تجديد خدمتك.' : 'الخدمة بتشتغل أول ما الإدارة تتأكد من الدفع${s.b('on') && !s.b('inPlan') ? '، والشهر الجديد بيتضاف بعد ميعادها الحالي.' : '، لمدة شهر.'}'}';
      case 'shop':
        final r = shopSvc;
        return r.b('on')
            ? 'متجرك شغال لحد **${dayAr(r.s('until'))}**. الشهر الجديد بيبدأ بعده، ومش هتخسر ولا يوم.'
            : r.b('inFree')
                ? 'متجرك مفتوح ببلاش لحد **${dateTime(r.s('free'))}**. الشهر بيبدأ بعدها، فادفع دلوقتي ومش هتخسر ولا ساعة.'
                : r.s('free').isEmpty && r.s('until').isEmpty
                    ? 'أول يومين بعد ما نفتح متجرك ببلاش. لو دفعت دلوقتي، اليومين بيتزادوا على شهرك.'
                    : 'شهر كامل من يوم الموافقة: متجرك باسمه ولينكه، وأوردراته في لوحتك.';
    }
    return '';
  }

  /// the line under the amount (rqSave)
  String get _save {
    switch (kind) {
      case 'upgrade':
        final x = ch ?? {};
        return x.n('amount') < x.n('newPrice') ? 'بدل ${nf(x.n('newPrice'))} ج.م سعر الباقة كامل' : 'لـ ${fmt(x.i('days'))} يوم';
      case 'topup':
        return '${fmt(msgs)} رسالة · ${tpCover(nd, msgs, pool: c.pool)}';
      case 'plan':
        final q = _period ?? {};
        final o = c.oldPriceOf(plan!.i('id'));
        final offer = c.oldOffer, lk = c.priceLock, off = _refOff, tot = _planTotal - off;
        if (o != null) {
          final used = months < o.left ? months : o.left;
          return '🔒 بسعرك القديم: ${nf(o.price)} ج.م بدل ${nf(o.regular)}. فاضلك بعد الطلب ده ${monthsAr((o.left - used) < 0 ? 0 : o.left - used)} بالسعر ده.';
        }
        if (plan!.b('once')) return '🔁 عرض لمرة واحدة: ${_perName(plan!, 1)} ومابيتجددش، وبعدها تكمّل على أي باقة تانية';
        if (offer != null && !plan!.b('noDiscounts') && !(lk != null && lk.i('planId') == plan!.i('id') && lk.i('left') <= 0)) {
          return '🔒 هتجدد ${off > 0 ? 'بسعر الباقة ده (${nf((tot + off) / months)} ج.م في الشهر)' : 'بنفس السعر ده'} أول ${monthsAr(offer.i('months'))} في الباقة، حتى بعد ما العرض يخلص.';
        }
        if (q.n('save') > 0) return 'وفّرت ${nf(q.n('save'))} ج.م';
        return plan!.b('noDiscounts') ? '💰 سعر ثابت، من غير عروض ولا خصومات' : '';
      case 'shop':
        return 'في الشهر';
    }
    return '';
  }

  String get _refLine {
    final off = _refOff, r = c.referral;
    if (off <= 0 || r == null) return '';
    final k = months < r.i('available') ? months : r.i('available');
    return '🎁 خصم دعوة تاجر ${nf(r.n('pct'))}%: −${nf(off)} ج.م من ${nf(_planTotal)} · ${k == 1 ? 'شهر' : monthsAr(k)} من اللي عندك (${fmt(r.i('available'))})';
  }

  // ---------- the screen ----------
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return SbPage(
      title: _title,
      body: ListView(
        padding: const EdgeInsets.fromLTRB(16, 8, 16, 40),
        children: [
          if (_name.isNotEmpty) Text(_name, style: const TextStyle(fontSize: 21, fontWeight: FontWeight.w800)),
          const SizedBox(height: 4),
          richText(context, _hint, style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.6)),
          const SizedBox(height: 14),
          if (kind == 'plan') ..._periods(context),
          if (kind == 'topup') ..._topupChoices(context),
          if (kind == 'upgrade') _explainUpgrade(context),
          if (kind == 'plan' && ch?.s('kind') == 'downgrade') _explainDowngrade(context),
          if (kind == 'topup') _explainTopup(context),
          if (_waShown) _waBox(context),
          if (_keepNote)
            _note(context, '📱 الواتساب جوه باقتك «${sv.s('planName')}» لحد يوم ${dateAr(sv.s('until'))}. الباقة دي مش فيها الواتساب، فبعد التاريخ ده بيبقى باشتراك شهري لوحده بـ ${nf(sv.n('price'))} ج.م، وهنفكّرك قبلها.')
          else if (_running && kind != 'topup' && kind != 'shop')
            _note(context, '📱 خدمة الواتساب شغالة عندك لحد يوم ${dateAr(sv.s('until'))}، وتجديدها شهري لوحده ومش بيتأثر بتجديد الباقة. هنفكّرك قبلها بيومين.'),
          if (_cpShown) _cpBox(context),
          const SizedBox(height: 4),
          PayBox(
            amount: kind == 'topup' && (msgs < nd.i('min') || msgs > nd.i('max')) ? '—' : egp(_amount),
            number: c.pd.s('payNumber'),
            info: c.pd.s('paymentInfo'),
            qr: c.pd.s('payQr'),
            under: [
              UnderAmount(_save),
              if (_refLine.isNotEmpty) UnderAmount(_refLine, color: s.ok),
              if (cpCode.isNotEmpty && _cpShown) UnderAmount('🎟️ كوبون $cpCode: −${nf(dry != null && dry!.has('couponValue') ? dry!.n('couponValue') : cpValue)} ج.م', color: s.ok),
              if (dryBusy) UnderAmount('بنحسب المبلغ…', color: s.muted),
              if (dryErr.isNotEmpty) UnderAmount('⚠️ $dryErr', color: s.err),
            ],
          ),
          const SizedBox(height: 16),
          RefBox(refNoC, hint: kind == 'shop' ? 'الرقم المرجعي اللي ظهرلك بعد التحويل' : 'الرقم اللي بيظهرلك في InstaPay بعد ما التحويل يتم، جنب «الرقم المرجعي». كل دفعة ليها رقم واحد، ومينفعش يتبعت في طلبين.'),
          const SizedBox(height: 12),
          MethodField(methods: kind == 'shop' ? const ['InstaPay', 'أورانج كاش', 'كاش'] : c.methods, value: method, pickFirst: kind == 'shop', onChanged: (v) => setState(() => method = v)),
          const SizedBox(height: 12),
          FromField(fromC),
          if (kind != 'shop') ...[
            const SizedBox(height: 12),
            TextField(controller: noteC, maxLength: 500, decoration: const InputDecoration(labelText: 'ملاحظة (اختياري)', hintText: 'أي حاجة عايز الإدارة تعرفها', counterText: '')),
          ],
          FormMsg(msg, ok: msgOk),
          const SizedBox(height: 16),
          SizedBox(
            width: double.infinity,
            child: FilledButton(
              onPressed: sending ? null : _send,
              child: sending ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2.4, color: Colors.white)) : Text(kind == 'shop' ? 'ابعت الطلب' : '📨 ابعت الطلب'),
            ),
          ),
        ],
      ),
    );
  }

  Widget _note(BuildContext context, String t) => Padding(padding: const EdgeInsets.only(bottom: 12), child: Note(t, color: Sb.of(context).ok));

  // «المدة»: the open periods, and the others as «قريبًا»
  List<Widget> _periods(BuildContext context) {
    final p = plan!;
    return [
      const SmallHead('المدة'),
      Wrap(spacing: 8, runSpacing: 8, children: [
        for (final q in p.ls('periods').where((q) => !p.b('once') || q.i('months') == 1))
          if (q.b('soon'))
            _Choice(
              on: false,
              locked: true,
              badge: 'قريبًا',
              title: _perName(p, q.i('months')),
              value: '🔒',
              sub: q.n('pct') > 0 ? 'بخصم ${nf(q.n('pct'))}%' : '',
            )
          else
            _Choice(
              on: q.i('months') == months,
              badge: q.n('pct') > 0 ? 'وفّر ${nf(q.n('pct'))}%' : '',
              title: _perName(p, q.i('months')),
              value: egp(c.storeTotal(q, p.i('id')) - c.refOff(c.storeTotal(q, p.i('id')), q.i('months'), p)),
              sub: p.b('once')
                  ? '🔁 مرة واحدة، مابتتجددش'
                  : q.i('months') > 1
                      ? '≈ ${nf(q.n('perMonth'))} ج.م ${perDur(p.i('durationDays'))}'
                      : 'بتتجدد ${perDur(p.i('durationDays')) == 'في الشهر' ? 'كل شهر' : perDur(p.i('durationDays'))}',
              onTap: () => _change(() => months = q.i('months')),
            ),
      ]),
      const SizedBox(height: 14),
    ];
  }

  // extra messages: three ready choices around the suggestion
  List<Widget> _topupChoices(BuildContext context) => [
        Wrap(spacing: 8, runSpacing: 8, children: [
          for (final o in nd.ls('options'))
            _Choice(
              on: o.i('msgs') == msgs,
              badge: o.b('suggest') ? '⭐ مقترح لك' : '',
              title: '${fmt(o.i('msgs'))} رسالة',
              value: egp(o.n('price')),
              sub: tpCover(nd, o.i('msgs'), pool: c.pool),
              onTap: () => _change(() {
                msgs = o.i('msgs');
                tpC.text = '$msgs';
                tpHint = '';
              }),
            ),
        ]),
        const SizedBox(height: 14),
      ];

  Widget _box(BuildContext context, String head, List<Widget> kids) {
    final s = Sb.of(context);
    return Container(
      margin: const EdgeInsets.only(bottom: 14),
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(color: s.info.withValues(alpha: .06), borderRadius: BorderRadius.circular(14), border: Border.all(color: s.info.withValues(alpha: .25))),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [SmallHead(head), ...kids]),
    );
  }

  Widget _calc(BuildContext context, String t) {
    final s = Sb.of(context);
    return Container(
      margin: const EdgeInsets.only(top: 6),
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 8),
      decoration: BoxDecoration(color: s.card, borderRadius: BorderRadius.circular(10), border: Border.all(color: s.line)),
      child: richText(context, t, style: const TextStyle(fontSize: 13.5, height: 1.6)),
    );
  }

  Widget _ex(BuildContext context) => Padding(padding: const EdgeInsets.only(top: 8), child: Text('مثال بأرقامك:', style: TextStyle(color: Sb.of(context).muted, fontWeight: FontWeight.w600, fontSize: 13)));

  // higher plan: now, same end date, the price difference for the days left
  Widget _explainUpgrade(BuildContext context) {
    final x = ch ?? {};
    final ends = Me.I.value.m('plan').s('endsAt'), name = plan!.s('name'), cur = x.s('curName');
    final same = x.i('curDuration') == x.i('newDuration');
    final nDays = x.i('newDuration') > 0 ? x.i('newDuration') : 1, cDays = x.i('curDuration') > 0 ? x.i('curDuration') : 1;
    final pool = c.pool;   // one balance for the whole period: what's left of it (the smaller of its days and its messages) comes off
    return _box(context, '⬆️ الترقية بتتحسب إزاي؟', [
      IconLine('✅', richText(context, 'باقة **$name** بتشتغل بكل مميزاتها ورصيدها أول ما الإدارة توافق على طلبك.')),
      IconLine('📅', richText(context, 'ميعاد تجديدك بيفضل زي ما هو: يوم **${dateAr(ends)}**.')),
      IconLine(
          '💰',
          Text(pool
              ? 'بتدفع تمن الأيام اللي فاضلة، وبنخصم منه اللي ماستخدمتوش من باقتك الحالية (حسب الأيام والرسايل الباقية). ورسايل الباقة الجديدة بتتحسب من الأول.'
              : 'مش بتدفع سعر الباقة كامل. بتدفع فرق السعر بين الباقتين عن الأيام اللي فاضلة في باقتك بس.')),
      _ex(context),
      _calc(context, 'فاضلك **${fmt(x.i('days'))} يوم** في باقة $cur (${nf(x.n('curPrice'))} ج.م ${perDur(x.i('curDuration'))})، وباقة $name بـ ${nf(x.n('newPrice'))} ج.م ${perDur(x.i('newDuration'))}.'),
      if (pool)
        _calc(context, 'تمن ${fmt(x.i('days'))} يوم في $name: ${nf(x.n('amount') + x.n('credit'))} ج.م − اللي فاضلك في $cur: ${nf(x.n('credit'))} ج.م = **${nf(x.n('amount'))} ج.م**')
      else if (same)
        _calc(context, '(${nf(x.n('newPrice'))} − ${nf(x.n('curPrice'))}) × ${fmt(x.i('days'))} يوم ÷ ${fmt(x.i('newDuration'))} يوم = **${nf(x.n('amount'))} ج.م**')
      else ...[
        _calc(context, 'سعر اليوم في $name: ${money2(x.n('newPrice') / nDays)} ج.م، وفي $cur: ${money2(x.n('curPrice') / cDays)} ج.م'),
        _calc(context, 'الفرق × ${fmt(x.i('days'))} يوم = **${nf(x.n('amount'))} ج.م**'),
      ],
      Padding(
        padding: const EdgeInsets.only(top: 8),
        child: Text('${x.n('amount') < x.n('newPrice') ? 'يعني بتدفع ${nf(x.n('amount'))} ج.م بس بدل ${nf(x.n('newPrice'))}. ' : ''}ولما ييجي ميعاد التجديد يوم ${dateAr(ends)}، بتجدد بسعر باقة $name العادي.',
            style: TextStyle(color: Sb.of(context).muted, fontSize: 13, height: 1.55)),
      ),
    ]);
  }

  // lower plan: the current one keeps running to its last day, then the lower one starts by itself
  Widget _explainDowngrade(BuildContext context) {
    final x = ch ?? {};
    final name = plan!.s('name'), cur = x.s('curName'), next = Me.I.value.m('plan').mOrNull('next');
    final start = x.s('startsAt');
    final end = parseIso(start)?.add(Duration(days: x.i('newDuration') * months)).toIso8601String();
    final curEnds = Me.I.value.m('plan').s('endsAt');
    final more = next != null && next.i('id') == plan!.i('id');
    final total = _planTotal - _refOff;
    return _box(context, '⬇️ النزول لباقة أقل بيتم إزاي؟', [
      if (more)
        IconLine('📅', richText(context, 'باقة **$name** مستنية تبدأ يوم ${dateAr(next.s('startsAt'))}. المدة دي بتتضاف بعدها على طول.'))
      else ...[
        IconLine('✅', richText(context, 'هتفضل على باقة **$cur** بكل مميزاتها لحد آخر يوم فيها، فمش هتخسر ولا يوم دفعت تمنه.')),
        IconLine('📅', richText(context, 'باقة **$name** بتبدأ لوحدها يوم **${dateAr(start)}**، لمدة ${_perName(plan!, months)}.')),
      ],
      IconLine('💰', Text('بتدفع سعر باقة $name (${nf(total)} ج.م) دلوقتي، والإدارة بتسجّلها تبدأ في ميعادها.')),
      _ex(context),
      if (!more) _calc(context, 'من النهارده لحد ${dateAr(curEnds)} (فاضل ${plural(x.i('days'), 'يوم واحد', 'يومين', 'أيام', 'يوم')}): باقة **$cur** زي ما هي'),
      _calc(context, 'من ${dateAr(start)} لحد ${dateAr(end)}: باقة **$name**'),
      if (!more)
        Padding(
          padding: const EdgeInsets.only(top: 8),
          child: Text('لو باقة $cur فيها مميزات مش موجودة في $name، المميزات دي بتقف من يوم ${dateAr(start)}.', style: TextStyle(color: Sb.of(context).muted, fontSize: 13, height: 1.55)),
        ),
    ]);
  }

  // extra messages: worked out from the store's own pace, with any number typed too
  Widget _explainTopup(BuildContext context) {
    final s = Sb.of(context);
    final pool = c.pool, end = pool ? 'لآخر الباقة' : 'لآخر الشهر';
    final have = nd.i('left'), need = nd.i('need');
    final tot = (have + need) < 1 ? 1 : have + need;
    final pl = c.planById(c.plan.i('id'));
    final pricey = pl != null && tpPrice(nd, nd.i('suggest')) >= pl.n('finalPrice') * 0.5;
    return _box(context, '📊 حسبناها من استهلاكك', [
      IconLine('📈',
          richText(context, '${pool ? 'من أول الباقة' : 'الشهر ده'} استخدمت **${fmt(nd.i('used'))} رسالة** في ${fmt(nd.i('daysPassed'))} يوم، يعني حوالي **${fmt(nd.i('rate'))} رسالة في اليوم**${nd.b('fromLastMonth') ? ' (حسب الشهر اللي فات، لسه بدري في الشهر ده)' : ''}.')),
      IconLine('📅', richText(context, 'فاضل **${fmt(nd.i('daysLeft'))} يوم** لحد ${dateAr(nd.s('until'))}، وفاضلك **${fmt(have)} رسالة** في رصيدك.')),
      IconLine(
          '🎯',
          richText(
              context,
              need > 0
                  ? 'عشان المساعد مايقفش $end محتاج حوالي **${fmt(need)} رسالة** زيادة (فيهم 10% احتياطي)، فاقترحنا **${fmt(nd.i('suggest'))}**.'
                  : 'رصيدك غالبًا هيكفيك $end، ولو حابب تحتاط اختار أقل كمية.')),
      // what's left vs what the rest of the month needs
      Padding(
        padding: const EdgeInsets.only(top: 8),
        child: ClipRRect(
          borderRadius: BorderRadius.circular(8),
          child: SizedBox(
            height: 26,
            child: Row(children: [
              if (have > 0)
                Expanded(
                  flex: (have * 1000 / tot).round().clamp(1, 1000),
                  child: Container(color: s.ok, alignment: Alignment.center, child: FittedBox(child: Text('فاضلك ${fmt(have)}', style: const TextStyle(color: Colors.white, fontSize: 12)))),
                ),
              if (need > 0)
                Expanded(
                  flex: (need * 1000 / tot).round().clamp(1, 1000),
                  child: Container(color: s.err, alignment: Alignment.center, child: FittedBox(child: Text('ناقصك ${fmt(need)}', style: const TextStyle(color: Colors.white, fontSize: 12)))),
                ),
            ]),
          ),
        ),
      ),
      Padding(padding: const EdgeInsets.only(top: 10), child: Text('أو اكتب العدد اللي تحبه:', style: TextStyle(color: s.muted, fontWeight: FontWeight.w600, fontSize: 13))),
      Row(children: [
        Expanded(
          child: TextField(
            controller: tpC,
            keyboardType: TextInputType.number,
            decoration: const InputDecoration(labelText: 'عدد الرسايل', suffixText: 'رسالة'),
            onChanged: (v) {
              final n = (readNumber(v) ?? 0).round();
              if (n >= nd.i('min') && n <= nd.i('max')) {
                _change(() {
                  msgs = n;
                  tpHint = '';
                });
              } else {
                // like the web: the last number that fits stays picked, and the field says the range
                setState(() => tpHint = 'من ${fmt(nd.i('min'))} لـ ${fmt(nd.i('max'))}');
              }
            },
          ),
        ),
        const SizedBox(width: 10),
        Text(tpHint.isNotEmpty ? tpHint : '= ${egp(tpPrice(nd, msgs))}', style: TextStyle(fontWeight: FontWeight.w700, color: tpHint.isNotEmpty ? s.err : s.ink)),
      ]),
      Padding(
        padding: const EdgeInsets.only(top: 8),
        child: Text(
            'نفس سعر الرسالة في باقتك على داتا متجرك (≈ ${money2(nd.n('pricePerMsg'))} ج.م للرسالة)، من ${fmt(nd.i('min'))} لـ ${fmt(nd.i('max'))} رسالة.${pricey ? (pool ? ' 💡 ممكن باقة جديدة تبقى أوفر، وبتبدأ فورًا لو رصيدك خلص.' : ' 💡 لو ده بيتكرر كل شهر، الترقية لباقة أعلى غالبًا أوفر.') : ''}',
            style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
      ),
    ]);
  }

  // «ضيف خدمة الواتساب» / «📱 الواتساب جوه الباقة» / «📱 أرقام واتساب زيادة»
  Widget _waBox(BuildContext context) {
    final s = Sb.of(context), x = sv, inPlan = _waInPlanReq, q = _qq;
    final title = inPlan ? '📱 الواتساب جوه الباقة' : _only && waMore ? '📱 أرقام واتساب زيادة' : 'ضيف خدمة الواتساب';
    final price = inPlan ? 'جوه الباقة' : _only ? nf(q.amount) : '+${nf(x.n('price'))}';
    final unit = inPlan ? '' : _only && q.add ? 'ج.م دلوقتي' : 'ج.م في الشهر';
    final when = inPlan
        ? 'بيتفعّل لوحده أول ما الإدارة توافق على الباقة، ويتجدد معاها، من غير اشتراك ولا طلب زيادة'
        : _only && waAdd
            ? 'بتشتغل من يوم ما الإدارة توافق لحد يوم ${dateAr(x.s('paidUntil'))} (ميعاد تجديد خدمتك)، وبعدها بتتجدد مع باقي أرقامك'
            : _only && x.b('inPlan')
                ? 'الرقم الأساسي جوه باقتك، والأرقام الزيادة بتشتغل من يوم ما الإدارة توافق لمدة شهر'
                : x.b('on')
                    ? 'شغالة عندك لحد يوم ${dateAr(x.s('until'))}، والشهر الجديد بيبدأ بعدها'
                    : 'بتشتغل من يوم ما الإدارة توافق لمدة شهر، وتجديدها شهري لوحده';
    final phoneLbl = inPlan ? 'رقم الواتساب اللي هتربطه بالمساعد (اختياري)' : _phoneOptional ? 'رقم الواتساب الجديد اللي هتربطه (اختياري)' : 'رقم الواتساب اللي هتربطه بالمساعد';
    final one = x.n('price') > 0 ? x.n('price') : 300.0;
    final mu = x.n('multi') > 0 ? x.n('multi') : one, multi = mu < one ? mu : one;
    final after = (x.i('count') > 0 ? x.i('count') : 1) + q.n;
    final svDays = x.i('days') > 0 ? x.i('days') : 30;
    final cntT = q.add
        ? '${fmt(q.n)} رقم × ${nf(q.unit)} ج.م × ${fmt(q.days)} يوم من ${fmt(svDays)} = ${nf(q.amount)} ج.م دلوقتي، لحد يوم ${dateAr(x.s('paidUntil'))} ميعاد تجديد خدمتك. ومن التجديد: ${fmt(after)} رقم × ${nf(q.unit)} = ${nf(after * q.unit)} ج.م في الشهر${x.b('inPlan') ? ' (غير رقم باقتك).' : '.'}'
        : x.b('inPlan')
            ? 'الرقم الأساسي جوه باقتك. ${fmt(q.n)} رقم زيادة × ${nf(q.unit)} ج.م = ${nf(q.amount)} ج.م في الشهر.'
            : q.n == 1
                ? 'رقم واحد بـ ${nf(one)} ج.م في الشهر. ولو عندك أكتر من رقم، كل رقم بـ ${nf(multi)} بس.'
                : '${fmt(q.n)} رقم × ${nf(q.unit)} ج.م = ${nf(q.amount)} ج.م في الشهر (بدل ${nf(q.n * one)} لو كل رقم بـ ${nf(one)}).';
    final sum = inPlan ? 'الواتساب جوه سعر الباقة، فمش بيتضاف عليه حاجة.' : waOn && kind != 'wa' ? 'المبلغ المطلوب فوق فيه ${nf(_waAmount)} ج.م لخدمة الواتساب.' : '';
    final ok = RegExp('[0-9]').allMatches(phoneC.text).length;
    const green = Color(0xFF1FAE55);
    return Container(
      margin: const EdgeInsets.only(bottom: 14),
      decoration: BoxDecoration(
          color: waOn ? green.withValues(alpha: .07) : s.card, borderRadius: BorderRadius.circular(14), border: Border.all(color: waOn ? green.withValues(alpha: .45) : s.line)),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        InkWell(
          borderRadius: BorderRadius.circular(14),
          onTap: _waLocked ? null : () => _change(() => waOn = !waOn),
          child: Padding(
            padding: const EdgeInsets.fromLTRB(6, 10, 12, 10),
            child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
              if (!inPlan) Checkbox(value: waOn, onChanged: _waLocked ? null : (v) => _change(() => waOn = v ?? false)) else const SizedBox(width: 8),
              const Padding(padding: EdgeInsets.only(top: 8), child: Text('📱', style: TextStyle(fontSize: 18))),
              const SizedBox(width: 8),
              Expanded(
                child: Padding(
                  padding: const EdgeInsets.only(top: 6),
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Text(title, style: const TextStyle(fontWeight: FontWeight.w700)),
                    Text('المساعد يرد على زباينك على رقم واتساب متجرك 24 ساعة، ويأكد الطلبات ويبعت رسالة يوم التوصيل.', style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
                  ]),
                ),
              ),
              const SizedBox(width: 6),
              Padding(
                padding: const EdgeInsets.only(top: 6),
                child: Column(children: [
                  Text(price, style: TextStyle(fontWeight: FontWeight.w800, color: green)),
                  if (unit.isNotEmpty) Text(unit, style: TextStyle(color: s.muted, fontSize: 11.5)),
                ]),
              ),
            ]),
          ),
        ),
        if (waOn)
          Padding(
            padding: const EdgeInsets.fromLTRB(14, 0, 14, 14),
            child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              const IconLine('♾️', Text('رسايل واتساب غير محدودة، من غير أي رسوم على الرسالة')),
              const IconLine('💬', Text('ردود المساعد بتتحسب من رصيد باقتك، زي الشات على موقعك بالظبط')),
              IconLine('📅', Text(when)),
              if (_only) ...[
                const SizedBox(height: 8),
                Text(waMore ? 'أرقام زيادة' : 'عدد أرقام الواتساب', style: const TextStyle(fontWeight: FontWeight.w600)),
                const SizedBox(height: 6),
                SegmentedButton<int>(
                  showSelectedIcon: false,
                  segments: [for (var i = 1; i <= 5; i++) ButtonSegment(value: i, label: Text(fmt(i)))],
                  selected: {waCount},
                  onSelectionChanged: (v) => _change(() => waCount = v.first),
                ),
                const SizedBox(height: 6),
                Text(cntT, style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.55)),
              ],
              const SizedBox(height: 12),
              TextField(
                controller: phoneC,
                maxLength: 20,
                keyboardType: TextInputType.phone,
                textDirection: TextDirection.ltr,
                onChanged: (v) {
                  final w = westDigits(v);
                  if (w != v) phoneC.value = TextEditingValue(text: w, selection: TextSelection.collapsed(offset: w.length));
                  setState(() {});
                },
                decoration: InputDecoration(
                  labelText: phoneLbl,
                  hintText: '01001234567',
                  counterText: '',
                  prefixIcon: Icon(Icons.chat_rounded, color: green),
                  suffixIcon: ok >= 10 && ok <= 15 ? Icon(Icons.check_circle_rounded, color: green) : null,
                  helperText: '💡 الرقم اللي عليه واتساب متجرك، عادي أو بيزنس. بعد التفعيل بتربطه بمسح QR من الموبايل.',
                  helperMaxLines: 3,
                ),
              ),
              if (sum.isNotEmpty) Padding(padding: const EdgeInsets.only(top: 8), child: Text(sum, style: TextStyle(color: s.muted, fontSize: 12.5))),
            ]),
          ),
      ]),
    );
  }
}

/// one choice (a period, an amount of messages): the web's .per button
class _Choice extends StatelessWidget {
  final bool on, locked;
  final String badge, title, value, sub;
  final VoidCallback? onTap;
  const _Choice({required this.on, this.locked = false, this.badge = '', required this.title, required this.value, this.sub = '', this.onTap});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final w = (MediaQuery.sizeOf(context).width - 32 - 8) / 2;
    return SizedBox(
      width: w,
      child: Opacity(
        opacity: locked ? .55 : 1,
        child: Material(
          color: on ? s.brand.withValues(alpha: .09) : s.card,
          shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14), side: BorderSide(color: on ? s.brand : s.line, width: on ? 1.6 : 1)),
          clipBehavior: Clip.antiAlias,
          child: InkWell(
            onTap: locked ? null : onTap,
            child: Padding(
              padding: const EdgeInsets.all(12),
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                if (badge.isNotEmpty) Padding(padding: const EdgeInsets.only(bottom: 4), child: Pill(badge, color: locked ? s.muted : s.ok)),
                Text(title, style: const TextStyle(fontWeight: FontWeight.w700)),
                Text(value, style: TextStyle(fontSize: 17, fontWeight: FontWeight.w800, color: on ? s.brand : s.ink)),
                if (sub.isNotEmpty) Text(sub, style: TextStyle(color: s.muted, fontSize: 12, height: 1.4)),
              ]),
            ),
          ),
        ),
      ),
    );
  }
}

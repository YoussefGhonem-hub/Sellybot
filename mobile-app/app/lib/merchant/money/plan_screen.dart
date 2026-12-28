// Phase 6: «💎 باقتي» (dashboard.html data-panel="plan"), the same parts and words as the web:
//   - the latest request as a tracker (renderLive): sent → the admin checks the transfer → on / rejected, the admin's note,
//     «ابعت صورة التحويل» (wa.me), «إلغاء الطلب», «عدّل وابعت الطلب تاني», «تمام 👍»
//   - the plan now (renderMyPlan) with the usage ring and «📅 مواعيدك» (mpDatesHtml)
//   - «عايز تعمل إيه؟» (renderActs): subscribe, renew, upgrade (openUpgrades), extra messages, WhatsApp, and «متجري»'s rent (rentCard)
//   - «دعوة تاجر» (renderRef): the link with «انسخ» and «شارك», the counts, who joined
//   - «💎 الباقات» (the plan cards), «📨 طلباتي والردود» (renderReqList), «🧾 سجل اشتراكاتي» (renderSubs)
// /m/plan?kind=renew|upgrade|topup|wa|shop opens the request form on that choice (and ?plan=<id> on that plan; kind=wa&add=1&count=2
// for more WhatsApp numbers). «رد جديد من الإدارة» (me.lastReply) shows on the tracker and is marked seen here, like the web.
// No screenshots of this screen (Android).
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../../core/config.dart';
import '../../core/lock.dart';
import '../../core/me.dart';
import '../../core/sales.dart';
import '../../core/session.dart';
import '../../ui/files.dart';
import '../../ui/kit.dart';
import '../crm/paged_rows.dart';
import 'common.dart';
import 'plan_ctx.dart';
import 'request_form.dart';

class PlanScreen extends StatefulWidget {
  final String kind;
  final int planId;
  final bool waAdd;
  final int waCount;
  const PlanScreen({super.key, this.kind = '', this.planId = 0, this.waAdd = false, this.waCount = 0});
  @override
  State<PlanScreen> createState() => _PlanScreenState();
}

class _PlanScreenState extends State<PlanScreen> {
  final key = GlobalKey<LoadViewState<PlanCtx>>();
  final tabsKey = GlobalKey(), topKey = GlobalKey();
  String tab = 'plans';
  String okId = '';
  bool unseen = false, _first = true, _kindDone = false;

  @override
  void initState() {
    super.initState();
    AppLock.secure(true);
  }

  @override
  void dispose() {
    AppLock.secure(false);
    super.dispose();
  }

  String get _okKey => 'sb-req-ok:${Me.I.slug}';

  Future<PlanCtx> _load() async {
    final shopF = Me.I.hasShop ? Api.I.get('shop.ashx', q: {'a': 'state'}).then<Json?>(asJson).catchError((_) => null) : Future<Json?>.value(null);
    final r = await Future.wait([Me.I.reload(), Api.I.get('plans.ashx'), Api.I.get('plans.ashx', q: {'mine': '1'})]);
    var shop = await shopF;
    if (shop == null && Me.I.hasShop) {
      try {
        shop = asJson(await Api.I.get('shop.ashx', q: {'a': 'state'}));
      } catch (_) {}
    }
    final c = PlanCtx(asJson(r[0]), asJson(r[1]), asJson(r[2]), shop);
    if (_first) {
      _first = false;
      try {
        okId = (await SharedPreferences.getInstance()).getString(_okKey) ?? '';
      } catch (_) {}
      // the admin's latest reply is shown on top of this page now (markReplySeen)
      await PlanReply.I.check();
      unseen = PlanReply.I.value;
      await PlanReply.I.seen();
      if (!_kindDone && (widget.kind.isNotEmpty || widget.planId > 0)) {
        _kindDone = true;
        WidgetsBinding.instance.addPostFrameCallback((_) {
          if (mounted) _doKind(c);
        });
      }
    }
    return c;
  }

  Future<void> _reload() async => key.currentState?.reload();

  // ---------- what the owner can do (doAct) ----------
  void _doKind(PlanCtx c) {
    if (noSales) return;   // the phone: the plan and usage only (../../core/sales.dart)
    if (widget.planId > 0) {
      _openRequest(c, widget.planId);
      return;
    }
    switch (widget.kind) {
      case 'renew':
      case 'upgrade':
      case 'topup':
      case 'wa':
      case 'shop':
      case 'plans':
        _doAct(c, widget.kind, add: widget.waAdd, count: widget.waCount);
    }
  }

  void _doAct(PlanCtx c, String a, {bool add = false, int count = 0}) {
    switch (a) {
      case 'plans':
        _showPlans();
      case 'upgrade':
        _openUpgrades(c);
      case 'topup':
        _openTopup(c);
      case 'wa':
        _openWa(c, add: add, count: count);
      case 'shop':
        _openRent(c);
      case 'main':   // to the main store (brands.ashx switch), on its «باقتي»
        final sh = c.plan.mOrNull('shared');
        if (sh == null) return;
        Session.I.switchStore(sh.i('id')).then((_) {
          if (mounted) context.go('/m/plan');
        }, onError: (e) {
          if (mounted) toast(context, errText(e), error: true);
        });
      case 'renew':
        final p = c.plan;
        if (p.i('id') > 0 && c.planById(p.i('id')) != null && !c.curOnce) {   // a once-only plan is never renewed: the plans instead
          _openRequest(c, p.i('id'));
        } else {
          _showPlans();
        }
    }
  }

  void _showPlans() {
    setState(() => tab = 'plans');
    WidgetsBinding.instance.addPostFrameCallback((_) {
      final cx = tabsKey.currentContext;
      if (cx != null) Scrollable.ensureVisible(cx, duration: const Duration(milliseconds: 350), alignment: .05);
    });
  }

  bool _hasPending(PlanCtx c) {
    if (c.pendingReq() == null) return false;
    toast(context, 'عندك طلب لسه بيتراجع. استنى الرد أو الغيه الأول.');
    final cx = topKey.currentContext;
    if (cx != null) Scrollable.ensureVisible(cx, duration: const Duration(milliseconds: 350));
    return true;
  }

  Future<void> _push(RequestScreen form) async {
    final sent = await Navigator.of(context).push<bool>(MaterialPageRoute(builder: (_) => form));
    if (sent == true && mounted) {
      await _reload();
      if (!mounted) return;
      final cx = topKey.currentContext;
      if (cx != null && cx.mounted) Scrollable.ensureVisible(cx, duration: const Duration(milliseconds: 350));
    }
  }

  void _openRequest(PlanCtx c, int planId, {int months = 1, Json? again}) {
    if (_hasPending(c)) return;
    final p = c.planById(planId);
    if (p == null) return;
    if (c.onceTaken(p)) {
      toast(context, 'عرض «${p.s('name')}» بيتاخد مرة واحدة بس لكل تاجر، وانت خدته قبل كده. اختار باقة تانية.');
      _showPlans();
      return;
    }
    final ch = c.changeOf(planId);
    if (ch != null && ch['blocked'] != null) {
      toast(context, ch.s('blocked'));
      return;
    }
    _push(RequestScreen(c: c, kind: 'plan', plan: p, months: months, again: again));
  }

  void _openTopup(PlanCtx c, {Json? again}) {
    if (_hasPending(c)) return;
    if (c.topupNeed == null) {
      toast(context, 'الرسايل الإضافية للباقات الشغالة بس. لو باقتك خلصت، جدّدها الأول.');
      return;
    }
    _push(RequestScreen(c: c, kind: 'topup', again: again));
  }

  void _openWa(PlanCtx c, {bool add = false, int count = 0, Json? again}) {
    if (_hasPending(c)) return;
    if (!c.planOn) {
      toast(context, c.plan.b('expired') ? 'باقتك خلصت. جدّدها الأول، وبعدها ضيف أرقام واتساب.' : 'الواتساب جوه كل الباقات. اشترك في باقة الأول وبيشتغل معاها.');
      _showPlans();
      return;
    }
    _push(RequestScreen(c: c, kind: 'wa', waAdd: add, waCount: count, again: again));
  }

  void _openRent(PlanCtx c, {Json? again}) {
    final s = c.shopSvc;
    if (s == null) {
      toast(context, 'المتاجر لسه مافتحتش.');
      return;
    }
    // more than one store on the account: the form ticks the ones that can pay, so this one being in its plan or waiting doesn't stop it
    final many = s.ls('stores').length > 1 && s.ls('stores').any((x) => x.b('can'));
    if (!many && (s.b('inPlan') || s.b('admin'))) {
      toast(context, 'المتجر جوه باقتك.');
      return;
    }
    if (!many && s.b('pending')) {
      toast(context, 'طلبك مستني موافقة الإدارة.');
      return;
    }
    if (!(s.n('price') > 0)) {
      toast(context, 'سعر المتجر لسه ماتحددش. كلّمنا.', error: true);
      return;
    }
    if (!many && _hasPending(c)) return;
    _push(RequestScreen(c: c, kind: 'shop', again: again));
  }

  /// a rejected request again: the same choice in the form, ready to fix and send
  void _resend(PlanCtx c, Json r) {
    switch (r.s('kind')) {
      case 'shop':
        _openRent(c, again: r);
      case 'wa':
        _openWa(c, again: r);
      case 'topup':
        _openTopup(c, again: r);
      default:
        if (c.planById(r.i('planId')) == null) {
          toast(context, 'الباقة دي مش متاحة دلوقتي، اختار باقة تانية.');
          _showPlans();
          return;
        }
        _openRequest(c, r.i('planId'), months: r.i('months') > 0 ? r.i('months') : 1, again: r);
    }
  }

  Future<void> _cancel(Json r) async {
    if (!await confirm(context, title: 'تلغي الطلب ده؟', ok: 'الغيه', cancel: 'سيبه', danger: true)) return;
    try {
      await Api.I.post('plans.ashx', {'id': r.i('id')}, q: {'action': 'cancel'});
      if (!mounted) return;
      toast(context, 'اتلغى الطلب');
      await _reload();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  Future<void> _okLive(Json r) async {
    setState(() => okId = r.s('id'));
    try {
      (await SharedPreferences.getInstance()).setString(_okKey, r.s('id'));
    } catch (_) {}
  }

  // ---------- the screen ----------
  @override
  Widget build(BuildContext context) {
    return SbPage(
      title: 'باقتي',
      actions: [
        if (!noSales)
          TextButton.icon(
            onPressed: () => waUs(context, 'أهلاً، عندي سؤال عن باقات Sellybot لمتجر ${storeTag()}'),
            icon: const Icon(Icons.chat_rounded, color: Color(0xFF1FAE55), size: 19),
            label: const Text('كلّمنا'),
          ),
      ],
      body: LoadView<PlanCtx>(
        key: key,
        load: _load,
        builder: (context, c, reload) {
          final s = Sb.of(context);
          final live = c.liveReq(okId);
          // the phone app sells nothing (../../core/sales.dart): the plan, its dates and the usage only
          if (noSales) {
            return ListView(
              physics: const AlwaysScrollableScrollPhysics(),
              padding: const EdgeInsets.fromLTRB(16, 4, 16, 96),
              children: [
                Text('باقتك ومواعيدها واستهلاكك.', style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.55)),
                const SizedBox(height: 12),
                _myPlan(context, c),
                ..._perks(context, c),
              ],
            );
          }
          return ListView(
            physics: const AlwaysScrollableScrollPhysics(),
            padding: const EdgeInsets.fromLTRB(16, 4, 16, 96),
            children: [
              Text('كل حاجة عن اشتراكك في مكان واحد: باقتك ومواعيدها، طلباتك وردود الإدارة عليها، وسجل اللي دفعته.', style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.55)),
              const SizedBox(height: 12),
              SizedBox(key: topKey, height: 0),
              if (live != null) ...[_live(context, c, live), const SizedBox(height: 12)],
              _myPlan(context, c),
              ..._perks(context, c),
              const SizedBox(height: 18),
              const Text('عايز تعمل إيه؟', style: TextStyle(fontSize: 17, fontWeight: FontWeight.w700)),
              const SizedBox(height: 8),
              ..._acts(context, c),
              if (_rentShown(c)) _rent(context, c),
              // a second store's plan is the main store's (ShopBrands.Ride), so its invites are there
              if (c.referral != null && c.referral!.n('egp') > 0 && c.plan.mOrNull('shared') == null) ...[const SizedBox(height: 12), _ref(context, c)],
              const SizedBox(height: 18),
              KeyedSubtree(
                key: tabsKey,
                child: Chips<String>(
                  values: const ['plans', 'reqs', 'subs'],
                  selected: tab,
                  label: (v) => v == 'plans' ? '💎 الباقات' : v == 'reqs' ? '📨 طلباتي والردود' : '🧾 سجل اشتراكاتي',
                  count: (v) => v == 'reqs' ? c.requests.length : v == 'subs' ? c.subs.length : 0,
                  onSelect: (v) => setState(() => tab = v),
                ),
              ),
              const SizedBox(height: 12),
              if (tab == 'plans') ..._plans(context, c),
              if (tab == 'reqs') ..._reqs(context, c),
              if (tab == 'subs') ..._subs(context, c),
            ],
          );
        },
      ),
    );
  }

  // ---------- the latest request as a tracker (renderLive) ----------
  Widget _live(BuildContext context, PlanCtx c, Json r) {
    final s = Sb.of(context), t = rqType(r);
    final ok = r.s('status') == 'approved', bad = r.s('status') == 'rejected', pend = r.s('status') == 'pending', top = r.s('kind') == 'topup';
    final k = r.s('kind');
    final meta = [
      'بعته ${dateAr(r.s('at'))}',
      egp(r.n('amount')),
      if (r.n('refAmount') > 0) '🎁 خصم دعوة تاجر ${egp(r.n('refAmount'))}',
      if (r.n('couponAmount') > 0) '🎟️ كوبون ${r.s('couponCode')} −${egp(r.n('couponAmount'))}',
      if (r.s('method').isNotEmpty) r.s('method'),
      if (r.s('refNo').isNotEmpty) 'الرقم المرجعي: ${r.s('refNo')}' else if (r.s('ref').isNotEmpty) 'رقم العملية: ${r.s('ref')}',
    ].join(' · ');
    final shot = 'أهلاً، بعت طلب ${k == 'shop' ? 'إيجار المتجر' : k == 'wa' ? 'أرقام واتساب زيادة' : k == 'upgrade' ? 'ترقية لباقة ${r.s('plan')}' : top ? 'رسايل إضافية لباقة ${r.s('plan')}' : 'باقة ${r.s('plan')} (${monthsAr(r.i('months'))})'}'
        ' لمتجر ${storeTag()}${r.s('refNo').isNotEmpty ? '، والرقم المرجعي ${r.s('refNo')}' : ''}، ودي صورة التحويل:';
    final col = ok ? s.ok : bad ? s.err : t.color;
    return CardBox(
      border: col.withValues(alpha: .45),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        if (unseen && !pend) Padding(padding: const EdgeInsets.only(bottom: 8), child: Align(alignment: AlignmentDirectional.centerStart, child: Pill('🆕 رد جديد من الإدارة', color: s.brand, solid: true))),
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          _icon(t),
          const SizedBox(width: 10),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text('${pend ? 'طلبك بيتراجع' : 'رد الإدارة على طلبك'} · ${t.name}', style: TextStyle(color: s.muted, fontSize: 12.5)),
              Text(reqTitle(r), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15.5)),
              Text(meta, style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
            ]),
          ),
          const SizedBox(width: 6),
          Pill(ok ? (top ? '✅ اتضاف' : '✅ اتفعّل') : bad ? '✕ اترفض' : '⏳ بيتراجع', color: ok ? s.ok : bad ? s.err : s.warn),
        ]),
        const SizedBox(height: 12),
        _Steps(steps: [
          ('✓', 'بعت الطلب', ago(r.s('at')), 'done'),
          (pend ? '🔎' : '✓', 'الإدارة بتراجع التحويل', pend ? 'دلوقتي' : dateAr(r.s('decidedAt')), pend ? 'cur' : 'done'),
          (
            ok ? '✓' : bad ? '✕' : '٣',
            ok ? (top ? 'الرسايل اتضافت' : 'اتفعّل') : bad ? 'اترفض' : top ? 'الرسايل تتضاف' : 'التفعيل',
            pend ? 'أول ما نتأكد من الدفع' : ago(r.s('decidedAt')),
            ok ? 'done' : bad ? 'bad' : '',
          ),
        ]),
        if (bad || r.s('adminNote').isNotEmpty) ...[const SizedBox(height: 10), _Reply(r)],
        if (ok) ...[const SizedBox(height: 10), Note(resultLine(c, r), color: s.ok)],
        const SizedBox(height: 12),
        if (pend) ...[
          Wrap(spacing: 8, runSpacing: 8, children: [
            FilledButton.icon(
              style: FilledButton.styleFrom(backgroundColor: const Color(0xFF1FAE55)),
              onPressed: () => waUs(context, shot),
              icon: const Icon(Icons.chat_rounded, size: 18),
              label: const Text('ابعت صورة التحويل'),
            ),
            OutlinedButton(onPressed: () => _cancel(r), child: const Text('إلغاء الطلب')),
          ]),
          const SizedBox(height: 6),
          Text(
              k == 'shop'
                  ? 'الإدارة هتفعّل متجرك أول ما تتأكد من الدفع.'
                  : k == 'wa'
                      ? 'الإدارة هتفعّل الأرقام الزيادة أول ما تتأكد من الدفع.'
                      : top
                          ? 'الإدارة هتضيف الرسايل أول ما تتأكد من الدفع.'
                          : 'الإدارة هتفعّل الباقة أول ما تتأكد من الدفع.',
              style: TextStyle(color: s.muted, fontSize: 12.5)),
        ] else if (bad)
          Wrap(spacing: 8, runSpacing: 8, children: [
            FilledButton(onPressed: () => _resend(c, r), child: const Text('✏️ عدّل وابعت الطلب تاني')),
            OutlinedButton(
                onPressed: () => waUs(context, 'أهلاً، طلب ${reqTitle(r)} لمتجر ${storeTag()} اترفض، وعندي سؤال عن السبب:'), child: const Text('💬 اسألنا على واتساب')),
          ])
        else
          Align(alignment: AlignmentDirectional.centerStart, child: OutlinedButton(onPressed: () => _okLive(r), child: const Text('تمام 👍'))),
      ]),
    );
  }

  Widget _icon(ReqKind t, {double size = 40}) => Container(
        width: size,
        height: size,
        alignment: Alignment.center,
        decoration: BoxDecoration(color: t.color.withValues(alpha: .14), shape: BoxShape.circle),
        child: Text(t.icon, style: TextStyle(fontSize: size * .45)),
      );

  // ---------- the plan now (renderMyPlan) ----------
  Widget _myPlan(BuildContext context, PlanCtx c) {
    final s = Sb.of(context), p = c.plan, tu = c.usage;
    // the trial's ring = the messages it used (the server says 100 once the days are over: «100%» over «٠ رسالة», the CRO review)
    final pct = tu.b('trial') ? (tu.i('trialUsed') * 100 / (tu.i('msgLimit') > 0 ? tu.i('msgLimit') : 500)).clamp(0, 100).round() : tu.n('pct').round();
    final red = Pill(p.s('name').isEmpty ? 'التجربة خلصت' : 'الاشتراك خلص', color: s.err);
    final status = p.s('name').isEmpty
        ? (tu.b('trialEnded') ? red : Pill(tu.b('trialWaits') ? 'تجربة مجانية · أيامها بتبدأ مع أول ربط' : 'تجربة مجانية · فاضل ${plural(tu.i('trialDaysLeft'), 'يوم واحد', 'يومين', 'أيام', 'يوم')}', color: s.info))
        : p.b('expired')
            ? red
            : p.m('salla').b('renews') ? Pill('شغالة · بتتجدد من سلة', color: s.ok) : Pill('شغالة · فاضل ${plural(p.i('daysLeft'), 'يوم واحد', 'يومين', 'أيام', 'يوم')}', color: s.ok);
    // paid for in Salla (SallaPlan.cs): it renews there by itself, or it was cancelled there
    final salla = p.mOrNull('salla'), renews = salla != null && salla.b('renews') && !p.b('expired');
    final line = salla != null && !p.b('expired')
        ? (renews
            ? 'اشتراكك من سلة وبيتجدد لوحده يوم ${dateAr(salla.s('endsAt'))}. تغييره أو إلغاؤه من صفحة تطبيق Sellybot في لوحة متجرك على سلة.'
            : 'بتخلص يوم ${dateAr(p.s('endsAt'))}، ومش هتتجدد لوحدها. اشتراكك من سلة، وتفاصيله في صفحة تطبيق Sellybot في لوحة متجرك هناك.')
        : p.s('name').isNotEmpty
        ? (c.curOnce
            // «عرض الشهرين»: one period, never renewed
            ? (p.b('expired')
                ? 'خلصت يوم ${dateAr(p.s('endsAt'))}. العرض ده مرة واحدة ومابيتجددش، والمساعد متوقف${noSales ? '.' : ' لحد ما تشترك في باقة تانية.'}'
                : 'بتخلص يوم ${dateAr(p.s('endsAt'))}. العرض ده مرة واحدة ومابيتجددش، فبعدها المساعد بيتوقف${noSales ? '.' : ' لحد ما تشترك في باقة تانية.'}')
            : p.b('expired') ? 'خلصت يوم ${dateAr(p.s('endsAt'))}. المساعد متوقف لحد ما تجدد.' : 'بتخلص يوم ${dateAr(p.s('endsAt'))}، وبعدها المساعد بيتوقف لحد ما تجدد.')
        : tu.b('trialEnded')
            ? 'التجربة المجانية خلصت يوم ${dateAr(tu.s('trialEnds'))}، والمساعد واقف ومش بيرد على زباينك.${noSales ? '' : ' اختار باقة من تحت ويرجع يشتغل على طول.'}'
            : tu.b('trialWaits')
                ? 'تجربة مجانية لمدة ${plural(tu.i('trialDays') > 0 ? tu.i('trialDays') : 3, 'يوم واحد', 'يومين', 'أيام', 'يوم')}، مرة واحدة بس، وفيها ${fmt(tu.i('msgLimit'))} رسالة. أيامها بتبدأ تتعد من أول ما تربط واتساب أو ماسنجر أو إنستجرام أو تيليجرام، عشان تشوف المساعد بيرد على زباينك بنفسك.${noSales ? '' : ' بعدها المساعد بيقف لحد ما تشترك في باقة.'}'
            : 'تجربة مجانية لمدة ${plural(tu.i('trialDays') > 0 ? tu.i('trialDays') : 7, 'يوم واحد', 'يومين', 'أيام', 'يوم')}، مرة واحدة بس: ${fmt(tu.i('msgLimit'))} رسالة لحد يوم ${dateAr(tu.s('trialEnds'))} عشان تختبر المساعد على داتا متجرك.${noSales ? '' : ' بعدها المساعد بيقف لحد ما تشترك في باقة.'}';
    final next = p.mOrNull('next');
    final trial = tu.b('trial');
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text('باقتك الحالية', style: TextStyle(color: s.muted, fontSize: 13)),
        Text(p.s('name').isNotEmpty ? p.s('name') : 'التجربة المجانية', style: const TextStyle(fontSize: 22, fontWeight: FontWeight.w800)),
        const SizedBox(height: 4),
        Align(alignment: AlignmentDirectional.centerStart, child: status),
        const SizedBox(height: 8),
        Text(line, style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.6)),
        if (p.s('name').isNotEmpty && !p.b('expired') && pct >= 80)
          Padding(padding: const EdgeInsets.only(top: 6), child: Text(
              c.pool
                  ? (pct >= 100
                      ? (noSales ? '⛔ رصيد باقتك خلص والمساعد واقف.' : '⛔ رصيد باقتك خلص والمساعد واقف. اشترك في باقة جديدة وبتبدأ فورًا برصيدها كامل، أو زوّد رسايل.')
                      : '⚠️ رصيد باقتك قرب يخلص. الرصيد ده للمدة كلها ومابيتجددش أول الشهر.')
                  : noSales
                      ? '⚠️ رصيد الشهر ده قرب يخلص.'
                      : '⚠️ رصيد الشهر ده قرب يخلص. زوّد الرصيد عشان المساعد مايقفش قبل آخر الشهر.',
              style: TextStyle(color: s.warn, fontSize: 13.5, height: 1.55))),
        if (next != null)
          Padding(
            padding: const EdgeInsets.only(top: 6),
            child: richText(context, '⬇️ من يوم **${dateAr(next.s('startsAt'))}** هتبدأ باقة **${next.s('name')}** لحد يوم ${dateAr(next.s('endsAt'))}. لحد كده باقتك الحالية شغالة بكل مميزاتها.',
                style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.55)),
          ),
        const SizedBox(height: 14),
        // the messages in a panel of their own, what's left as the big number (the web's .mp-b, 2026-12-03)
        Container(
          padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 14),
          decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(16), border: Border.all(color: s.line)),
          child: Row(mainAxisAlignment: MainAxisAlignment.center, children: [
            _Ring(value: pct.toDouble(), label: trial ? 'من رسايل التجربة' : c.pool ? 'من رصيد الباقة' : 'من رصيد الشهر'),
            const SizedBox(width: 18),
            Flexible(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(trial ? 'فاضلك في التجربة' : c.pool ? 'فاضلك في باقتك' : 'فاضلك الشهر ده', style: TextStyle(color: s.muted, fontSize: 13)),
                Text.rich(TextSpan(children: [
                  TextSpan(text: fmt(tu.i('msgLeft')), style: const TextStyle(fontSize: 26, fontWeight: FontWeight.w700)),
                  TextSpan(text: ' رسالة', style: TextStyle(color: s.muted, fontSize: 14, fontWeight: FontWeight.w600)),
                ])),
                richText(context, 'استخدمت **${fmt(trial ? tu.i('trialUsed') : msgUsedOf(tu))}** من ${fmt(tu.i('msgLimit'))} رسالة${trial ? '' : c.pool ? '، رصيد واحد للمدة كلها' : ' الشهر ده'}', style: TextStyle(color: s.muted, fontSize: 13)),
                if (!trial && tu.n('weight') > 1.05) Text(weightNote(tu), style: TextStyle(color: s.muted, fontSize: 12.5)),
                if (tu.n('extra') > 0) Text(c.pool ? '➕ فيه رصيد إضافي' : '➕ فيه رصيد إضافي الشهر ده', style: TextStyle(color: s.muted, fontSize: 13)),
              ]),
            ),
          ]),
        ),
        ..._dates(context, c),
      ]),
    );
  }

  // «📅 مواعيدك»: every date that matters to this store, each with how much of its time is left
  List<Widget> _dates(BuildContext context, PlanCtx c) {
    final p = c.plan, tu = c.usage, sv = c.waSvc(), out = <Widget>[];
    Widget chip(String ic, String title, String sub, double? leftPct, bool warn, Color col) => _DateRow(icon: ic, title: title, sub: sub, left: leftPct, warn: warn, color: col);
    if (p.s('name').isNotEmpty) {
      final pl = c.planById(p.i('id'));
      final dur = pl != null && pl.i('durationDays') > 0 ? pl.i('durationDays') : 30;
      out.add(chip('💎', '${p.b('expired') ? 'باقتك خلصت يوم ' : 'باقتك بتخلص يوم '}${dateAr(p.s('endsAt'))}', p.b('expired') ? 'المساعد واقف لحد ما تجدّد' : 'فاضل ${plural(p.i('daysLeft'), 'يوم واحد', 'يومين', 'أيام', 'يوم')}',
          p.b('expired') ? 0 : p.i('daysLeft') * 100 / dur, p.b('expired') || p.i('daysLeft') <= 5, const Color(0xFF3B82F6)));
      // «السعر القديم»: its first months on this plan at the price it paid before the offer ended
      final lk = c.priceLock;
      if (!noSales && lk != null && lk.i('planId') == p.i('id') && lk.i('left') > 0 && (parseIso(lk.s('expiresAt'))?.isAfter(DateTime.now()) ?? false)) {
        out.add(chip('🔒', 'بتجدد بسعرك القديم: ${egp(lk.n('price'))}${lk.n('regular') > lk.n('price') ? ' بدل ${nf(lk.n('regular'))}' : ''}',
            'فاضلك ${monthsAr(lk.i('left'))} بالسعر ده (من أول ${monthsAr(lk.i('months'))} في باقتك)', lk.i('left') * 100 / (lk.i('months') < 1 ? 1 : lk.i('months')), false, const Color(0xFF16A34A)));
      }
      // the month's messages start again on the 1st, while the plan still runs then
      final d = DateTime.now(), nm = DateTime(d.year, d.month + 1, 1);
      if (c.pool && !p.b('expired')) {
        // one balance for the whole period (2026-12-16): nothing starts again on the 1st
        out.add(chip('💬', 'رصيد الرسايل واحد لحد آخر باقتك', 'فاضلك ${fmt(tu.i('msgLeft'))} من ${fmt(tu.i('msgLimit'))} رسالة${tu.n('pct') >= 100 ? '' : '، استخدمهم براحتك'}', 100 - tu.n('pct'), tu.n('pct') >= 80, const Color(0xFF0EA5A4)));
      } else if (!p.b('expired') && (parseIso(p.s('endsAt'))?.isAfter(nm) ?? false)) {
        out.add(chip('🔄', 'رصيد الرسايل بيتجدد يوم ${dateAr(nm.toIso8601String())}', 'فاضلك ${fmt(tu.i('msgLeft'))} رسالة الشهر ده', 100 - tu.n('pct'), tu.n('pct') >= 80, const Color(0xFF0EA5A4)));
      }
      final next = p.mOrNull('next');
      if (next != null) out.add(chip('⬇️', 'باقة ${next.s('name')} بتبدأ يوم ${dateAr(next.s('startsAt'))}', 'لحد يوم ${dateAr(next.s('endsAt'))}', null, false, const Color(0xFF64748B)));
    } else if (tu.b('trialWaits')) {   // its days start at the first channel link
      out.add(chip('🎁', 'التجربة ${plural(tu.i('trialDays') > 0 ? tu.i('trialDays') : 3, 'يوم واحد', 'يومين', 'أيام', 'يوم')} بتبدأ مع أول ربط', 'اربط واتساب أو ماسنجر أو إنستجرام', 100, false, Sb.of(context).brand));
    } else if (tu.s('trialEnds').isNotEmpty) {
      out.add(chip('🎁', '${tu.b('trialEnded') ? 'التجربة خلصت يوم ' : 'التجربة بتخلص يوم '}${dateAr(tu.s('trialEnds'))}',
          tu.b('trialEnded') ? (noSales ? 'المساعد واقف' : 'اختار باقة والمساعد يرجع يرد') : 'فاضل ${plural(tu.i('trialDaysLeft'), 'يوم واحد', 'يومين', 'أيام', 'يوم')} · مرة واحدة بس', tu.b('trialEnded') ? 0 : tu.i('trialDaysLeft') * 100 / (tu.i('trialDays') > 0 ? tu.i('trialDays') : 7),
          tu.b('trialEnded') || tu.i('trialDaysLeft') <= 5, Sb.of(context).brand));
    }
    if (sv.n('price') > 0 && !sv.b('always') && sv.s('until').isNotEmpty) {
      final warnDays = sv.i('warnDays') > 0 ? sv.i('warnDays') : 2, days = sv.i('days') > 0 ? sv.i('days') : 30;
      out.add(chip(
          '📱',
          sv.b('inPlan') ? 'الواتساب جوه باقتك لحد يوم ${dateAr(sv.s('until'))}' : '${sv.b('on') ? 'الواتساب شغال لحد يوم ' : 'الواتساب وقف يوم '}${dateAr(sv.s('until'))}',
          sv.b('inPlan') ? 'بيتجدد مع الباقة' : sv.b('on') ? 'فاضل ${plural(sv.i('daysLeft'), 'يوم واحد', 'يومين', 'أيام', 'يوم')}، وبعدها مع باقتك' : 'المساعد مش بيرد على واتساب متجرك',
          sv.b('on') ? sv.i('daysLeft') * 100 / days : 0,
          !sv.b('on') || sv.i('daysLeft') <= warnDays,
          const Color(0xFF1FAE55)));
    }
    if (out.isEmpty) return const [];
    return [const Divider(height: 26), const Text('📅 مواعيدك', style: TextStyle(fontWeight: FontWeight.w700)), const SizedBox(height: 6), ...out];
  }

  // ---------- «🎁 هدية «متجري» والتجربة المجانية» (renderPerks) ----------
  // «متجري»'s first month free with any plan, once per store (me.rentGift: offer / waiting / given, RentGift.cs), and the trial a new
  // account gets now (plans.ashx trial; 7 days since 2026-12-01, older accounts keep theirs). The phone sells nothing: no «اشترك» there.
  List<Widget> _perks(BuildContext context, PlanCtx c) {
    final s = Sb.of(context), p = c.plan, tu = c.usage, tr = c.pd.mOrNull('trial'), g = c.me.mOrNull('rentGift');
    if (tr == null) return const [];
    String dd(int n) => plural(n, 'يوم واحد', 'يومين', 'أيام', 'يوم');
    final t = tr.i('days'), rows = <Widget>[];
    Widget row(Color col, String ic, String title, String sub, [String btn = '', VoidCallback? go]) => Container(
          margin: const EdgeInsets.only(top: 8),
          padding: const EdgeInsets.all(12),
          decoration: BoxDecoration(color: col.withValues(alpha: .08), borderRadius: BorderRadius.circular(14), border: Border.all(color: col.withValues(alpha: .35))),
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(ic, style: const TextStyle(fontSize: 22)),
              const SizedBox(width: 10),
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(title, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
                  const SizedBox(height: 2),
                  Text(sub, style: TextStyle(color: s.muted, fontSize: 13, height: 1.6)),
                ]),
              ),
            ]),
            if (btn.isNotEmpty && go != null) Align(alignment: AlignmentDirectional.centerEnd, child: TextButton(onPressed: go, child: Text(btn))),
          ]),
        );
    final state = g?.s('state') ?? '';
    if (g != null && state.isNotEmpty) {
      final gd = g.i('days') > 0 ? g.i('days') : 30, first = gd == 30 ? 'أول شهر' : 'أول ${dd(gd)}';
      void shop() => context.push('/m/shop-home');
      if (state == 'given') {
        rows.add(row(s.ok, '✅', 'خدت $first من «متجري» ببلاش',
            'هدية اشتراكك في ${g.s('plan').isNotEmpty ? '«${g.s('plan')}»' : 'باقتك'}${g.s('until').isNotEmpty ? '، ومتجرك مفتوح بيها لحد يوم ${dateAr(g.s('until'))}' : ''}. الهدية مرة واحدة لكل متجر${noSales ? '.' : '، وبعدها بتجدد الإيجار من «متجري».'}',
            '🏪 افتح «متجري»', shop));
      } else if (state == 'waiting') {
        final pn = g.s('plan').isNotEmpty ? g.s('plan') : p.s('name');
        rows.add(row(const Color(0xFFE8A33D), '🎁', '«متجري» ببلاش $first مع باقتك',
            'اشتراكك في «$pn» معاه $first من «متجري» ببلاش، مرة واحدة. الشهر بيبدأ من يوم ما الإدارة توافق على متجرك وتفتحه${noSales ? '.' : '، وبعده بتدفع الإيجار العادي.'}',
            '🏪 كمّل متجرك', shop));
      } else if (!noSales) {
        rows.add(row(const Color(0xFFE8A33D), '🎁', '«متجري» ببلاش $first مع أي باقة',
            'اشترك في أي باقة، و$first من «متجري» (متجرك الأونلاين باسمك) هدية مننا، مرة واحدة لكل متجر. الشهر بيبدأ من يوم ما متجرك يتفتح، وبعده بتدفع الإيجار العادي.',
            '💎 شوف الباقات', () => _doAct(c, 'plans')));
      }
    }
    final mine = tu.i('trialDays') > 0 ? tu.i('trialDays') : t;
    const blue = Color(0xFF3B82F6);
    if (p.s('name').isEmpty && tu.b('trial') && !tu.b('trialEnded')) {
      rows.add(row(blue, '⏳', 'التجربة المجانية بقت ${dd(t)}',
          mine > t
              ? 'حسابك اتعمل قبل التغيير، فتجربتك فضلت ${dd(mine)} زي ما اتوعدت: لحد يوم ${dateAr(tu.s('trialEnds'))}${noSales ? '.' : '، وبعدها الحساب بيتقفل لحد ما تشترك في باقة.'}'
              : 'تجربتك ${dd(mine)} و${fmt(tu.i('msgLimit'))} رسالة، مرة واحدة بس، ${tu.b('trialWaits') ? 'وأيامها بتبدأ تتعد من أول ما تربط واتساب أو ماسنجر أو إنستجرام أو تيليجرام' : 'لحد يوم ${dateAr(tu.s('trialEnds'))}'}.${noSales ? '' : ' بعدها الحساب بيتقفل لحد ما تشترك في باقة.'}'));
    } else if (p.s('name').isEmpty && tu.b('trialEnded')) {
      rows.add(row(blue, '⏳', 'التجربة المجانية ${dd(t)}',
          'تجربتك خلصت يوم ${dateAr(tu.s('trialEnds'))}${noSales ? '.' : '، والحساب مقفول لحد ما تشترك في باقة. اشترك والمساعد يرجع يرد على زباينك أول ما الإدارة توافق.'}'));
    } else if (p.s('name').isNotEmpty) {
      rows.add(row(blue, '⏳', 'التجربة المجانية بقت ${dd(t)}', 'الحسابات الجديدة بتبدأ بـ ${dd(t)} و${fmt(tr.i('messages'))} رسالة ببلاش، مرة واحدة. باقتك مش بتتأثر بالتغيير ده.'));
    }
    if (rows.isEmpty) return const [];
    return [
      const SizedBox(height: 12),
      CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Text(g != null && state.isNotEmpty && (state != 'offer' || !noSales) ? '🎁 هدية «متجري» والتجربة المجانية' : '⏳ التجربة المجانية', style: TextStyle(fontWeight: FontWeight.w700, color: s.muted, fontSize: 13.5)),
          ...rows,
        ]),
      ),
    ];
  }

  // ---------- «عايز تعمل إيه؟» (renderActs) ----------
  List<Widget> _acts(BuildContext context, PlanCtx c) {
    final p = c.plan, tu = c.usage, nd = c.topupNeed, ups = c.upgrades(), pend = c.pendingReq() != null;
    final a = <({String k, String ic, String t, String s, bool main})>[];
    void act(String k, String ic, String t, String s, [bool main = false]) => a.add((k: k, ic: ic, t: t, s: s, main: main));
    if (p.s('name').isEmpty) {
      act('plans', '💎', tu.b('trialEnded') ? 'اختار باقتك' : 'اشترك في باقة',
          tu.b('trialEnded') ? 'التجربة خلصت والمساعد واقف. اختار باقة ويرجع يرد على زباينك أول ما الإدارة توافق.' : 'قبل ما التجربة تخلص، عشان المساعد مايقفش عن زباينك. شوف الباقات واختار اللي على أدّك.', true);
    } else {
      final there = p.m('salla').b('renews') && !p.b('expired');   // Salla renews it: nothing to buy here but extra messages and numbers
      if (there) {
      } else if (c.curOnce) {
        // «عرض الشهرين» is never renewed: the next plan instead
        act('plans', '💎', p.b('expired') || c.poolOut ? 'اختار باقتك' : 'اختار الباقة اللي هتكمّل بيها',
            c.poolOut
                ? 'رسايل عرض «${p.s('name')}» خلصت والمساعد واقف. اختار باقة وبتبدأ برصيدها كامل أول ما الإدارة توافق.'
                : p.b('expired')
                ? 'عرض «${p.s('name')}» خلص يوم ${dateAr(p.s('endsAt'))}، وهو مرة واحدة ومابيتجددش. اختار باقة والمساعد يرجع يرد أول ما الإدارة توافق.'
                : 'عرض «${p.s('name')}» مرة واحدة ومابيتجددش، وبيخلص يوم ${dateAr(p.s('endsAt'))}. اختار باقتك الجاية قبلها عشان المساعد مايقفش.',
            p.b('expired') || c.poolOut || p.i('daysLeft') <= 5);
      } else {
        act('renew', '🔁', p.b('expired') ? 'جدّد باقتك' : 'جدّد قبل ميعادها',
            p.b('expired') ? 'المساعد واقف من يوم ${dateAr(p.s('endsAt'))}. جدّد ويرجع يشتغل أول ما الإدارة توافق.' : 'المدة الجديدة بتبدأ بعد يوم ${dateAr(p.s('endsAt'))}، فمش هتخسر ولا يوم.',
            p.b('expired') || p.i('daysLeft') <= 5);
      }
      if (ups.isNotEmpty && !p.b('expired') && !there) act('upgrade', '⬆️', 'رقّي باقتك', c.pool ? 'تنقل لباقة شهرية من النهارده، وبنخصم من تمنها اللي فاضلك في باقتك.' : 'رسايل ومميزات أكتر من النهارده، وبتدفع فرق السعر عن الأيام الباقية بس.');
      if (nd != null) {
        final end = c.pool ? 'لآخر الباقة' : 'لآخر الشهر';
        final sug = nd.ls('options').where((o) => o.b('suggest')).firstOrNull;
        // one balance to the plan's end: at a fast pace the messages he'd need cost more than a whole new plan, so say that instead
        final prices = [for (final x in c.plans) if (!x.b('once')) x.n('finalPrice')]..sort();
        final least = prices.isEmpty ? 0.0 : prices.first;
        final dear = c.pool && nd.i('need') > 0 && sug != null && least > 0 && sug.n('price') >= least;
        act(
            'topup',
            '➕',
            c.pool ? 'زوّد رسايل لباقتك' : 'زوّد رسايل للشهر ده',
            dear
                ? 'على أد استهلاكك هتحتاج رسايل كتير $end، فباقة جديدة غالبًا أوفر لك من ${egp(least)}. ولو محتاج عدد بسيط، زوّده من هنا.'
                : nd.i('need') > 0 && sug != null
                ? 'على أد استهلاكك محتاج حوالي ${fmt(nd.i('need'))} رسالة $end. نقترح ${fmt(sug.i('msgs'))} رسالة بـ ${egp(sug.n('price'))}.'
                : 'رصيدك غالبًا هيكفيك $end، ولو حابب تحتاط زوّد شوية بنفس سعر الرسالة في باقتك.',
            !dear && nd.i('need') > 0 && tu.n('pct') >= 80);
      }
      if (p.b('expired') && !c.curOnce) act('plans', '🔀', 'غيّر لباقة تانية', 'شوف كل الباقات واختار اللي على أد استهلاكك.');
    }
    // a merchant's second store rides the main store's plan (ShopBrands.Ride): plans, renewals and extra messages are asked there
    final shared = p.mOrNull('shared');
    if (shared != null) {
      a.removeWhere((x) => x.k != 'wa');
      a.insert(0, (k: 'main', ic: '🏪', t: 'باقتك من متجرك «${shared.s('name')}»', s: 'المتجر ده ماشي على باقة «${shared.s('name')}» والرصيد واحد للمتجرين. الاشتراك والتجديد وزيادة الرصيد من هناك.', main: true));
    }
    final s = Sb.of(context);
    return [
      for (final x in a)
        Padding(
          padding: const EdgeInsets.only(bottom: 10),
          child: CardBox(
            color: x.main ? s.brand.withValues(alpha: .08) : null,
            border: x.main ? s.brand.withValues(alpha: .5) : null,
            onTap: () => _doAct(c, x.k),
            child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(x.ic, style: const TextStyle(fontSize: 24)),
              const SizedBox(width: 12),
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(x.t, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15.5)),
                  const SizedBox(height: 2),
                  Text(x.s, style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
                  const SizedBox(height: 6),
                  Text(pend ? '⏳ استنى رد طلبك الأول' : x.k == 'plans' ? 'شوف الباقات ←' : 'ابدأ ←', style: TextStyle(color: pend ? s.muted : s.brand, fontWeight: FontWeight.w600, fontSize: 13)),
                ]),
              ),
            ]),
          ),
        ),
    ];
  }

  // higher plans with what each one adds and the price difference (openUpgrades)
  void _openUpgrades(PlanCtx c) {
    final ups = c.upgrades();
    if (ups.isEmpty) {
      _showPlans();
      return;
    }
    final p = c.plan, cur = c.planById(p.i('id')), cm = cur != null ? c.planMsgs(cur) : 0;
    showModalBottomSheet<void>(
      context: context,
      isScrollControlled: true,
      showDragHandle: true,
      builder: (sheet) {
        final s = Sb.of(sheet);
        return SafeArea(
          child: ConstrainedBox(
            constraints: BoxConstraints(maxHeight: MediaQuery.sizeOf(sheet).height * .85),
            child: ListView(shrinkWrap: true, padding: const EdgeInsets.fromLTRB(16, 0, 16, 20), children: [
              const Text('⬆️ رقّي باقتك', style: TextStyle(fontSize: 18, fontWeight: FontWeight.w800)),
              const SizedBox(height: 4),
              richText(sheet, 'الباقة الأعلى بتشتغل أول ما الإدارة توافق، وميعاد تجديدك بيفضل يوم **${dateAr(p.s('endsAt'))}**. ${c.pool ? 'بتدفع تمن الـ ${fmt(p.i('daysLeft'))} يوم الباقيين بعد ما نخصم اللي فاضلك في باقتك.' : 'بتدفع فرق السعر عن الـ ${fmt(p.i('daysLeft'))} يوم الباقيين بس.'}',
                  style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.6)),
              const SizedBox(height: 12),
              if (cur != null)
                CardBox(
                  color: s.soft,
                  child: Row(children: [
                    Expanded(
                      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        Text('باقتك دلوقتي', style: TextStyle(color: s.muted, fontSize: 12)),
                        Text(cur.s('name'), style: const TextStyle(fontWeight: FontWeight.w700)),
                        Text('${fmt(cm)} ${c.msgsPer(cur)} · ${egp(cur.n('finalPrice'))} ${perDur(cur.i('durationDays'))}', style: TextStyle(color: s.muted, fontSize: 12.5)),
                      ]),
                    ),
                    Pill('باقتك', color: s.ok),
                  ]),
                ),
              for (final x in ups) ...[
                const SizedBox(height: 10),
                Builder(builder: (_) {
                  final ch = c.changeOf(x.i('id'))!, m = c.planMsgs(x);
                  // a month against a month: «عرض الشهرين» counts its whole period
                  final cmM = cur != null && c.poolPlan(cur) ? cm * 30 / (cur.i('durationDays') > 0 ? cur.i('durationDays') : 30) : cm.toDouble(), times = cmM > 0 ? m / cmM : 0.0;
                  final plus = cur != null ? x.ss('features').where((f) => !cur.ss('features').contains(f)).take(3).toList() : <String>[];
                  return CardBox(
                    child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                      Row(children: [
                        Expanded(
                          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                            Text('رقّي لـ', style: TextStyle(color: s.muted, fontSize: 12)),
                            Text(x.s('name'), style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 16)),
                            Text('${fmt(m)} ${c.msgsPer(x)}${times >= 1.1 ? '  × ${fmt((times * 10).round() / 10, 1)}' : ''}', style: TextStyle(color: s.muted, fontSize: 12.5)),
                          ]),
                        ),
                        Column(crossAxisAlignment: CrossAxisAlignment.end, children: [
                          Text(egp(ch.n('amount')), style: TextStyle(fontWeight: FontWeight.w800, color: s.brand, fontSize: 16)),
                          Text(ch.n('amount') < x.n('finalPrice') ? 'دلوقتي، بدل ${nf(x.n('finalPrice'))}' : 'لـ ${fmt(ch.i('days'))} يوم', style: TextStyle(color: s.muted, fontSize: 12)),
                        ]),
                      ]),
                      if (plus.isNotEmpty) Padding(padding: const EdgeInsets.only(top: 6), child: Text('✨ فيها كمان: ${plus.join('، ')}', style: const TextStyle(fontSize: 13))),
                      const SizedBox(height: 8),
                      FilledButton(
                          onPressed: () {
                            Navigator.pop(sheet);
                            _openRequest(c, x.i('id'));
                          },
                          child: const Text('⬆️ رقّي')),
                    ]),
                  );
                }),
              ],
              const SizedBox(height: 12),
              Text('💡 لما تختار باقة، هنوريك الحساب بأرقامك قبل ما تبعت الطلب.', style: TextStyle(color: s.muted, fontSize: 13)),
            ]),
          ),
        );
      },
    );
  }

  // ---------- «متجري»'s rent (rentCard in shop-admin/app.js) ----------
  bool _rentShown(PlanCtx c) {
    final s = c.shopSvc;
    return s != null && !s.b('admin');
  }

  Widget _rent(BuildContext context, PlanCtx c) {
    final x = c.shopSvc!, s = Sb.of(context);
    String dd(int n) => plural(n, 'يوم واحد', 'يومين', 'أيام', 'يوم');
    final price = x.n('price');
    String ic, title, sub, btn = '';
    Color col;
    if (x.b('inPlan')) {
      (ic, title, sub, col) = ('✅', 'المتجر جوه باقتك', 'شغال طول ما باقتك شغالة.', s.ok);
    } else if (x.b('pending')) {
      final gl = dd((x.i('graceDays') + x.i('days')).clamp(1, 999));
      (ic, title, col) = ('⏳', 'طلب الإيجار مستني موافقة الإدارة', s.warn);
      sub = 'بنراجع التحويل ونفعّله.${x.b('inFree') && !x.b('on') ? ' المتجر مفتوح ببلاش لحد ${dateTime(x.s('free'))}.' : x.b('grace') ? ' المتجر لسه فاتح $gl.' : ''}';
    } else if (x.b('grace')) {
      final gl = dd((x.i('graceDays') + x.i('days')).clamp(1, 999));
      (ic, title, sub, col, btn) = ('⚠️', 'إيجار المتجر خلص', 'المتجر لسه فاتح $gl، وبعدها بيقفل قدام الزباين لحد ما تجدّد.', s.err, 'جدّد دلوقتي');
    } else if (x.b('on')) {
      final soon = x.i('days') <= 7;
      (ic, title, sub, col) = (soon ? '⏰' : '✅', 'إيجار المتجر شغال لحد ${dayAr(x.s('until'))}', 'باقي ${dd(x.i('days') < 0 ? 0 : x.i('days'))}.', soon ? s.warn : s.ok);
      if (soon) btn = 'جدّد';
    } else if (x.b('inFree')) {
      final h = x.i('hoursLeft');
      final left = h < 24
          ? plural(h < 1 ? 1 : h, 'ساعة واحدة', 'ساعتين', 'ساعات', 'ساعة')
          : dd(h ~/ 24) + (h % 24 > 0 ? ' و${plural(h % 24, 'ساعة', 'ساعتين', 'ساعات', 'ساعة')}' : '');
      (ic, title, col) = ('🎁', 'متجرك مفتوح ببلاش لحد ${dateTime(x.s('free'))}', h <= 12 ? s.err : s.warn);
      sub = 'باقي $left. بعدها بيتقفل على الزباين لحد ما تدفع الإيجار${price > 0 ? ' (${nf(price)} ج في الشهر)' : ''}. الشهر بيبدأ بعد الأيام المجانية، فادفع بدري ومش هتخسر حاجة.';
      if (price > 0) btn = 'ادفع الإيجار';
    } else if (x.s('until').isNotEmpty) {
      (ic, title, col, btn) = ('🔒', 'المتجر مقفول قدام الزباين', s.err, 'رجّعه شغال');
      sub = 'الإيجار خلص ${dayAr(x.s('until'))}. كل منتجاتك وأوردراتك محفوظة ${fmt(x.i('keepDays'))} يوم من يوم ما خلص.';
    } else if (x.s('free').isNotEmpty) {
      (ic, title, col) = ('🔒', 'المتجر مقفول قدام الزباين', s.err);
      sub = 'الأيام المجانية خلصت ${dateTime(x.s('free'))}. ادفع الإيجار ويرجع يفتح أول ما نتأكد من التحويل. كل منتجاتك وأوردراتك محفوظة.';
      if (price > 0) btn = 'ادفع وافتحه';
    } else {
      (ic, title, col) = ('🎁', 'أول 3 أيام بعد فتح متجرك ببلاش', s.ok);
      sub = price > 0
          ? 'جهّزه وابعته للمراجعة، ولما نفتحه هيفضل مفتوح 3 أيام ببلاش. بعدها ${nf(price)} ج في الشهر عشان يفضل مفتوح للزباين.'
          : 'جهّزه وابعته للمراجعة، ولما نفتحه هيفضل مفتوح 3 أيام ببلاش. سعر الشهر لسه ماتحددش، كلّمنا.';
      if (price > 0) btn = 'ادفع بدري';
    }
    return Padding(
      padding: const EdgeInsets.only(bottom: 10),
      child: CardBox(
        border: col.withValues(alpha: .45),
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            const Text('🏪', style: TextStyle(fontSize: 24)),
            const SizedBox(width: 12),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text('إيجار المتجر', style: TextStyle(color: s.muted, fontSize: 12.5)),
                Text('$ic $title', style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
                const SizedBox(height: 2),
                Text(sub, style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
              ]),
            ),
          ]),
          if (btn.isNotEmpty) ...[const SizedBox(height: 8), Align(alignment: AlignmentDirectional.centerEnd, child: FilledButton(onPressed: () => _openRent(c), child: Text(btn)))],
        ]),
      ),
    );
  }

  // ---------- «دعوة تاجر» (renderRef) ----------
  Widget _ref(BuildContext context, PlanCtx c) {
    final s = Sb.of(context), r = c.referral!;
    final each = '${nf(r.n('egp'))} جنيه';
    final nd = c.plans.where((x) => x.b('noDiscounts')).firstOrNull;
    final noDiscName = nd?.s('name') ?? '';
    final text = 'جرّب Sellybot: مساعد ذكي بيرد على زباين متجرك 24 ساعة على موقعك والواتساب والمسنجر والإنستجرام. جرّبه 3 أيام ببلاش ومن غير كارت:\n${r.s('link')}';
    const st = {'joined': ('⏳', 'سجّل، ولسه ماشتركش'), 'held': ('📨', 'اشترك · خصمه في طلبك اللي بيتراجع'), 'used': ('✅', 'اشترك · خصمه اتخصم من تجديدك')};
    Widget stat(String v, String l, {bool hot = false}) => Expanded(
          child: Container(
            padding: const EdgeInsets.symmetric(vertical: 10, horizontal: 6),
            decoration: BoxDecoration(color: hot ? s.brand.withValues(alpha: .1) : s.soft, borderRadius: BorderRadius.circular(12)),
            child: Column(children: [
              Text(v, style: TextStyle(fontWeight: FontWeight.w800, fontSize: 18, color: hot ? s.brand : s.ink)),
              Text(l, textAlign: TextAlign.center, style: TextStyle(color: s.muted, fontSize: 11.5, height: 1.35)),
            ]),
          ),
        );
    final list = r.ls('list');
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Icon(Icons.group_rounded, size: 28, color: s.brand),
          const SizedBox(width: 10),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Row(children: [const Text('دعوة تاجر', style: TextStyle(fontWeight: FontWeight.w800, fontSize: 17)), const SizedBox(width: 6), Pill('جديد', color: s.brand, solid: true)]),
              Text('$each عن كل تاجر تدعوه للتطبيق', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 14, color: s.brand, height: 1.5)),
              Text('كل تاجر يسجّل من لينكك ويشترك في أي باقة، ليك $each خصم من اشتراكك. يعني 10 اشتركوا = ${nf(r.n('egp') * 10)} جنيه خصم.', style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
            ]),
          ),
        ]),
        const SizedBox(height: 10),
        Container(
          padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
          decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(12), border: Border.all(color: s.line)),
          child: SelectableText(r.s('link'), textDirection: TextDirection.ltr, style: const TextStyle(fontSize: 13.5)),
        ),
        const SizedBox(height: 8),
        Row(children: [
          Expanded(child: OutlinedButton.icon(onPressed: () => copyText(context, r.s('link'), '✅ اتنسخ لينك الدعوة'), icon: const Icon(Icons.copy_rounded, size: 18), label: const Text('انسخ'))),
          const SizedBox(width: 8),
          Expanded(child: FilledButton.icon(onPressed: () => shareText(context, text), icon: const Icon(Icons.share_rounded, size: 18), label: const Text('شارك'))),
        ]),
        const SizedBox(height: 8),
        Row(children: [
          stat(fmt(r.i('joined')), 'سجّلوا من لينكك'),
          const SizedBox(width: 6),
          stat(fmt(r.i('paid')), 'اشتركوا'),
          const SizedBox(width: 6),
          stat(nf(r.i('available') * r.n('egp')), 'جنيه خصم مستنياك', hot: true),
          const SizedBox(width: 6),
          stat(fmt(r.i('used')), 'دعوات اتخصمت من تجديداتك'),
        ]),
        if (list.isNotEmpty) ...[
          const SizedBox(height: 10),
          PagedRows<Json>(   // who signed up from the link, 10 a page
            items: list,
            say: (n) => '${fmt(n)} تاجر',
            row: (context, x) => Padding(
              padding: const EdgeInsets.symmetric(vertical: 3),
              child: Builder(builder: (_) {
                final t = x.s('state') == 'ready' ? ('🎁', 'اشترك · $each خصم مستنياك') : (st[x.s('state')] ?? st['joined']!);
                return Row(children: [
                  Text(t.$1),
                  const SizedBox(width: 8),
                  Expanded(
                    child: Text.rich(TextSpan(children: [
                      TextSpan(text: x.s('name'), style: const TextStyle(fontWeight: FontWeight.w600)),
                      TextSpan(text: '  ${t.$2} · ${dateAr(x.s('paidAt').isNotEmpty ? x.s('paidAt') : x.s('joinedAt'))}', style: TextStyle(color: s.muted, fontSize: 12.5)),
                    ])),
                  ),
                ]);
              }),
            ),
          ),
        ],
        const SizedBox(height: 10),
        Text(
            'الخصم بيتخصم لوحده لما تبعت طلب اشتراك أو تجديد: كل اللي مستنيك مرة واحدة لحد سعر الباقة، واللي يزيد يستناك للطلب اللي بعده. '
            'بيتحسب لما التاجر يدفع أول باقة (مش بالتسجيل بس)، وعلى الباقة بس: مش على الواتساب ولا الرسايل الإضافية'
            '${noDiscName.isNotEmpty ? '، ومش على باقة «$noDiscName» لأن سعرها ثابت: خصمك بيستناك لحد ما تشترك في باقة تانية' : ''}.',
            style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.6)),
      ]),
    );
  }

  // ---------- «💎 الباقات» ----------
  List<Widget> _plans(BuildContext context, PlanCtx c) {
    final s = Sb.of(context);
    final size = const {'small': 'صغيرة', 'medium': 'متوسطة', 'large': 'كبيرة'}[c.dataSize()];
    final w = c.weight;
    return [
      Text(c.dataSize() == 'small' || w <= 1.05 ? 'الباقات المتاحة · داتا متجرك ($size)، وكل رد بيتحسب رسالة واحدة' : 'الباقات المتاحة · داتا متجرك ($size)، فكل رد بيتحسب ${perReply(w)}', style: TextStyle(color: s.muted, fontSize: 13)),
      const SizedBox(height: 10),
      if (c.plans.isEmpty) const EmptyState('مفيش باقات متاحة دلوقتي. كلّمنا على واتساب.', icon: '💎'),
      // «عرض الشهرين» not taken yet comes first, the others keep their order
      for (final p in [...c.plans.where((x) => _hotOffer(c, x)), ...c.plans.where((x) => !_hotOffer(c, x))]) ...[_planCard(context, c, p), const SizedBox(height: 12)],
      Note('عدد الرسايل تقديري: بيعتمد على حجم داتا متجرك واستهلاكك الحقيقي، وهتشوف استهلاكك أول بأول في الصفحة دي.',
          icon: '💡', action: TextButton(onPressed: () => openUrl(context, '${Config.base}/pricing.html'), child: const Text('تفاصيل الأسعار ↗'))),
    ];
  }

  /// the once-only offer this merchant didn't take and isn't on: the first card, with the ring (the website's .sbo-hot)
  bool _hotOffer(PlanCtx c, Json p) => p.b('once') && !c.onceTaken(p) && !(c.plan.s('name').isNotEmpty && c.plan.i('id') == p.i('id'));

  Widget _planCard(BuildContext context, PlanCtx c, Json p) {
    final s = Sb.of(context), me = c.plan, next = me.mOrNull('next');
    final cur = me.s('name').isNotEmpty && me.i('id') == p.i('id');
    final d = p.mOrNull('discount');
    final ch = c.changeOf(p.i('id'));
    var k = ch?.s('kind') ?? 'new';
    final waiting = next != null && next.i('id') == p.i('id');
    if (cur && k == 'new') k = 'renew';   // their own plan that ended: renewing it
    // «عرض الشهرين»: once per merchant, one period, never renewed; already had = shown off with «اتاخد قبل كده»
    final once = p.b('once'), taken = c.onceTaken(p) || (once && cur);
    final btn = taken
        ? 'اتاخد قبل كده'
        : k == 'renew'
            ? '🔁 جدّد الباقة'
            : k == 'upgrade'
                ? '⬆️ رقّي للباقة دي'
                : k == 'downgrade'
                    ? (waiting ? '🔁 زوّد مدة الباقة الجاية' : '⬇️ انزل للباقة دي')
                    : '📨 اطلب الباقة';
    final note = taken
        ? 'العرض ده بيتاخد مرة واحدة بس لكل تاجر'
        : k == 'upgrade'
            ? '${c.pool ? 'بعد خصم اللي فاضلك في باقتك، بتدفع' : 'بتدفع فرق السعر بس'}: ${egp(ch?.n('amount'))}'
            : k == 'new' && c.poolOut
            ? 'رصيد باقتك خلص، فدي بتبدأ فورًا برصيدها كامل'
            : k == 'downgrade' && !waiting
                ? 'بتبدأ بعد ما باقتك الحالية تخلص'
                : '';
    final msgs = c.planMsgs(p);
    final label = d == null ? '' : (d.s('label').isNotEmpty ? d.s('label') : d.s('type') == 'percent' ? 'خصم ${nf(d.n('value'))}%' : 'وفّر ${nf(d.n('value'))} ج.م');
    var maxPct = 0.0;
    for (final q in p.ls('periods')) {
      if (q.n('pct') > maxPct) maxPct = q.n('pct');
    }
    final mine1 = c.oldPriceOf(p.i('id')), offer = c.oldOffer;
    final pill = cur
        ? Pill('باقتك', color: s.ok)
        : waiting
            ? Pill('جاية يوم ${dateAr(next.s('startsAt'))}', color: s.warn)
            : d != null
                ? Pill('🔥 $label', color: s.err)
                : p.b('once')
                    ? Pill('🔁 عرض لمرة واحدة', color: s.info)
                    : p.b('isFeatured')
                    ? Pill('⭐ الأكثر طلبًا', color: s.brand)
                    : null;
    final dur = planDur(p.i('durationDays'));
    final strike = mine1 != null ? nf(mine1.regular) : d != null ? nf(p.n('priceEgp')) : '';
    final hot = _hotOffer(c, p), saving = p.n('priceEgp') - p.n('finalPrice');
    final card = CardBox(
      border: hot ? Colors.transparent : cur ? s.ok.withValues(alpha: .6) : p.b('isFeatured') ? s.brand.withValues(alpha: .6) : null,
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        if (hot) ...[
          Align(
            alignment: AlignmentDirectional.centerStart,
            child: Container(
              padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
              decoration: BoxDecoration(gradient: const LinearGradient(colors: [Color(0xFFF2561D), Color(0xFFFF8A3D), Color(0xFFEC4A6A)]), borderRadius: BorderRadius.circular(99), boxShadow: const [BoxShadow(color: Color(0x80F0561E), blurRadius: 14, offset: Offset(0, 5))]),
              child: Row(mainAxisSize: MainAxisSize.min, children: [
                const Icon(Icons.bolt_rounded, size: 16, color: Colors.white),
                const SizedBox(width: 5),
                Text('عرض ${planDur(p.i('durationDays'))}${saving > 0 ? ' · وفّر ${nf(saving)} ج.م' : ''}', style: const TextStyle(color: Colors.white, fontWeight: FontWeight.w800, fontSize: 13)),
              ]),
            ),
          ),
          const SizedBox(height: 10),
        ],
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(p.s('name'), style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w800)),
              if (p.s('description').isNotEmpty) Text(p.s('description'), style: TextStyle(color: s.muted, fontSize: 13)),
            ]),
          ),
          ?pill,
        ]),
        const SizedBox(height: 8),
        Row(crossAxisAlignment: CrossAxisAlignment.end, children: [
          Text(nf(mine1 != null ? mine1.price : p.n('finalPrice')), style: TextStyle(fontSize: hot ? 38 : 26, fontWeight: FontWeight.w800, color: hot ? const Color(0xFFF2561D) : s.brand)),
          const SizedBox(width: 4),
          Padding(padding: const EdgeInsets.only(bottom: 5), child: Text('ج.م / $dur', style: TextStyle(color: s.muted, fontSize: 13))),
          if (strike.isNotEmpty) ...[
            const SizedBox(width: 8),
            Padding(padding: const EdgeInsets.only(bottom: 5), child: Text(strike, style: TextStyle(color: s.muted, decoration: TextDecoration.lineThrough))),
          ],
        ]),
        if (mine1 != null)
          _planNote(context, '🔒 سعرك القديم: فاضلك ${monthsAr(mine1.left)} بـ ${nf(mine1.price)} ج.م، وبعدها ${nf(mine1.regular)} ج.م', s.ok)
        else if (offer != null && !p.b('noDiscounts') && !once)
          _planNote(context, '🔒 اشترك لحد ${dayMonth(offer.s('day'))}، وجدّد بنفس السعر أول ${monthsAr(offer.i('months'))} في الباقة', s.ok),
        if (once) _planNote(context, '🔁 عرض لمرة واحدة: ${dur == 'شهر' ? 'شهر واحد' : dur} ومابيتجددش، وبعدها تكمّل على أي باقة تانية', s.info),
        _planNote(context, '📱 الواتساب جوه الباقة، من غير اشتراك زيادة', const Color(0xFF1FAE55)),
        const SizedBox(height: 8),
        Container(
          padding: const EdgeInsets.all(10),
          decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(12)),
          child: Row(children: [
            const Text('💬', style: TextStyle(fontSize: 18)),
            const SizedBox(width: 8),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text.rich(TextSpan(children: [TextSpan(text: fmt(msgs), style: const TextStyle(fontWeight: FontWeight.w800)), TextSpan(text: ' ${c.msgsPer(p)}')])),
                if (c.poolPlan(p)) Text('للمدة كلها ومابتتجددش أول الشهر. استخدمها براحتك، ولو خلصت بدري اشترك في باقة جديدة وبتبدأ فورًا.', style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
                Text(c.msgsSub(p), style: TextStyle(color: s.muted, fontSize: 12)),
              ]),
            ),
          ]),
        ),
        const SizedBox(height: 8),
        for (final f in p.ss('features'))
          Padding(
            padding: const EdgeInsets.symmetric(vertical: 3),
            child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Icon(featIcon(f), size: 18, color: s.brand),
              const SizedBox(width: 8),
              Expanded(child: Text(f, style: const TextStyle(fontSize: 14, height: 1.45))),
            ]),
          ),
        if (maxPct > 0 && !once)
          Padding(
            padding: const EdgeInsets.only(top: 6),
            child: Row(children: [
              Expanded(child: Text('🔒 اشتراك 4 و 6 شهور وسنة بخصم لحد ${nf(maxPct)}%', style: TextStyle(color: s.muted, fontSize: 12.5))),
              const Pill('قريبًا'),
            ]),
          ),
        const SizedBox(height: 10),
        taken
            ? OutlinedButton(onPressed: null, child: Text(btn))
            : cur || waiting
                ? OutlinedButton(onPressed: () => _openRequest(c, p.i('id')), child: Text(btn))
                : FilledButton(onPressed: () => _openRequest(c, p.i('id')), child: Text(btn)),
        if (note.isNotEmpty) Padding(padding: const EdgeInsets.only(top: 6), child: Text(note, textAlign: TextAlign.center, style: TextStyle(color: s.muted, fontSize: 12.5))),
      ]),
    );
    if (!hot) return card;
    // «عرض الشهرين»: the ring (orange, amber, pink) and the glow of the website's .sbo-hot
    return Container(
      padding: const EdgeInsets.all(2.5),
      decoration: BoxDecoration(
        gradient: const LinearGradient(colors: [Color(0xFFFF7A3D), Color(0xFFFFC15E), Color(0xFFEC4A6A)], begin: Alignment.topRight, end: Alignment.bottomLeft),
        borderRadius: BorderRadius.circular(18.5),
        boxShadow: const [BoxShadow(color: Color(0x73FF6E32), blurRadius: 30, offset: Offset(0, 12), spreadRadius: -6)],
      ),
      child: ClipRRect(borderRadius: BorderRadius.circular(16), child: card),
    );
  }

  Widget _planNote(BuildContext context, String t, Color c) => Padding(padding: const EdgeInsets.only(top: 6), child: Text(t, style: TextStyle(color: c, fontSize: 13, height: 1.5)));

  // ---------- «📨 طلباتي والردود» (renderReqList) ----------
  List<Widget> _reqs(BuildContext context, PlanCtx c) {
    final s = Sb.of(context), rs = c.requests;
    if (rs.isEmpty) return const [EmptyState('لسه مابعتش طلبات. اختار باقة من «الباقات» وابعت أول طلب.', icon: '📨')];
    final again = rs.first.s('status') == 'rejected' ? rs.first.i('id') : 0;   // only the newest one, if it was rejected, can be sent again
    // 10 a page (the web's rowsPage); every page starts with its month
    Widget one(BuildContext context, Json r, int i) {
      final m = monthYear(r.s('at'));
      final head = i % 10 == 0 || monthYear(rs[i - 1].s('at')) != m;
      final t = rqType(r), cancelled = r.s('status') == 'cancelled';
      final meta = [
        dateAr(r.s('at')),
        egp(r.n('amount')),
        if (r.n('refAmount') > 0) '🎁 خصم دعوة تاجر ${egp(r.n('refAmount'))}',
        if (r.n('couponAmount') > 0) '🎟️ كوبون ${r.s('couponCode')} −${egp(r.n('couponAmount'))}',
        if (r.s('method').isNotEmpty) r.s('method'),
        if (r.s('refNo').isNotEmpty) 'الرقم المرجعي: ${r.s('refNo')}',
        if (r.s('waPhone').isNotEmpty) '📱 ${r.s('waPhone')}',
        if (r.s('kind') == 'wa' && r.i('waCount') > 1) '${fmt(r.i('waCount'))} رقم واتساب',
        if (r.s('calc').isNotEmpty && r.s('what') == 'wa-add') r.s('calc'),
      ].join(' · ');
      return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        if (head) Padding(padding: const EdgeInsets.only(top: 14, bottom: 6), child: Text(m, style: TextStyle(color: s.muted, fontWeight: FontWeight.w700))),
        Padding(
          padding: const EdgeInsets.only(bottom: 10),
          child: Opacity(
            opacity: cancelled ? .6 : 1,
            child: CardBox(
              child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  _icon(t, size: 34),
                  const SizedBox(width: 10),
                  Expanded(
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Text(t.name, style: TextStyle(color: s.muted, fontSize: 12)),
                      Text(reqTitle(r), style: const TextStyle(fontWeight: FontWeight.w700)),
                    ]),
                  ),
                  reqPill(context, r),
                ]),
                const SizedBox(height: 6),
                Text(meta, style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
                if (r.s('note').isNotEmpty) Text('📝 ملاحظتك: ${r.s('note')}', style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
                if (r.s('status') == 'pending') Text('⏳ الإدارة بتراجع التحويل، والرد هيظهرلك هنا.', style: TextStyle(color: s.muted, fontSize: 12.5)),
                if (r.s('status') == 'approved') Padding(padding: const EdgeInsets.only(top: 4), child: Text(resultLine(c, r), style: TextStyle(color: s.ok, fontSize: 13, height: 1.5))),
                if (r.s('status') == 'rejected' || (r.s('adminNote').isNotEmpty && !cancelled)) ...[const SizedBox(height: 8), _Reply(r)],
                if (r.i('id') == again)
                  Padding(
                    padding: const EdgeInsets.only(top: 8),
                    child: Align(alignment: AlignmentDirectional.centerStart, child: FilledButton(onPressed: () => _resend(c, rs.first), child: const Text('✏️ عدّل وابعته تاني'))),
                  ),
              ]),
            ),
          ),
        ),
      ]);
    }

    return [
      Text('كل طلب بعته، وحالته، ورد الإدارة عليه. الإدارة بتراجع التحويل وبتفعّل أو بترد عليك بالسبب.', style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
      PagedRows<Json>(key: const ValueKey('reqs'), items: rs, say: (n) => '${fmt(n)} طلب', row: (c, r) => one(c, r, rs.indexOf(r))),
    ];
  }

  // ---------- «🧾 سجل اشتراكاتي» (renderSubs) ----------
  List<Widget> _subs(BuildContext context, PlanCtx c) {
    final s = Sb.of(context), ss = c.subs, now = DateTime.now();
    if (ss.isEmpty) return const [EmptyState('مفيش اشتراكات لسه. أول ما الإدارة تفعّل طلبك هيظهر هنا.', icon: '🧾')];
    var paid = 0.0;
    String? first;
    for (final x in ss) {
      paid += x.n('paid');
      if (first == null || (parseIso(x.s('startsAt'))?.isBefore(parseIso(first) ?? now) ?? false)) first = x.s('startsAt');
    }
    final out = <Widget>[
      KpiGrid([
        Kpi(icon: '💰', label: 'إجمالي اللي دفعته', value: egp(paid)),
        Kpi(icon: '📅', label: 'معانا من', value: dateAr(first)),
        Kpi(icon: '🧾', label: 'عدد الاشتراكات', value: fmt(ss.length)),
      ]),
      const SizedBox(height: 12),
    ];
    // 10 a page (the web's rowsPage)
    Widget one(BuildContext context, Json x) {
      final st = parseIso(x.s('startsAt')), en = parseIso(x.s('endsAt'));
      final live = en != null && st != null && en.isAfter(now) && !st.isAfter(now), later = st != null && st.isAfter(now);
      final cnl = x.s('kind') == 'council', top = x.b('topup');
      final t = cnl
          ? const ReqKind('🧠', Color(0xFFB0762A), 'فكّر معانا')
          : reqKinds[top ? 'topup' : x.s('kind') == 'upgrade' ? 'upgrade' : x.s('kind') == 'wa' ? 'wa-new' : x.s('kind') == 'shop' ? 'shop-new' : 'new']!;
      final title = top || cnl
          ? x.s('plan')
          : x.s('kind') == 'upgrade'
              ? 'ترقية لباقة ${x.s('plan')}'
              : x.s('kind') == 'wa'
                  ? 'أرقام واتساب زيادة · ${monthsAr(x.i('months'))}'
                  : x.s('kind') == 'shop'
                      ? 'إيجار المتجر · ${monthsAr(x.i('months'))}'
                      : planPer(x.s('plan'), x.i('months'));
      final meta = cnl
          ? '${dateAr(x.s('startsAt'))} · دفعت ${egp(x.n('paid'))} · مابتخلصش بوقت'
          : top
              ? '${en != null && st != null && en.difference(st).inDays > 32 ? 'لحد ${dateAr(x.s('endsAt'))}' : 'لشهر ${monthYear(x.s('startsAt'))}'} · دفعت ${egp(x.n('paid'))}'
              : 'من ${dateAr(x.s('startsAt'))} لحد ${dateAr(x.s('endsAt'))} · ${x.s('kind') == 'upgrade' ? 'دفعت فرق السعر ' : 'دفعت '}${egp(x.n('paid'))}';
      final pill = top || cnl
          ? null
          : live
              ? Pill('شغالة دلوقتي', color: s.ok)
              : later
                  ? Pill('هتبدأ ${dateAr(x.s('startsAt'))}', color: s.warn)
                  : const Pill('خلصت');
      final span = en != null && st != null ? en.difference(st).inMilliseconds : 0;
      final leftPct = live && span > 0 ? en.difference(now).inMilliseconds * 100 / span : 0.0;
      return Padding(
        padding: const EdgeInsets.only(bottom: 10),
        child: Opacity(
          opacity: !live && !later && !top && !cnl ? .6 : 1,
          child: CardBox(
            child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                _icon(t, size: 34),
                const SizedBox(width: 10),
                Expanded(
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Text(t.name, style: TextStyle(color: s.muted, fontSize: 12)),
                    Text(title, style: const TextStyle(fontWeight: FontWeight.w700)),
                  ]),
                ),
                ?pill,
              ]),
              const SizedBox(height: 6),
              Text(meta, style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
              if (live && !top) ...[
                const SizedBox(height: 8),
                ClipRRect(
                  borderRadius: BorderRadius.circular(99),
                  child: LinearProgressIndicator(value: (leftPct < 3 ? 3 : leftPct).clamp(0, 100) / 100, minHeight: 6, color: t.color, backgroundColor: s.line),
                ),
              ],
            ]),
          ),
        ),
      );
    }

    return [...out, PagedRows<Json>(key: const ValueKey('subs'), items: ss, say: (n) => '${fmt(n)} اشتراك', row: one)];
  }
}

/// the three steps of a request: sent → the admin checks the transfer → on / rejected (state: done / cur / bad / "")
class _Steps extends StatelessWidget {
  final List<(String, String, String, String)> steps;
  const _Steps({required this.steps});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
      for (var i = 0; i < steps.length; i++)
        Expanded(
          child: Builder(builder: (_) {
            final (ic, t, sub, st) = steps[i];
            final c = st == 'done' ? s.ok : st == 'bad' ? s.err : st == 'cur' ? s.warn : s.muted;
            return Column(children: [
              Container(
                width: 30,
                height: 30,
                alignment: Alignment.center,
                decoration: BoxDecoration(color: st.isEmpty ? s.soft : c.withValues(alpha: .15), shape: BoxShape.circle, border: Border.all(color: c.withValues(alpha: .6))),
                child: Text(ic, style: TextStyle(color: c, fontWeight: FontWeight.w800, fontSize: 13)),
              ),
              const SizedBox(height: 4),
              Text(t, textAlign: TextAlign.center, style: TextStyle(fontWeight: FontWeight.w600, fontSize: 12.5, color: st.isEmpty ? s.muted : s.ink)),
              Text(sub, textAlign: TextAlign.center, style: TextStyle(color: s.muted, fontSize: 11.5)),
            ]);
          }),
        ),
    ]);
  }
}

/// the admin's reply as a chat bubble (the web's replyHtml)
class _Reply extends StatelessWidget {
  final Json r;
  const _Reply(this.r);
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final bad = r.s('status') == 'rejected';
    final c = bad ? s.err : s.ok;
    return Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
      Container(
        width: 30,
        height: 30,
        alignment: Alignment.center,
        decoration: BoxDecoration(gradient: s.grad, shape: BoxShape.circle),
        child: const Text('S', style: TextStyle(color: Colors.white, fontWeight: FontWeight.w800)),
      ),
      const SizedBox(width: 8),
      Expanded(
        child: Container(
          padding: const EdgeInsets.all(10),
          decoration: BoxDecoration(color: c.withValues(alpha: .08), borderRadius: BorderRadius.circular(12), border: Border.all(color: c.withValues(alpha: .3))),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text('${bad ? 'سبب الرفض من الإدارة' : 'رسالة من الإدارة'}${r.s('decidedAt').isNotEmpty ? ' · ${ago(r.s('decidedAt'))}' : ''}', style: TextStyle(fontWeight: FontWeight.w700, color: c, fontSize: 13)),
            const SizedBox(height: 2),
            SelectableText(r.s('adminNote').isNotEmpty ? r.s('adminNote') : 'مفيش سبب مكتوب. كلّمنا على واتساب ونفهّمك.', style: const TextStyle(fontSize: 14, height: 1.55)),
          ]),
        ),
      ),
    ]);
  }
}

/// «مواعيدك»: one date, with how much of its time is left
class _DateRow extends StatelessWidget {
  final String icon, title, sub;
  final double? left;
  final bool warn;
  final Color color;
  const _DateRow({required this.icon, required this.title, required this.sub, this.left, required this.warn, required this.color});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final c = warn ? s.err : color;
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 6),
      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Container(
          width: 34,
          height: 34,
          alignment: Alignment.center,
          decoration: BoxDecoration(color: c.withValues(alpha: .12), borderRadius: BorderRadius.circular(10)),
          child: Text(icon, style: const TextStyle(fontSize: 16)),
        ),
        const SizedBox(width: 10),
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(title, style: TextStyle(fontWeight: FontWeight.w600, fontSize: 14, color: warn ? s.err : s.ink)),
            Text(sub, style: TextStyle(color: s.muted, fontSize: 12.5)),
            if (left != null) ...[
              const SizedBox(height: 4),
              ClipRRect(
                borderRadius: BorderRadius.circular(99),
                child: LinearProgressIndicator(value: left!.clamp(3, 100) / 100, minHeight: 5, color: c, backgroundColor: s.line),
              ),
            ],
          ]),
        ),
      ]),
    );
  }
}

/// the usage ring (the web's .mp-ring), filling up when it shows
class _Ring extends StatelessWidget {
  final double value;
  final String label;
  const _Ring({required this.value, required this.label});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final c = value >= 85 ? s.err : value >= 60 ? s.warn : s.brand;
    return TweenAnimationBuilder<double>(
      tween: Tween(begin: 0, end: value.clamp(0, 100) / 100),
      duration: const Duration(milliseconds: 900),
      curve: Curves.easeOutCubic,
      builder: (context, v, _) => SizedBox(
        width: 112,
        height: 112,
        child: Stack(alignment: Alignment.center, children: [
          SizedBox.expand(child: CircularProgressIndicator(value: v, strokeWidth: 10, color: c, backgroundColor: s.line, strokeCap: StrokeCap.round)),
          Column(mainAxisSize: MainAxisSize.min, children: [
            Text(pct(value.round()), style: const TextStyle(fontSize: 22, fontWeight: FontWeight.w800)),
            Padding(padding: const EdgeInsets.symmetric(horizontal: 14), child: Text(label, textAlign: TextAlign.center, style: TextStyle(color: s.muted, fontSize: 10.5, height: 1.25))),
          ]),
        ]),
      ),
    );
  }
}

/// opens «باقتي» from another screen (e.g. a banner): `openPlan(context, kind: 'topup')`
void openPlan(BuildContext context, {String kind = ''}) => context.push(kind.isEmpty ? '/m/plan' : '/m/plan?kind=$kind');

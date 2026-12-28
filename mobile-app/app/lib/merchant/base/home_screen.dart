// «الرئيسية» for a store owner (phase 2, the dashboard's home: renderHome / render / crHome):
//   - the warning bars on top, worked out from "me" the way render() does: the plan ended or ends within 5 days, the free trial
//     ended or ends soon, 90% / 100% of the month's messages, WhatsApp unlinked by the phone or ending, the admin's answer to a
//     request, the server's storage nearly full
//   - hello, the store and its assistant, «المساعد شغال / واقف» and «جرّب الشات»
//   - the four numbers: this month's messages, what's left (a bar), the data's size, the plan
//   - «متجري» when it's open: today / this week / this month (shop.ashx?a=home), the best sellers, low stock
//   - «زبايني»: who's worth a look today (customers.ashx?summary=1, at most once a minute)
//   - where the assistant answers, and the tiles to every part with where the store stands (the next one glows)
//   - help: support and Sellybot's WhatsApp; and «الجديد في Sellybot» when there's something not seen yet
import 'dart:convert';

import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../../core/config.dart';
import '../../core/live.dart';
import '../../core/me.dart';
import '../../core/sales.dart';
import '../../core/session.dart';
import '../../core/stores.dart';
import '../../ui/guide.dart' show metaNudge, nextStep, NextStepCard;
import '../../ui/kit.dart';
import '../../ui/new_year.dart';
import '../../ui/web_screen.dart';
import '../channels/bot_stop.dart';
import '../channels/chat_kit.dart' show chatHome;
import '../catalog/common.dart' show plural;
import '../money/plan_ctx.dart' show msgUsedOf;
import 'news_screen.dart';
import 'store_switch.dart';

/// the dashboard's fmtSize: the data's characters as bytes (×2), in Arabic units
String dataSize(num chars) {
  var b = chars * 2.0;
  const u = ['بايت', 'كيلوبايت', 'ميجابايت', 'جيجابايت'];
  var i = 0;
  while (b >= 1000 && i < u.length - 1) {
    b /= 1000;
    i++;
  }
  return '${fmt(b, i > 0 && b < 10 ? 1 : 0)} ${u[i]}';
}

/// the plan request kinds as the dashboard's reqTitle says them
String requestTitle(Json r) {
  final k = r.s('kind');
  if (k == 'topup') return 'رسايل إضافية';
  if (k == 'wa') return 'أرقام واتساب زيادة';
  if (k == 'shop') return 'إيجار «متجري»';
  final p = r.s('planName', r.s('plan'));
  return p.isEmpty ? 'طلب الباقة' : 'باقة $p';
}

class MHomeScreen extends StatefulWidget {
  const MHomeScreen({super.key});
  @override
  State<MHomeScreen> createState() => _MHomeScreenState();
}

class _MHomeScreenState extends State<MHomeScreen> {
  Json? shop, crm, earn;
  DateTime crmAt = DateTime(2000);
  String replySeen = '';
  Json? news;
  Map<String, dynamic> _bnShut = {};   // the bars closed today: title → day (the web's localStorage "sb-bn-x")

  @override
  void initState() {
    super.initState();
    _extras();
    // just signed in: an account with more than one store picks one first (store_switch.dart)
    if (Session.I.pickStore) {
      Session.I.pickStore = false;
      WidgetsBinding.instance.addPostFrameCallback((_) async {
        final d = await Stores.I.load();
        if (mounted && (d?.ls('list').length ?? 0) > 1) pickStore(context, first: true);
      });
    }
  }

  Future<void> _extras({bool force = false}) async {
    final p = await SharedPreferences.getInstance();
    replySeen = p.getString('sb.m.reply.seen') ?? '';
    try {
      _bnShut = Map<String, dynamic>.from(jsonDecode(p.getString('sb.m.bn.x') ?? '{}') as Map);
    } catch (_) {}
    final me = Me.I;
    final jobs = <Future<void>>[];
    if (me.hasShop) {
      jobs.add(() async {
        try {
          shop = asJson(await Api.I.get('shop.ashx', q: {'a': 'home'}));
        } catch (_) {}
      }());
    }
    if (me.can('crm') && (force || DateTime.now().difference(crmAt).inSeconds >= 60)) {
      crmAt = DateTime.now();
      jobs.add(() async {
        try {
          crm = asJson(await Api.I.get('customers.ashx', q: {'summary': '1'}));
        } catch (_) {}
      }());
    }
    // «المساعد كسّبك كام» (Earned.cs on the server), the same block as the web home's #hmEarn
    jobs.add(() async {
      try {
        earn = asJson(await Api.I.get('earned.ashx', q: {'days': '30'}));
      } catch (_) {}
    }());
    jobs.add(() async {
      try {
        final l = await NewsSeen.load();
        final seen = await NewsSeen.get();
        news = l.isNotEmpty && l.first.s('id') != seen ? l.first : null;
      } catch (_) {}
    }());
    await Future.wait(jobs);
    if (mounted) setState(() {});
    if (!force && mounted) metaNudge(context);   // Messenger + Instagram not linked yet: once a day (ui/guide.dart)
  }

  Future<void> _refresh() async {
    try {
      await Me.I.reload();
    } catch (_) {}
    Badges.I.refresh();
    await _extras(force: true);
  }

  Future<void> _replySeen(Json r) async {
    final p = await SharedPreferences.getInstance();
    await p.setString('sb.m.reply.seen', r.s('id'));
    if (mounted) setState(() => replySeen = r.s('id'));
  }

  String get _chatLink => '${Config.base}/?store=${Me.I.slug}';

  @override
  Widget build(BuildContext context) {
    return SbPage(
      title: 'الرئيسية',
      bell: true,
      actions: [const StoreSwitchButton(), IconButton(tooltip: 'الحساب', icon: const Icon(Icons.account_circle_outlined), onPressed: () => context.push('/m/account'))],
      body: ValueListenableBuilder(
        valueListenable: Me.I,
        builder: (context, me, _) => RefreshIndicator(
          onRefresh: _refresh,
          child: me.isEmpty ? ListView(children: const [SizedBox(height: 200), Center(child: CircularProgressIndicator())]) : _body(context, me),
        ),
      ),
    );
  }

  Widget _body(BuildContext context, Json me) {
    final s = Sb.of(context);
    final pl = me.m('plan'), u = me.m('usage'), kn = me.m('knowledge');
    final h = DateTime.now().hour;
    final why = me.s('status') != 'active'
        ? 'الحساب موقوف'
        : pl.s('name').isNotEmpty && pl.b('expired')
            ? 'الباقة خلصت'
            : u.n('pct') >= 100
                ? (u.b('pool') ? 'رصيد الباقة خلص' : 'رصيد الشهر خلص')
                : botStopped(me)
                    ? 'إنت موقّف ردوده ${stopTill(me)}'   // BotStop.cs
                    : '';
    final stopped = botStopped(me);
    final left = u.n('msgLeft') < 0 ? 0 : u.n('msgLeft').round();
    final chars = kn.i('chars');
    final lk = me.m('linked');
    final dataL = chars > 0 || me.m('shopify').s('domain').isNotEmpty || me.m('easyorders').b('connected');
    final where = [
      if (me.m('orderConfirm').b('whatsapp')) 'واتساب',
      if (lk.b('fb')) 'ماسنجر',
      if (lk.b('ig')) 'إنستجرام',
      if (lk.b('tg')) 'تيليجرام',
      if (me.s('allowedOrigins').split(',').any((o) => o.trim().isNotEmpty)) 'موقعك',
    ];
    final half = why.isEmpty && (!dataL || where.isEmpty);
    // a clinic / beauty centre / service business (me.biz, the web's bizD): its services come before the link
    final biz = me.s('biz').isNotEmpty, first = biz && !dataL;
    return ListView(padding: const EdgeInsets.fromLTRB(16, 12, 16, 28), children: [
      const NewYearBanner(margin: EdgeInsets.only(bottom: 12)),   // «2027» (ui/new_year.dart)
      ..._banners(context, me),
      CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text('${h >= 5 && h < 12 ? 'صباح الخير' : 'مساء الخير'}، أهلاً بيك', style: TextStyle(color: s.muted)),
          const SizedBox(height: 2),
          Text(me.s('name', 'متجرك'), style: const TextStyle(fontSize: 22, fontWeight: FontWeight.w700)),
          Text('🤖 ${me.s('botName').isEmpty ? 'مساعد ${me.s('name', 'متجرك')}' : me.s('botName')}', style: TextStyle(color: s.muted)),
          const SizedBox(height: 10),
          // what's true (the web's #hmLive; the CRO review: «شغال وبيرد» with no data and no channel)
          Row(children: [
            Container(width: 10, height: 10, decoration: BoxDecoration(shape: BoxShape.circle, color: why.isNotEmpty ? s.err : half ? s.warn : s.ok)),
            const SizedBox(width: 8),
            Expanded(
                child: Text(
                    why.isNotEmpty
                        ? 'المساعد واقف: $why'
                        : where.isEmpty
                            ? 'المساعد لسه مش مربوط بأي قناة'
                            : !dataL
                                ? 'المساعد مربوط على ${where.join(' و')}، ولسه مايعرفش ${biz ? 'خدماتك' : 'منتجاتك'} (بيرحّب بالزباين ويبلّغك)'
                                : 'المساعد شغال وبيرد على زباينك على ${where.join(' و')}',
                    style: TextStyle(fontWeight: FontWeight.w600, color: why.isEmpty ? null : s.err))),
          ]),
          if (stopped && me.s('status') == 'active')
            Align(alignment: AlignmentDirectional.centerStart, child: TextButton(onPressed: () => setBotStop(context, false), child: const Text('خلّيه يرد تاني ←')))
          else if (why.isEmpty && !half && me.containsKey('botStop'))
            Align(alignment: AlignmentDirectional.centerStart, child: TextButton(onPressed: () => askBotStop(context), child: const Text('وقّف الرد')))
          else if (why.isNotEmpty && me.s('status') == 'active')
            Align(alignment: AlignmentDirectional.centerStart, child: TextButton(onPressed: () => context.push('/m/plan'), child: Text(noSales ? 'تفاصيل باقتك ←' : 'جدّده من «باقتي» ←')))
          else if (half)
            Align(
                alignment: AlignmentDirectional.centerStart,
                child: TextButton(onPressed: () => context.push(where.isEmpty && !first ? '/m/wa' : '/m/data'), child: Text(where.isEmpty && !first ? 'اربطه ←' : biz ? 'ارفع خدماتك ←' : 'ابعتله منتجاتك ←'))),
          const SizedBox(height: 8),
          // the main button follows the state (the web's .hm-cta; the CRO review): no data → «علّم مساعدك» (+ files on Sellybot's WhatsApp)
          Wrap(spacing: 8, runSpacing: 8, children: [
            if (why.isEmpty && where.isEmpty && !first) FilledButton.icon(onPressed: () => context.push('/m/wa'), icon: const Text('📱'), label: const Text('اربط الواتساب')),
            if (why.isEmpty && (where.isNotEmpty || biz) && !dataL) ...[
              FilledButton.icon(onPressed: () => context.push('/m/data'), icon: Text(biz ? '📄' : '🎓'), label: Text(biz ? 'ارفع خدماتك وأسعارك' : 'علّم مساعدك')),
              if (me.s('filesWa').isNotEmpty)
                OutlinedButton.icon(
                    onPressed: () => openWhatsApp(context, me.s('filesWa'), (me.s('filesText').isNotEmpty ? me.s('filesText') : 'عايز أبعت ملفات لمساعد متجري «${me.s('name')}»')), icon: const Text('📲'), label: const Text('ابعت ملفاتك على الواتساب')),
            ],
            FilledButton.tonalIcon(onPressed: () => openWeb(context, _chatLink, 'جرّب الشات'), icon: const Icon(Icons.chat_bubble_outline_rounded), label: const Text('جرّب الشات')),
            OutlinedButton.icon(onPressed: () => copyText(context, _chatLink, 'اتنسخ اللينك ✅'), icon: const Icon(Icons.link_rounded), label: const Text('انسخ لينك الشات')),
          ]),
        ]),
      ),
      if (nextStep(me) case final one?) ...[const SizedBox(height: 12), NextStepCard(one)],
      const SizedBox(height: 12),
      KpiGrid([
        Kpi(label: u.b('pool') ? 'رسايل الباقة' : 'رسايل الشهر', value: fmt(u.i('messages')), icon: '💬',
            sub: !u.b('trial') && u.n('weight') > 1.05 ? 'بيتحسبوا ${fmt(msgUsedOf(u))} رسالة من رصيدك' : null),
        Kpi(
          label: 'فاضل',
          value: fmt(left),
          sub: u.b('trial') ? 'رسالة فاضلة من ${fmt(u.i('msgLimit'))} في التجربة' : 'رسالة فاضلة من ${fmt(u.i('msgLimit'))}${u.b('pool') ? ' في باقتك' : ' الشهر ده'}',
          icon: '🔋',
          color: u.n('pct') >= 80 ? s.err : null,
          onTap: () => context.push('/m/plan'),
        ),
        Kpi(label: 'الداتا', value: chars > 0 ? (chars <= 40000 ? 'صغيرة' : chars <= 150000 ? 'متوسطة' : 'كبيرة') : dataL ? 'من متجرك' : 'لسه فاضية', sub: chars > 0 ? 'داتا متجرك اللي المساعد بيرد منها' : 'لسه مفيش داتا، ضيفها من «علّم مساعدك»', icon: '🎓', onTap: () => context.push('/m/data')),
        Kpi(
          label: 'الباقة',
          value: pl.s('name', 'تجربة مجانية'),
          sub: pl.s('name').isEmpty ? (noSales ? 'التجربة المجانية' : 'اشترك في باقة عشان المساعد مايقفش') : pl.b('expired') ? (noSales ? 'خلصت' : 'خلصت، جدّدها من «باقتي»') : 'فاضل ${plural(pl.i('daysLeft'), 'يوم واحد', 'يومين', 'أيام', 'يوم')} في باقتك',
          icon: '💎',
          onTap: () => context.push('/m/plan'),
        ),
      ]),
      ..._earned(context),
      if (Me.I.hasShop) ..._shop(context),
      if (Me.I.can('crm')) ..._customers(context),
      const SizedBox(height: 14),
      ..._channels(context, me),
      const SizedBox(height: 14),
      ..._tiles(context, me),
      if (news != null) ...[
        const SizedBox(height: 14),
        CardBox(
          onTap: () async {
            await context.push('/m/news');
            _extras();
          },
          border: s.brand.withValues(alpha: .4),
          child: Row(children: [
            Text(news!.s('icon', '✨'), style: const TextStyle(fontSize: 24)),
            const SizedBox(width: 10),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                const Text('✨ جديد في Sellybot', style: TextStyle(fontWeight: FontWeight.w700)),
                Text(news!.s('title'), maxLines: 2, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted)),
              ]),
            ),
            Icon(Icons.chevron_left_rounded, color: s.muted),
          ]),
        ),
      ],
      const SizedBox(height: 14),
      Section(title: 'محتاج مساعدة؟', children: [
        CardBox(
          child: Wrap(spacing: 8, runSpacing: 8, children: [
            OutlinedButton.icon(onPressed: () => context.push('/m/support'), icon: const Text('🎧'), label: const Text('الدعم الفني')),
            if (me.s('whatsapp').isNotEmpty)
              OutlinedButton.icon(
                onPressed: () => openWhatsApp(context, me.s('whatsapp'), 'أهلاً، أنا صاحب متجر ${me.s('name')} (${me.s('slug')}) على Sellybot'),
                icon: const Text('💬'),
                label: const Text('كلّمنا واتساب'),
              ),
          ]),
        ),
      ]),
    ]);
  }

  // ------------------------------------------------------------------ the warning bars (render(), renderWaBanner, renderReplyBanner)
  Widget _bar(BuildContext context, String icon, String title, String sub, String cta, VoidCallback onTap, {bool full = false, double? pctUsed, bool sale = false}) {
    if (sale && noSales) {   // the phone: the state only, no way to pay (../../core/sales.dart)
      sub = planInfo;
      cta = '💎 باقتي';
      onTap = () => context.push('/m/plan');
    }
    // one plain line with ✕ (the user, 2026-12-27; the web's .banner): the icon, the title, a small button, and ✕. A closed bar stays
    // closed today on this phone for the same words (other words = a new bar, so «بعد ٢ يوم» comes back tomorrow). The longer line
    // (sub) isn't shown, as on the web's phone width: the button opens the page that has it.
    if (_bnShut[title] == _bnDay()) return const SizedBox.shrink();
    final s = Sb.of(context);
    final c = full ? s.err : s.warn;
    final label = cta.replaceFirst(RegExp(r'^[^\u0600-\u06FFA-Za-z0-9]+'), '');
    return Padding(
      padding: const EdgeInsets.only(bottom: 10),
      child: Material(
        color: Color.alphaBlend(c.withValues(alpha: .07), s.card),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12), side: BorderSide(color: c.withValues(alpha: .32))),
        clipBehavior: Clip.antiAlias,
        child: InkWell(
          onTap: onTap,
          child: Padding(
            padding: const EdgeInsetsDirectional.fromSTEB(12, 4, 2, 4),
            child: Column(mainAxisSize: MainAxisSize.min, children: [
              Row(children: [
                Text(icon, style: const TextStyle(fontSize: 15)),
                const SizedBox(width: 8),
                Expanded(child: Text(title, maxLines: 2, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 13.5, height: 1.4))),
                const SizedBox(width: 6),
                OutlinedButton(
                  onPressed: onTap,
                  style: OutlinedButton.styleFrom(
                    visualDensity: VisualDensity.compact,
                    minimumSize: const Size(0, 32),
                    padding: const EdgeInsets.symmetric(horizontal: 10),
                    foregroundColor: c,
                    backgroundColor: s.card,
                    side: BorderSide(color: c.withValues(alpha: .45)),
                    shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(9)),
                  ),
                  child: Text(label, style: const TextStyle(fontSize: 12.5, fontWeight: FontWeight.w600)),
                ),
                IconButton(
                  tooltip: 'اقفل',
                  visualDensity: VisualDensity.compact,
                  iconSize: 18,
                  onPressed: () => _bnClose(title),
                  icon: Icon(Icons.close_rounded, color: s.muted),
                ),
              ]),
              if (pctUsed != null) Padding(padding: const EdgeInsetsDirectional.only(end: 10, bottom: 6), child: UsageBar(pctUsed.clamp(0, 100).toDouble())),
            ]),
          ),
        ),
      ),
    );
  }

  String _bnDay() {
    final d = DateTime.now();
    return '${d.year}-${d.month}-${d.day}';
  }

  Future<void> _bnClose(String title) async {
    final d = _bnDay();
    setState(() {
      _bnShut.removeWhere((k, v) => v != d);
      _bnShut[title] = d;
    });
    try {
      (await SharedPreferences.getInstance()).setString('sb.m.bn.x', jsonEncode(_bnShut));
    } catch (_) {}
  }

  List<Widget> _banners(BuildContext context, Json me) {
    final s = Sb.of(context);
    final out = <Widget>[];
    final pl = me.m('plan'), u = me.m('usage');
    final upct = u.n('pct');
    final pending = me.s('pendingRequest');
    final asked = pending.isNotEmpty && pending != 'wa' && pending != 'topup';
    final running = pl.s('name').isNotEmpty && !pl.b('expired'), topupAsked = pending == 'topup';
    // «عرض الشهرين»: its one balance is used up, so the banner is about a new plan (it starts right away)
    final pool = u.b('pool'), poolOut = pool && running && upct >= 100;
    void plan([String kind = '']) => context.push(kind.isEmpty ? '/m/plan' : '/m/plan?kind=$kind');
    if (pl.s('name').isNotEmpty && pl.b('expired')) {
      out.add(_bar(context, '⛔', 'اشتراكك في باقة ${pl.s('name')} خلص يوم ${date(pl.s('endsAt'))}',
          asked ? 'طلب التجديد وصلنا وبيتراجع، والمساعد هيرجع يرد أول ما نتأكد من الدفع.' : 'المساعد واقف على موقعك ومش بيرد على زباينك. جدّد ويرجع يشتغل في ساعتها.',
          asked ? 'شوف الطلب' : '🔁 جدّد دلوقتي', () => plan(asked ? '' : 'renew'), full: true, sale: true));
    } else if (pl.s('name').isNotEmpty && pl.i('daysLeft') <= 5 && !pl.has('next') && !pl.m('salla').b('renews')) {
      final d = pl.i('daysLeft');
      out.add(_bar(context, '⏳', 'تجديد باقتك قرّب: بتخلص يوم ${date(pl.s('endsAt'))}${d <= 1 ? ' (بكرة)' : ' (بعد ${fmt(d)} يوم)'}',
          asked ? 'طلب التجديد وصلنا وبيتراجع، والمدة الجديدة بتبدأ بعد آخر يوم في باقتك.' : 'جدّد من دلوقتي عشان المساعد مايقفش لحظة، والمدة الجديدة بتبدأ بعد آخر يوم في باقتك.',
          asked ? 'شوف الطلب' : '🔁 جدّد الباقة', () => plan(asked ? '' : 'renew'), sale: true));
    } else if (pl.s('name').isEmpty && u.b('trialEnded')) {
      out.add(_bar(context, '⛔', 'التجربة المجانية خلصت يوم ${date(u.s('trialEnds'))}',
          asked ? 'طلب الاشتراك وصلنا وبيتراجع، والمساعد هيرجع يرد أول ما نتأكد من الدفع.' : 'المساعد واقف ومش بيرد على زباينك. اختار باقة ويرجع يشتغل على طول.',
          asked ? 'شوف الطلب' : '💎 اختار باقة', plan, full: true, sale: true));
    } else if (pl.s('name').isEmpty && u.b('trialWaits') && upct < 100) {   // the trial's days wait for the first channel link (the web's banner)
      out.add(_bar(context, '⏱️', 'تجربتك المجانية لسه مابدأتش تتعد', 'أيامها الـ ${fmt(u.i('trialDays') > 0 ? u.i('trialDays') : 3)} بتبدأ من أول ما تربط واتساب أو ماسنجر أو إنستجرام أو تيليجرام. اربط دلوقتي وشوف المساعد بيرد على زباينك بنفسك.',
          '📱 اربط الواتساب', () => context.push('/m/wa')));
    } else if (pl.s('name').isEmpty && u.b('trial') && u.i('trialDaysLeft') <= 5 && upct < 100) {
      final d = u.i('trialDaysLeft');
      out.add(_bar(context, '⏳', 'التجربة المجانية بتخلص يوم ${date(u.s('trialEnds'))}${d <= 1 ? ' (بكرة)' : ' (بعد ${fmt(d)} يوم)'}',
          asked ? 'طلب الاشتراك وصلنا وبيتراجع.' : 'التجربة مش بتتجدد. اشترك في باقة من دلوقتي عشان المساعد مايقفش عن زباينك.', asked ? 'شوف الطلب' : '💎 اختار باقة', plan, sale: true));
    } else if (!pl.b('expired') && upct >= 100) {
      out.add(_bar(
          context,
          '🪫',
          pl.s('name').isNotEmpty ? (pool ? 'رصيد باقتك خلص' : 'رصيد الشهر خلص') : 'رسايل التجربة المجانية خلصت',
          topupAsked
              ? 'طلب الرسايل الإضافية وصلنا وبيتراجع، والمساعد هيرجع يرد أول ما نتأكد من الدفع.'
              : asked
              ? 'طلب الباقة وصلنا وبيتراجع، والمساعد هيرجع يرد أول ما نتأكد من الدفع.'
              : poolOut
              ? 'المساعد واقف ومش بيرد على زباينك. اشترك في باقة جديدة وبتبدأ فورًا برصيدها كامل، أو زوّد رسايل من «باقتي».'
              : running
                  ? 'المساعد واقف لحد أول الشهر. زوّد رسايل تكمّل بيها الشهر، وإحنا هنحسبلك العدد المناسب من استهلاكك.'
                  : 'المساعد واقف. اشترك في باقة ويرجع يرد على زباينك على طول.',
          topupAsked || asked ? 'شوف الطلب' : poolOut ? '💎 اختار باقة' : running ? '➕ زوّد رسايل' : '🚀 اشترك في باقة',
          () => plan(running && !topupAsked && !asked && !poolOut ? 'topup' : ''),
          full: true,
          pctUsed: 100,
          sale: true));
    } else if (!pl.b('expired') && upct >= 90) {
      out.add(_bar(
          context,
          '⚡',
          'استهلكت ${fmt(upct.round())}${pl.s('name').isNotEmpty ? (pool ? '% من رصيد باقتك' : '% من رصيد الشهر') : '% من رسايل التجربة'}',
          topupAsked
              ? 'طلب الرسايل الإضافية وصلنا وبيتراجع.'
              : running
                  ? 'زباينك بيسألوا كتير 👏 زوّد رسايل قبل ما الرصيد يخلص، وهنقترحلك العدد اللي يكفيك ${pool ? 'لآخر الباقة' : 'لآخر الشهر'}.'
                  : 'زباينك بيسألوا كتير 👏 اشترك في باقة قبل ما الرصيد يخلص والمساعد يقف.',
          topupAsked ? 'شوف الطلب' : running ? '➕ زوّد رسايل' : '🚀 اشترك في باقة',
          () => plan(running && !topupAsked ? 'topup' : ''),
          pctUsed: upct,
          sale: true));
    }
    // WhatsApp: unlinked by the phone, ending, or ended with a number still linked
    final sv = me.m('waService');
    if (sv.b('on') && sv.b('relink')) {
      out.add(_bar(context, '📵', 'واتساب المتجر اتفصل عن الموبايل', 'المساعد مش بيرد على زباينك على الواتساب لحد ما تربطه تاني من موبايل المتجر.', '📷 اربطه تاني', () => context.push('/m/wa'), full: true));
    } else {
      // the free WhatsApp days (WaAccount.FreeDays) aren't a renewal: no «جدّد» while they run
      final ending = sv.b('on') && !sv.b('always') && !sv.b('inPlan') && !sv.b('free') && sv.s('until').isNotEmpty && sv.i('daysLeft') <= sv.i('warnDays', 2);
      final ended = !sv.b('on') && !sv.b('always') && sv.s('until').isNotEmpty && sv.b('connected');
      if (ending || ended) {
        final d = sv.i('daysLeft');
        final subTx = pl.b('expired') ? 'جدّد باقتك' : 'اشترك في باقة';
        out.add(_bar(
            context,
            '📱',
            ended ? 'الواتساب وقف يوم ${date(sv.s('until'))}' : 'الواتساب شغال لحد يوم ${date(sv.s('until'))}${d <= 1 ? ' (بكرة)' : ' (بعد ${fmt(d)} يوم)'}',
            sv.b('pending')
                ? 'طلبك وصلنا وبيتراجع، والواتساب يرجع يشتغل أول ما نتأكد من الدفع.'
                : ended
                    ? 'المساعد مش بيرد على الواتساب ومفيش رسايل بتطلع من رقمك. الواتساب جوه كل الباقات: $subTx وكل حاجة ترجع زي ما كانت.'
                    : 'الواتساب جوه كل الباقات، فمش بيتجدد لوحده: اشترك في باقة قبل الميعاد ده عشان المساعد يفضل يرد على الواتساب.',
            sv.b('pending') ? 'شوف الطلب' : '💎 $subTx',
            () => plan(sv.b('pending') ? '' : 'plans'),
            full: ended,
            sale: true));
      }
    }
    // the admin approved / rejected a request
    final r = me.mOrNull('lastReply');
    if (r != null && r.s('id') != replySeen) {
      final bad = r.s('status') == 'rejected';
      final c = bad ? s.err : s.ok;
      out.add(Padding(
        padding: const EdgeInsets.only(bottom: 10),
        child: CardBox(
          color: c.withValues(alpha: .09),
          border: c.withValues(alpha: .35),
          onTap: () {
            _replySeen(r);
            context.push('/m/plan');
          },
          child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(bad ? '✕' : '✅', style: const TextStyle(fontSize: 22)),
            const SizedBox(width: 10),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text('${bad ? 'طلبك اترفض: ' : 'الإدارة وافقت على طلبك: '}${requestTitle(r)}', style: const TextStyle(fontWeight: FontWeight.w700)),
                Text(
                    bad
                        ? 'السبب: ${r.s('adminNote', '—')}'
                        : r.s('adminNote').isNotEmpty
                            ? 'رسالة الإدارة: ${r.s('adminNote')}'
                            : r.s('kind') == 'wa'
                                ? 'أرقام الواتساب الزيادة اشتغلت.'
                                : r.s('kind') == 'topup'
                                    ? (Me.I.value.m('usage').b('pool') ? 'الرسايل اتضافت لرصيد باقتك.' : 'الرسايل اتضافت لرصيد الشهر ده.')
                                    : 'باقتك اشتغلت.',
                    style: TextStyle(color: s.muted, fontSize: 13)),
                Align(alignment: AlignmentDirectional.centerEnd, child: Text(bad ? 'شوف الرد وابعته تاني ←' : 'شوف التفاصيل ←', style: TextStyle(color: s.brand, fontWeight: FontWeight.w600))),
              ]),
            ),
            IconButton(tooltip: 'شفته', icon: const Icon(Icons.close_rounded, size: 18), onPressed: () => _replySeen(r)),
          ]),
        ),
      ));
    }
    // the server's storage
    final st = me.m('storage');
    if (st.b('full')) {
      out.add(Padding(
          padding: const EdgeInsets.only(bottom: 10),
          child: Note('مساحة التخزين على السيرفر خلصت. مش هتقدر تضيف أو تعدّل داتا لحد ما تتمسح ملفات قديمة أو إدارة الموقع تزوّد المساحة. الشات نفسه شغال عادي.', color: s.err, icon: '⛔')));
    } else if (st.b('nearlyFull')) {
      out.add(Padding(
          padding: const EdgeInsets.only(bottom: 10),
          child: Note('مساحة التخزين على السيرفر قربت تخلص (${pct(st.i('percent'))}). لو رفعت ملفات كبيرة ممكن الرفع يتوقف، امسح الملفات اللي مش محتاجها.', color: s.warn, icon: '⚠️')));
    }
    return out;
  }

  // ------------------------------------------------------------------ «متجري»
  List<Widget> _shop(BuildContext context) {
    final s = Sb.of(context);
    final d = shop;
    if (d == null) return const [];
    Widget period(String label, Json p) => CardBox(
          onTap: () => context.go('/m/shop'),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(label, style: TextStyle(color: s.muted, fontSize: 12.5)),
            const SizedBox(height: 4),
            Text('${fmt(p.i('orders'))} أوردر', style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
            Text(money(p.n('sales')), style: TextStyle(color: s.brand, fontWeight: FontWeight.w600, fontSize: 13)),
            if (p.i('visitors') > 0) Text('${fmt(p.i('visitors'))} زائر', style: TextStyle(color: s.muted, fontSize: 12)),
          ]),
        );
    final top = d.ls('top'), low = d.ls('low');
    return [
      const SizedBox(height: 14),
      Section(
        title: '🛍️ متجري',
        trailing: TextButton(onPressed: () => context.push('/m/shop-home'), child: const Text('إعداد المتجر')),
        children: [
          Row(children: [
            Expanded(child: period('النهارده', d.m('today'))),
            const SizedBox(width: 8),
            Expanded(child: period('الأسبوع ده', d.m('week'))),
            const SizedBox(width: 8),
            Expanded(child: period('الشهر ده', d.m('month'))),
          ]),
          if (top.isNotEmpty)
            CardBox(
              child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                const Text('🔥 الأكتر مبيعًا', style: TextStyle(fontWeight: FontWeight.w600)),
                for (final p in top.take(5))
                  InkWell(
                    onTap: p.i('id') > 0 ? () => context.push('/m/products/${p.i('id')}') : null,
                    child: Padding(
                      padding: const EdgeInsets.symmetric(vertical: 6),
                      child: Row(children: [
                        Expanded(child: Text(p.s('name'), maxLines: 1, overflow: TextOverflow.ellipsis)),
                        Text('${fmt(p.i('qty', p.i('sold')))} قطعة', style: TextStyle(color: s.muted, fontSize: 12.5)),
                      ]),
                    ),
                  ),
              ]),
            ),
          if (low.isNotEmpty)
            CardBox(
              color: s.warn.withValues(alpha: .07),
              onTap: () => context.push('/m/products?st=low'),
              child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                const Text('⚠️ المخزون قرّب يخلص', style: TextStyle(fontWeight: FontWeight.w600)),
                for (final p in low.take(5))
                  Padding(
                    padding: const EdgeInsets.symmetric(vertical: 4),
                    child: Row(children: [
                      Expanded(child: Text(p.s('name'), maxLines: 1, overflow: TextOverflow.ellipsis)),
                      Text('فاضل ${fmt(p.i('stock'))}', style: TextStyle(color: s.err, fontSize: 12.5, fontWeight: FontWeight.w600)),
                    ]),
                  ),
              ]),
            ),
        ],
      ),
    ];
  }

  // ------------------------------------------------------------------ «زبايني» (crHome)
  static const _groups = {
    'lost': ('😴', 'اشتروا واختفوا'),
    'cart': ('🛒', 'سابوا السلة'),
    'ask': ('💬', 'سألوا وماشتروش'),
    'fresh': ('🌱', 'أول أوردر ليهم'),
    'vip': ('⭐', 'أحسن زباينك'),
  };

  // «المساعد كسّبك كام»: chat orders, carts back, «بلّغني لما يرجع», fake orders stopped; hidden while there is none
  List<Widget> _earned(BuildContext context) {
    final r = earn;
    if (r == null) return const [];
    String money(num v) => '${fmt(v.round())} ج.م';
    final rows = <String>[
      if (r.i('chatN') > 0) '🤖 ${fmt(r.i('chatN'))} أوردر من الشات: ${money(r.n('chat'))}',
      if (r.i('cartN') > 0) '🛒 ${fmt(r.i('cartN'))} سلة متروكة رجعت اشترت: ${money(r.n('cart'))}',
      if (r.i('restockN') > 0) '🔔 ${fmt(r.i('restockN'))} أوردر بعد «بلّغني لما يرجع»: ${money(r.n('restock'))}',
      if (r.i('fakeN') > 0)
        '🚫 ${fmt(r.i('fakeN'))} أوردر وهمي اتلغى قبل الشحن${r.n('saved') > 0 ? '، وفّر عليك ${money(r.n('saved'))} شحن ومرتجع' : r.n('fakeValue') > 0 ? ' (قيمتهم ${money(r.n('fakeValue'))})' : ''}',
    ];
    if (rows.isEmpty) return const [];
    final total = r.n('total');
    return [
      const SizedBox(height: 14),
      Section(title: '💰 المساعد كسّبك ${total > 0 ? '${money(total)} ' : ''}آخر 30 يوم', children: [
        Wrap(spacing: 8, runSpacing: 8, children: [for (final t in rows) Chip(label: Text(t))]),
      ]),
    ];
  }

  List<Widget> _customers(BuildContext context) {
    final s = Sb.of(context);
    final r = crm;
    if (r == null) return const [];
    final chips = <Widget>[];
    final watch = r.i('watch');
    if (watch > 0) {
      chips.add(ActionChip(
        avatar: const Text('⚠️'),
        label: Text('${fmt(watch)} ${watch == 1 ? 'أوردر محتاج' : watch == 2 ? 'أوردرين محتاجين' : 'أوردرات محتاجة'} تبص عليه قبل الشحن'),
        labelStyle: TextStyle(color: s.err),
        onPressed: () => context.push('/m/crm'),
      ));
    }
    final g = r.m('groups');
    for (final k in _groups.keys) {
      final n = g.m(k).i('n');
      if (n > 0) {
        chips.add(ActionChip(avatar: Text(_groups[k]!.$1), label: Text('${fmt(n)} ${_groups[k]!.$2}'), onPressed: () => context.push('/m/crm?group=$k')));
      }
    }
    if (chips.isEmpty) return const [];
    return [
      const SizedBox(height: 14),
      Section(title: '👥 زباينك', children: [Wrap(spacing: 8, runSpacing: 8, children: chips.take(5).toList())]),
    ];
  }

  // ------------------------------------------------------------------ where the assistant answers
  List<Widget> _channels(BuildContext context, Json me) {
    final s = Sb.of(context);
    final sh = me.m('shopify'), eo = me.m('easyorders');
    final shLinked = sh.s('domain').isNotEmpty;
    final eoLinked = eo.b('connected');
    final wcLinked = me.m('woocommerce').b('connected');
    final wa = me.m('orderConfirm').b('whatsapp');
    final origins = me.s('allowedOrigins').split(',').where((x) => x.trim().isNotEmpty).length;
    Widget chip(bool on, String text, String route) => ActionChip(
          label: Text('$text${on ? ' ✓' : ''}'),
          side: BorderSide(color: on ? s.ok.withValues(alpha: .5) : s.line),
          backgroundColor: on ? s.ok.withValues(alpha: .08) : null,
          onPressed: () => context.push(route),
        );
    return [
      Section(title: 'المساعد بيرد فين', children: [
        Wrap(spacing: 8, runSpacing: 8, children: [
          chip(origins > 0, '🌐 شات موقعك', chatHome()),
          chip(true, '🔗 لينك الشات', '/m/install?tab=link'),
          chip(wa, '💬 واتساب', '/m/wa'),
          if (Me.I.can('shopify') || shLinked) chip(shLinked, 'Shopify', '/m/shopify'),
          if (Me.I.can('easyorders') || eoLinked) chip(eoLinked, 'EasyOrders', '/m/easyorders'),
          if (Me.I.can('woocommerce') || wcLinked) chip(wcLinked, 'WooCommerce', '/m/woocommerce'),
          if (me.m('zid').b('connected')) chip(true, 'Zid', '/m/zid'),
          if (me['salla'] != null) chip(me.m('salla').b('connected'), 'سلة', '/m/salla'),
        ]),
      ]),
    ];
  }

  // ------------------------------------------------------------------ the tiles (HM_TILES)
  List<Widget> _tiles(BuildContext context, Json me) {
    final s = Sb.of(context);
    final kn = me.m('knowledge'), pl = me.m('plan'), sv = me.m('waService');
    final sh = me.m('shopify'), eo = me.m('easyorders');
    final hasData = kn.i('chars') > 0 || sh.s('domain').isNotEmpty || eo.b('connected') || me.m('woocommerce').b('connected') || me.m('salla').b('connected') || me.m('zid').b('connected');
    final origins = me.s('allowedOrigins').split(',').where((x) => x.trim().isNotEmpty).length;
    final wa = me.m('orderConfirm').b('whatsapp');
    final next = !hasData ? 'data' : origins == 0 ? 'install' : '';
    final custN = crm?.i('all') ?? 0;
    final waText = wa && sv.b('on')
        ? '✓ مربوط'
        : wa
            ? (noSales ? '⏳ الخدمة خلصت' : '⏳ الخدمة خلصت، جدّدها')
            : sv.b('on')
                ? 'اربطه'
                : me.s('waComing').isNotEmpty
                    ? '⏳ جاي مع «${me.s('waComing')}»'
                    : '📱 ضيفه لباقتك';
    // id, icon, name, what it is, where it stands, route, done
    final tiles = <(String, String, String, String, String, String, bool)>[
      if (Me.I.can('crm')) ('customers', '👥', 'زبايني', 'ملف لكل زبون، ومين تبيعله تاني ومين تاخد بالك منه', custN > 0 ? '✓ ${fmt(custN)} زبون' : 'هيظهروا لوحدهم', '/m/crm', custN > 0),
      if (Me.I.can('broadcast')) ('offers', '📣', 'ابعت عرض', 'عرضك يوصل لزباينك على الواتساب والتيليجرام', '📣 ابعت عرضك', '/m/offers', false),
      ('data', '🎓', 'علّم مساعدك', 'ارفع ملفاتك أو اكتب نصوص، والمساعد يتعلّم منها', hasData ? '✓ فيه داتا · ${dataSize(kn.i('chars'))}' : 'ابدأ من هنا', '/m/data', hasData),
      ('look', '🎨', 'شكل الشات', Me.I.can('styles') ? 'أكتر من 30 شكل للفقاعة وأي لون يناسب براندك' : 'اسم الشات وشكل الفقاعة ولونها', '🎨 غيّر الشكل واللون', '/m/chat-look', false),
      ('install', '🧩', 'الشات على موقعك', 'فقاعة شات على متجرك في Shopify أو EasyOrders أو أي موقع', origins > 0 ? '✓ شغال على ${fmt(origins)} دومين' : '⏳ ضيف الكود لموقعك', chatHome(), origins > 0),
      ('wa', '💬', 'واتساب', 'المساعد يرد على واتساب متجرك بنفس الداتا', waText, '/m/wa', wa && sv.b('on')),
      ('settings', '⚙️', 'المساعد', 'اسمه وأسلوب كلامه وتعليماتك ليه', me.s('botName').isNotEmpty ? '🤖 ${me.s('botName')}' : 'سمّيه', '/m/assistant', false),
      ('plan', '💎', 'باقتي', noSales ? 'استهلاكك وباقتك' : 'استهلاكك وباقتك والتجديد', pl.s('name').isNotEmpty ? (pl.b('expired') ? (noSales ? '⛔ خلصت' : '⛔ جدّدها') : '✓ ${pl.s('name')}') : 'تجربة مجانية', '/m/plan', pl.s('name').isNotEmpty && !pl.b('expired')),
      if (Me.I.can('council')) ('council', '🧠', 'فكّر معانا', 'اعرض فكرتك على 7 مستشارين وخد رأي واضح', '💡 اعرض فكرة', '/m/council', false),
    ];
    return [
      Section(title: 'كمّل تجهيز مساعدك', children: [
        GridView.count(
          crossAxisCount: 2,
          shrinkWrap: true,
          physics: const NeverScrollableScrollPhysics(),
          mainAxisSpacing: 10,
          crossAxisSpacing: 10,
          childAspectRatio: 1.0,
          children: [
            for (final t in tiles)
              CardBox(
                border: t.$1 == next ? s.brand : null,
                color: t.$1 == next ? s.brand.withValues(alpha: .07) : null,
                onTap: () => context.push(t.$6),
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(t.$2, style: const TextStyle(fontSize: 24)),
                  const SizedBox(height: 4),
                  Text(t.$3, style: const TextStyle(fontWeight: FontWeight.w700)),
                  Expanded(child: Text(t.$4, maxLines: 3, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 12))),
                  Pill(t.$1 == next ? '👈 ${t.$5}' : t.$5, color: t.$7 ? s.ok : t.$1 == next ? s.brand : s.muted),
                ]),
              ),
          ],
        ),
      ]),
    ];
  }
}

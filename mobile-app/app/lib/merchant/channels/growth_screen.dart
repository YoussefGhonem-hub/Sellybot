// /m/growth «مميزات الواتساب» (api/growth.ashx, Growth.cs), the web's #growth card (renderGrowth): messages Sellybot sends by itself from
// the store's number. Each part shows only when the plan has it (me.hide: carts, waimages, restock, report, handoff), like data-feat.
//   - the owner's own number (owner {phone}) for the report and «الزبون محتاجك»
//   - 🛒 abandoned carts (carts {enabled, delay, coupon}), 📷 pictures (on with the service), 🔔 back in stock (restock {enabled}),
//     📊 the weekly report (report {enabled}) and ☀️ the morning summary (report-daily {enabled}), each with «ابعتلي … دلوقتي»
//     (report-now {daily}), 🙋 «الزبون محتاجك» (handoff {enabled}) with who asked
//   - 📵 an unanswered order confirmation: the reminder after 1/3/6 hours or none (follow {hours}; me.orderConfirm.follow)
// Every POST answers with the whole state.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../core/me.dart';
import '../../core/sales.dart';
import '../../ui/kit.dart';
import 'common.dart';

const _cartSt = {'waiting': '⏳ مستني ميعاده', 'sent': '📤 اتبعت', 'recovered': '🎉 اشترى بعد الرسالة', 'ordered': '✅ اشترى لوحده', 'skipped': '— ماتبعتتش', 'failed': '⚠️ محتاج تبص عليه'};
const _rsSt = {'sent': '📤 اتبلّغ إنه رجع', 'expired': '— انتهى', 'failed': '⚠️ محتاج تبص عليه'};

String hoursAr(int h) => h == 1 ? 'ساعة' : h == 2 ? 'ساعتين' : '${fmt(h)} ساعات';

/// the text under «لو الزبون مردّش» (the web's ocFollowPaint)
String followText(Json f) {
  final h = f.has('hours') ? f.i('hours') : 3, team = f.ss('team');
  if (h == 0) return 'مش هنبعت تذكير، والطلب هيفضل «⏳ مستني رد الزبون» لحد ما يرد.';
  return 'لو مردّش بعد ${hoursAr(h)}، بنبعتله تذكير واحد من رقم متجرك. ولو فضل مردّش ${hoursAr(h)} كمان، بيبان «📵 مردّش» و'
      '${team.isNotEmpty ? 'بنبلّغ فريقك بالدور (${team.join('، ')}) يكلّمه.' : f.b('owner') ? 'بيوصلك تنبيه على رقمك تكلّمه.' : 'بيوصلك تنبيه تكلّمه، لو كتبت رقمك في صفحة الواتساب.'}'
      ' مش بنبعت بالليل، ولو رد بـ 1 أو 2 بعد كده بيتأكد أو يتلغي لوحده.';
}

/// «📵 لو الزبون مردّش»: the hours, its text and the last 30 days (shared by this screen, Shopify and EasyOrders)
class FollowPart extends StatelessWidget {
  final Json follow;
  final Future<void> Function(int hours) onPick;
  const FollowPart({super.key, required this.follow, required this.onPick});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final h = follow.has('hours') ? follow.i('hours') : 3;
    final st = follow.m('stats');
    final n = st.i('yes') + st.i('no') + st.i('silent');
    String pc(int x) => n > 0 ? pct((x * 100 / n).round()) : '—';
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      const Text('📵 لو الزبون مردّش', style: TextStyle(fontWeight: FontWeight.w600)),
      const SizedBox(height: 6),
      Seg<int>(values: const [1, 3, 6, 0], selected: h, label: (v) => v == 1 ? 'تذكير بعد ساعة' : v == 0 ? 'من غير تذكير' : 'بعد ${fmt(v)} ساعات', onPick: onPick),
      const SizedBox(height: 6),
      Text(followText(follow), style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
      if (n > 0 || st.i('waiting') > 0) ...[
        const SizedBox(height: 8),
        StatRow([
          (pc(st.i('yes')), 'اتأكدوا (آخر 30 يوم)', true),
          (pc(st.i('no')), 'الزباين لغوهم', false),
          (pc(st.i('silent')), 'مردّوش', false),
          if (st.i('waiting') > 0) (fmt(st.i('waiting')), 'لسه مستنيين ردهم', false),
          if (h > 0 && st.i('saved') > 0) (fmt(st.i('saved')), 'اتأكدوا بعد التذكير', true),
        ]),
      ],
    ]);
  }
}

/// POST growth.ashx?action=follow {hours}, then the "me" that shows it (shared)
Future<void> saveFollow(BuildContext context, int h) async {
  try {
    await Api.I.post('growth.ashx', {'hours': h}, q: {'action': 'follow'});
    await Me.I.reload();
    if (context.mounted) toast(context, h > 0 ? 'اتحفظ ✓ التذكير بعد ${hoursAr(h)}' : 'التذكير اتقفل');
  } catch (e) {
    if (context.mounted) toast(context, errText(e), error: true);
  }
}

/// «تذكير السلة المتروكة» on the Salla page: the same setting as this screen's carts card (growth.ashx action=carts), loaded by itself
class SallaCartPart extends StatefulWidget {
  final Json? state;   // tests: no call
  final bool zid;   // the same part on Zid's page
  const SallaCartPart({super.key, this.state, this.zid = false});
  @override
  State<SallaCartPart> createState() => _SallaCartPartState();
}

class _SallaCartPartState extends State<SallaCartPart> {
  late Json? g = widget.state;
  final coupon = TextEditingController();
  String msg = '';
  bool busy = false;

  @override
  void initState() {
    super.initState();
    if (g == null) _load();
  }

  @override
  void dispose() {
    coupon.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    try {
      final d = asJson(await Api.I.get('growth.ashx'));
      if (!mounted) return;
      setState(() => g = d);
      coupon.text = d.m('carts').s('coupon');
    } catch (e) {
      if (mounted) setState(() => msg = errText(e));
    }
  }

  Future<void> _save(Json over, String ok) async {
    final ct = g!.m('carts');
    setState(() {
      busy = true;
      msg = '';
    });
    try {
      final d = asJson(await Api.I.post('growth.ashx', {'enabled': ct.b('on'), 'delay': ct.i('delay') == 0 ? 60 : ct.i('delay'), 'coupon': coupon.text.trim(), ...over}, q: {'action': 'carts'}));
      if (!mounted) return;
      setState(() => g = d);
      toast(context, ok);
    } catch (e) {
      if (mounted) setState(() => msg = errText(e));
    }
    if (mounted) setState(() => busy = false);
  }

  @override
  Widget build(BuildContext context) {
    final d = g;
    if (d == null) return msg.isEmpty ? const SizedBox.shrink() : Msg(msg);
    final ct = d.m('carts'), sys = widget.zid ? 'Zid' : 'سلة';
    final by = ct.m('by').m(widget.zid ? 'zid' : 'salla');   // this platform's carts only
    final own = by.isEmpty ? ct : by, st = own.m('stats');
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        SwitchRow(
          title: 'تذكير السلة المتروكة',
          sub: 'زبون حط منتجات في السلة ومشي من غير ما يطلب؟ يوصله تذكير واحد من رقم متجرك فيه اللي اختاره ولينك يكمّل منه الطلب. بنتأكد من $sys إنه ماطلبش قبل ما نبعت.',
          value: ct.b('on'),
          onChanged: busy ? null : (v) => _save({'enabled': v}, v ? 'تذكير السلة المتروكة اتفعّل ✅' : 'تذكير السلة المتروكة اتقفل'),
        ),
        if (ct.b('on')) ...[
          const SizedBox(height: 10),
          StatRow([(fmt(st.i('sent')), 'تذكير اتبعت (30 يوم)', false), (fmt(st.i('recovered')), 'رجعوا اشتروا بعده', true), (fmt(st.i('waiting')), 'مستنيين ميعادهم', false)]),
          const SizedBox(height: 10),
          const Text('يتبعت بعد', style: TextStyle(fontWeight: FontWeight.w600)),
          const SizedBox(height: 6),
          Seg<int>(
            values: const [30, 60, 180],
            selected: ct.i('delay'),
            label: (v) => v == 30 ? 'نص ساعة' : v == 60 ? 'ساعة' : '3 ساعات',
            onPick: (v) => _save({'delay': v}, 'اتحفظ ✓'),
          ),
          const SizedBox(height: 10),
          Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Expanded(child: Field(coupon, 'كود خصم (اختياري)', hint: 'مثلًا: BACK10', dir: TextDirection.ltr, maxLength: 30)),
            const SizedBox(width: 8),
            Padding(
              padding: const EdgeInsets.only(top: 6),
              child: BusyButton('حفظ', ghost: true, onPressed: () => _save({}, coupon.text.trim().isNotEmpty ? 'اتحفظ كود الخصم ✓' : 'اتشال كود الخصم')),
            ),
          ]),
          Text(
            'الكود لازم يكون معمول عندك في $sys. ومش بنبعت بالليل (من 11 لـ 9 الصبح بتوقيت مصر)، ولا أكتر من تذكير لنفس الرقم كل 3 أيام. لو مشغّل تذكير السلات من ${widget.zid ? 'Zid نفسه' : 'سلة نفسها'}، سيب واحد فيهم بس عشان الزبون مايوصلوش رسالتين.',
            style: TextStyle(color: Sb.of(context).muted, fontSize: 13, height: 1.55),
          ),
          Warns([
            if (!d.b('service')) '⚠️ الواتساب مش شغال دلوقتي، فالرسايل مش هتتبعت.' else if (!d.b('whatsapp')) '⚠️ واتساب المتجر مش مربوط، فالرسايل مش هتتبعت. اربطه من صفحة الواتساب.',
          ]),
          _cartRows(context, own),
        ],
        if (msg.isNotEmpty) Msg(msg),
      ]),
    );
  }
}

Widget _cartRows(BuildContext context, Json ct) => RecentRows(
      rows: ct.ls('recent'),
      empty: 'لسه مفيش سلات متروكة من ساعة ما فعّلتها. أول واحدة هتظهر هنا.',
      unit: 'سلة',
      row: (r) => RecentRow(
        head: r.s('customer', 'زبون'),
        line: [r.s('items'), r.s('total')].where((x) => x.isNotEmpty).join(' · '),
        status: _cartSt[r.s('status')] ?? r.s('status'),
        tone: stTone(Sb.of(context), r.s('status')),
        small: [ago(r.s('at')), r.s('note')].where((x) => x.isNotEmpty).join(' · '),
      ),
    );

class MGrowthScreen extends StatefulWidget {
  const MGrowthScreen({super.key});
  @override
  State<MGrowthScreen> createState() => _MGrowthScreenState();
}

class _MGrowthScreenState extends State<MGrowthScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  Json? fresh;
  final owner = TextEditingController(), coupon = TextEditingController(), lkCoupon = TextEditingController();
  String msg = '', weekly = '', daily = '';
  bool _filled = false;

  @override
  void dispose() {
    owner.dispose();
    coupon.dispose();
    lkCoupon.dispose();
    super.dispose();
  }

  Future<Json> _load() async {
    final d = asJson(await Api.I.get('growth.ashx'));
    fresh = null;
    _fill(d, force: !_filled);
    _filled = true;
    return d;
  }

  void _fill(Json g, {bool force = false}) {
    if (force) {
      owner.text = localPhone(g.s('ownerPhone'));
      coupon.text = g.m('carts').s('coupon');
      lkCoupon.text = g.m('browse').s('coupon');
    }
  }

  Future<bool> _save(String action, Json body, String? ok) async {
    setState(() => msg = '');
    try {
      final g = asJson(await Api.I.post('growth.ashx', body, q: {'action': action}));
      if (!mounted) return true;
      setState(() => fresh = g);
      if (ok != null) toast(context, ok);
      return true;
    } catch (e) {
      if (mounted) setState(() => msg = errText(e));
      return false;
    }
  }

  @override
  Widget build(BuildContext context) => SbPage(
        title: 'مميزات الواتساب',
        actions: [IconButton(tooltip: 'حدّث', icon: const Icon(Icons.refresh_rounded), onPressed: () => key.currentState?.reload())],
        body: ValueListenableBuilder<Json>(
          valueListenable: Me.I,
          builder: (context, _, _) => LoadView<Json>(key: key, load: _load, builder: (context, d, reload) => _page(context, fresh ?? d)),
        ),
      );

  /// what stands in the way of the messages going out (the web's grBase)
  List<String> _base(Json g) => !g.b('service')
      ? ['⚠️ الواتساب مش شغال دلوقتي، فالرسايل مش هتتبعت. هو جوه كل الباقات: اشترك أو جدّد من «باقتي».']
      : !g.b('whatsapp')
          ? ['⚠️ واتساب المتجر مش مربوط، فالرسايل مش هتتبعت. اربطه من صفحة الواتساب.']
          : [];

  Widget _page(BuildContext context, Json g) {
    final s = Sb.of(context);
    final can = Me.I.can;
    final any = ['carts', 'waimages', 'restock', 'report', 'handoff'].any(can);
    return Items([
      Text('رسايل بتتبعت لوحدها من رقم متجرك، كل واحدة لزبون معيّن بسبب حاجة عملها، عشان تبيع أكتر وماتفوّتش زبون.', style: TextStyle(color: s.muted, height: 1.55)),
      if (!g.b('service'))
        Note('⚠️ الواتساب مش شغال دلوقتي، فالرسايل مش هتتبعت.', color: s.warn, action: noSales ? null : TextButton(onPressed: () => goTo(context, '/m/plan?kind=plans'), child: const Text('💎 شوف الباقات')))
      else if (!g.b('whatsapp'))
        Note('⚠️ واتساب المتجر مش مربوط، فالرسايل مش هتتبعت.', color: s.warn, action: TextButton(onPressed: () => goTo(context, '/m/wa'), child: const Text('اربطه'))),
      if (can('report') || can('handoff')) _owner(context),
      if (can('carts')) _carts(context, g),
      if (can('carts') && g.m('browse').isNotEmpty) _look(context, g),
      if (can('waimages')) _images(context, g),
      if (can('restock')) _restock(context, g),
      if (can('report')) _report(context, g),
      if (can('report')) _daily(context, g),
      if (can('handoff')) _handoff(context, g),
      _follow(context),
      if (!any) const EmptyState('باقتك مافيهاش مميزات الواتساب دي.', icon: '🚀'),
      if (msg.isNotEmpty) Msg(msg),
    ]);
  }

  Widget _owner(BuildContext context) => Panel(
        title: '📱 رقمك انت على الواتساب',
        sub: 'التقرير الأسبوعي وتنبيه «زبون محتاجك» بيوصلوك على الرقم ده من رقم المتجر. لو كتبت نفس رقم المتجر، تنبيهات الزباين بتوصلك من رقم Sellybot عشان يجيلك إشعار.',
        children: [
          Field(owner, 'رقمك', hint: '01001234567', keyboard: TextInputType.phone, dir: TextDirection.ltr),
          BusyButton('💾 حفظ', ghost: true, onPressed: () async {
            final p = phoneTyped(owner.text);
            await _save('owner', {'phone': p}, p.isNotEmpty ? 'اتحفظ رقمك ✓' : 'اتشال رقمك');
          }),
        ],
      );

  Json _cartBody(Json g, Json over) {
    final ct = g.m('carts');
    return {'enabled': ct.b('on'), 'delay': ct.i('delay') == 0 ? 60 : ct.i('delay'), 'coupon': coupon.text.trim(), ...over};
  }

  Widget _carts(BuildContext context, Json g) {
    final ct = g.m('carts'), st = ct.m('stats');
    final w = <String>[..._base(g)];
    if (ct.b('on') && !g.b('shopify') && !g.b('salla')) {
      w.add('⚠️ استرجاع السلة شغال مع Shopify بس، وربط Shopify الكامل مش موجود.');
    } else if (ct.b('on') && g.b('shopify') && !ct.b('scope')) {
      w.add('⚠️ التطبيق ناقصه صلاحية read_orders، فمش هنعرف السلات المتروكة. ضيفها في Scopes واعمل Release ووافق عليها، وبعدين اربط تاني.');
    }
    if (ct.b('on') && g.b('shopify') && st.i('nophone') >= 5 && st.i('sent') == 0) {
      w.add('ℹ️ ${fmt(st.i('nophone'))} سلة متروكة من غير رقم موبايل. لو ده بيحصل مع كل الزباين، غالبًا Shopify مخبّي الأرقام عن التطبيق: فعّل الوصول لـ Protected customer data (الاسم ورقم الموبايل) من إعدادات التطبيق.');
    }
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        SwitchRow(
          title: '🛒 استرجاع السلة المتروكة',
          sub: 'زبون وصل لصفحة الدفع وكتب رقمه ومشي من غير ما يطلب؟ يوصله تذكير واحد من رقم متجرك فيه اللي اختاره ولينك يكمّل منه الطلب.',
          value: ct.b('on'),
          onChanged: (v) => _save('carts', _cartBody(g, {'enabled': v}), v ? 'استرجاع السلة اتفعّل ✅' : 'استرجاع السلة اتقفل'),
        ),
        const Expand(
          title: '💡 إزاي بتشتغل؟ ولازمها إيه؟',
          child: Text('• شغالة مع Shopify (ربط كامل). EasyOrders مابتديش أي طريقة نعرف بيها السلات المتروكة، فمش هتشتغل معاها.\n'
              '• Shopify بيبلّغنا أول ما الزبون يوصل لصفحة الدفع. لو كتب رقم موبايله وماطلبش، بنستنى المدة اللي تختارها، ونتأكد من Shopify إنه ماطلبش، وبعدين نبعتله رسالة واحدة.\n'
              '• مش بنبعت بالليل (من 11 بالليل لـ 9 الصبح بتوقيت مصر)، ومش أكتر من تذكير لنفس الرقم كل 3 أيام، والزبون يقدر يبعت «وقف» فمايوصلهوش تاني.\n'
              '• لو الزبون رد على التذكير، المساعد عارف هو كان عايز يطلب إيه ومعاه اللينك، فيساعده يكمّل.\n'
              '• Shopify بيخبّي اسم الزبون ورقمه عن التطبيقات لحد ما تسمح: لو لقيت في اللستة «Shopify مخبّيه»، فعّل الوصول لـ Protected customer data (الاسم ورقم الموبايل) من إعدادات التطبيق على Shopify.',
              style: TextStyle(height: 1.6, fontSize: 13.5)),
        ),
        if (ct.b('on')) ...[
          const SizedBox(height: 10),
          StatRow([(fmt(st.i('sent')), 'تذكير اتبعت (30 يوم)', false), (fmt(st.i('recovered')), 'رجعوا اشتروا بعده', true), (fmt(st.i('waiting')), 'مستنيين ميعادهم', false)]),
          const SizedBox(height: 10),
          const Text('يتبعت بعد', style: TextStyle(fontWeight: FontWeight.w600)),
          const SizedBox(height: 6),
          Seg<int>(
            values: const [30, 60, 180],
            selected: ct.i('delay'),
            label: (v) => v == 30 ? 'نص ساعة' : v == 60 ? 'ساعة' : '3 ساعات',
            onPick: (v) => _save('carts', _cartBody(g, {'delay': v}), 'اتحفظ ✓'),
          ),
          const SizedBox(height: 10),
          Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Expanded(child: Field(coupon, 'كود خصم (اختياري)', hint: 'مثلًا: BACK10', dir: TextDirection.ltr, maxLength: 30)),
            const SizedBox(width: 8),
            Padding(
              padding: const EdgeInsets.only(top: 6),
              child: BusyButton('حفظ', ghost: true, onPressed: () => _save('carts', _cartBody(g, {}), coupon.text.trim().isNotEmpty ? 'اتحفظ كود الخصم ✓' : 'اتشال كود الخصم')),
            ),
          ]),
          Warns(w),
          _cartRows(context, ct),
        ],
      ]),
    );
  }

  // «👀 اتفرجوا ومشتروش» (Browse.cs; the web's #gfLook): the message's switch, after how many looks, a code; the group itself is in «زبايني»
  static const _lookSt = {'sent': '📤 اتبعتله', 'bought': '🎉 اشترى بعد الرسالة', 'off': '— الرسالة مقفولة', 'skipped': '— ماتبعتتش', 'failed': '⚠️ محتاج تبص عليه', 'sending': '⏳ بيتبعت'};
  Json _lookBody(Json g, Json over) {
    final lk = g.m('browse');
    return {'enabled': lk.b('on'), 'min': lk.i('min') == 0 ? 4 : lk.i('min'), 'coupon': lkCoupon.text.trim(), ...over};
  }

  Widget _look(BuildContext context, Json g) {
    final lk = g.m('browse');
    final w = <String>[if (lk.b('on')) ..._base(g)];
    if (!lk.b('shop') && !lk.b('shopify')) {
      w.add('ℹ️ الميزة دي بتشتغل مع «متجري»، أو مع Shopify لما أبلكيشن Sellybot يكون متسطّب على متجرك.');
    } else if (lk.b('shopify') && !lk.b('shop') && !lk.b('pixel')) {
      w.add(lk.b('pixelScopes') ? '⏳ بنشغّل متابعة الزيارات على متجرك في Shopify، خلال ساعة.' : 'ℹ️ عشان نعرف مين اتفرج على إيه في Shopify، الأبلكيشن محتاج صلاحية «متابعة الزيارات». هنبعتلك لينك توافق عليها منه أول ما نحدّث الأبلكيشن.');
    }
    final cats = lk.ls('cats');
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        SwitchRow(
          title: '👀 «اتفرجوا ومشتروش»',
          sub: 'زبون فتح نفس المنتج كذا مرة ومشي من غير ما يشتريه؟ يدخل جروب في «زبايني» على حسب قسم المنتج، ويوصله رسالة واحدة من رقم متجرك إن المنتج لسه متاح ولينكه.',
          value: lk.b('on'),
          onChanged: (v) => _save('browse', _lookBody(g, {'enabled': v}), v ? 'رسالة «اتفرجوا ومشتروش» اتفعّلت ✅' : 'رسالة «اتفرجوا ومشتروش» اتقفلت (الجروب لسه شغال في «زبايني»)'),
        ),
        const Expand(
          title: '💡 إزاي بتشتغل؟ ولازمها إيه؟',
          child: Text('• شغالة مع «متجري» لوحدها، ومع Shopify لما أبلكيشن Sellybot يكون متسطّب على متجرك وفيه صلاحية متابعة الزيارات.\n'
              '• بنعدّ كل مرة الزبون يفتح المنتج (الريفريش في نفس الخمس دقايق مش بيتعد). ولو فضل أسبوعين مايفتحهوش، العدّ بيبدأ من الأول.\n'
              '• الرسالة مابتروحش غير لزبون كتب رقمه بنفسه قبل كده: طلب قبل كده، أو كتب رقمه في صفحة الدفع، أو في «بلّغني لما يرجع». الزائر اللي عمره ماكتب رقمه بيتعد بس، ومش بيوصله حاجة.\n'
              '• بتتبعت بعد ساعتين من آخر مرة فتح فيها المنتج، لو ماطلبهوش. مش بنبعت بالليل، ولا لنفس الزبون أكتر من مرة في الأسبوع، ولا لو اتبعتله تذكير بالسلة. والزبون يقدر يبعت «وقف».\n'
              '• لو قفلت الرسالة، الزباين بيفضلوا يدخلوا الجروب في «زبايني»، وتقدر تبعتلهم عرض بنفسك من «ابعت عرض».',
              style: TextStyle(height: 1.6, fontSize: 13.5)),
        ),
        const SizedBox(height: 10),
        StatRow([(fmt(lk.i('all')), 'زبون اتفرج ومشتراش (${lk.i('days')} يوم)', false), (fmt(lk.i('sent')), 'اتبعتلهم رسالة', false), (fmt(lk.i('bought')), 'اشتروا بعد الرسالة', true)]),
        const SizedBox(height: 10),
        const Text('بعد كام مرة فتح المنتج', style: TextStyle(fontWeight: FontWeight.w600)),
        const SizedBox(height: 6),
        Seg<int>(values: const [3, 4, 5, 6], selected: lk.i('min'), label: (v) => '$v', onPick: (v) => _save('browse', _lookBody(g, {'min': v}), 'اتحفظ ✓')),
        const SizedBox(height: 10),
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Expanded(child: Field(lkCoupon, 'كود خصم في الرسالة (اختياري)', hint: 'مثلًا: LOOK10', dir: TextDirection.ltr, maxLength: 30)),
          const SizedBox(width: 8),
          Padding(
            padding: const EdgeInsets.only(top: 6),
            child: BusyButton('حفظ', ghost: true, onPressed: () => _save('browse', _lookBody(g, {}), lkCoupon.text.trim().isNotEmpty ? 'اتحفظ كود الخصم ✓' : 'اتشال كود الخصم')),
          ),
        ]),
        Expand(title: '👁️ شكل الرسالة', child: _preview(context, lk.s('sample'))),
        if (cats.isNotEmpty) ...[
          const SizedBox(height: 8),
          const Text('📂 على حسب القسم', style: TextStyle(fontWeight: FontWeight.w600)),
          for (final k in cats)
            ListTile(
              dense: true,
              contentPadding: EdgeInsets.zero,
              title: Text(k.s('name')),
              trailing: Text('${fmt(k.i('n'))} زبون ←'),
              onTap: () => context.push('/m/crm?group=${Uri.encodeQueryComponent('look:${k.s('name')}')}'),
            ),
        ],
        Warns(w),
        RecentRows(
          rows: lk.ls('last'),
          empty: 'لسه محدش اتفرج على منتج ${lk.i('min')} مرات ومشتراش. أول واحد هيظهر هنا.',
          unit: 'زبون',
          row: (r) => RecentRow(
            head: r.s('title'),
            line: [r.s('name').isNotEmpty ? r.s('name') : r.s('phone'), '${r.i('views')} مرات', r.s('cat')].where((x) => x.isNotEmpty).join(' · '),
            status: _lookSt[r.s('status')] ?? r.s('status'),
            tone: stTone(Sb.of(context), r.s('status')),
            small: [ago(r.s('at')), r.s('note')].where((x) => x.isNotEmpty).join(' · '),
          ),
        ),
      ]),
    );
  }

  Widget _images(BuildContext context, Json g) {
    final s = Sb.of(context);
    final on = g.m('images').b('on');
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          const Text('📷', style: TextStyle(fontSize: 20)),
          const SizedBox(width: 8),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              const Text('المساعد بيفهم الصور', style: TextStyle(fontWeight: FontWeight.w600)),
              Text('الزبون يبعت صورة منتج شافه في حتة تانية، والمساعد يدوّر في منتجاتك ويرشّحله الأقرب بسعره ولينكه. ولو صورة مشكلة، يعتذر ويقوله إنك هتتابع معاه.',
                  style: TextStyle(color: s.muted, fontSize: 13, height: 1.5)),
            ]),
          ),
          const SizedBox(width: 8),
          Pill(on ? '✅ شغالة لوحدها' : 'بتشتغل مع الواتساب', color: on ? s.ok : s.muted),
        ]),
        const SizedBox(height: 6),
        Text('🎤 والفويس نوت كمان: المساعد بيسمعها ويرد عليها زي الرسالة المكتوبة.', style: TextStyle(color: s.muted, fontSize: 12.5)),
      ]),
    );
  }

  Widget _restock(BuildContext context, Json g) {
    final rs = g.m('restock');
    final w = <String>[..._base(g)];
    if (rs.b('on') && !rs.b('canWatch')) w.add('⚠️ عشان نعرف إن المنتج رجع، لازم متجرك يكون مربوط بـ Shopify (ربط كامل) أو EasyOrders.');
    final top = rs.ls('top');
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        SwitchRow(
          title: '🔔 «بلّغني لما يرجع»',
          sub: 'زبون سأل على منتج أو مقاس خلصان؟ المساعد يعرض يبلّغه، ولو وافق، يوصله رسالة من رقم متجرك أول ما المنتج يرجع المخزون، فيه لينكه.',
          value: rs.b('on'),
          onChanged: (v) => _save('restock', {'enabled': v}, v ? '«بلّغني لما يرجع» اتفعّلت ✅' : '«بلّغني لما يرجع» اتقفلت'),
        ),
        const Expand(
          title: '💡 إزاي بتشتغل؟ ولازمها إيه؟',
          child: Text('• شغالة مع Shopify (ربط كامل) وEasyOrders، لأننا بنعرف المخزون منهم.\n'
              '• المساعد مش بيسجّل الزبون إلا لو وافق، وبيسجّل المقاس أو اللون بالظبط. لو المنتج طلع متاح، بيقوله ويبعتله اللينك على طول.\n'
              '• بنراجع المخزون كل شوية (مع Shopify بنعرف أول ما يتغيّر)، وأول ما يرجع بنبعت لكل اللي مستنيينه رسالة واحدة. مش بنبعت بالليل.\n'
              '• الطلب بيفضل مستني 60 يوم بالكتير، والزبون يقدر يبعت «وقف».\n'
              '• هتعرف من هنا أكتر منتجات الزباين مستنيينها، فتعرف تجيب إيه تاني.',
              style: TextStyle(height: 1.6, fontSize: 13.5)),
        ),
        if (rs.b('on')) ...[
          const SizedBox(height: 10),
          StatRow([(fmt(rs.i('waiting')), 'زبون مستني منتج يرجع', false), (fmt(rs.i('sent')), 'اتبلّغوا إنه رجع (30 يوم)', true)]),
          if (top.isNotEmpty) ...[
            const SizedBox(height: 10),
            const Text('🔥 أكتر منتجات الزباين مستنيينها', style: TextStyle(fontWeight: FontWeight.w700)),
            for (final t in top) InfoRow('${t.s('product')}${t.s('variant').isNotEmpty ? ' (${t.s('variant')})' : ''}', value: '${fmt(t.i('count'))} زبون'),
          ],
          Warns(w),
          RecentRows(
            rows: rs.ls('recent'),
            empty: 'لسه محدش اتبلّغ. أول ما منتج يرجع للي مستنيينه هيظهر هنا.',
            unit: 'زبون',
            row: (r) => RecentRow(
              head: r.s('product'),
              line: r.s('variant'),
              status: _rsSt[r.s('status')] ?? r.s('status'),
              tone: stTone(Sb.of(context), r.s('status')),
              small: [ago(r.s('at')), r.s('note')].where((x) => x.isNotEmpty).join(' · '),
            ),
          ),
        ],
      ]),
    );
  }

  Future<void> _now(bool isDaily) async {
    setState(() => msg = '');
    try {
      final r = asJson(await Api.I.post('growth.ashx', isDaily ? {'daily': true} : <String, dynamic>{}, q: {'action': 'report-now'}));
      if (!mounted) return;
      final text = r.s('text').replaceAll('*', '');
      setState(() {
        if (isDaily) {
          daily = text;
        } else {
          weekly = text;
        }
      });
      toast(context, isDaily ? 'الملخص اتبعتلك على الواتساب ✅' : 'التقرير اتبعتلك على الواتساب ✅');
    } catch (e) {
      if (mounted) setState(() => msg = errText(e));
    }
  }

  Widget _preview(BuildContext context, String t) => Container(
        padding: const EdgeInsets.all(10),
        decoration: BoxDecoration(color: Sb.of(context).soft, borderRadius: BorderRadius.circular(12)),
        child: SelectableText(t, style: const TextStyle(fontSize: 13, height: 1.5)),
      );

  Widget _report(BuildContext context, Json g) {
    final rp = g.m('report');
    final w = <String>[..._base(g)];
    if (rp.b('on') && g.s('ownerPhone').isEmpty) w.add('⚠️ اكتب رقمك انت على الواتساب فوق، عشان التقرير يوصلك.');
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        SwitchRow(
          title: '📊 التقرير الأسبوعي على واتساب',
          sub: 'كل يوم سبت الصبح يوصلك على رقمك: المساعد رد على كام رسالة، ونتايج المميزات، وأكتر حاجات الزباين سألوا عنها، والأسئلة اللي المساعد ماكانش عنده إجابتها عشان تضيفها.',
          value: rp.b('on'),
          onChanged: (v) => _save('report', {'enabled': v}, v ? 'التقرير الأسبوعي اتفعّل ✅ أول واحد يوم السبت الصبح' : 'التقرير الأسبوعي اتقفل'),
        ),
        if (rp.b('on')) ...[
          Wrap(spacing: 8, runSpacing: 6, crossAxisAlignment: WrapCrossAlignment.center, children: [
            BusyButton('📤 ابعتلي تقرير دلوقتي', ghost: true, onPressed: () => _now(false)),
            Text('📅 التقرير الجاي يوم السبت الصبح', style: TextStyle(color: Sb.of(context).muted, fontSize: 13)),
          ]),
          Warns(w),
          if (weekly.isNotEmpty) ...[const SizedBox(height: 8), _preview(context, weekly)],
        ],
      ]),
    );
  }

  Widget _daily(BuildContext context, Json g) {
    final rp = g.m('report');
    final w = <String>[..._base(g)];
    if (rp.b('daily') && g.s('ownerPhone').isEmpty) w.add('⚠️ اكتب رقمك انت على الواتساب فوق، عشان الملخص يوصلك.');
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        SwitchRow(
          title: '☀️ ملخص كل صباح على واتساب',
          sub: 'كل يوم الساعة 9 الصبح يوصلك على رقمك ملخص امبارح: المساعد رد على كام زبون، والأوردرات اللي اتأكدت واللي اتلغت واللي مردّش أصحابها ومين اتبلّغ يكلّمهم، والزباين اللي طلبوا يكلّموكم، والأسئلة اللي المساعد ماعرفش يرد عليها.',
          value: rp.b('daily'),
          onChanged: (v) => _save('report-daily', {'enabled': v}, v ? 'ملخص كل صباح اتفعّل ✅ أول واحد بكرة الساعة 9' : 'ملخص كل صباح اتقفل'),
        ),
        if (rp.b('daily')) ...[
          Wrap(spacing: 8, runSpacing: 6, crossAxisAlignment: WrapCrossAlignment.center, children: [
            BusyButton('📤 ابعتلي ملخص دلوقتي', ghost: true, onPressed: () => _now(true)),
            Text('📅 الملخص الجاي بكرة الساعة 9 الصبح', style: TextStyle(color: Sb.of(context).muted, fontSize: 13)),
          ]),
          Warns(w),
          if (daily.isNotEmpty) ...[const SizedBox(height: 8), _preview(context, daily)],
        ],
      ]),
    );
  }

  Widget _handoff(BuildContext context, Json g) {
    final ho = g.m('handoff');
    final w = <String>[..._base(g)];
    if (ho.b('on') && g.s('ownerPhone').isEmpty) w.add('⚠️ اكتب رقمك انت على الواتساب فوق، عشان التنبيه يوصلك. لحد كده الزباين بيتسجّلوا في «زباين محتاجينك» بس.');
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        SwitchRow(
          title: '🙋 «الزبون محتاجك»',
          sub: 'زبون طلب يكلّم حد من المتجر، أو عنده شكوى، أو عايز حاجة مهمة مش في داتا متجرك (جملة، مشكلة في أوردر، استرجاع)؟ المساعد يبلّغك على رقمك بالسبب وطلبه ورقم الزبون، فتكلّمه بنفسك.',
          value: ho.b('on'),
          onChanged: (v) => _save('handoff', {'enabled': v}, v ? '«الزبون محتاجك» اتفعّلت ✅' : '«الزبون محتاجك» اتقفلت'),
        ),
        const Expand(
          title: '💡 إزاي بتشتغل؟',
          child: Text('• شغالة على الواتساب وشات الموقع. على الموقع المساعد بياخد رقم الزبون الأول.\n'
              '• التنبيه بيوصلك من رقم المتجر على رقمك انت (اكتبه فوق)، ومعاه لينك تكلّم الزبون منه. مرة واحدة لكل زبون كل ساعتين.\n'
              '• عندك أكتر من رقم واتساب وعليهم موظفين؟ اكتب اسم الموظف جنب رقمه في «👥 أرقام الواتساب والفريق»، والتنبيهات تروح لهم بالدور بدل ما تيجي ليك لوحدك.\n'
              '• لو رديت على الزبون بنفسك من رقم المتجر، المساعد بيسكت في المحادثة دي المدة اللي اخترتها في «المساعد».\n'
              '• كل الزباين اللي طلبوك بيظهروا في «زباين محتاجينك»، حتى لو التنبيه ماوصلكش.',
              style: TextStyle(height: 1.6, fontSize: 13.5)),
        ),
        if (ho.b('on')) ...[
          Warns(w),
          // the customers themselves: «زباين محتاجينك» (/m/needs, Needs.cs)
          Align(
            alignment: AlignmentDirectional.centerStart,
            child: OutlinedButton.icon(
              onPressed: () => goTo(context, '/m/needs'),
              icon: const Text('🙋'),
              label: Text(Badges.I.n('needs') > 0 ? 'افتح «زباين محتاجينك» (${fmt(Badges.I.n('needs'))} مستنيين)' : 'افتح «زباين محتاجينك»'),
            ),
          ),
        ],
      ]),
    );
  }

  Widget _follow(BuildContext context) {
    final me = Me.I.value;
    // the hours are the store's; the numbers are the linked store's (Shopify, else EasyOrders, else WooCommerce)
    final f = me.m('orderConfirm').mOrNull('follow') ??
        (!me.m('easyorders').b('connected') && me.m('woocommerce').b('connected') ? me.m('woocommerce').m('confirm').m('follow') : me.m('easyorders').m('confirm').m('follow'));
    return Panel(
      title: '📵 متابعة الأوردرات اللي مردّش أصحابها على التأكيد',
      sub: 'مع «📲 تأكيد الطلبات على واتساب»: تذكير للزبون اللي مردّش، وبعده حد من فريقك يكلّمه.',
      children: [FollowPart(follow: f, onPick: (h) => saveFollow(context, h))],
    );
  }
}

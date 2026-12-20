// Three things the dashboard has too (deploy/site/dashboard.html), for a store owner in the app:
//   - «🧭 ابدأ هنا» next to the 🔔: a sheet with three steps (the store's data, linking WhatsApp / Messenger / Instagram, «متجري»),
//     «دليل خدماتنا» (about.html?app=1) and a link to every part. The button moves until it was opened once, calmer after, still once
//     the three steps are done.
//   - the lock (me.lock, PlanLock.cs on the server): the trial or the plan ended, so every screen but the plan, support and the account
//     shows LockBody (SbPage does it by the route). The phone sells nothing (../core/sales.dart): no price, no «اشترك», no word that
//     sends the owner to pay; it says what's closed, that nothing is lost, and where to see the plan.
//   - Messenger + Instagram not linked: once a day on «الرئيسية» (metaNudge), with the store's data first.
import 'dart:math' as math;

import 'package:material_ui/material_ui.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../core/config.dart';
import '../core/me.dart';
import '../core/sales.dart';
import '../core/session.dart';
import '../merchant/base/rate_ask.dart' show RateAsk;
import '../router.dart' show openRoute;
import 'kit.dart';
import 'reels.dart' show openReels;
import 'web_screen.dart' show openWeb;

// ---------------- the lock ----------------

/// screens that stay open on a closed account; «متجري»'s while its own rent runs (me.lock.shop)
const _lockOpen = {'/m/more', '/m/plan', '/m/support', '/m/support/:id', '/m/account', '/m/password', '/m/devices', '/m/delete', '/m/news',
  '/m/notifications', '/m/notify', '/m/brands', '/m/calc', '/m/rate'};   // «⭐ قيّم Sellybot» needs no plan
bool _shopRoute(String r) =>
    r == '/m/shop' || r.startsWith('/m/shop-') || r.startsWith('/m/orders') || r.startsWith('/m/products') || r.startsWith('/m/categories') ||
    const {'/m/ship', '/m/prep', '/m/pay-settings', '/m/reviews', '/m/returns', '/m/rewards', '/m/team', '/m/reports'}.contains(r);

/// true = this route shows LockBody now
bool lockedRoute(String? route) {
  if (route == null || !Session.I.isMerchant || Session.I.isStaff) return false;
  final lk = Me.I.lock;
  if (lk == null || _lockOpen.contains(route)) return false;
  if (route == '/m/salla' && Me.I.value.m('salla').b('pay')) return false;   // a plan bought in Salla starts with the link code
  if (lk.b('shop') && Me.I.hasShop && _shopRoute(route)) return false;
  return true;
}

class LockBody extends StatelessWidget {
  const LockBody({super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context), lk = Me.I.lock ?? <String, dynamic>{};
    final trial = lk.s('why') == 'trial';
    final pending = Me.I.value.s('pendingRequest');
    final asked = pending.isNotEmpty && !const ['wa', 'topup', 'shop'].contains(pending);
    final keep = ['داتا متجرك', 'إعدادات المساعد', 'زباينك ومحادثاتك', 'أوردراتك'];
    return ListView(padding: const EdgeInsets.fromLTRB(20, 32, 20, 40), children: [
      const Center(child: Text('🔒', style: TextStyle(fontSize: 54))),
      const SizedBox(height: 12),
      Text(trial ? 'التجربة المجانية خلصت يوم ${date(lk.s('at'))}' : 'باقة «${lk.s('plan')}» خلصت يوم ${date(lk.s('at'))}',
          textAlign: TextAlign.center, style: const TextStyle(fontSize: 20, fontWeight: FontWeight.w700, height: 1.5)),
      const SizedBox(height: 10),
      Text('حسابك مقفول دلوقتي: المساعد واقف ومش بيرد على زباينك، والمميزات مقفولة لحد ما اشتراكك يبقى شغال.',
          textAlign: TextAlign.center, style: TextStyle(color: s.muted, height: 1.8)),
      const SizedBox(height: 16),
      Wrap(alignment: WrapAlignment.center, spacing: 6, runSpacing: 6, children: [
        for (final k in keep)
          Container(
            padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 3),
            decoration: BoxDecoration(color: s.ok.withValues(alpha: .12), borderRadius: BorderRadius.circular(99)),
            child: Text('✓ $k', style: TextStyle(color: s.ok, fontSize: 12.5, fontWeight: FontWeight.w600)),
          ),
      ]),
      const SizedBox(height: 14),
      Text('كل حاجة محفوظة زي ما هي، وأول ما الاشتراك يتفعّل كل المميزات بترجع على طول.', textAlign: TextAlign.center, style: TextStyle(color: s.muted, height: 1.8)),
      if (asked) ...[
        const SizedBox(height: 14),
        Container(
          padding: const EdgeInsets.all(12),
          decoration: BoxDecoration(color: s.warn.withValues(alpha: .14), borderRadius: BorderRadius.circular(12)),
          child: const Text('⏳ طلبك وصلنا وبيتراجع. أول ما يتفعّل حسابك بيفتح لوحده.', textAlign: TextAlign.center),
        ),
      ],
      const SizedBox(height: 20),
      // the trial is over and nothing asked yet: straight to the plans (the web's planView "all"; the CRO review, 2026-12-03)
      FilledButton(onPressed: () => openRoute(trial && !asked && !noSales ? '/m/plan?kind=plans' : '/m/plan'), child: Text(noSales ? 'تفاصيل باقتك' : (trial ? '💎 اختار باقتك' : '🔁 جدّد اشتراكك'))),
      const SizedBox(height: 8),
      OutlinedButton(onPressed: () => openRoute('/m/support'), child: const Text('💬 كلّم الدعم')),
      if (lk.b('shop') && Me.I.hasShop) ...[
        const SizedBox(height: 8),
        OutlinedButton(onPressed: () => openRoute('/m/shop'), child: const Text('🏪 «متجري» شغال، افتحه')),
      ],
    ]);
  }
}

// ---------------- «🧭 ابدأ هنا» ----------------

class _Steps {
  final bool data, thin, wa, fb, ig, tg, shop;
  final int items;
  final String shopStatus;
  // «ضيف الداتا» is done with real data (the web's gdState; the CRO review): 200+ characters, or a store linked
  static bool _store(Json me) => me.m('shopify').s('domain').isNotEmpty || me.m('easyorders').b('connected') || me.m('woocommerce').b('connected') || me.m('salla').b('connected') || me.m('zid').b('connected');
  _Steps(Json me)
      : items = me.m('knowledge').i('items'),
        data = me.m('knowledge').i('chars') >= 200 || _store(me),
        thin = me.m('knowledge').i('items') > 0 && me.m('knowledge').i('chars') < 200 && !_store(me),
        wa = me.m('orderConfirm').b('whatsapp'),
        fb = me.m('linked').b('fb'),
        ig = me.m('linked').b('ig'),
        tg = me.m('linked').b('tg'),
        shop = me['shop'] != null && me.m('shop').s('status') == 'live',
        shopStatus = me['shop'] != null ? me.m('shop').s('status') : '';
  bool get link => wa || fb || ig || tg;
  bool get done => data && link && (shop || !Me.I.hasShop || _biz);
}

/// a clinic, a beauty centre or a service business (me.biz, AdVisits.cs; the web's bizOf): the services first, then the channels, no shop steps
bool get _biz => const {'clinic', 'beauty', 'services'}.contains(Me.I.value.s('biz'));

bool get _metaOn => Me.I.value.b('meta') && (Me.I.can('messenger') || Me.I.can('instagram'));

// ---------------- «خطوة واحدة» (the web's nextOne / oneHtml in dashboard.html; the ads report, 2026-12-07: «مفيش خطوة واضحة بعد
// التسجيل»; the user picked link first): no channel yet → «اربط صفحتك أو رقمك» (with the 15-second video); linked but the assistant
// knows nothing → «ابعتله منتجاتك»; both → nothing. On «الرئيسية» under the greeting and on top of «ابدأ هنا». Until the products come
// the assistant greets the customer and tells the owner (NoData.cs on the server), so linking first is safe.

/// 'link', 'data', or null
String? nextStep(Json me) {
  if (me.isEmpty || !Session.I.isMerchant || Session.I.isStaff || Me.I.lock != null) return null;
  final g = _Steps(me), site = me.s('allowedOrigins').split(',').any((o) => o.trim().isNotEmpty);
  if (_biz && !g.data) return 'data';
  if (!g.link && !site) return 'link';
  return g.data ? null : 'data';
}

class NextStepCard extends StatelessWidget {
  final String kind;
  final VoidCallback? before;   // the «ابدأ هنا» sheet closes first
  const NextStepCard(this.kind, {super.key, this.before});

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context), me = Me.I.value, link = kind == 'link';
    void go(String r) {
      before?.call();
      openRoute(r);
    }

    Widget way(bool main, Widget lead, String title, String sub, VoidCallback onTap, String key) => Padding(
          padding: const EdgeInsets.only(bottom: 8),
          child: Material(
            color: main ? s.brand : s.card,
            borderRadius: BorderRadius.circular(14),
            child: InkWell(
              key: Key(key),
              borderRadius: BorderRadius.circular(14),
              onTap: onTap,
              child: Container(
                padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 11),
                decoration: BoxDecoration(borderRadius: BorderRadius.circular(14), border: Border.all(color: main ? s.brand : s.line)),
                child: Row(children: [
                  lead,
                  const SizedBox(width: 10),
                  Expanded(
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Text(title, style: TextStyle(fontWeight: FontWeight.w700, fontSize: 14.5, height: 1.4, color: main ? Colors.white : null)),
                      Text(sub, style: TextStyle(fontSize: 12.5, height: 1.5, color: main ? Colors.white.withValues(alpha: .9) : s.muted)),
                    ]),
                  ),
                ]),
              ),
            ),
          ),
        );
    Widget ic(String e) => Text(e, style: const TextStyle(fontSize: 20));
    final systems = [
      if (Me.I.can('shopify')) ('Shopify', '/m/shopify'),
      if (Me.I.can('easyorders')) ('EasyOrders', '/m/easyorders'),
      if (Me.I.can('woocommerce')) ('WooCommerce', '/m/woocommerce'),
    ];
    return Container(
      key: Key('next-step-$kind'),
      padding: const EdgeInsets.all(16),
      decoration: BoxDecoration(
        color: s.brand.withValues(alpha: .05),
        border: Border.all(color: s.brand.withValues(alpha: .45), width: 1.5),
        borderRadius: BorderRadius.circular(18),
      ),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text(link ? 'الخطوة الجاية' : _biz ? 'أول خطوة' : '✓ اتربطت · فاضل خطوة', style: TextStyle(color: s.brand, fontWeight: FontWeight.w800, fontSize: 12.5)),
        const SizedBox(height: 4),
        Text(link ? '🔗 اربط صفحتك أو رقمك' : _biz ? 'ارفع قايمة خدماتك وأسعارك ومواعيدك' : '📦 ابعتله منتجاتك وأسعارك', style: const TextStyle(fontSize: 19, fontWeight: FontWeight.w700, height: 1.45)),
        const SizedBox(height: 6),
        Text(
            link
                ? 'عشان المساعد يبدأ يرد على ${_biz ? 'عملائك' : 'زباينك'} لوحده، ليل ونهار. الربط بياخد دقيقتين.'
                : _biz
                ? 'المساعد بيرد منها بس: الخدمة بكام، ومواعيدك، وعنوانك. وبعدها نربط الواتساب وصفحتك.'
                : 'عشان المساعد يرد هو على زباينك بالأسعار والمقاسات والشحن. دلوقتي بيرحّب بيهم ويقولهم إنكم هتردوا عليهم، ويبلّغك.',
            style: TextStyle(color: s.muted, fontSize: 14, height: 1.75)),
        const SizedBox(height: 12),
        if (link) ...[
          way(true, ic('📱'), 'اربط رقم الواتساب', 'تمسح كود من موبايلك، وخلاص', () => go('/m/wa'), 'next-wa'),
          if (_metaOn) way(false, ic('💬'), 'اربط صفحة فيسبوك أو إنستجرام', 'المساعد يرد على رسايل صفحتك', () => go('/m/meta'), 'next-meta'),
          if (Me.I.can('telegram')) way(false, ic('✈️'), 'تيليجرام', 'بوت باسم متجرك', () => go('/m/tg'), 'next-tg'),
          // the dashboard's 15-second video (deploy/site/reels/link-wa.mp4): its picture here, a tap plays it
          way(
            false,
            ClipRRect(
              borderRadius: BorderRadius.circular(8),
              child: Stack(alignment: Alignment.center, children: [
                Image.network('${Config.base}/reels/link-wa.jpg', width: 40, height: 70, fit: BoxFit.cover,
                    errorBuilder: (_, _, _) => Container(width: 40, height: 70, color: Colors.black12)),
                const Icon(Icons.play_circle_fill_rounded, color: Colors.white, size: 24),
              ]),
            ),
            '🎬 شوف إزاي في 15 ثانية',
            'ربط الواتساب خطوة بخطوة',
            () {
              before?.call();
              openWeb(context, 'reels/link-wa.mp4', 'ربط الواتساب في 15 ثانية');
            },
            'next-video',
          ),
          if (!_biz) Container(
            margin: const EdgeInsets.only(top: 4),
            padding: const EdgeInsets.all(10),
            decoration: BoxDecoration(color: s.ok.withValues(alpha: .09), borderRadius: BorderRadius.circular(12)),
            child: const Text('🛡️ لسه مابعتّش منتجاتك؟ عادي. لحد ما تبعتها، المساعد مش هيألّف أسعار: هيرحّب بالزبون ويقوله إنكم هتردوا عليه، ويبلّغك على طول.',
                style: TextStyle(fontSize: 13, height: 1.7)),
          ),
          const SizedBox(height: 8),
          if (!_biz) Text('وبعدها: 📦 ابعتله منتجاتك، ملف Excel أو PDF، أو على الواتساب.', style: TextStyle(color: s.muted, fontSize: 13, height: 1.7)),
        ] else ...[
          way(true, ic('📄'), _biz ? 'ارفع ملف' : 'ارفع ملف منتجاتك وأسعارك', 'Excel أو PDF أو Word، والمساعد يتعلّم منه في دقيقة', () => go('/m/data'), 'next-file'),
          if (me.s('filesWa').isNotEmpty)
            way(false, ic('📲'), 'ابعت الملف على الواتساب', 'من موبايلك لرقم Sellybot، ويتضاف على طول',
                () => openWhatsApp(context, me.s('filesWa'), (me.s('filesText').isNotEmpty ? me.s('filesText') : 'عايز أبعت ملفات لمساعد متجري «${me.s('name')}»')), 'next-files-wa'),
          way(false, ic('✍️'), 'اكتبهم بإيدك', _biz ? 'اسم الخدمة وسعرها، ومواعيد الشغل والعنوان' : 'اسم المنتج وسعره، والشحن ومواعيدك', () => go('/m/data'), 'next-type'),
          if (systems.isNotEmpty)
            Wrap(crossAxisAlignment: WrapCrossAlignment.center, children: [
              Text('عندك متجر على ', style: TextStyle(color: s.muted, fontSize: 13)),
              for (var i = 0; i < systems.length; i++) ...[
                if (i > 0) Text(' أو ', style: TextStyle(color: s.muted, fontSize: 13)),
                InkWell(onTap: () => go(systems[i].$2), child: Text(systems[i].$1, style: TextStyle(color: s.brand, fontWeight: FontWeight.w700, fontSize: 13))),
              ],
              Text('؟ اربطه ومنتجاتك تيجي لوحدها.', style: TextStyle(color: s.muted, fontSize: 13)),
            ]),
        ],
        // Sellybot's own number with «ظبطهولي» alone: TrialCalls.cs answers it and puts the store on the team's call list
        if (me.s('filesWa').isNotEmpty || me.s('whatsapp').isNotEmpty)
          Align(
            alignment: AlignmentDirectional.centerStart,
            child: TextButton(
              key: const Key('next-help'),
              onPressed: () => me.s('filesWa').isNotEmpty
                  ? openWhatsApp(context, me.s('filesWa'), 'ظبطهولي')
                  : openWhatsApp(context, me.s('whatsapp'), 'ظبطهولي 🙋 عايز حد يظبطلي متجر «${me.s('name')}» معايا'),
              child: const Text('📞 عايز حد يظبطهولك معاك في 5 دقايق؟ كلّمنا'),
            ),
          ),
      ]),
    );
  }
}


class GuideButton extends StatefulWidget {
  const GuideButton({super.key});
  @override
  State<GuideButton> createState() => _GuideButtonState();
}

class _GuideButtonState extends State<GuideButton> with SingleTickerProviderStateMixin {
  late final AnimationController _a = AnimationController(vsync: this, duration: const Duration(milliseconds: 1800));
  bool _seen = true;

  @override
  void initState() {
    super.initState();
    SharedPreferences.getInstance().then((p) {
      if (!mounted) return;
      setState(() => _seen = p.getBool('sb.guide.seen.${Me.I.id}') ?? false);
    });
  }

  @override
  void dispose() {
    _a.dispose();
    super.dispose();
  }

  Future<void> _open() async {
    final p = await SharedPreferences.getInstance();
    await p.setBool('sb.guide.seen.${Me.I.id}', true);
    if (mounted) setState(() => _seen = true);
    if (mounted) await openGuide(context);
  }

  @override
  Widget build(BuildContext context) {
    if (!Session.I.isMerchant || Session.I.isStaff) return const SizedBox.shrink();
    final s = Sb.of(context);
    return ValueListenableBuilder<Json>(
      valueListenable: Me.I,
      builder: (context, me, _) {
        final done = me.isNotEmpty && _Steps(me).done, still = done || MediaQuery.of(context).disableAnimations;
        if (still) {
          _a.stop();
        } else if (!_a.isAnimating) {
          _a.repeat();
        }
        final icon = Container(
          width: 34,
          height: 34,
          alignment: Alignment.center,
          decoration: done ? BoxDecoration(shape: BoxShape.circle, border: Border.all(color: s.line)) : BoxDecoration(shape: BoxShape.circle, gradient: s.grad),
          child: const Text('🧭', style: TextStyle(fontSize: 18)),
        );
        return IconButton(
          tooltip: 'ابدأ هنا: دليل سريع',
          onPressed: _open,
          icon: still
              ? icon
              : AnimatedBuilder(
                  animation: _a,
                  builder: (context, child) {
                    final t = _a.value, calm = _seen;
                    // a ring that grows and fades, and the compass tilting (calmer once it was opened)
                    final ring = (t * (calm ? 1 : 2)) % 1;
                    final tilt = calm || t > .5 ? 0.0 : math.sin(t * math.pi * 4) * .2;
                    return Stack(alignment: Alignment.center, clipBehavior: Clip.none, children: [
                      Container(
                        width: 34 + 14 * ring,
                        height: 34 + 14 * ring,
                        decoration: BoxDecoration(shape: BoxShape.circle, border: Border.all(color: s.brand.withValues(alpha: (1 - ring) * .7), width: 2)),
                      ),
                      Transform.rotate(angle: tilt, child: child),
                    ]);
                  },
                  child: icon,
                ),
        );
      },
    );
  }
}

Future<void> openGuide(BuildContext context) {
  return showModalBottomSheet(
    context: context,
    isScrollControlled: true,
    useSafeArea: true,
    showDragHandle: true,
    builder: (context) => DraggableScrollableSheet(
      expand: false,
      initialChildSize: .86,
      maxChildSize: .95,
      minChildSize: .5,
      builder: (context, scroll) => _Guide(scroll),
    ),
  );
}

class _Guide extends StatelessWidget {
  final ScrollController scroll;
  const _Guide(this.scroll);

  @override
  Widget build(BuildContext context) {
    final one = nextStep(Me.I.value);
    final s = Sb.of(context), me = Me.I.value, g = _Steps(me), shopOn = Me.I.hasShop, did = (g.data ? 1 : 0) + (g.link ? 1 : 0) + (Me.I.hasShop && !_biz && g.shop ? 1 : 0), gift = me['rentGift'] is Map ? me.m('rentGift') : null;
    void go(String route) {
      Navigator.of(context).pop();
      openRoute(route);
    }

    void reel(String page) {
      Navigator.of(context).pop();
      openReels(context, page, 'فيديو الشرح');
    }

    final pills = ['واتساب ${g.wa ? '✓' : 'لسه'}', if (_metaOn) ...['مسنجر ${g.fb ? '✓' : 'لسه'}', 'إنستجرام ${g.ig ? '✓' : 'لسه'}'], if (g.tg) 'تيليجرام ✓'];
    final giftLine = gift == null || !shopOn
        ? null
        : gift.s('state') == 'waiting'
            ? '🎁 اشتراكك في «${gift.s('plan')}» معاه أول شهر من «متجري» ببلاش، وبيبدأ من يوم ما متجرك يتفتح.'
            : gift.s('state') == 'offer' && !noSales
                ? '🎁 ${gift.s('plan').isEmpty ? 'اشترك في أي باقة' : 'اشترك في باقة «${gift.s('plan')}»'} وخد أول شهر من «متجري» ببلاش.'
                : null;
    final links = <(String, String, String)>[
      ('🏠', 'الرئيسية', '/m/home'), ('🎓', 'علّم مساعدك', '/m/data'), ('⚙️', 'المساعد', '/m/assistant'), ('🎨', 'شكل الشات', '/m/chat-look'),
      ('🌐', 'موقع تاني', '/m/install'), ('📱', 'واتساب', '/m/wa'), if (_metaOn) ('💬', 'مسنجر وإنستجرام', '/m/meta'),
      if (Me.I.can('telegram')) ('✈️', 'تيليجرام', '/m/tg'), if (shopOn) ('🏪', 'متجري', '/m/shop'), if (Me.I.can('crm')) ('👥', 'زبايني', '/m/crm'),
      if (Me.I.can('inbox')) ('💬', 'محادثاتي', '/m/chats'),
      if (Me.I.can('broadcast')) ('📣', 'ابعت عرض', '/m/offers'), if (Me.I.can('council')) ('🧠', 'فكّر معانا', '/m/council'),
      ('💎', 'باقتي', '/m/plan'), ('🧮', 'احسبها الأول', '/m/calc'), ('🎧', 'الدعم', '/m/support'),
    ];
    return ListView(controller: scroll, padding: const EdgeInsets.fromLTRB(16, 0, 16, 32), children: [
      Container(
        padding: const EdgeInsets.all(16),
        decoration: BoxDecoration(gradient: s.grad, borderRadius: BorderRadius.circular(18)),
        child: Row(children: [
          const Text('🧭', style: TextStyle(fontSize: 32)),
          const SizedBox(width: 12),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(one != null ? 'خطوة واحدة وتبدأ' : shopOn && !_biz ? 'ابدأ متجرك في 3 خطوات' : 'ابدأ في خطوتين', style: const TextStyle(color: Colors.white, fontSize: 18, fontWeight: FontWeight.w700)),
              Text('${did > 0 ? '✓ خلّصت ${fmt(did)} من ${fmt(shopOn && !_biz ? 3 : 2)} · ' : ''}كل خطوة بدوسة، وترجع هنا في أي وقت من 🧭', style: const TextStyle(color: Colors.white, fontSize: 12.5)),
            ]),
          ),
        ]),
      ),
      const SizedBox(height: 12),
      if (one != null) ...[NextStepCard(one, before: () => Navigator.of(context).pop()), const SizedBox(height: 6)],
      _folded(one != null, [
      _Step(_biz ? 2 : 1, g.link, '🔗 اربط البوت بالواتساب والمسنجر والإنستجرام', pills.join(' · '),
          'المساعد بيرد لوحده على رسايل رقمك وصفحتك وحسابك، في ثانية و24 ساعة. ولحد ما تبعتله منتجاتك، بيرحّب بالزبون ويقوله إنكم هتردوا عليه، ويبلّغك.', [
        FilledButton(onPressed: () => go('/m/wa'), child: const Text('📱 اربط الواتساب')),
        if (_metaOn) FilledButton(onPressed: () => go('/m/meta'), child: const Text('💬 اربط المسنجر والإنستجرام')),
        if (Me.I.can('telegram')) OutlinedButton(onPressed: () => go('/m/tg'), child: const Text('✈️ تيليجرام')),
        OutlinedButton(onPressed: () => reel('reels.html?app=1#messenger'), child: const Text('🎬 شوف الشرح')),
      ]),
      _Step(_biz ? 1 : 2, g.data, _biz ? '🎓 ارفع خدماتك وأسعارك ومواعيدك' : '🎓 علّم مساعدك منتجاتك وأسعارك', g.data ? (g.items > 0 ? '✓ عندك ${fmt(g.items)} حاجة في «علّم مساعدك»' : '✓ منتجاتك جاية من متجرك') : g.thin ? 'فيه حاجة قليلة: ضيف منتجاتك وأسعارك' : 'أول خطوة',
          _biz ? 'ملف PDF أو Word أو Excel، أو اكتبها بإيدك: الخدمات والأسعار والمواعيد والعنوان. المساعد بيرد منها بس.' : 'منتجاتك وأسعارك والشحن والاسترجاع ومواعيدك: ارفعها ملف أو اكتبها في «علّم مساعدك»، ولو متجرك على Shopify أو EasyOrders اربطه من «ربط بحساباتك». المساعد بيرد على زباينك من الداتا دي بس.', [
        FilledButton(onPressed: () => go('/m/data'), child: const Text('🎓 افتح «علّم مساعدك»')),
        if (!g.data && Me.I.value.s('filesWa').isNotEmpty)
          OutlinedButton(
              onPressed: () => openWhatsApp(context, Me.I.value.s('filesWa'), (Me.I.value.s('filesText').isNotEmpty ? Me.I.value.s('filesText') : 'عايز أبعت ملفات لمساعد متجري «${Me.I.value.s('name')}»')), child: const Text('📲 ابعت ملفاتك على الواتساب')),
        OutlinedButton(onPressed: () => reel('reels.html?app=1#files'), child: const Text('🎬 شوف الشرح')),
      ]),
      if (_biz && shopOn && Me.I.value.s('biz') == 'clinic')
        _Step(3, g.shop, '🩺 صفحة حجز باسم عيادتك', 'اختياري', 'المريض يختار الدكتور والميعاد ويحجز أونلاين. من «متجري» اختار قالب «العيادة».', [
          OutlinedButton(onPressed: () => go('/m/shop'), child: const Text('افتح صفحة الحجز')),
        ]),
      if (!_biz) _Step(3, g.shop, '🏪 ابني متجرك بنفسك', g.shop ? '✓ متجرك شغال' : g.shopStatus == 'review' ? 'مستني مراجعتنا' : g.shopStatus.isNotEmpty ? 'لسه ماتنشرش' : '',
          'متجر أونلاين باسمك ولينكه في دقايق، من غير مبرمج: منتجاتك بصورها، والأوردرات والدفع والشحن، والمساعد بيرد فيه على زباينك.', [
        if (shopOn) ...[
          FilledButton(onPressed: () => go('/m/shop'), child: Text(g.shopStatus.isNotEmpty ? '🏪 افتح «متجري»' : '🏪 ابدأ متجرك')),
          OutlinedButton(onPressed: () => reel('reels.html?app=1&list=matjari'), child: const Text('🎬 شوف الشرح')),
        ] else
          OutlinedButton(onPressed: () => go('/m/support'), child: const Text('💬 عايز متجر؟ كلّمنا')),
      ], extra: giftLine),
      ]),
      const SizedBox(height: 6),
      // every page, folded (the web's .gd-more; the CRO review: the long list under the steps)
      ExpansionTile(
        tilePadding: EdgeInsets.zero,
        title: const Text('كل صفحات Sellybot', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
        children: [
          Align(
            alignment: AlignmentDirectional.centerStart,
            child: Wrap(spacing: 6, runSpacing: 6, children: [
              for (final l in links) ActionChip(label: Text('${l.$1} ${l.$2}'), onPressed: () => go(l.$3)),
            ]),
          ),
        ],
      ),
      const SizedBox(height: 14),
      FilledButton.tonal(
        onPressed: () {
          Navigator.of(context).pop();
          openWeb(context, 'about.html?app=1', 'دليل خدماتنا');
        },
        child: const Text('📖 دليل خدماتنا: Sellybot بيقدّملك إيه'),
      ),
      const SizedBox(height: 8),
      OutlinedButton(
        onPressed: () {
          Navigator.of(context).pop();
          openReels(context);
        },
        child: const Text('🎬 كل فيديوهات الشرح'),
      ),
    ]);
  }
}

/// the three steps as they are, or folded under «كل الخطوات» when one step is on top
Widget _folded(bool fold, List<Widget> steps) => !fold
    ? Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: steps)
    : ExpansionTile(
        key: const Key('guide-all-steps'),
        tilePadding: EdgeInsets.zero,
        title: const Text('كل الخطوات', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
        children: steps,
      );

class _Step extends StatelessWidget {
  final int n;
  final bool ok;
  final String title, status, text;
  final List<Widget> acts;
  final String? extra;
  const _Step(this.n, this.ok, this.title, this.status, this.text, this.acts, {this.extra});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context), c = ok ? s.ok : s.brand;
    return Container(
      margin: const EdgeInsets.only(bottom: 10),
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(
        color: ok ? s.ok.withValues(alpha: .06) : s.card,
        border: Border.all(color: ok ? s.ok.withValues(alpha: .45) : s.line),
        borderRadius: BorderRadius.circular(16),
      ),
      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        CircleAvatar(radius: 16, backgroundColor: c, child: Text(ok ? '✓' : '$n', style: const TextStyle(color: Colors.white, fontWeight: FontWeight.w800))),
        const SizedBox(width: 12),
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(title, style: const TextStyle(fontSize: 15.5, fontWeight: FontWeight.w700, height: 1.5)),
            if (status.isNotEmpty)
              Container(
                margin: const EdgeInsets.only(top: 4, bottom: 6),
                padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 2),
                decoration: BoxDecoration(color: c.withValues(alpha: .13), borderRadius: BorderRadius.circular(99)),
                child: Text(status, style: TextStyle(color: c, fontSize: 12.5, fontWeight: FontWeight.w700)),
              ),
            Text(text, style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.7)),
            const SizedBox(height: 8),
            Wrap(spacing: 8, runSpacing: 8, children: acts),
            if (extra != null)
              Container(
                margin: const EdgeInsets.only(top: 8),
                padding: const EdgeInsets.all(10),
                decoration: BoxDecoration(color: s.warn.withValues(alpha: .14), borderRadius: BorderRadius.circular(10)),
                child: Text(extra!, style: const TextStyle(fontSize: 13, height: 1.6)),
              ),
          ]),
        ),
      ]),
    );
  }
}

// ---------------- Messenger + Instagram not linked: once a day ----------------

/// «الرئيسية» calls it after it shows: a sheet with «اربط دلوقتي» and the store's data first. Once a day (on this phone), until both are linked.
Future<void> metaNudge(BuildContext context) async {
  // one window at a time: «⭐ قيّم Sellybot»'s check first (rate_ask.dart); when its window came up since the app opened, this one
  // comes another time
  for (var i = 0; RateAsk.I.busy && i < 240; i++) {
    await Future.delayed(const Duration(milliseconds: 500));
  }
  if (RateAsk.I.busy || RateAsk.I.shown > 0 || !context.mounted) return;
  final me = Me.I.value;
  if (me.isEmpty || !Session.I.isMerchant || Session.I.isStaff || Me.I.lock != null || !me.b('meta')) return;
  final fbOn = Me.I.can('messenger'), igOn = Me.I.can('instagram'), ln = me.m('linked');
  if ((ln.b('fb') || !fbOn) && (ln.b('ig') || !igOn)) return;
  // not before there's data to answer from, as the web's mpPop: till then the one step on «الرئيسية» is the only push
  if (!_Steps(me).data) return;
  final p = await SharedPreferences.getInstance();
  final key = 'sb.meta.nudge.${Me.I.id}', now = DateTime.now(), today = '${now.year}-${now.month}-${now.day}';
  if (p.getString(key) == today) return;
  await p.setString(key, today);
  if (!context.mounted) return;
  final items = me.m('knowledge').i('items');
  await showModalBottomSheet(
    context: context,
    isScrollControlled: true,
    useSafeArea: true,
    showDragHandle: true,
    builder: (context) {
      final s = Sb.of(context);
      return SingleChildScrollView(
        padding: const EdgeInsets.fromLTRB(20, 0, 20, 24),
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          const Text('💬📸', textAlign: TextAlign.center, style: TextStyle(fontSize: 34)),
          const SizedBox(height: 8),
          const Text('خلّي المساعد يرد على المسنجر والإنستجرام', textAlign: TextAlign.center, style: TextStyle(fontSize: 18, fontWeight: FontWeight.w700)),
          const SizedBox(height: 8),
          Text('اربط صفحتك على فيسبوك وحسابك على إنستجرام، والمساعد يرد على رسايل زباينك في ثانية، 24 ساعة، حتى وانت نايم.',
              textAlign: TextAlign.center, style: TextStyle(color: s.muted, height: 1.7)),
          const SizedBox(height: 10),
          Wrap(alignment: WrapAlignment.center, spacing: 6, children: [
            if (fbOn) Chip(label: Text(ln.b('fb') ? '✓ المسنجر مربوط' : 'المسنجر لسه مش مربوط')),
            if (igOn) Chip(label: Text(ln.b('ig') ? '✓ الإنستجرام مربوط' : 'الإنستجرام لسه مش مربوط')),
          ]),
          const SizedBox(height: 10),
          Container(
            padding: const EdgeInsets.all(12),
            decoration: BoxDecoration(color: s.warn.withValues(alpha: .15), borderRadius: BorderRadius.circular(14), border: Border.all(color: s.warn.withValues(alpha: .4))),
            child: Text(
                '⚠️ مهم قبل ما تربط: ضيف داتا متجرك الأول (منتجاتك وأسعارك والشحن والاسترجاع) من «🎓 علّم مساعدك». المساعد بيرد من الداتا دي بس، ومن غيرها مش هيعرف يرد على زباينك.\n'
                '${items > 0 ? '✅ عندك ${fmt(items)} حاجة في الداتا، يعني جاهز تربط.' : '📭 لسه مفيش داتا في متجرك.'}',
                style: const TextStyle(height: 1.7)),
          ),
          const SizedBox(height: 16),
          FilledButton(
            onPressed: () {
              Navigator.of(context).pop();
              openRoute('/m/meta');
            },
            child: const Text('🔗 اربط دلوقتي'),
          ),
          if (items == 0) ...[
            const SizedBox(height: 8),
            OutlinedButton(
              onPressed: () {
                Navigator.of(context).pop();
                openRoute('/m/data');
              },
              child: const Text('📚 ضيف الداتا الأول'),
            ),
          ],
          TextButton(onPressed: () => Navigator.of(context).pop(), child: const Text('بعدين')),
        ]),
      );
    },
  );
}

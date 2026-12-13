// /m/shopify, the web's data-panel="shopify" (renderShop, api/knowledge.ashx in KnowledgeHandler.cs), in tabs (?tab=info|chat|orders|ship;
// the user, 2026-12-03: everything about the store's Shopify on its own page):
//   - «🔗 الربط»: not linked: the quick link by domain (shopify-connect {domain}); the full link with the owner's Shopify app keys is a
//     computer job (MERCHANT-PHASES §4), so it's a «الأسهل من الكمبيوتر» note here. Linked: the state, «🔄 حدّث دلوقتي» (shopify-sync),
//     «افتح المتجر ↗», «إلغاء الربط» (shopify-disconnect, red). The linking only (the user, 2026-12-03), with «ℹ️ الربط بيعمل إيه؟ ←»
//   - «ℹ️ معلومات» (the last tab): what the link does + which wins (pfRule), why the full link (PfWhy), the messages / shipping
//     companies / «طلبي فين؟» (pfInfoMore), and the data pulled from it; the cards are accordions (PfInfo, PfAcc)
//   - «💬 الشات في متجرك»: the embed line, Shopify's steps and the domains (ChatKit)
//   - «📲 الطلبات والواتساب» (the full link): «تتبع الأوردرات في الشات» (shopify-orders), «🛒 الطلب من الشات» (api/chatorders.ashx
//     {enabled, pay}), «📲 تأكيد الطلبات على واتساب» (order-confirm {enabled, scope}, follow), «🚚 رسالة يوم التوصيل» (delivery-msg {enabled})
//   - «📦 المنتجات» (right after «الربط»): the live Shopify products, what each sold, and the edit sheet (shopify_products.dart)
//   - «📊 التحليلات» (stats): opens /m/stats?src=shopify, the store's Shopify numbers only (StatsLink)
//   - «🚚 شركات الشحن» (me.shipOutCan): the parcels of these orders (ShipOutPart, once linked)
// The state is "me" (me.shopify, me.orderConfirm, me.delivery): every action ends with Me.I.reload().
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../core/sales.dart';
import '../../ui/kit.dart';
import 'chat_kit.dart';
import 'common.dart';
import 'confirm_parts.dart';
import 'data_screen.dart' show SyncedParts;
import 'pf_info.dart';
import 'ship_out.dart';
import 'shopify_products.dart';

const _coStatus = {'placed': '✅ اتعمل في Shopify', 'awaiting_payment': '💳 مستني الدفع', 'failed': '⚠️ محتاج تبص عليه'};

/// «🚚 شركات الشحن» is a tab when the carriers are open to the store, linked or not (an older server: only once linked)
bool shipTab() => Me.I.value.has('shipOutCan') ? Me.I.value.b('shipOutCan') : Me.I.value.b('shipOut');

class MShopifyScreen extends StatefulWidget {
  final String? tab;
  const MShopifyScreen({super.key, this.tab});
  @override
  State<MShopifyScreen> createState() => _MShopifyScreenState();
}

class _MShopifyScreenState extends State<MShopifyScreen> {
  final domain = TextEditingController();
  final reqShop = TextEditingController();   // «اطلب الأبلكيشن»: the shop's domain (_ask)
  String msg = '';
  bool msgOk = false;
  Json? co;

  @override
  void initState() {
    super.initState();
    final guess = Me.I.value.s('allowedOrigins').split(',').map((o) => o.replaceFirst(RegExp(r'^https?://'), '').trim()).where((o) => o.endsWith('myshopify.com')).firstOrNull;
    if (guess != null) domain.text = reqShop.text = guess;
    _refresh();
  }

  @override
  void dispose() {
    domain.dispose();
    reqShop.dispose();
    super.dispose();
  }

  Json get sh => Me.I.value.m('shopify');
  bool get linked => sh.s('domain').isNotEmpty;

  Future<void> _refresh() async {
    try {
      await Me.I.reload();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
    await _loadCo();
  }

  Future<void> _loadCo() async {
    if (!linked || !sh.b('full') || !Me.I.can('chatorders')) return;
    try {
      final d = asJson(await Api.I.get('chatorders.ashx'));
      if (mounted) setState(() => co = d);
    } catch (_) {}
  }

  void _say(String t, [bool ok = false]) => setState(() {
        msg = t;
        msgOk = ok;
      });

  /// POST knowledge.ashx?action=…, then "me" again; null = it failed (the message is under the card)
  Future<Json?> _call(String action, [Json? body]) async {
    _say('');
    try {
      final r = asJson(await Api.I.post('knowledge.ashx', body ?? {}, q: {'action': action}));
      await Me.I.reload();
      return r;
    } catch (e) {
      if (mounted) _say(errText(e));
      if (e is ApiError && e.status == 507) Me.I.reload().ignore();
      return null;
    }
  }

  @override
  Widget build(BuildContext context) => ValueListenableBuilder<Json>(
        valueListenable: Me.I,
        builder: (context, me, _) => !Me.I.can('shopify')
            ? SbPage(title: 'Shopify', body: Items([const EmptyState('باقتك مافيهاش ربط Shopify.', icon: '🛍️')]))
            : PfPage(
                title: 'Shopify',
                tab: widget.tab,
                onRefresh: _refresh,
                actions: [IconButton(tooltip: 'حدّث', icon: const Icon(Icons.refresh_rounded), onPressed: _refresh)],
                tabs: [
                  ('link', 'الربط${linked ? ' ✓' : ''}', _link),
                  ('products', 'المنتجات', (c) => [
                        const PfLead('📦 منتجاتك على Shopify: كل منتج وكام أوردر اتعمل عليه وكام قطعة اتباعت منه. ودوس على أي منتج تعدّل اسمه وسعره وكميته، ويتحفظ في Shopify على طول.'),
                        const ShopifyProducts(),
                      ]),
                  ('chat', 'الشات${chatOn('shopify') ? ' ✓' : ''}', (c) => [
                        PfLead('💬 فقاعة شات على متجرك: الزبون يسأل وهو بيتفرج على المنتجات، والمساعد يرد عليه في ثانية. ${_embedUrl.isNotEmpty ? 'خطوة واحدة: دوس الزرار تحت، وفي شوبي فاي دوس Save.' : '3 خطوات: انسخ الكود، حطه في Shopify، وضيف دومين متجرك.'}'),
                        ?_embed(c),
                        ChatKit(plat: 'shopify', domainsOnly: _embedUrl.isNotEmpty),   // one-click bubble: the code + its steps are of no use (the user, 2026-12-13)
                      ]),
                  ('orders', 'الطلبات', _orders),
                  if (Me.I.can('stats')) ('stats', 'التحليلات', (c) => [StatsLink(src: 'shopify', name: 'Shopify', linked: linked)]),
                  if (shipTab()) ('ship', 'الشحن', _ship),
                  ('info', 'معلومات', _info),   // the last tab (the user, 2026-12-03)
                ],
              ),
      );

  List<Widget> _orders(BuildContext context) {
    final s = Sb.of(context);
    return [
      const PfLead('📲 اللي المساعد بيعمله في أوردرات Shopify: يرد على «طلبي فين؟»، والزبون يطلب من جوه الشات، وكل طلب جديد يتأكد مع الزبون على واتساب، ورسالة يوم التوصيل.'),
      if (!linked)
        const PfNeed('الحاجات دي بتشتغل على أوردرات متجرك، فمحتاجة الربط الكامل مع Shopify.')
      else if (!sh.b('full')) ...[
        Note(
            '📲 عايز تأكيد الطلبات على واتساب؟ الميزة دي محتاجة الربط الكامل مع Shopify، لأنها بتعرف الطلبات الجديدة أول بأول وبتلغي الأوردر اللي الزبون يرفضه. الربط السريع بيقرا المنتجات والأسعار بس.'
            ' ومع الربط الكامل كمان المساعد يعرف الكمية بالظبط${Me.I.can('tracking') ? ' ويرد على "الأوردر بتاعي فين؟"' : ''}.',
            color: s.info),
        fromComputer(context, 'الربط الكامل محتاج تطبيق على dev.shopify.com ومفاتيحه (الـ Client ID والـ secret).'),
      ] else
        ..._fullParts(context),
      if (msg.isNotEmpty) Msg(msg, ok: msgOk),
    ];
  }

  List<Widget> _ship(BuildContext context) => [
        const PfLead('🚚 تابع شحنات أوردرات Shopify مع شركة الشحن، وسبب أي أوردر مااتسلّمش يوصلك على واتساب.'),
        if (!linked) const PfNeed('بعد الربط، شحنات أوردرات Shopify بتظهر هنا مع شركة الشحن.') else const ShipOutPart(src: 'shopify'),
      ];

  /// The old ways to link (the quick link, the owner's own app keys) are hidden: merchants only ask for Sellybot's own app (the user,
  /// 2026-12-12: «اخفي الربط دا»). A store linked the old way keeps working and still shows here.
  static const _oldWays = false;

  List<Widget> _link(BuildContext context) {
    final blocked = linked ? const <Widget>[] : bothBlocked(context, 'shopify');   // one store system per plan
    return [
      ?shopNote(context),
      Panel(
        icon: '🛍️',
        title: 'اربط متجرك على Shopify',
        children: [
          const PfMore(),
          ?_app(context),
          if (!linked && blocked.isEmpty) ?_ask(context),
          if (blocked.isNotEmpty)
            ...blocked
          else if (!linked)
            ...(_oldWays ? _off(context) : const <Widget>[])   // only «سطّب Sellybot على Shopify بضغطة واحدة» now (the web's #shopOff)
          else
            ..._on(context),
          if (msg.isNotEmpty) Msg(msg, ok: msgOk),
        ],
      ),
    ];
  }

  /// Sellybot's own Shopify app the admin made for this store (ShopifyApp.cs, the web's #shopApp): one Install in Shopify links
  /// everything, from the phone too; shown until the store is linked through it
  Widget? _app(BuildContext context) {
    final app = sh.mOrNull('app');
    if (app == null || app.s('link').isEmpty || app.s('state') == 'linked') return null;
    final s = Sb.of(context);
    final st = app.s('state'), again = st == 'removed' || st == 'expired';
    return CardBox(
      key: const ValueKey('shopify-app'),
      color: s.brand.withValues(alpha: .06),
      border: s.brand.withValues(alpha: .35),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text(st == 'removed' ? 'أبلكيشن Sellybot اتشال من متجرك على Shopify' : st == 'expired' ? 'الربط مع Shopify وقف' : 'أبلكيشن Sellybot جاهز لمتجرك على Shopify',
            style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
        const SizedBox(height: 4),
        Text(
            again
                ? 'دوس الزرار وسطّبه تاني في Shopify، والربط يرجع لوحده.'
                : 'جهّزناه مخصوص لمتجرك${app.s('shop').isNotEmpty ? ' (${app.s('shop')})' : ''}. دوس الزرار، وفي Shopify دوس Install، وخلاص: من غير مفاتيح ولا خطوات. بيدّيك الكمية بالظبط، و«الأوردر بتاعي فين؟»، وتأكيد الطلبات على واتساب.',
            style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.55)),
        const SizedBox(height: 10),
        FilledButton(onPressed: () => openUrl(context, app.s('link')), child: Text(again ? 'سطّبه تاني على شوبي فاي' : 'سطّب أبلكيشن Sellybot على شوبي فاي')),
        if (st != 'expired') ...[const SizedBox(height: 6), _cancelBtn()],   // expired = linked through it: that one is «إلغاء الربط»
      ]),
    );
  }

  /// the app's chat bubble deep link (the web's #shopEmbed, ShopifyApp.EmbedUrl): linked through Sellybot's own app only
  String get _embedUrl {
    final app = sh.mOrNull('app');
    return app != null && app.s('state') == 'linked' ? app.s('embedUrl') : '';
  }

  /// «💬 شغّل فقاعة الشات على متجرك بضغطة»: the theme editor opens with the app's chat block switched on, the owner presses Save
  Widget? _embed(BuildContext context) {
    final url = _embedUrl;
    if (url.isEmpty) return null;
    final s = Sb.of(context);
    return CardBox(
      key: const ValueKey('shopify-embed'),
      color: s.brand.withValues(alpha: .06),
      border: s.brand.withValues(alpha: .35),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        const Text('💬 شغّل فقاعة الشات على متجرك بضغطة', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
        const SizedBox(height: 4),
        Text('هيفتحلك محرر الثيم في شوبي فاي والفقاعة متفعّلة: دوس Save فوق، وخلاص. دومين متجرك اتضاف لوحده.', style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.55)),
        const SizedBox(height: 8),
        // the web's .sp-save-note: without Save in Shopify nothing is kept and the bubble never shows
        Container(
          padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 8),
          decoration: BoxDecoration(color: s.err.withValues(alpha: .07), border: Border.all(color: s.err.withValues(alpha: .35)), borderRadius: BorderRadius.circular(10)),
          child: Text.rich(TextSpan(style: TextStyle(fontSize: 13, height: 1.6, color: s.ink), children: [
            TextSpan(text: '⚠️ مهم: لازم تدوس Save', style: TextStyle(fontWeight: FontWeight.w700, color: s.err)),
            const TextSpan(text: ' فوق على اليمين في شوبي فاي. من غيرها مفيش حاجة بتتحفظ والفقاعة مش هتظهر على متجرك. زرار Save بيفضل غامق لحد ما تحفظ.'),
          ])),
        ),
        const SizedBox(height: 10),
        FilledButton(onPressed: () => openUrl(context, url), child: const Text('شغّل الفقاعة على شوبي فاي')),
      ]),
    );
  }

  /// «إلغاء الطلب» (the web's #shopAppCancel / #shopReqCancel, ShopifyApp.Cancel): asked, made or uninstalled, not linked through it
  Widget _cancelBtn() => BusyButton('إلغاء الطلب', ghost: true, onPressed: () async {
        if (!await confirm(context,
            title: 'تلغي طلب الأبلكيشن؟',
            body: 'مش هنكمّل تجهيز أبلكيشن Sellybot لمتجرك، ولينك التسطيب اللي وصلك مش هيشتغل. تقدر تطلبه تاني في أي وقت.',
            ok: 'الغيه',
            cancel: 'سيبه',
            danger: true)) {
          return;
        }
        final r = await _call('shopify-app-cancel');
        if (r == null || !mounted) return;
        _say(r.s('message').isNotEmpty ? r.s('message') : 'اتلغى الطلب.', true);
        toast(context, 'اتلغى الطلب');
      });

  /// «سطّب Sellybot على Shopify بضغطة واحدة» (the web's #shopReq, ShopifyApp.Request): no prepared app yet and not linked; the owner
  /// writes the shop's domain, we make Sellybot's app for it and the install link comes on WhatsApp. Asked already (or made, its link
  /// not out yet): «طلبك وصل». The quick link and the owner's own app stay under it.
  Widget? _ask(BuildContext context) {
    final app = sh.mOrNull('app');
    final st = app?.s('state') ?? '';
    final asked = st == 'requested' || (st == 'waiting' && app!.s('link').isEmpty);
    if (app != null && !asked) return null;
    final s = Sb.of(context);
    return CardBox(
      key: const ValueKey('shopify-ask'),
      color: s.brand.withValues(alpha: .06),
      border: s.brand.withValues(alpha: .35),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        const Text('سطّب Sellybot على Shopify بضغطة واحدة', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
        const SizedBox(height: 4),
        if (asked) ...[
          Text('✅ طلبك وصل، هيوصلك لينك التسطيب على الواتساب في أقرب وقت.${app!.s('shop').isNotEmpty ? ' (${app.s('shop')})' : ''}',
              style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.55)),
          const SizedBox(height: 8),
          _cancelBtn(),
        ] else ...[
          Text('اكتب دومين متجرك، وإحنا نجهّزلك أبلكيشن Sellybot مخصوص لمتجرك ويوصلك لينك التسطيب على الواتساب. من غير مفاتيح ولا خطوات: بيدّيك الكمية بالظبط، و«الأوردر بتاعي فين؟»، وتأكيد الطلبات على واتساب.',
              style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.55)),
          const SizedBox(height: 6),
          Field(reqShop, 'دومين متجرك على Shopify', hint: 'my-shop.myshopify.com', keyboard: TextInputType.url, dir: TextDirection.ltr),
          const SizedBox(height: 8),
          BusyButton('اطلب الأبلكيشن', expand: true, onPressed: () async {
            final d = reqShop.text.trim();
            if (d.isEmpty) {
              _say('اكتب دومين متجرك على Shopify الأول.');
              return;
            }
            final r = await _call('shopify-app-request', {'shop': d});
            if (r == null || !mounted) return;
            _say(r.s('message').isNotEmpty ? r.s('message') : 'طلبك وصل، هيوصلك لينك التسطيب على الواتساب في أقرب وقت', true);
            toast(this.context, 'طلبك وصل ✓');
          }),
        ],
      ]),
    );
  }

  /// «ℹ️ معلومات»: what the link does, why the full link, the messages / shipping / tracking, the data pulled; every card an
  /// accordion, the first open (the web, 2026-12-03)
  List<Widget> _info(BuildContext context) {
    final s = Sb.of(context);
    return [
      PfInfo([
        pfBenefits('shopify'),
        pfCompare(context,
            name: 'EasyOrders',
            title: 'كل اللي بتاخده من ربط Shopify',
            sub: 'ميزة ميزة، وجنبها اللي في EasyOrders.',
            color: s.brand,
            shFirst: true,
            rows: shEoCmpRows,
            why: shEoCmpFoot),
        PfAcc(
          key: const ValueKey('pf-what'),
          icon: '🔗',
          title: 'الربط بيعمل إيه؟',
          sub: 'اللي المساعد بياخده من متجرك على Shopify، وبياخد بكلام مين لو المعلومة مختلفة.',
          children: [
            const Text('المساعد يقرا منتجاتك وأسعارها والمخزون وسياسات الشحن والاسترجاع من متجرك على Shopify على طول، فيرد على زباينك منها في الشات والواتساب بإجابات أدق، من غير ما ترفع ملفات. والداتا بتتحدث لوحدها. وعشان فقاعة الشات تظهر على متجرك، افتح تاب «💬 الشات».',
                style: TextStyle(fontSize: 13.5, height: 1.6)),
            Text(pfRule, style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
            Text('🔒 مش بنغيّر في متجرك غير اللي إنت مشغّله: إلغاء الأوردر اللي الزبون رفضه، والأوردر اللي طلبه من الشات، والتعديل اللي بتحفظه بنفسك من تاب «المنتجات». ومش بنشوف بيانات الدفع، والمفتاح بيتحفظ متشفّر، وتقدر توقفه من Shopify في أي وقت.',
                style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
          ],
        ),
        if (linked && !sh.b('full'))   // only who is still on the quick link
        PfAcc(
          key: const ValueKey('pf-full'),
          icon: '🔐',
          title: 'متجرك مربوط «ربط سريع»: الكامل بيزوّدلك إيه؟',
          sub: 'السريع بيقرا بس اللي أي زبون بيشوفه على متجرك. اطلب أبلكيشن Sellybot من تاب «الربط» وهتاخد كمان:',
          children: [
            PfWhy([
              ('📦', 'الكمية بالظبط', 'المساعد يقول للزبون "فاضل 3 قطع من مقاس 42" بدل "متاح" بس، فيشجّعه يطلب.'),
              if (Me.I.can('tracking')) ('🚚', '"الأوردر بتاعي فين؟"', 'الزبون يعرف حالة أوردره وشركة الشحن ولينك التتبع من الشات، بدل ما يكلّمك. بعد ما يأكد رقم الأوردر والإيميل أو الموبايل اللي طلب بيه.'),
              ('⚡', 'تحديث فوري', 'أول ما تغيّر سعر أو منتج يخلص، المساعد يعرف في ثواني.'),
              ('📲', 'تأكيد الطلبات على واتساب', 'كل طلب جديد يوصل للزبون على واتساب يأكده أو يلغيه، والإلغاء بيتنفذ في Shopify لوحده. أقل أوردرات وهمية ومرتجعات. متاحة مع الربط الكامل بس.'),
            ]),
          ],
        ),
        ...pfInfoMore(context, 'shopify'),   // the messages, the shipping companies, «طلبي فين؟»
        if (linked) const SyncedParts(type: 'shopify', title: '🛍️ الداتا اللي اتسحبت من Shopify'),
      ]),
    ];
  }

  List<Widget> _off(BuildContext context) {
    final s = Sb.of(context);
    return [
      const Text('⚡ ربط سريع بالدومين', style: TextStyle(fontWeight: FontWeight.w700)),
      Field(domain, 'دومين متجرك على Shopify', hint: 'my-shop.myshopify.com', keyboard: TextInputType.url, dir: TextDirection.ltr),
      Text('اكتب دومين متجرك (نفس اللينك اللي زباينك بيدخلوا منه). مش محتاج أي مفاتيح: بنسحب بس اللي أي زبون بيشوفه (المنتجات والأسعار ومتاح ولا خلصان والسياسات)، ونحدّثه كل 6 ساعات. مافيهوش الكمية بالظبط ولا تتبع الأوردرات، ولا تأكيد الطلبات على واتساب (دي محتاجة الربط الكامل).',
          style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
      BusyButton('🔗 اربط واسحب الداتا', expand: true, onPressed: () async {
        final d = domain.text.trim();
        if (d.isEmpty) {
          _say('اكتب دومين متجرك الأول.');
          return;
        }
        _say('⏳ بنسحب منتجاتك… ممكن ياخد دقيقة', true);
        final r = await _call('shopify-connect', {'domain': d});
        if (r == null || !mounted) return;
        _say('✅ اتربط! سحبنا ${fmt(r.i('products'))} منتج${r.i('policies') > 0 ? ' و${fmt(r.i('policies'))} سياسات' : ''}، والمساعد بقى بيرد منها.', true);
        toast(this.context, 'اتربط متجرك على Shopify 🎉');
      }),
      fromComputer(context,
          '«🔐 الربط الكامل» (الأفضل): الكمية بالظبط، و«الأوردر بتاعي فين؟»، والتحديث الفوري، وتأكيد الطلبات على واتساب. محتاج تعمل تطبيق على dev.shopify.com وتحط الـ Client ID والـ secret في صفحة Shopify في لوحة التحكم (حوالي 5 دقايق).'),
    ];
  }

  List<Widget> _on(BuildContext context) {
    final s = Sb.of(context);
    final st = sh.s('status');
    final warn = st.startsWith('⚠️');
    final full = sh.b('full');
    final missing = sh.ss('missing');
    bool has(String sc) => !missing.contains(sc);
    Widget chip(bool ok, String t) => Pill('${ok ? '✓' : '✕'} $t', color: ok ? s.ok : s.muted);
    return [
      Pill(warn ? '⚠️ مربوط، بس آخر تحديث فشل' : '${full ? '✅ ربط كامل بـ ' : '✅ ربط سريع بـ '}${full ? sh.s('shop') : sh.s('domain')}', color: warn ? s.warn : s.ok),
      Text('${warn ? st.replaceFirst(RegExp(r'^⚠️\s*'), '') : st}${sh.s('syncedAt').isNotEmpty ? ' · آخر تحديث ${ago(sh.s('syncedAt'))}' : ''}', style: TextStyle(color: s.muted, fontSize: 13)),
      if (full)
        Wrap(spacing: 6, runSpacing: 6, children: [
          chip(has('read_products'), 'المنتجات والأسعار'),
          chip(has('read_inventory'), 'الكمية بالظبط'),
          if (Me.I.can('tracking')) chip(has('read_orders'), 'تتبع الأوردرات'),
          chip(sh.i('webhooks') > 0, sh.i('webhooks') > 0 ? 'تحديث فوري' : 'تحديث فوري (بيشتغل على السيرفر بس)'),
        ])
      else   // what the full link adds is said on «📲 الطلبات والواتساب»
        fromComputer(context, '«🔐 الربط الكامل» (الأفضل): الكمية بالظبط، وتأكيد الطلبات على واتساب. محتاج تطبيق على dev.shopify.com ومفاتيحه (الـ Client ID والـ secret).'),
      if (_embedUrl.isNotEmpty)   // the web's #shopEmbedGo: to the «الشات» tab (the second)
        Align(
          alignment: AlignmentDirectional.centerStart,
          child: TextButton(onPressed: () => DefaultTabController.maybeOf(context)?.animateTo(1), child: const Text('💬 فقاعة الشات: شغّلها بضغطة ←')),
        ),
      Wrap(spacing: 8, runSpacing: 8, children: [
        BusyButton('🔄 حدّث دلوقتي', onPressed: () async {
          _say('⏳ بنحدّث…', true);
          final r = await _call('shopify-sync');
          if (r != null && mounted) _say('✅ اتحدثت: ${fmt(r.i('products'))} منتج${r.i('policies') > 0 ? ' و${fmt(r.i('policies'))} سياسات' : ''}.', true);
        }),
        OutlinedButton(onPressed: () => openUrl(context, 'https://${sh.s('domain')}'), child: const Text('افتح المتجر ↗')),
        BusyButton('إلغاء الربط', ghost: true, danger: true, onPressed: () async {
          if (!await confirm(context,
              title: 'تفصل Shopify؟',
              body: 'هنمسح داتا Shopify اللي اتسحبت والمساعد مش هيرد منها تاني. ملفاتك التانية مش هتتأثر، وتقدر تربط تاني في أي وقت.',
              ok: 'افصله',
              cancel: 'سيبه',
              danger: true)) {
            return;
          }
          final r = await _call('shopify-disconnect');
          if (r != null && mounted) {
            setState(() => co = null);
            _say('اتلغى الربط.', true);
          }
        }),
      ]),
    ];
  }

  // ---------- the full link's switches ----------
  List<Widget> _fullParts(BuildContext context) {
    if (!sh.b('full')) return const [];
    final me = Me.I.value;
    final oc = me.m('orderConfirm'), dn = me.m('delivery');
    final ocWarn = <String>[
      if (oc.b('on') && !oc.b('whatsapp')) '⚠️ واتساب المتجر مش مربوط، فالرسايل مش هتتبعت. اربطه من صفحة الواتساب.',
      if (oc.b('on') && !oc.b('canCancel'))
        '⚠️ التطبيق ناقصه صلاحية write_orders، فلما الزبون يلغي هنعلّم الأوردر عندك بس، ومش هنقدر نلغيه في Shopify. ضيفها في Scopes واعمل Release ووافق عليها، وبعدين اربط تاني.',
    ];
    final dnWarn = <String>[
      if (dn.b('on') && !dn.b('whatsapp')) '⚠️ واتساب المتجر مش مربوط، فالرسايل مش هتتبعت. اربطه من صفحة الواتساب.',
      if (dn.b('on') && !dn.b('scope')) '⚠️ التطبيق ناقصه صلاحية read_fulfillments، فمش هنعرف إن الأوردر خرج للتوصيل. ضيفها في Scopes واعمل Release ووافق عليها، وبعدين اربط تاني.',
    ];
    return [
      if (Me.I.can('tracking'))
        CardBox(
          child: SwitchRow(
            title: 'تتبع الأوردرات في الشات',
            sub: sh.b('ordersAvailable')
                ? 'الزبون يسأل عن أوردره ويعرف حالته بعد ما يأكد رقم الأوردر والإيميل أو الموبايل.'
                : 'محتاج صلاحية read_orders: ضيفها في Scopes، اعمل Release ووافق عليها في متجرك، وبعدين اربط تاني.',
            value: sh.b('orders'),
            onChanged: !sh.b('ordersAvailable') && !sh.b('orders')
                ? null
                : (v) async {
                    try {
                      await Api.I.post('knowledge.ashx', {'enabled': v}, q: {'action': 'shopify-orders'});
                      await Me.I.reload();
                      if (mounted) toast(this.context, v ? 'تتبع الأوردرات اتفعّل ✅' : 'تتبع الأوردرات اتقفل');
                    } catch (e) {
                      if (mounted) _say(errText(e));
                    }
                  },
          ),
        ),
      if (Me.I.can('chatorders')) _co(context),
      OcPart(
        oc: oc,
        sub: 'أول ما زبون يطلب، يوصله من رقم متجرك رسالة فيها تفاصيل طلبه. يرد بـ 1 يأكد أو 2 يلغي، والإلغاء بيتنفذ في Shopify على طول.',
        warns: ocWarn,
        onSave: (on, scope) async {
          final ok = await _call('order-confirm', {'enabled': on, 'scope': scope});
          if (ok != null && mounted) toast(this.context, on == oc.b('on') ? 'اتحفظ ✓' : on ? 'تأكيد الطلبات على واتساب اتفعّل ✅' : 'تأكيد الطلبات اتقفل');
        },
      ),
      const ExtPart(),
      if (Me.I.can('delivery'))
        DnPart(
          dn: dn,
          sub: 'لما شركة الشحن تحدّث الشحنة في Shopify إنها «خرجت للتوصيل»، يوصل للزبون من رقم متجرك: المندوب جايلك النهارده، جهّز المبلغ، وخلّي موبايلك جنبك. بتقلّل الأوردرات اللي بترجع عشان الزبون مارَدّش على المندوب.',
          how: '• الرسالة بتتبعت لوحدها لما شركة الشحن تبلّغ Shopify إن الأوردر «خرج للتوصيل» (Out for delivery).\n'
              '• مش كل شركات الشحن بتعمل كده. لو بتعلّم الأوردر «Fulfilled» بإيدك من غير تطبيق تتبع، الرسالة مش هتتبعت. لو مش متأكد، اسأل شركة الشحن: «التطبيق بتاعكم بيحدّث حالة الشحنة في Shopify لـ Out for delivery؟»\n'
              '• الرسايل بتتبعت من رقم واتساب متجرك، فلازم يكون مربوط من صفحة الواتساب.\n'
              '• تعرف إنها شغالة إزاي؟ أول أوردر يخرج للتوصيل هيظهر في اللستة تحت الزرار، ومكتوب جنبه الرسالة اتبعتت ولا لأ وليه.',
          warns: dnWarn,
          onSave: (on) async {
            final ok = await _call('delivery-msg', {'enabled': on});
            if (ok != null && mounted) toast(this.context, on ? 'رسالة يوم التوصيل اتفعّلت ✅' : 'رسالة يوم التوصيل اتقفلت');
          },
        ),
    ];
  }

  Widget _co(BuildContext context) {
    final s = Sb.of(context);
    final c = co;
    if (c == null) return const SizedBox.shrink();
    final locked = c.mOrNull('locked');
    final on = c.b('enabled') && locked == null;
    final warn = <String>[
      if (c.ss('missing').isNotEmpty) '⚠️ التطبيق ناقصه صلاحية ${c.ss('missing').join(' و ')}. ضيفها في Scopes واعمل Release ووافق عليها، وبعدين اربط تاني.',
      if (c.b('enabled') && !c.b('whatsapp')) '⚠️ واتساب المتجر مش مربوط، فمش هنقدر نبعت للزبون كود تأكيد. الطلبات هتنزل عندك بعلامة «رقم غير مؤكد». اربط الواتساب من صفحته.',
    ];
    Future<void> save(bool enabled, String pay, String okText) async {
      _say('');
      try {
        final d = asJson(await Api.I.post('chatorders.ashx', {'enabled': enabled, 'pay': pay}));
        if (!mounted) return;
        setState(() => co = d);
        toast(this.context, okText);
      } catch (e) {
        if (mounted) _say(errText(e));
      }
    }

    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        SwitchRow(
          title: '🛒 الطلب من الشات',
          sub: 'الزبون يطلب من جوه الشات من غير ما يفتح الموقع: المساعد يسأله عن اختيارات المنتج (المقاس، اللون…) والكمية وعنوانه وطريقة الشحن، Shopify يحسب الإجمالي، والزبون يأكد برقمه على واتساب، والأوردر ينزل عندك في Shopify.',
          value: on,
          onChanged: locked != null && !c.b('enabled') ? null : (v) => save(v, c.s('pay', 'cod'), v ? 'الطلب من الشات اتفعّل 🛒' : 'الطلب من الشات اتقفل'),
        ),
        if (locked != null)
          Note('🔒 الطلب من الشات متاح من باقة «${locked.s('name', 'أعلى')}».', color: s.warn, action: noSales ? null : TextButton(onPressed: () => goTo(context, '/m/plan?kind=upgrade'), child: const Text('رقّي باقتك ←'))),
        if (on) ...[
          Text('طريقة الدفع اللي الزبون يختار منها:', style: TextStyle(color: s.muted, fontSize: 13)),
          const SizedBox(height: 6),
          Seg<String>(
            values: const ['cod', 'card', 'both'],
            selected: c.s('pay', 'cod'),
            label: (v) => v == 'cod' ? '💵 كاش عند الاستلام' : v == 'card' ? '💳 أونلاين (لينك دفع)' : 'الاتنين',
            onPick: (v) => save(true, v, 'اتحفظ ✓'),
          ),
          const SizedBox(height: 8),
          Warns(warn),
          RecentRows(
            rows: c.ls('recent'),
            empty: 'لسه مفيش طلبات من الشات. أول طلب هيظهر هنا وفي Shopify.',
            row: (r) => RecentRow(
              head: r.s('order', '—'),
              line: [r.s('customer'), r.s('total'), r.s('channel') == 'whatsapp' ? 'واتساب' : 'الموقع'].where((x) => x.isNotEmpty).join(' · '),
              status: _coStatus[r.s('status')] ?? r.s('status'),
              tone: stTone(s, r.s('status')),
              small: [ago(r.s('at')), r.s('note')].where((x) => x.isNotEmpty).join(' · '),
            ),
          ),
        ] else
          Warns(c.ss('missing').isNotEmpty ? [warn.first] : const []),
      ]),
    );
  }
}

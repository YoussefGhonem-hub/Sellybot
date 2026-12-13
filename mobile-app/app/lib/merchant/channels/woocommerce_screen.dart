// /m/woocommerce, the web's data-panel="woocommerce" (renderWoo, api/woocommerce.ashx in WooCommerce.cs, 2026-12-03), in tabs
// (?tab=chat|orders|stats|ship|info), the same way as EasyOrders (easyorders_screen.dart):
//   - «🔗 الربط»: not linked: the store's link, then «⚡ ربط بضغطة»: start {url} checks the site runs WooCommerce and gives WooCommerce's own
//     approval page (installUrl), opened in the browser; the key reaches the server by itself, so "me" is asked for every 5 s (6 minutes
//     at most, while the app is in front) until it's linked and the products are in. Or «🔑 ربط بمفتاح REST API» (connect {url, key,
//     secret}). Linked: the state, the webhooks (we make them on the store: me.woocommerce.hooks), «🔄 حدّث دلوقتي» (sync), «افتح
//     المتجر ↗», «إلغاء الربط» (disconnect, red). One store system per plan (bothBlocked)
//   - «💬 الشات»: the embed line, WordPress' steps (WPCode) and the domains (ChatKit)
//   - «📲 الطلبات»: «تتبع الأوردرات في الشات» (orders {enabled}), «📲 تأكيد الطلبات على واتساب» (confirm {enabled, scope}, follow),
//     «🚚 رسالة يوم التوصيل» (delivery {enabled, status}: which of the store's statuses means «خرج للتوصيل», GET ?action=statuses)
//   - «📊 التحليلات» (stats): /m/stats?src=wc (StatsLink)
//   - «🚚 الشحن» (me.shipOutCan): the parcels of these orders (ShipOutPart src wc, once linked)
//   - «ℹ️ معلومات» (the last tab): what the link does (PfFlow) + which wins, what it needs, the messages / shipping companies / «طلبي
//     فين؟» (pfInfoMore), what WooCommerce gives next to Shopify (pfCompare), the data pulled from it; accordions (PfInfo, PfAcc)
// The state is "me" (me.woocommerce): every action ends with Me.I.reload().
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../ui/kit.dart';
import 'chat_kit.dart';
import 'common.dart';
import 'confirm_parts.dart';
import 'data_screen.dart' show SyncedParts;
import 'pf_info.dart';
import 'ship_out.dart';
import 'shopify_screen.dart' show shipTab;

/// WooCommerce's own colour (the web's #7f54b3)
const wooColor = Color(0xFF7F54B3);

/// the store's statuses that can't mean «خرج للتوصيل» (the web's wooFillStatuses)
const _notDelivery = {'pending', 'processing', 'on-hold', 'completed', 'cancelled', 'refunded', 'failed', 'checkout-draft'};

class MWooCommerceScreen extends StatefulWidget {
  final String? tab;
  const MWooCommerceScreen({super.key, this.tab});
  @override
  State<MWooCommerceScreen> createState() => _MWooCommerceScreenState();
}

class _MWooCommerceScreenState extends State<MWooCommerceScreen> {
  final urlIn = TextEditingController(), key = TextEditingController(), secret = TextEditingController();
  bool byKey = false;
  String msg = '';
  bool msgOk = false;
  int tries = 0;
  late final Poll poll = Poll(const Duration(seconds: 5), _tick);
  /// the store's order statuses for the delivery-day message (null = not asked yet)
  List<Json>? statuses;

  Json get wc => Me.I.value.m('woocommerce');
  String _bare(String u) => u.replaceFirst(RegExp(r'^https?://'), '').replaceFirst(RegExp(r'/$'), '');

  @override
  void initState() {
    super.initState();
    urlIn.text = _bare(wc.s('url'));
    _refresh();
  }

  @override
  void dispose() {
    poll.dispose();
    urlIn.dispose();
    key.dispose();
    secret.dispose();
    super.dispose();
  }

  Future<void> _refresh() async {
    try {
      await Me.I.reload();
      if (mounted && urlIn.text.trim().isEmpty) urlIn.text = _bare(wc.s('url'));
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
    await _statuses(again: true);
  }

  /// the store's statuses (GET ?action=statuses), for the «خرج للتوصيل» list
  Future<void> _statuses({bool again = false}) async {
    if (!wc.b('connected') || !Me.I.can('delivery') || (statuses != null && !again)) return;
    try {
      final r = asJson(await Api.I.get('woocommerce.ashx', q: {'action': 'statuses'}));
      if (mounted) setState(() => statuses = r.ls('statuses'));
    } catch (_) {}
  }

  /// after «اربط بـ WooCommerce»: the owner approves on their own site, and the key comes to the server by itself
  Future<bool> _tick() async {
    if (!mounted || ++tries > 72) return false;
    final was = wc.b('connected');
    try {
      await Me.I.reload();
    } catch (_) {
      return true;
    }
    if (!mounted) return false;
    final now = wc;
    if (now.b('connected') && !was) toast(context, 'اتربط متجرك على WooCommerce 🎉');
    if (now.b('connected') && !now.s('status').startsWith('⏳')) {
      _say('');
      _statuses();
      return false;
    }
    return true;
  }

  void _say(String t, [bool ok = false]) => setState(() {
        msg = t;
        msgOk = ok;
      });

  Future<Json?> _call(String action, Json body) async {
    _say('');
    try {
      final r = asJson(await Api.I.post('woocommerce.ashx', body, q: {'action': action}));
      if (action != 'start') await Me.I.reload();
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
        builder: (context, me, _) => !Me.I.can('woocommerce')
            ? SbPage(title: 'WooCommerce', body: Items([const EmptyState('باقتك مافيهاش ربط WooCommerce.', icon: '🟣')]))
            : PfPage(
                title: 'WooCommerce',
                tab: widget.tab,
                onRefresh: _refresh,
                actions: [IconButton(tooltip: 'حدّث', icon: const Icon(Icons.refresh_rounded), onPressed: _refresh)],
                tabs: [
                  ('link', 'الربط${wc.b('connected') ? ' ✓' : ''}', _link),
                  ('chat', 'الشات${chatOn('woocommerce') ? ' ✓' : ''}', (c) => const [
                        PfLead('💬 فقاعة شات على متجرك: الزبون يسأل وهو بيتفرج على المنتجات، والمساعد يرد عليه في ثانية. 3 خطوات: انسخ الكود، حطه في WordPress، وضيف لينك متجرك.'),
                        ChatKit(plat: 'woocommerce'),
                      ]),
                  ('orders', 'الطلبات', _orders),
                  if (Me.I.can('stats')) ('stats', 'التحليلات', (c) => [StatsLink(src: 'wc', name: 'WooCommerce', linked: wc.b('connected'))]),
                  if (shipTab()) ('ship', 'الشحن', _ship),
                  ('info', 'معلومات', _info),   // the last tab, like Shopify's and EasyOrders'
                ],
              ),
      );

  // ------------------------------------------------------------------ «🔗 الربط»
  List<Widget> _link(BuildContext context) {
    final blocked = bothBlocked(context, 'woocommerce');   // one store system per plan
    return [
      ?shopNote(context),
      Panel(
        icon: '🟣',
        title: 'اربط متجرك على WooCommerce',
        children: [
          const PfMore(),
          if (blocked.isNotEmpty)
            ...blocked
          else if (!wc.b('connected'))
            ..._off(context)
          else
            ..._on(context),
          if (msg.isNotEmpty) Msg(msg, ok: msgOk),
        ],
      ),
    ];
  }

  List<Widget> _off(BuildContext context) {
    final s = Sb.of(context);
    return [
      Seg<bool>(values: const [false, true], selected: byKey, label: (v) => v ? '🔑 ربط بمفتاح REST API' : '⚡ ربط بضغطة (الأسهل)', onPick: (v) => setState(() => byKey = v)),
      Field(urlIn, 'لينك متجرك (الصفحة الرئيسية)', hint: 'mystore.com', keyboard: TextInputType.url, dir: TextDirection.ltr),
      if (!byKey) ...[
        Text('اكتب لينك متجرك ودوس الزرار. هتفتحلك صفحة من موقعك نفسه (WordPress): سجّل دخول بحساب الأدمن لو طلب منك، ودوس «Approve» (موافقة). ارجع هنا وهتلاقي الربط شغال، والـ Webhooks إحنا بنعملها بنفسنا.',
            style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.55)),
        BusyButton('اربط بـ WooCommerce', expand: true, onPressed: () async {
          final u = urlIn.text.trim();
          if (u.isEmpty) {
            _say('اكتب لينك متجرك الأول (الصفحة الرئيسية بتاعته).');
            return;
          }
          _say('⏳ بنتأكد إن متجرك عليه WooCommerce…', true);
          final r = await _call('start', {'url': u});
          if (r == null || !mounted) return;
          if (r.s('installUrl').isEmpty) {
            _say('حصلت مشكلة، جرّب تاني.');
            return;
          }
          await openUrl(this.context, r.s('installUrl'));
          tries = 0;
          poll.stop();
          poll.start(now: false);
          if (mounted) _say('⏳ أول ما توافق على موقعك، الربط هيظهر هنا لوحده.', true);
        }),
        Text('لو الصفحة دي ماشتغلتش معاك، استخدم «ربط بمفتاح REST API».', style: TextStyle(color: s.muted, fontSize: 12.5)),
      ] else ...[
        const Text('الخطوات (حوالي دقيقتين)', style: TextStyle(fontWeight: FontWeight.w700)),
        const Steps([
          ('افتح إعدادات WooCommerce', 'من لوحة WordPress ادخل على WooCommerce ← الإعدادات ← متقدم ← REST API (Settings ← Advanced ← REST API).'),
          ('اعمل مفتاح جديد', 'دوس «إضافة مفتاح» (Add key)، اكتب في الوصف Sellybot، واختار حساب أدمن، والصلاحيات «قراءة/كتابة» (Read/Write)، ودوس «إنشاء مفتاح API».'),
          ('انسخ المفتاحين وحطهم هنا', 'الـ Consumer key بيبدأ بـ ck_ والـ Consumer secret بيبدأ بـ cs_ . الـ secret بيظهر مرة واحدة بس، فانسخه على طول.'),
        ]),
        Field(key, 'Consumer key', hint: 'ck_…', dir: TextDirection.ltr),
        Field(secret, 'Consumer secret', hint: 'cs_…', obscure: true, dir: TextDirection.ltr),
        BusyButton('🔐 احفظ واختبر الربط', expand: true, onPressed: () async {
          final u = urlIn.text.trim(), k = key.text.trim(), x = secret.text.trim();
          if (u.isEmpty) {
            _say('اكتب لينك متجرك الأول.');
            return;
          }
          if (k.isEmpty || x.isEmpty) {
            _say('الصق الـ Consumer key والـ Consumer secret الاتنين.');
            return;
          }
          _say('⏳ بنختبر المفتاح ونسحب منتجاتك…', true);
          final r = await _call('connect', {'url': u, 'key': k, 'secret': x});
          if (r == null || !mounted) return;
          key.clear();
          secret.clear();
          final hookErr = r.s('hookError');
          _say('✅ الربط شغال! سحبنا ${fmt(r.i('products'))} منتج${hookErr.isNotEmpty ? '، بس مقدرناش نعمل الـ Webhooks: $hookErr' : '، وعملنا الـ Webhooks على متجرك.'}', hookErr.isEmpty);
          toast(this.context, 'اتربط متجرك على WooCommerce 🎉');
          _statuses(again: true);
        }),
      ],
    ];
  }

  List<Widget> _on(BuildContext context) {
    final s = Sb.of(context);
    final st = wc.s('status');
    final bad = st.startsWith('⚠️'), busy = st.startsWith('⏳');
    final hookAt = wc.s('hookAt');
    final info = [
      bad ? st.replaceFirst(RegExp(r'^⚠️\s*'), '') : busy ? '' : st,
      if (wc.s('syncedAt').isNotEmpty) 'آخر تحديث ${ago(wc.s('syncedAt'))}',
      _bare(wc.s('url')),
    ].where((x) => x.isNotEmpty).join(' · ');
    return [
      Align(
        alignment: AlignmentDirectional.centerStart,
        child: Pill(bad ? '⚠️ مربوط، بس فيه مشكلة' : busy ? '⏳ بنسحب منتجاتك…' : '✅ مربوط بـ WooCommerce', color: bad ? s.warn : busy ? s.info : s.ok),
      ),
      if (info.isNotEmpty) Text(info, style: TextStyle(color: s.muted, fontSize: 13, height: 1.5)),
      Text(
          !wc.b('hooks') && busy
              // right after «Approve» the webhooks are still being made (in the background, before the products)
              ? '⏳ بنعمل الـ Webhooks على متجرك، عشان الطلبات الجديدة توصلنا لوحدها.'
              : !wc.b('hooks')
                  ? '⚠️ الـ Webhooks مش معمولة على متجرك، فالطلبات الجديدة مش هتوصلنا. دوس «🔄 حدّث دلوقتي» ونحاول نعملها تاني.'
                  : hookAt.isNotEmpty
                      ? '✅ WooCommerce بتبعتلنا الطلبات والتغييرات · آخر حاجة وصلت ${ago(hookAt)}'
                      : '✅ الـ Webhooks معمولة على متجرك. أول طلب جديد هيوصلنا لوحده.',
          style: TextStyle(color: wc.b('hooks') || busy ? s.muted : s.warn, fontSize: 13, height: 1.5)),
      Wrap(spacing: 8, runSpacing: 8, children: [
        BusyButton('🔄 حدّث دلوقتي', onPressed: () async {
          _say('⏳ بنحدّث…', true);
          final r = await _call('sync', {});
          if (r == null || !mounted) return;
          final hookErr = r.s('hookError');
          _say('✅ اتحدثت: ${fmt(r.i('products'))} منتج.${hookErr.isNotEmpty ? ' ⚠️ الـ Webhooks لسه: $hookErr' : ''}', hookErr.isEmpty);
        }),
        if (wc.s('url').isNotEmpty) OutlinedButton(onPressed: () => openUrl(context, wc.s('url')), child: const Text('افتح المتجر ↗')),
        BusyButton('إلغاء الربط', ghost: true, danger: true, onPressed: () async {
          if (!await confirm(context,
              title: 'تفصل WooCommerce؟',
              body: 'هنمسح داتا WooCommerce اللي اتسحبت، ونشيل الـ Webhooks بتاعتنا من متجرك، ونوقف تتبع الأوردرات وتأكيدها على واتساب. ملفاتك التانية مش هتتأثر، وتقدر تربط تاني في أي وقت.',
              ok: 'افصله',
              cancel: 'سيبه',
              danger: true)) {
            return;
          }
          final r = await _call('disconnect', {});
          if (r != null && mounted) {
            statuses = null;
            _say('اتلغى الربط.', true);
          }
        }),
      ]),
    ];
  }

  // ------------------------------------------------------------------ «📲 الطلبات»
  List<Widget> _orders(BuildContext context) => [
        const PfLead('📲 اللي المساعد بيعمله في أوردرات WooCommerce: يرد على «طلبي فين؟»، وكل طلب جديد يتأكد مع الزبون على واتساب واللي يرفضه يتلغي في WooCommerce لوحده، ورسالة يوم التوصيل.'),
        if (!wc.b('connected')) const PfNeed('الحاجات دي بتشتغل على أوردرات متجرك، فمحتاجة ربط WooCommerce (بضغطة واحدة).') else ..._parts(context),
        if (msg.isNotEmpty) Msg(msg, ok: msgOk),
      ];

  List<Widget> _parts(BuildContext context) {
    final oc = wc.m('confirm'), dn = wc.m('delivery');
    final hooks = wc.b('hooks');
    const noWa = '⚠️ واتساب المتجر مش مربوط، فالرسايل مش هتتبعت. اربطه من صفحة الواتساب.';
    final ocWarn = <String>[
      if (oc.b('on') && !oc.b('whatsapp')) noWa,
      if (oc.b('on') && !hooks) '⚠️ الـ Webhooks مش معمولة على متجرك، فالطلبات الجديدة مش هتوصلنا. دوس «🔄 حدّث دلوقتي» في «🔗 الربط».',
    ];
    final dnWarn = <String>[
      if (dn.b('on') && !dn.b('whatsapp')) noWa,
      if (dn.b('on') && !hooks) '⚠️ الـ Webhooks مش معمولة على متجرك، فمش هنعرف إن الأوردر خرج للتوصيل. دوس «🔄 حدّث دلوقتي» في «🔗 الربط».',
    ];
    return [
      if (Me.I.can('tracking'))
        CardBox(
          child: SwitchRow(
            title: 'تتبع الأوردرات في الشات',
            sub: 'الزبون يسأل عن أوردره ويعرف حالته بعد ما يأكد رقم الأوردر والموبايل أو الإيميل اللي طلب بيه.',
            value: wc.b('orders'),
            onChanged: (v) async {
              final ok = await _call('orders', {'enabled': v});
              if (ok != null && mounted) toast(this.context, v ? 'تتبع الأوردرات اتفعّل ✅' : 'تتبع الأوردرات اتقفل');
            },
          ),
        ),
      OcPart(
        oc: oc,
        sub: 'أول ما زبون يطلب، يوصله من رقم متجرك رسالة فيها تفاصيل طلبه. يرد بـ 1 يأكد (وبنكتب ملاحظة على الأوردر) أو 2 يلغي، والأوردر بيتلغي في WooCommerce لوحده.',
        warns: ocWarn,
        onSave: (on, scope) async {
          final ok = await _call('confirm', {'enabled': on, 'scope': scope});
          if (ok != null && mounted) toast(this.context, on == oc.b('on') ? 'اتحفظ ✓' : on ? 'تأكيد الطلبات على واتساب اتفعّل ✅' : 'تأكيد الطلبات اتقفل');
        },
      ),
      const ExtPart(),
      if (Me.I.can('delivery'))
        DnPart(
          dn: dn,
          sub: 'لما الأوردر يبقى على حالة «خرج للتوصيل»، يوصل للزبون من رقم متجرك إن طلبه خرج مع شركة الشحن، والمبلغ اللي يجهّزه، ويخلّي موبايله جنبه. بتقلّل الأوردرات اللي بترجع عشان الزبون مارَدّش على المندوب.',
          how: '• WooCommerce نفسها مافيهاش حالة «خرج للتوصيل». إضافات شركات الشحن (أو إضافة «حالات الطلبات») بتضيفها، واللستة اللي فوق فيها حالات متجرك كلها، فاختار منها.\n'
              '• لو مفيش إضافة، اعمل حالة بالاسم ده، أو غيّر الحالة بإيدك لما تسلّم الأوردر للمندوب، والرسالة هتروح للزبون على طول.\n'
              '• الرسايل بتتبعت من رقم واتساب متجرك، فلازم يكون مربوط من صفحة الواتساب.\n'
              '• جرّبها: اعمل أوردر تجربة برقمك إنت وحطه على الحالة دي، هتوصلك الرسالة وتظهر في اللستة تحت.',
          warns: dnWarn,
          extra: _dnStatus(context, dn),
          onSave: (on) async {
            final ok = await _call('delivery', {'enabled': on});
            if (ok != null && mounted) toast(this.context, on ? 'رسالة يوم التوصيل اتفعّلت ✅' : 'رسالة يوم التوصيل اتقفلت');
          },
        ),
    ];
  }

  /// «📦 حالة «خرج للتوصيل» عندك»: '' = automatic (a status called «Out for delivery»), or one of the store's own statuses
  Widget _dnStatus(BuildContext context, Json dn) {
    final cur = dn.s('status');
    final items = <(String, String)>[
      ('', 'تلقائي: أي حالة اسمها «Out for delivery»'),
      for (final x in statuses ?? const <Json>[])
        if (x.s('slug').isNotEmpty && !_notDelivery.contains(x.s('slug'))) (x.s('slug'), x.s('name') != x.s('slug') && x.s('name').isNotEmpty ? '${x.s('name')} (${x.s('slug')})' : x.s('slug')),
    ];
    if (cur.isNotEmpty && !items.any((i) => i.$1 == cur)) items.add((cur, cur));
    return DropdownButtonFormField<String>(
      key: ValueKey('dn-$cur-${items.length}'),
      initialValue: cur,
      isExpanded: true,
      decoration: const InputDecoration(labelText: '📦 حالة «خرج للتوصيل» عندك'),
      items: [for (final i in items) DropdownMenuItem(value: i.$1, child: Text(i.$2, overflow: TextOverflow.ellipsis))],
      onChanged: (v) async {
        final want = v ?? '';
        if (want == cur) return;
        final ok = await _call('delivery', {'enabled': dn.b('on'), 'status': want});
        if (ok != null && mounted) toast(this.context, want.isNotEmpty ? 'اتحفظ ✓ الرسالة هتتبعت على حالة «$want»' : 'اتحفظ ✓');
      },
    );
  }

  // ------------------------------------------------------------------ «🚚 الشحن»
  List<Widget> _ship(BuildContext context) => [
        const PfLead('🚚 تابع شحنات أوردرات WooCommerce مع شركة الشحن، وسبب أي أوردر مااتسلّمش يوصلك على واتساب.'),
        if (!wc.b('connected')) const PfNeed('بعد الربط، شحنات أوردرات WooCommerce بتظهر هنا مع شركة الشحن.') else const ShipOutPart(src: 'wc'),
      ];

  // ------------------------------------------------------------------ «ℹ️ معلومات»
  List<Widget> _info(BuildContext context) {
    final s = Sb.of(context);
    final on = wc.b('connected'), bad = on && wc.s('status').startsWith('⚠️'), hooks = wc.b('hooks');
    final hookAt = wc.s('hookAt');
    final uses = [if (wc.b('orders')) 'التتبع', if (wc.m('confirm').b('on')) 'التأكيد'];
    return [
      PfInfo([
        pfBenefits('woocommerce'),
        PfAcc(
          key: const ValueKey('pf-what'),
          icon: '🔗',
          title: 'الربط بيعمل إيه؟',
          sub: 'إزاي متجرك على WooCommerce بيتكلم مع المساعد، وبعد الربط كل خط بيقولك شغال ولا لأ.',
          children: [
            const Text(
                'المساعد يقرا منتجاتك وأسعارها واختياراتها (المقاس، اللون…) والمخزون بالظبط وأسعار الشحن لكل منطقة من متجرك على WooCommerce، ويتابع أوردرات زباينك، فيرد عليهم منها في الشات والواتساب. وأي تغيير في منتج أو طلب بيوصلنا في ثانيته. وعشان فقاعة الشات تظهر على متجرك، افتح تاب «💬 الشات».',
                style: TextStyle(fontSize: 13.5, height: 1.6)),
            PfFlow(
              store: ('🟣', 'متجرك على WooCommerce', 'المنتجات والأوردرات'),
              lanes: [
                ('🔑 REST API', 'بنقرا منتجاتك ونلغي الأوردر اللي الزبون رفضه', !on ? '' : bad ? '⚠️ فيه مشكلة' : '✅ شغال', bad),
                (
                  '📬 Webhooks',
                  'WooCommerce بتبلّغنا بكل طلب وكل تغيير',
                  !on ? '' : !hooks ? '⚠️ مش معمولة، دوس «حدّث دلوقتي»' : hookAt.isNotEmpty ? '✅ آخر حاجة وصلت ${ago(hookAt)}' : '⏳ معمولة، ومستنيين أول طلب',
                  on && !hooks
                ),
              ],
              cust: ('💬 الشات و 📲 واتساب', 'بيرد ويتابع ويأكد الطلب', !on ? '' : uses.isNotEmpty ? '✅ شغال: ${uses.join(' و')}' : '⏸️ التتبع والتأكيد مقفولين، شغّلهم من «📲 الطلبات»', false),
            ),
            Text(pfRuleWoo, style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
          ],
        ),
        PfAcc(
          key: const ValueKey('pf-needs'),
          icon: '🔑',
          title: 'الربط محتاج إيه؟',
          sub: 'مفتاح واحد بس، والباقي بنعمله إحنا.',
          children: [
            PfNeedBox(
              icon: '🔑',
              title: 'مفتاح REST API',
              sub: '«قراءة/كتابة» من حساب أدمن',
              tag: 'لازم',
              text: 'مع «ربط بضغطة» WooCommerce بتعمله لوحدها بعد ما توافق، ومع «ربط بمفتاح» بتعمله إنت في دقيقتين.',
              gets: [
                '📦 المنتجات والأسعار والمقاسات والمخزون بالظبط',
                '🚚 أسعار الشحن من «مناطق الشحن» في WooCommerce',
                if (Me.I.can('tracking')) '📍 حالة الأوردر لما الزبون يسأل «طلبي فين؟»',
                '❌ إلغاء الأوردر اللي الزبون نفسه رفضه على واتساب',
              ],
            ),
            const PfNeedBox(
              icon: '📬',
              title: 'Webhooks',
              sub: 'بنعملها إحنا على متجرك',
              tag: 'لوحدها',
              must: false,
              text: 'أول ما تربط، بنضيف على متجرك 5 Webhooks باسم «Sellybot»: طلب جديد، تغيير حالة طلب، ومنتج اتضاف أو اتعدّل أو اتمسح. وكل رسالة منهم متوقّعة بسر خاص بمتجرك.',
              gets: ['📲 رسالة التأكيد توصل للزبون على واتساب في نفس الثانية', '🔄 المنتجات والمخزون يتحدثوا أول ما تغيّرهم'],
              foot: ['ولما تلغي الربط بنشيلهم من متجرك لوحدنا.'],
            ),
            Text('🔒 مش بنغيّر حاجة في متجرك، غير إننا نلغي الأوردر اللي الزبون نفسه رفضه، ونكتب ملاحظة على الأوردر اللي اتأكد. المفتاح بيتحفظ متشفّر، وتقدر تمسحه من WooCommerce في أي وقت. ولازم موقعك يكون https.',
                style: TextStyle(color: s.muted, fontSize: 13, height: 1.5)),
          ],
        ),
        ...pfInfoMore(context, 'woocommerce'),   // the messages, the shipping companies, «طلبي فين؟»
        pfCompare(
          context,
          name: 'WooCommerce',
          color: wooColor,
          sub: 'بصراحة: WooCommerce بتدّينا تقريبًا كل اللي محتاجينه، وشوية حاجات بتعتمد على الإضافات اللي على موقعك.',
          rows: const [
            ('📦', 'المنتجات والأسعار والخصومات', true, '', '', ''),
            ('🎨', 'المقاسات والألوان والكمية بالظبط', true, '', '', ''),
            ('🔄', 'التحديث لوحده', true, 'فوري مع كل تغيير في منتج أو طلب', '', ''),
            ('🚚', 'أسعار الشحن لكل منطقة', true, 'من «مناطق الشحن» في WooCommerce', 'من سياسات المتجر', ''),
            ('📍', '«طلبي فين؟» وحالة الأوردر', true, '', '', 'tracking'),
            ('📲', 'تأكيد الطلبات على واتساب', true, '2 بيلغي الأوردر في WooCommerce، و1 بيكتب ملاحظة عليه', '', ''),
            ('📅', 'رسالة يوم التوصيل', true, 'على الحالة اللي بتختارها (إضافة شركة الشحن)', 'لو شركة الشحن بتحدّث Shopify', 'delivery'),
            ('🏷️', 'اسم شركة الشحن ورقم ولينك التتبع', false, 'WooCommerce نفسها مافيهاش رقم تتبع؛ بندوّر على الشحنة عند بوسطة وShipBlu', '', 'tracking'),
            ('🛒', 'الطلب من جوه الشات', false, 'المساعد بيبعت لينك المنتج والزبون يطلب من متجرك', '', 'chatorders'),
            ('🧺', 'استرجاع السلة المتروكة', false, 'مش متاحة مع WooCommerce دلوقتي', '', 'carts'),
            ('🧾', 'الفاتورة للزبون بعد ما يأكد', true, '', '', ''),
            ('📦', 'رسالة «اتشحن» برقم التتبع', true, 'لما تربط شركة الشحن', 'لما الأوردر يتعمله Fulfilled', ''),
            ('✏️', 'تعديل المنتجات من Sellybot', false, 'بتعدّل من لوحة WooCommerce', '', ''),
          ],
          why: '💡 ليه فيه حاجات ناقصة؟ WooCommerce بتشتغل على موقعك إنت، والحاجات زي رقم التتبع وحالة «خرج للتوصيل» بتيجي من إضافات شركات الشحن، فبتختلف من متجر للتاني. عشان كده بنكمّل الناقص من شركات الشحن نفسها في «🚚 الشحن»، وبتختار حالة «خرج للتوصيل» بإيدك.',
        ),
        if (on) const SyncedParts(type: 'woo', title: '🟣 الداتا اللي اتسحبت من WooCommerce'),
      ]),
    ];
  }
}

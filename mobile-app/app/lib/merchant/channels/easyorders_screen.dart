// /m/easyorders, the web's data-panel="easyorders" (renderEo, api/easyorders.ashx in EasyOrders.cs), in tabs (?tab=products|info|chat|orders|ship;
// the user, 2026-12-03: everything about the store's EasyOrders on its own page):
//   - «🔗 الربط»: not linked: «⚡ ربط بضغطة»: installUrl opens in the browser, then "me" is asked for every 5 s (6 minutes at most, while
//     the app is in front) until the key has arrived and the products are in; or «🔑 ربط بـ API Key» (connect {key, url}). Linked: the
//     state, the webhook link with «انسخ» (when EasyOrders hasn't sent an order yet), the store's link with «🔄 حدّث دلوقتي» (sync {url}),
//     «افتح المتجر ↗», «إلغاء الربط» (disconnect, red). The linking only (the user, 2026-12-03), with «ℹ️ الربط بيعمل إيه؟ ←»
//   - «📦 المنتجات»: the store's products with what each sold, read-only, a tap = the details (EasyOrdersProducts, easyorders_products.dart)
//   - «ℹ️ معلومات» (the last tab): what the link does + which wins (pfRule), the key and the webhook, the messages / shipping
//     companies / «طلبي فين؟» (pfInfoMore), what EasyOrders gives compared with Shopify, «✍️ اكتب معلومات الشحن» (a ready text in
//     «علّم مساعدك»), and the data pulled from it; the cards are accordions (PfInfo, PfAcc), the link's lines with their state (PfFlow)
//   - «💬 الشات في متجرك»: the embed line, EasyOrders' steps and the domains (ChatKit)
//   - «📲 الطلبات والواتساب»: «تتبع الأوردرات في الشات» (orders {enabled}), «📲 تأكيد الطلبات على واتساب» (confirm {enabled, scope},
//     follow), «🚚 رسالة يوم التوصيل» (delivery {enabled})
//   - «🚚 شركات الشحن» (me.shipOutCan): the parcels of these orders (ShipOutPart, once linked)
// The state is "me" (me.easyorders): every action ends with Me.I.reload().
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../ui/kit.dart';
import 'chat_kit.dart';
import 'common.dart';
import 'confirm_parts.dart';
import 'easyorders_products.dart';
import 'data_screen.dart' show SyncedParts;
import 'pf_info.dart';
import 'ship_out.dart';
import 'shopify_screen.dart' show shipTab;

class MEasyOrdersScreen extends StatefulWidget {
  final String? tab;
  const MEasyOrdersScreen({super.key, this.tab});
  @override
  State<MEasyOrdersScreen> createState() => _MEasyOrdersScreenState();
}

class _MEasyOrdersScreenState extends State<MEasyOrdersScreen> {
  final key = TextEditingController(), urlIn = TextEditingController(), urlOn = TextEditingController();
  bool byKey = false, hookOpen = false;
  String msg = '';
  bool msgOk = false;
  int tries = 0;
  late final Poll poll = Poll(const Duration(seconds: 5), _tick);

  Json get eo => Me.I.value.m('easyorders');

  @override
  void initState() {
    super.initState();
    urlOn.text = eo.s('url').replaceFirst(RegExp(r'^https://'), '');
    _refresh();
  }

  @override
  void dispose() {
    poll.dispose();
    key.dispose();
    urlIn.dispose();
    urlOn.dispose();
    super.dispose();
  }

  Future<void> _refresh() async {
    try {
      await Me.I.reload();
      if (mounted) urlOn.text = eo.s('url').replaceFirst(RegExp(r'^https://'), '');
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  /// after «اربط بـ EasyOrders»: the owner approves in the browser, and the key comes to the server by itself
  Future<bool> _tick() async {
    if (!mounted || ++tries > 72) return false;
    final was = eo.b('connected');
    try {
      await Me.I.reload();
    } catch (_) {
      return true;
    }
    if (!mounted) return false;
    final now = eo;
    if (now.b('connected') && !was) toast(context, 'اتربط متجرك على EasyOrders 🎉');
    if (now.b('connected') && !now.s('status').startsWith('⏳')) {
      urlOn.text = now.s('url').replaceFirst(RegExp(r'^https://'), '');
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
      final r = asJson(await Api.I.post('easyorders.ashx', body, q: {'action': action}));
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
        builder: (context, me, _) => !Me.I.can('easyorders')
            ? SbPage(title: 'EasyOrders', body: Items([const EmptyState('باقتك مافيهاش ربط EasyOrders.', icon: '🟢')]))
            : PfPage(
                title: 'EasyOrders',
                tab: widget.tab,
                onRefresh: _refresh,
                actions: [IconButton(tooltip: 'حدّث', icon: const Icon(Icons.refresh_rounded), onPressed: _refresh)],
                tabs: [
                  ('link', 'الربط${eo.b('connected') ? ' ✓' : ''}', _link),
                  ('products', 'المنتجات', (c) => const [   // the web's data-pfp="products" (EoProducts.cs; the user, 2026-12-13)
                        PfLead('📦 منتجاتك على EasyOrders: كل منتج وكام أوردر اتعمل عليه وكام قطعة اتباعت منه، والمخزون اللي فاضل. ودوس على أي منتج تشوف أنواعه وسعر وكمية كل نوع.'),
                        EasyOrdersProducts(),
                      ]),
                  ('chat', 'الشات${chatOn('easyorders') ? ' ✓' : ''}', (c) => const [
                        PfLead('💬 فقاعة شات على متجرك: الزبون يسأل وهو بيتفرج على المنتجات، والمساعد يرد عليه في ثانية. خطوتين: انسخ الكود وحطه في EasyOrders، ولينك متجرك بيتضاف للدومينات لوحده.'),
                        ChatKit(plat: 'easyorders'),
                      ]),
                  ('orders', 'الطلبات', _orders),
                  if (Me.I.can('stats')) ('stats', 'التحليلات', (c) => [StatsLink(src: 'eo', name: 'EasyOrders', linked: eo.b('connected'))]),
                  if (shipTab()) ('ship', 'الشحن', _ship),
                  ('info', 'معلومات', _info),   // the last tab (the user, 2026-12-03)
                ],
              ),
      );

  List<Widget> _orders(BuildContext context) => [
        const PfLead('📲 اللي المساعد بيعمله في أوردرات EasyOrders: يرد على «طلبي فين؟»، وكل طلب جديد يتأكد مع الزبون على واتساب وحالته تتغيّر في EasyOrders لوحدها، ورسالة يوم التوصيل.'),
        if (!eo.b('connected')) const PfNeed('الحاجات دي بتشتغل على أوردرات متجرك، فمحتاجة ربط EasyOrders (بضغطة واحدة).') else ..._parts(context),
        if (msg.isNotEmpty) Msg(msg, ok: msgOk),
      ];

  List<Widget> _ship(BuildContext context) => [
        const PfLead('🚚 تابع شحنات أوردرات EasyOrders مع شركة الشحن، وسبب أي أوردر مااتسلّمش يوصلك على واتساب.'),
        if (!eo.b('connected')) const PfNeed('بعد الربط، شحنات أوردرات EasyOrders بتظهر هنا مع شركة الشحن.') else const ShipOutPart(src: 'eo'),
      ];

  List<Widget> _link(BuildContext context) {
    final on = eo.b('connected');
    final blocked = bothBlocked(context, 'easyorders');   // one store system per plan
    return [
      ?shopNote(context),
      Panel(
        icon: '🟢',
        title: 'اربط متجرك على EasyOrders',
        children: [
          const PfMore(),
          if (blocked.isNotEmpty)
            ...blocked
          else if (!on)
            ..._off(context)
          else
            ..._on(context),
          if (msg.isNotEmpty) Msg(msg, ok: msgOk),
        ],
      ),
    ];
  }

  /// «ℹ️ معلومات»: what the link does (with the web's diagram, PfFlow), what it needs, the messages / shipping / tracking, what
  /// EasyOrders gives next to Shopify, the data pulled; every card an accordion, the first open (the web, 2026-12-03)
  List<Widget> _info(BuildContext context) {
    final s = Sb.of(context);
    final on = eo.b('connected'), bad = on && eo.s('status').startsWith('⚠️');
    final uses = [if (eo.b('orders')) 'التتبع', if (eo.m('confirm').b('on')) 'التأكيد'];
    final hookAt = eo.s('hookAt');
    return [
      PfInfo([
        pfBenefits('easyorders'),
        PfAcc(
          key: const ValueKey('pf-what'),
          icon: '🔗',
          title: 'الربط بيعمل إيه؟',
          sub: 'إزاي متجرك على EasyOrders بيتكلم مع المساعد، وبعد الربط كل خط بيقولك شغال ولا لأ.',
          children: [
            const Text('المساعد يقرا منتجاتك وأسعارها واختياراتها (المقاس، اللون…) والمخزون من متجرك على EasyOrders على طول، ويتابع أوردرات زباينك، فيرد عليهم منها في الشات والواتساب. وعشان فقاعة الشات تظهر على متجرك، افتح تاب «💬 الشات».',
                style: TextStyle(fontSize: 13.5, height: 1.6)),
            PfFlow(
              store: ('🟢', 'متجرك على EasyOrders', 'المنتجات والأوردرات'),
              lanes: [
                ('🔑 API Key', 'بنقرا منتجاتك ونحدّث حالة الأوردر', !on ? '' : bad ? '⚠️ آخر تحديث فشل' : '✅ شغال', bad),
                ('📬 Webhook', 'EasyOrders بتبلّغنا بكل طلب جديد', !on ? '' : hookAt.isNotEmpty ? '✅ آخر طلب وصل ${ago(hookAt)}' : '⏳ لسه مستنيين أول طلب', false),
              ],
              cust: ('💬 الشات و 📲 واتساب', 'بيرد ويتابع ويأكد الطلب', !on ? '' : uses.isNotEmpty ? '✅ شغال: ${uses.join(' و')}' : '⏸️ التتبع والتأكيد مقفولين، شغّلهم من «📲 الطلبات»', false),
            ),
            Text(pfRule, style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
          ],
        ),
        PfAcc(
          key: const ValueKey('pf-needs'),
          icon: '🔑',
          title: 'الربط محتاج حاجتين: API Key و Webhook',
          sub: 'كل واحدة فيهم بتعمل إيه، ومن غير الـ Webhook إيه اللي مش هيشتغل.',
          children: [
            PfNeedBox(
              icon: '🔑',
              title: 'API Key',
              sub: '«المفتاح» اللي بيخلّينا نقرا من متجرك',
              tag: 'لازم',
              text: 'تصريح منك لـ Sellybot يدخل متجرك على EasyOrders. من غيره مفيش ربط.',
              gets: [
                '📦 المنتجات والأسعار والمقاسات والمخزون',
                if (Me.I.can('tracking')) '🚚 حالة الأوردر لما الزبون يسأل «طلبي فين؟»',
                '✅ تغيير حالة الأوردر لما الزبون يأكد أو يلغي',
              ],
              foot: const ['الصلاحيات: Read Products · Read Orders · Update Orders'],
            ),
            PfNeedBox(
              icon: '📬',
              title: 'Webhook',
              sub: '«جرس» بيرن عندنا مع كل طلب',
              tag: 'عشان تأكيد واتساب',
              must: false,
              text: 'لينك من عندنا بيتحط في EasyOrders. أول ما زبون يطلب، EasyOrders بتبلّغنا في نفس الثانية.',
              gets: const ['📲 رسالة التأكيد توصل للزبون على واتساب على طول', '🔄 المخزون يتحدث بعد كل طلب'],
              foot: [
                'نوعين: Orders · Order Status Update',
                'من غيره: المنتجات بتتحدث كل 6 ساعات${Me.I.can('tracking') ? '، وتتبع الأوردر شغال عادي' : ''}، بس مفيش تأكيد للطلبات على واتساب.',
              ],
            ),
            Note('⚡ مع «ربط بضغطة»، EasyOrders بتعمل الاتنين لوحدها. ومع «ربط بـ API Key» بتعملهم بإيدك في دقيقتين، والخطوات في تاب «🔗 الربط».', color: s.info),
            Text('🔒 بنقرا بس، ومش بنغيّر غير حالة الأوردر اللي الزبون نفسه أكده أو لغاه. المفتاح بيتحفظ متشفّر، وتقدر توقفه من EasyOrders في أي وقت.', style: TextStyle(color: s.muted, fontSize: 13, height: 1.5)),
          ],
        ),
        ...pfInfoMore(context, 'easyorders'),   // the messages, the shipping companies, «طلبي فين؟»
        _compare(context),
        if (on) const SyncedParts(type: 'easyorders', title: '🟢 الداتا اللي اتسحبت من EasyOrders'),
      ]),
    ];
  }

  List<Widget> _off(BuildContext context) {
    final s = Sb.of(context);
    return [
      Seg<bool>(values: const [false, true], selected: byKey, label: (v) => v ? '🔑 ربط بـ API Key' : '⚡ ربط بضغطة (الأسهل)', onPick: (v) => setState(() => byKey = v)),
      if (!byKey) ...[
        Text('دوس الزرار، وهتفتحلك صفحة من EasyOrders فيها الصلاحيات اللي محتاجينها (قراءة المنتجات، وقراءة وتعديل حالة الأوردرات). وافق، وارجع هنا هتلاقي الربط شغال. EasyOrders هتبعتلنا الطلبات الجديدة لوحدها.',
            style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.55)),
        FilledButton(
          onPressed: eo.s('installUrl').isEmpty
              ? null
              : () async {
                  await openUrl(context, eo.s('installUrl'));
                  tries = 0;
                  poll.stop();
                  poll.start(now: false);
                  if (mounted) _say('⏳ أول ما توافق في EasyOrders، الربط هيظهر هنا لوحده.', true);
                },
          child: const Text('اربط بـ EasyOrders'),
        ),
        Text('لو الصفحة دي ماشتغلتش معاك، استخدم «ربط بـ API Key».', style: TextStyle(color: s.muted, fontSize: 12.5)),
      ] else ...[
        Text('💡 لو «⚡ ربط بضغطة» اشتغل معاك، مش محتاج الطريقة دي ولا الـ Webhook. دي للي الربط بضغطة ماشتغلش معاه.', style: TextStyle(color: s.muted, fontSize: 12.5)),
        const Steps([
          ('افتح إعدادات EasyOrders', 'من لوحة متجرك على EasyOrders ادخل على Settings ← Public API.'),
          ('اعمل مفتاح جديد', 'دوس Create New API Key، وعلّم على Read Products وRead Orders وUpdate Orders، وخلّي Is Active شغال، ودوس Save.'),
          ('انسخ المفتاح وحطه هنا', 'المفتاح بيظهر مرة واحدة بس، فانسخه على طول.'),
          ('خلّي EasyOrders تبعتلنا الطلبات', 'بعد ما تربط، هيظهرلك لينك تحطه في Webhooks في نفس الصفحة.'),
        ]),
        Field(key, 'API Key', obscure: true, dir: TextDirection.ltr),
        Field(urlIn, 'لينك متجرك (اختياري)', hint: 'mystore.myeasyorders.com', keyboard: TextInputType.url, dir: TextDirection.ltr, helper: 'لينك المتجر عشان المساعد يبعت للزبون لينك المنتج اللي بيسأل عليه.'),
        BusyButton('🔐 احفظ واختبر الربط', expand: true, onPressed: () async {
          final k = key.text.trim();
          if (k.isEmpty) {
            _say('الصق الـ API Key الأول.');
            return;
          }
          _say('⏳ بنختبر الربط ونسحب منتجاتك…', true);
          final r = await _call('connect', {'key': k, 'url': urlIn.text.trim()});
          if (r == null || !mounted) return;
          key.clear();
          urlOn.text = eo.s('url').replaceFirst(RegExp(r'^https://'), '');
          _say('✅ الربط شغال! سحبنا ${fmt(r.i('products'))} منتج. فاضل خطوة الـ Webhook عشان الطلبات الجديدة توصلنا.', true);
          toast(this.context, 'اتربط متجرك على EasyOrders 🎉');
        }),
      ],
    ];
  }

  List<Widget> _on(BuildContext context) {
    final s = Sb.of(context);
    final st = eo.s('status');
    final bad = st.startsWith('⚠️');
    final manual = eo.s('mode') != 'app';
    final hookAt = eo.s('hookAt');
    return [
      Pill(bad ? '⚠️ مربوط، بس آخر تحديث فشل' : '✅ مربوط بـ EasyOrders', color: bad ? s.warn : s.ok),
      Text('${bad ? st.replaceFirst(RegExp(r'^⚠️\s*'), '') : st}${eo.s('syncedAt').isNotEmpty ? ' · آخر تحديث ${ago(eo.s('syncedAt'))}' : ''}', style: TextStyle(color: s.muted, fontSize: 13)),
      if (hookAt.isEmpty && (manual || hookOpen)) ...[
        Text(manual ? '📬 خطوة أخيرة: خلّي EasyOrders تبعتلنا الطلبات الجديدة' : '📬 اعمل الـ Webhook بإيدك', style: const TextStyle(fontWeight: FontWeight.w700)),
        Text('عشان تأكيد الطلبات على واتساب، ونحدّث المخزون بعد كل طلب. في EasyOrders ادخل على Settings ← Public API ← Webhooks ودوس Create Webhook: الصق اللينك ده في URL، واختار في Type «Orders»، ودوس Save. واعمل واحد كمان بنفس اللينك ونوعه «Order Status Update».',
            style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
        CopyBox(eo.s('hookUrl'), share: true),
      ],
      Text(
          hookAt.isNotEmpty
              ? '✅ EasyOrders بتبعتلنا الطلبات الجديدة · آخر واحد وصل ${ago(hookAt)}'
              : manual
                  ? '⏳ لسه ماوصلناش أي طلب من EasyOrders. بعد ما تعمل الـ Webhook، أول طلب جديد هيأكد إنه شغال.'
                  : '⏳ لسه ماوصلناش أي طلب من EasyOrders. المفروض EasyOrders تبعتهم لوحدها، وأول طلب جديد هيأكد ده.',
          style: TextStyle(color: s.muted, fontSize: 13, height: 1.5)),
      if (hookAt.isEmpty && !manual && !hookOpen)
        Align(alignment: AlignmentDirectional.centerStart, child: TextButton(onPressed: () => setState(() => hookOpen = true), child: const Text('لو الطلبات ماوصلتش، اعمله بإيدك ←'))),
      Field(urlOn, 'لينك متجرك (عشان لينكات المنتجات)', hint: 'mystore.myeasyorders.com', keyboard: TextInputType.url, dir: TextDirection.ltr),
      Wrap(spacing: 8, runSpacing: 8, children: [
        BusyButton('🔄 حدّث دلوقتي', onPressed: () async {
          final u = urlOn.text.trim();
          final body = <String, dynamic>{if (u != eo.s('url').replaceFirst(RegExp(r'^https://'), '')) 'url': u};
          _say('⏳ بنحدّث…', true);
          final r = await _call('sync', body);
          if (r != null && mounted) _say('✅ اتحدثت: ${fmt(r.i('products'))} منتج.', true);
        }),
        if (eo.s('url').isNotEmpty) OutlinedButton(onPressed: () => openUrl(context, eo.s('url')), child: const Text('افتح المتجر ↗')),
        BusyButton('إلغاء الربط', ghost: true, danger: true, onPressed: () async {
          if (!await confirm(context,
              title: 'تفصل EasyOrders؟',
              body: 'هنمسح داتا EasyOrders اللي اتسحبت، ونوقف تتبع الأوردرات وتأكيدها على واتساب. ملفاتك التانية مش هتتأثر، وتقدر تربط تاني في أي وقت.',
              ok: 'افصله',
              cancel: 'سيبه',
              danger: true)) {
            return;
          }
          final r = await _call('disconnect', {});
          if (r != null && mounted) {
            hookOpen = false;
            _say('اتلغى الربط.', true);
          }
        }),
      ]),
    ];
  }

  List<Widget> _parts(BuildContext context) {
    final oc = eo.m('confirm'), dn = eo.m('delivery');
    final hook = eo.s('hookAt').isNotEmpty;
    final ocWarn = <String>[
      if (oc.b('on') && !oc.b('whatsapp')) '⚠️ واتساب المتجر مش مربوط، فالرسايل مش هتتبعت. اربطه من صفحة الواتساب.',
      if (oc.b('on') && !hook) '⚠️ لسه ماوصلناش أي طلب من EasyOrders. اتأكد إن الـ Webhook معمول.',
    ];
    final dnWarn = <String>[
      if (dn.b('on') && !dn.b('whatsapp')) '⚠️ واتساب المتجر مش مربوط، فالرسايل مش هتتبعت. اربطه من صفحة الواتساب.',
      if (dn.b('on') && !hook) '⚠️ لسه ماوصلناش أي حاجة من EasyOrders. اتأكد إن الـ Webhook بتاع «Order Status Update» معمول.',
    ];
    return [
      if (Me.I.can('tracking'))
        CardBox(
          child: SwitchRow(
            title: 'تتبع الأوردرات في الشات',
            sub: 'الزبون يسأل عن أوردره ويعرف حالته بعد ما يأكد رقم الأوردر والموبايل اللي طلب بيه.',
            value: eo.b('orders'),
            onChanged: (v) async {
              final ok = await _call('orders', {'enabled': v});
              if (ok != null && mounted) toast(this.context, v ? 'تتبع الأوردرات اتفعّل ✅' : 'تتبع الأوردرات اتقفل');
            },
          ),
        ),
      OcPart(
        oc: oc,
        sub: 'أول ما زبون يطلب، يوصله من رقم متجرك رسالة فيها تفاصيل طلبه. يرد بـ 1 يأكد أو 2 يلغي، وحالة الأوردر بتتغيّر في EasyOrders لوحدها.',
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
          sub: 'لما حالة الأوردر في EasyOrders تبقى «In delivery»، يوصل للزبون من رقم متجرك إن طلبه خرج مع شركة الشحن، والمبلغ اللي يجهّزه، ويخلّي موبايله جنبه. بتقلّل الأوردرات اللي بترجع عشان الزبون مارَدّش على المندوب.',
          how: '• الرسالة بتتبعت لوحدها أول ما حالة الأوردر في EasyOrders تبقى «In delivery».\n'
              '• لو شركة الشحن مش بتغيّر الحالة دي لوحدها، غيّرها إنت من EasyOrders لما تسلّم الأوردر للمندوب، والرسالة هتروح للزبون على طول.\n'
              '• الرسايل بتتبعت من رقم واتساب متجرك، فلازم يكون مربوط من صفحة الواتساب.\n'
              '• جرّبها: اعمل أوردر تجربة برقمك إنت وغيّر حالته لـ «In delivery»، هتوصلك الرسالة وتظهر في اللستة تحت الزرار.',
          warns: dnWarn,
          onSave: (on) async {
            final ok = await _call('delivery', {'enabled': on});
            if (ok != null && mounted) toast(this.context, on ? 'رسالة يوم التوصيل اتفعّلت ✅' : 'رسالة يوم التوصيل اتقفلت');
          },
        ),
    ];
  }

  /// the web's #eoCmp (EO_CMP): [icon, feature, EasyOrders has it, its note, Shopify's note, the plan feature it needs]
  Widget _compare(BuildContext context) => pfCompare(
        context,
        name: 'EasyOrders',
        color: Sb.of(context).brand,
        sub: 'بصراحة: EasyOrders بتدّينا بيانات أقل من Shopify، فشوية حاجات مش هتبقى متاحة. اعرفهم من الأول.',
        rows: const [
          ('📦', 'المنتجات والأسعار والخصومات', true, '', '', ''),
          ('🎨', 'المقاسات والألوان والمخزون', true, '', '', ''),
          ('🔄', 'التحديث لوحده', true, 'بعد كل طلب، وكل 6 ساعات', '', ''),
          ('🚚', '«طلبي فين؟» وحالة الأوردر', true, '', '', 'tracking'),
          ('📲', 'تأكيد الطلبات على واتساب', true, 'والحالة بتتغيّر في EasyOrders لوحدها', '', ''),
          ('🏷️', 'اسم شركة الشحن ورقم ولينك التتبع', false, 'المساعد بيقول الحالة بس، زي «خرج مع شركة الشحن»', '', 'tracking'),
          ('📅', 'ميعاد التوصيل المتوقع', false, 'اكتب مدة التوصيل في معلومات الشحن', 'لو شركة الشحن بتدّيه', ''),
          ('📜', 'سياسة الشحن والاسترجاع', false, 'اكتبها في معلومات الشحن', 'بتتسحب من متجرك', ''),
          ('🛒', 'الطلب من جوه الشات', false, 'المساعد بيبعت لينك المنتج والزبون يطلب من متجرك', '', 'chatorders'),
          ('🧾', 'الفاتورة للزبون بعد ما يأكد', true, '', '', ''),
          ('📦', 'رسالة «اتشحن» برقم التتبع', true, 'لما تربط شركة الشحن', 'لما الأوردر يتعمله Fulfilled', ''),
          ('✏️', 'تعديل المنتجات من Sellybot', false, 'بتعدّل من لوحة EasyOrders، وهنا بتتفرج', '', ''),
          ('🧺', 'استرجاع السلة المتروكة', false, 'EasyOrders مابتدّيناش السلات', '', 'carts'),
        ],
        why: '💡 ليه EasyOrders أقل؟ الفرق مش من عندنا. EasyOrders بتدّي البرامج اللي بتتربط بيها، زي Sellybot، بيانات أقل من Shopify: مفيهاش اسم شركة الشحن، ولا رقم التتبع، ولا ميعاد التوصيل، ولا سياسات المتجر، ومفيهاش طريقة نعمل بيها أوردر جديد من الشات، ولا السلات المتروكة. ولو EasyOrders ضافت أي حاجة منهم، هنضيفها عندك على طول.',
        more: [
          const Text('✍️ كمّل الناقص في دقيقة: اكتب أسعار الشحن لكل محافظة، ومدة التوصيل، وشركة الشحن، وسياسة الاسترجاع، والمساعد هيرد بيهم على طول. جهزنالك قالب تملاه.', style: TextStyle(fontSize: 13.5, height: 1.55)),
          Align(alignment: AlignmentDirectional.centerStart, child: OutlinedButton(onPressed: () => goTo(context, '/m/data/0?tpl=ship'), child: const Text('✍️ اكتب معلومات الشحن'))),
        ],
      );
}

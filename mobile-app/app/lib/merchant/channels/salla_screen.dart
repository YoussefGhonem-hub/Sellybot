// /m/salla, the web's data-panel="salla" (renderSalla, api/salla.ashx in Salla.cs and SallaConfirm.cs, 2026-12-19), in tabs (?tab=products|chat|orders|stats|ship|info).
// Drawn only when me.salla is there: until Salla opens to merchants, that is a store the admin already linked.
//   - «الربط»: not linked: the steps and the link code the owner writes in the app's settings in Salla (action=code); "status" is then
//     asked for every 5 s (6 minutes at most) until it's linked. Linked: the state, sync, open the store, unlink, the pulled data
//   - «الشات»: the bubble shows on the store by itself, only the switch (SiteBubbleCard)
//   - «الطلبات»: «تأكيد الطلبات على واتساب» (confirm&on=&scope=) the order's link after «1» and «طلبك اتشحن»
//     (orderExtras.invoice / ship), and the abandoned cart (SallaCartPart, growth.ashx)
import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../ui/kit.dart';
import 'chat_kit.dart';
import 'common.dart';
import 'confirm_parts.dart';
import 'data_screen.dart' show SyncedParts;
import 'easyorders_products.dart';
import 'growth_screen.dart' show SallaCartPart;
import 'pf_info.dart';
import 'shopify_screen.dart' show shipTab;
import 'site_bubble.dart';

class MSallaScreen extends StatefulWidget {
  final String? tab;
  const MSallaScreen({super.key, this.tab});
  @override
  State<MSallaScreen> createState() => _MSallaScreenState();
}

class _MSallaScreenState extends State<MSallaScreen> {
  String code = '', msg = '';
  bool msgOk = false;
  int tries = 0;
  late final Poll poll = Poll(const Duration(seconds: 5), _tick);

  Json get sa => Me.I.value.m('salla');

  @override
  void initState() {
    super.initState();
    _refresh();
  }

  @override
  void dispose() {
    poll.dispose();
    super.dispose();
  }

  Future<void> _refresh() async {
    try {
      await Me.I.reload();
      if (mounted && sa.s('status').startsWith('⏳')) _watch();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  void _watch() {
    tries = 0;
    poll.stop();
    poll.start(now: false);
  }

  Future<bool> _tick() async {
    if (!mounted || ++tries > 72) return false;
    final was = sa.b('connected');
    try {
      await Me.I.reload();
    } catch (_) {
      return true;
    }
    if (!mounted) return false;
    if (sa.b('connected') && !was) toast(context, 'اتربط متجرك على سلة ✅');
    return !sa.b('connected') || sa.s('status').startsWith('⏳');
  }

  void _say(String t, [bool ok = false]) => setState(() {
        msg = t;
        msgOk = ok;
      });

  Future<Json?> _call(String action, [Map<String, dynamic> q = const {}]) async {
    _say('');
    try {
      final r = asJson(await Api.I.post('salla.ashx', {}, q: {'action': action, ...q}));
      if (action != 'code') await Me.I.reload();
      return r;
    } catch (e) {
      if (mounted) _say(errText(e));
      return null;
    }
  }

  @override
  Widget build(BuildContext context) => ValueListenableBuilder<Json>(
        valueListenable: Me.I,
        builder: (context, me, _) => me['salla'] == null
            ? SbPage(title: 'سلة', body: Items([const EmptyState('ربط سلة مش متاح على حسابك دلوقتي.', icon: '🛒')]))
            : PfPage(
                title: 'سلة',
                tab: widget.tab,
                onRefresh: _refresh,
                actions: [IconButton(tooltip: 'حدّث', icon: const Icon(Icons.refresh_rounded), onPressed: _refresh)],
                tabs: [
                  ('link', 'الربط${sa.b('connected') ? ' ✓' : ''}', _link),
                  ('products', 'المنتجات', (c) => const [EasyOrdersProducts(plat: 'salla')]),
                  ('chat', 'الشات${sa.b('connected') && me.m('siteBubble').b('on') ? ' ✓' : ''}', _chat),
                  ('orders', 'الطلبات', _orders),
                  if (Me.I.can('stats')) ('stats', 'التحليلات', (c) => [StatsLink(src: 'salla', name: 'سلة', linked: sa.b('connected'))]),
                  if (shipTab()) ('ship', 'الشحن', (c) => pfShipApp('salla')),
                  ('info', 'معلومات', (c) => [PfInfo(pfInfoApp(c, 'salla'))]),
                ],
              ),
      );

  List<Widget> _link(BuildContext context) => [
        ?shopNote(context),
        Panel(title: 'اربط متجرك على سلة', children: [
          ...(sa.b('connected') ? _on(context) : _off(context)),
          if (msg.isNotEmpty) Msg(msg, ok: msgOk),
        ]),
        if (sa.b('connected')) const SyncedParts(type: 'salla', title: 'الداتا اللي اتسحبت من سلة'),
      ];

  List<Widget> _off(BuildContext context) {
    final blocked = sa.s('blocked');
    if (blocked.isNotEmpty) return [Note(blocked, color: Sb.of(context).warn)];
    return [
      if (sa.b('pay')) const Note('الاشتراك في الباقة بيتم من سلة وانت بتركّب التطبيق. بعد ما تربط بالكود، باقتك بتتفعّل هنا لوحدها.'),
      const Steps([
        ('ركّب تطبيق Sellybot على متجرك', 'من لوحة تحكم سلة، افتح متجر التطبيقات ودوّر على Sellybot وركّبه.'),
        ('انسخ كود الربط', 'الكود بتاع متجرك إنت، بيشتغل مرة واحدة ولمدة يومين. ماتدّيهوش لحد.'),
        ('الصقه في إعدادات التطبيق على سلة', 'افتح التطبيق من «تطبيقاتي»، والصق الكود في خانة «كود الربط»، واحفظ. الربط هيظهر هنا لوحده.'),
      ]),
      if (code.isNotEmpty) SelectableText(code, textDirection: TextDirection.ltr, textAlign: TextAlign.center, style: const TextStyle(fontSize: 20, fontWeight: FontWeight.w700, letterSpacing: 1)),
      BusyButton(code.isEmpty ? 'هات كود الربط' : 'انسخ الكود', expand: true, onPressed: () async {
        if (code.isEmpty) {
          final r = await _call('code');
          if (r == null || !mounted) return;
          setState(() => code = r.s('code'));
        }
        await Clipboard.setData(ClipboardData(text: code));
        if (mounted) toast(this.context, 'الكود اتنسخ ✅');
        _watch();
      }),
    ];
  }

  List<Widget> _on(BuildContext context) {
    final s = Sb.of(context);
    final st = sa.s('status'), bad = st.startsWith('⚠️'), busy = st.startsWith('⏳');
    final info = [
      st.replaceFirst(RegExp(r'^(⚠️|⏳)\s*'), ''),
      if (sa.s('syncedAt').isNotEmpty) 'آخر تحديث ${ago(sa.s('syncedAt'))}',
      sa.s('url').replaceFirst(RegExp(r'^https?://'), ''),
    ].where((x) => x.isNotEmpty).join(' · ');
    return [
      Align(
        alignment: AlignmentDirectional.centerStart,
        child: Pill(bad ? 'مربوط، بس فيه مشكلة' : busy ? 'بنسحب منتجاتك…' : 'مربوط بسلة', color: bad ? s.warn : busy ? s.info : s.ok),
      ),
      if (info.isNotEmpty) Text(info, style: TextStyle(color: s.muted, fontSize: 13, height: 1.5)),
      Wrap(spacing: 8, runSpacing: 8, children: [
        BusyButton('حدّث دلوقتي', onPressed: () async {
          final r = await _call('sync');
          if (r != null && mounted && !r.s('status').startsWith('⚠️')) _say('اتحدثت ✅', true);
        }),
        if (sa.s('url').startsWith('https:')) OutlinedButton(onPressed: () => openUrl(context, sa.s('url')), child: const Text('افتح المتجر ↗')),
        BusyButton('إلغاء الربط', ghost: true, danger: true, onPressed: () async {
          if (!await confirm(context,
              title: 'تفصل سلة؟',
              body: 'هنمسح المنتجات اللي اتسحبت من سلة، والفقاعة هتختفي من متجرك، ونوقف رسايل الطلبات والسلة المتروكة على واتساب. ملفاتك التانية مش هتتأثر.',
              ok: 'افصله',
              cancel: 'سيبه',
              danger: true)) {
            return;
          }
          final r = await _call('unlink');
          if (r != null && mounted) {
            code = '';
            toast(this.context, 'اتلغى الربط');
          }
        }),
      ]),
    ];
  }

  List<Widget> _chat(BuildContext context) => [
        if (!sa.b('connected'))
          const PfNeed('أول ما تربط، فقاعة الشات بتظهر على متجرك من غير أي كود.')
        else ...[
          const SiteBubbleCard(code: false),
          OutlinedButton(onPressed: () => goTo(context, '/m/chat-look'), child: const Text('غيّر شكل الفقاعة ولونها')),
        ],
      ];

  // when Salla's last message came, and what became of the last order in them (Salla.Heard)
  String _heard() {
    final h = sa.m('heard'), at = h.s('at'), no = h.s('refusedAt');
    return (at.isEmpty ? 'لسه ما وصلتناش رسايل من سلة.' : 'آخر رسالة وصلتنا من سلة: ${ago(at)}.') +
        (h.s('order').isEmpty ? ' ولسه ما وصلش أي طلب.' : ' آخر طلب (${ago(h.s('orderAt'))}) ${h.s('order')}.') +
        (no.isNotEmpty && no.compareTo(at) > 0 ? ' وصلت رسالة ${ago(no)} ورفضناها: كود الحماية (Webhook Secret) مش مطابق.' : '');
  }

  List<Widget> _orders(BuildContext context) {
    if (!sa.b('connected')) return const [PfNeed('الحاجات دي بتشتغل على طلبات متجرك، فمحتاجة ربط سلة.')];
    final oc = sa.m('confirm');
    return [
      PfLead(sa.b('orders')
          ? 'تتبع الطلبات في الشات شغال لوحده: الزبون يسأل «طلبي فين؟» ويعرف حالته بعد ما يأكد رقم الطلب والموبايل أو الإيميل.'
          : 'تتبع الطلبات في الشات مش في باقتك الحالية.'),
      PfLead(_heard()),
      OcPart(
        oc: oc,
        sub: 'أول ما زبون يطلب، يوصله من رقم متجرك رسالة فيها تفاصيل طلبه. يرد بـ 1 يأكد (وبنكتب ملاحظة على الطلب) أو 2 يلغي، والطلب بيتلغي في سلة لوحده.',
        warns: [if (oc.b('on') && !oc.b('whatsapp')) 'واتساب المتجر مش مربوط، فالرسايل مش هتتبعت. اربطه من صفحة الواتساب.'],
        onSave: (on, scope) async {
          final was = oc.b('on');
          final ok = await _call('confirm', {'on': on ? '1' : '0', 'scope': scope});
          if (ok != null && mounted) toast(this.context, on == was ? 'اتحفظ ✓' : on ? 'تأكيد الطلبات على واتساب اتفعّل ✅' : 'تأكيد الطلبات اتقفل');
        },
      ),
      const ExtPart(salla: true),
      if (Me.I.can('carts')) const SallaCartPart(),
      if (msg.isNotEmpty) Msg(msg, ok: msgOk),
    ];
  }
}

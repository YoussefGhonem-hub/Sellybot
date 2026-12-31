// /m/zid, the web's data-panel="zid" (renderZid, api/zid.ashx in Zid.cs, 2026-12-19): linking opens Zid's own page in the browser
// (api/zid-install.ashx: the owner signs in to Sellybot there once); here its state, «حدّث دلوقتي», the chat bubble's switch and unlinking.
// In tabs like سلة's (?tab=products|chat|orders|stats|ship|info, 2026-12-20). me.zid.open = false: Zid hasn't approved the app yet, so «قريب».
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../ui/kit.dart';
import 'chat_kit.dart';
import 'common.dart';
import 'confirm_parts.dart';
import 'data_screen.dart';
import 'easyorders_products.dart';
import 'growth_screen.dart' show SallaCartPart;
import 'pf_info.dart';
import 'shopify_screen.dart' show shipTab;
import 'site_bubble.dart';

class MZidScreen extends StatefulWidget {
  final String? tab;
  const MZidScreen({super.key, this.tab});
  @override
  State<MZidScreen> createState() => _MZidScreenState();
}

class _MZidScreenState extends State<MZidScreen> {
  Future<void> _reload() async {
    try {
      await Me.I.reload();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  Future<void> _call(String action, String done) async {
    try {
      await Api.I.post('zid.ashx', {}, q: {'action': action});
      await Me.I.reload();
      if (mounted) toast(context, done);
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  // the confirmation, «طلبك اتشحن» and the abandoned cart, the same parts as Salla's page
  List<Widget> _orders(Json z) {
    final oc = z.m('confirm');
    return [
      OcPart(
        oc: oc,
        sub: 'أول ما زبون يطلب، يوصله من رقم متجرك رسالة فيها تفاصيل طلبه. يرد بـ 1 يأكد (وبنكتب ملاحظة على الطلب) أو 2 يلغي، والطلب بيتلغي في Zid لوحده.',
        warns: [if (oc.b('on') && !oc.b('whatsapp')) 'واتساب المتجر مش مربوط، فالرسايل مش هتتبعت. اربطه من صفحة الواتساب.'],
        onSave: (on, scope) async {
          try {
            await Api.I.post('zid.ashx', {}, q: {'action': 'confirm', 'on': on ? '1' : '0', 'scope': scope});
            await Me.I.reload();
            if (mounted) toast(context, on == oc.b('on') ? 'اتحفظ ✓' : on ? 'تأكيد الطلبات على واتساب اتفعّل ✅' : 'تأكيد الطلبات اتقفل');
          } catch (e) {
            if (mounted) toast(context, errText(e), error: true);
          }
        },
      ),
      const ExtPart(salla: true, sys: 'Zid'),
      if (Me.I.can('carts')) const SallaCartPart(zid: true),
    ];
  }

  Future<void> _unlink() async {
    final ok = await confirm(context,
        title: 'تفصل متجر Zid؟', body: 'هنمسح منتجات Zid من داتا المساعد، والفقاعة هتختفي من متجرك، ونوقف رسايل الطلبات والسلة المتروكة على واتساب. متجرك على Zid مش هيتغير فيه حاجة، وتقدر تربطه تاني.', ok: 'افصله', danger: true);
    if (ok) await _call('unlink', 'المتجر اتفصل ✅');
  }

  Widget _text(String t) => Text(t, style: TextStyle(color: Sb.of(context).muted, fontSize: 13.5, height: 1.6));

  List<Widget> _link(Json z) {
    final s = Sb.of(context);
    final on = z.b('connected'), st = z.s('status');
    final busy = st.startsWith('⏳'), bad = st.startsWith('⚠');
    return [
      if (on)
        Panel(title: 'متجرك مربوط', sub: z.s('url').replaceFirst(RegExp(r'^https?://'), ''), children: [
          Align(
            alignment: AlignmentDirectional.centerStart,
            child: Pill(bad ? '⚠️ فيه مشكلة' : busy ? '⏳ بنسحب منتجاتك…' : '✅ مربوط · $st', color: bad || busy ? s.warn : s.ok),
          ),
          if (bad) _text(st.replaceFirst(RegExp(r'^⚠\uFE0F?\s*'), '')),
          if (bad) BusyButton('اربط تاني', onPressed: () => openUrl(context, '${siteBase}api/zid-install.ashx?again=1')),
          BusyButton('🔄 حدّث دلوقتي', onPressed: () => _call('sync', 'المنتجات اتحدّثت ✅')),
          OutlinedButton(onPressed: _unlink, child: const Text('افصل المتجر')),
        ])
      else if (z.b('open'))
        Panel(title: 'اربط متجرك على Zid', sub: 'هتتفتح صفحة Zid في المتصفح، وافق على الصلاحيات، وهنسحب منتجاتك لوحدنا.', children: [
          BusyButton('اربط متجرك على Zid', expand: true, onPressed: () => openUrl(context, '${siteBase}api/zid-install.ashx?mine=1')),
          _text('بعد ما توافق ارجع هنا واسحب الصفحة لتحت عشان تشوف الربط.'),
        ])
      else
        Panel(
            title: 'الربط مع Zid هيتفتح قريب',
            sub: 'مستنيين Zid يوافق على التطبيق. لحد ما يفتح، تقدر تحط الشات على متجرك بكود من «موقع تاني»، وتضيف منتجاتك من «علّم مساعدك».',
            children: [OutlinedButton(onPressed: () => goTo(context, '/m/install'), child: const Text('افتح «موقع تاني» ←'))]),
      if (on) const SyncedParts(type: 'zid', title: 'الداتا اللي اتسحبت من Zid'),
    ];
  }

  @override
  Widget build(BuildContext context) => ValueListenableBuilder<Json>(
        valueListenable: Me.I,
        builder: (context, me, _) {
          final z = me.m('zid');
          final on = z.b('connected');
          return PfPage(
            title: 'Zid',
            tab: widget.tab,
            onRefresh: _reload,
            actions: [IconButton(tooltip: 'حدّث', icon: const Icon(Icons.refresh_rounded), onPressed: _reload)],
            tabs: [
              ('link', 'الربط${on ? ' ✓' : ''}', (_) => _link(z)),
              ('products', 'المنتجات', (_) => const [EasyOrdersProducts(plat: 'zid')]),
              (
                'chat',
                'الشات${on && me.m('siteBubble').b('on') ? ' ✓' : ''}',
                (c) => on
                    ? [const SiteBubbleCard(), OutlinedButton(onPressed: () => goTo(c, '/m/chat-look'), child: const Text('غيّر شكل الفقاعة ولونها'))]
                    : const [PfNeed('أول ما تربط، فقاعة الشات بتظهر على متجرك من غير أي كود.')]
              ),
              ('orders', 'الطلبات', (_) => on ? _orders(z) : const [PfNeed('الحاجات دي بتشتغل على طلبات متجرك، فمحتاجة ربط Zid.')]),
              if (Me.I.can('stats')) ('stats', 'التحليلات', (c) => [StatsLink(src: 'zid', name: 'Zid', linked: on)]),
              if (shipTab()) ('ship', 'الشحن', (c) => pfShipApp('zid')),
              ('info', 'معلومات', (c) => [PfInfo(pfInfoApp(c, 'zid'))]),
            ],
          );
        },
      );
}

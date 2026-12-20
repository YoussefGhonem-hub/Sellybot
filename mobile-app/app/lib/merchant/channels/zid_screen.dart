// /m/zid, the web's data-panel="zid" (renderZid, api/zid.ashx in Zid.cs, 2026-12-19): linking opens Zid's own page in the browser
// (api/zid-install.ashx: the owner signs in to Sellybot there once); here its state, «حدّث دلوقتي», the chat bubble's switch and unlinking.
// me.zid.open = false: Zid hasn't approved the app yet, so «قريب».
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../ui/kit.dart';
import 'chat_kit.dart';
import 'common.dart';
import 'confirm_parts.dart';
import 'data_screen.dart';
import 'growth_screen.dart' show SallaCartPart;
import 'site_bubble.dart';

class MZidScreen extends StatefulWidget {
  const MZidScreen({super.key});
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

  @override
  Widget build(BuildContext context) => ValueListenableBuilder<Json>(
        valueListenable: Me.I,
        builder: (context, me, _) {
          final s = Sb.of(context);
          final z = me.m('zid');
          final on = z.b('connected'), st = z.s('status');
          final busy = st.startsWith('⏳'), bad = st.startsWith('⚠');
          Widget text(String t) => Text(t, style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.6));
          return SbPage(
            title: 'Zid',
            body: RefreshIndicator(
              onRefresh: _reload,
              child: Items([
                if (on)
                  Panel(title: 'متجرك مربوط', sub: z.s('url').replaceFirst(RegExp(r'^https?://'), ''), children: [
                    Align(
                      alignment: AlignmentDirectional.centerStart,
                      child: Pill(bad ? '⚠️ فيه مشكلة' : busy ? '⏳ بنسحب منتجاتك…' : '✅ مربوط · $st', color: bad || busy ? s.warn : s.ok),
                    ),
                    if (bad) text(st.replaceFirst(RegExp(r'^⚠\uFE0F?\s*'), '')),
                    if (bad) BusyButton('اربط تاني', onPressed: () => openUrl(context, '${siteBase}api/zid-install.ashx?again=1')),
                    BusyButton('🔄 حدّث دلوقتي', onPressed: () => _call('sync', 'المنتجات اتحدّثت ✅')),
                    OutlinedButton(onPressed: _unlink, child: const Text('افصل المتجر')),
                  ])
                else if (z.b('open'))
                  Panel(title: 'اربط متجرك على Zid', sub: 'هتتفتح صفحة Zid في المتصفح، وافق على الصلاحيات، وهنسحب منتجاتك لوحدنا.', children: [
                    BusyButton('اربط متجرك على Zid', expand: true, onPressed: () => openUrl(context, '${siteBase}api/zid-install.ashx')),
                    text('بعد ما توافق ارجع هنا واسحب الصفحة لتحت عشان تشوف الربط.'),
                  ])
                else
                  Panel(
                      title: 'الربط مع Zid هيتفتح قريب',
                      sub: 'مستنيين Zid يوافق على التطبيق. لحد ما يفتح، تقدر تحط الشات على متجرك بكود من «موقع تاني»، وتضيف منتجاتك من «علّم مساعدك».',
                      children: [OutlinedButton(onPressed: () => goTo(context, '/m/install'), child: const Text('افتح «موقع تاني» ←'))]),
                if (on) const SiteBubbleCard(),
                if (on) ..._orders(z),
                if (on) const SyncedParts(type: 'zid', title: 'الداتا اللي اتسحبت من Zid'),
                const Panel(title: 'الربط بيعمل إيه؟', children: [
                  PfWhy([
                    ('📦', 'يرد من منتجاتك', 'الأسعار والخيارات (زي المقاس واللون) والكميات المتاحة، ومعاها لينك المنتج.'),
                    ('🔄', 'بيتحدث لوحده', 'لما تغيّر سعر أو كمية أو تضيف منتج في Zid، التعديل بيوصل للمساعد من غير ما تعمل حاجة.'),
                    ('🧾', '«أوردري فين؟»', 'الزبون يبعت رقم أوردره وموبايله، والمساعد يقوله الحالة والتفاصيل.'),
                    ('💬', 'الشات على متجرك', 'الفقاعة بتظهر في متجرك لوحدها بعد الربط، من غير كود.'),
                    ('✅', 'تأكيد الطلبات على واتساب', 'الزبون يأكد طلبه أو يلغيه برد واحد، والتغيير بيتكتب في Zid.'),
                    ('📦', '«طلبك اتشحن» وتذكير السلة المتروكة', 'رسايل من رقم متجرك، وإنت اللي بتشغّلها وتقفلها.'),
                    ('👥', 'عملاء متجرك في «زبايني»', 'كل زبون وطلباته على Zid، القديمة والجديدة.'),
                  ]),
                ]),
              ]),
            ),
          );
        },
      );
}

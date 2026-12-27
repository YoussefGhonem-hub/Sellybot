// /m/install «🌐 موقع تاني» (was «ضيفه لمتجرك»; the user, 2026-12-03), the web's data-panel="install", in two tabs (?tab=link):
//   - «💬 الشات في موقعك»: the code, the steps for any site and the domains (ChatKit). Shopify / EasyOrders / WooCommerce have this in their own screen
//     («💬 الشات في متجرك»), so a line sends there; a plan without those screens picks them here («موقعك على إيه؟»)
//   - «🔗 لينك الشات»: the chat page with the store's name, for a store with no site (bio, WhatsApp, ads)
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../ui/kit.dart';
import 'chat_kit.dart';
import 'common.dart';
import 'site_bubble.dart';

class MInstallScreen extends StatefulWidget {
  final String? tab;
  const MInstallScreen({super.key, this.tab});
  @override
  State<MInstallScreen> createState() => _MInstallScreenState();
}

class _MInstallScreenState extends State<MInstallScreen> {
  String plat = 'site';

  Future<void> _refresh() async {
    try {
      await Me.I.reload();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) => ValueListenableBuilder<Json>(
        valueListenable: Me.I,
        builder: (context, _, _) => PfPage(
          title: '🌐 موقع تاني',
          tab: widget.tab,
          onRefresh: _refresh,
          tabs: [
            ('chat', 'الشات على موقعك${chatOn('site') ? ' ✓' : ''}', _chat),
            ('link', 'لينك الشات', _link),
          ],
        ),
      );

  List<Widget> _chat(BuildContext context) {
    final s = Sb.of(context);
    final own = storeSys.keys.where(Me.I.can).toList();
    final here = storeSys.keys.where((x) => !Me.I.can(x)).toList();
    if (plat != 'site' && Me.I.can(plat)) plat = 'site';   // that store has its own screen
    String name(String x) => storeSys[x] ?? x;
    return [
      const PfLead('متجرك على WordPress أو سلة أو Zid أو Wix أو أي موقع؟ حط فقاعة الشات عليه بكود واحد، والمساعد يرد على زوارك من داتا متجرك.'),
      if (own.isNotEmpty)
        CardBox(
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Text('متجرك على ${own.map(name).join(' أو ')}؟ الشات بتاعه في صفحته، جنب الربط:', style: const TextStyle(height: 1.5)),
            const SizedBox(height: 8),
            Wrap(spacing: 8, runSpacing: 8, children: [
              for (final x in own) OutlinedButton(onPressed: () => goTo(context, '/m/$x?tab=chat'), child: Text('${name(x)} ← 💬 الشات')),
            ]),
          ]),
        ),
      if (here.isNotEmpty) ...[
        Text(own.isEmpty ? 'موقعك على إيه؟ اختار، وهنوريك الخطوات بالظبط.' : 'أو موقعك على:', style: TextStyle(color: s.muted, fontSize: 13.5)),
        Seg<String>(
          values: ['site', ...here],
          selected: plat,
          label: (v) => v == 'site' ? '🌐 أي موقع تاني' : name(v),
          onPick: (v) => setState(() => plat = v),
        ),
      ],
      if (Me.I.value.m('siteBubble').s('name').isNotEmpty) const SiteBubbleCard(),
      ChatKit(key: ValueKey(plat), plat: plat),
    ];
  }

  List<Widget> _link(BuildContext context) {
    final s = Sb.of(context);
    return [
      const PfLead('معندكش موقع؟ لينك الشات صفحة شات كاملة باسم متجرك، من غير ما تركّب أي حاجة.'),
      Panel(title: '🔗 لينك الشات: من غير موقع خالص', sub: 'حطه في البايو وفي إعلاناتك وابعته على الواتساب.', children: [
        CopyBox(chatLink(), share: true),
        if (!Me.I.value.b('slugFixed'))   // «غيّر لينك الشات» lives in «المساعد» (SlugChange.cs)
          Align(
              alignment: AlignmentDirectional.centerStart,
              child: TextButton(onPressed: () => goTo(context, '/m/assistant?tab=link'), child: const Text('عايز آخر اللينك يبقى اسم متجرك؟ غيّره من «المساعد» ←'))),
        Align(alignment: AlignmentDirectional.centerStart, child: TextButton(onPressed: () => openUrl(context, chatLink()), child: const Text('افتحه ↗'))),
        const Steps([
          ('حطه في البايو', 'انستجرام وتيك توك وفيسبوك: الزبون يدوس ويسأل على طول.'),
          ('ابعته على الواتساب', 'في الرد السريع أو رسالة الترحيب في واتساب بيزنس.'),
          ('حطه في إعلاناتك', 'زرار «اسألنا» يفتح الشات، بدل ما الزبون يستنى رد.'),
        ]),
        Note('💡 عايز المساعد يرد على الواتساب نفسه؟ اربط رقمك من صفحة الواتساب، ويرد على زباينك هناك من غير لينك.',
            color: s.info, action: TextButton(onPressed: () => goTo(context, '/m/wa'), child: const Text('واتساب ←'))),
      ]),
    ];
  }
}

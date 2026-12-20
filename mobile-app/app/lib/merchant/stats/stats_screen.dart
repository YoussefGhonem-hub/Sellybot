// /m/stats: the web's stats.js on the phone, as a dashboard (StatsView, stats_view.dart), from the same api/stats.ashx.
//   /m/stats?src=shopify|eo|wc: the Shopify / EasyOrders / WooCommerce screens' «📊 التحليلات» (StatsLink): that source only, no source chips, its own title
//   /m/stats: every source with the source chips (old links; the menus don't have it since 2026-12-03)
//   GET ?export=1 → Excel to the share sheet (statsplus, the bar's 📥)
// The full parts (profit, tips, cities, hours, slow products, a chosen period, Excel) come when the plan has "statsplus"; the server
// leaves them out otherwise. On the phone (noSales) ns=1: what was paid to Sellybot is counted inside «مصاريف ثابتة», no price shown.
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../ui/kit.dart';
import 'stats_view.dart';

const _onlyNames = {'shopify': 'Shopify', 'eo': 'EasyOrders', 'wc': 'WooCommerce', 'zid': 'Zid', 'salla': 'سلة'};

class StatsScreen extends StatefulWidget {
  /// one source only (/m/stats?src=shopify|eo, from the Shopify / EasyOrders screens): no source chips, its own title
  final String only;
  /// that source's store isn't linked yet (&off=1 from StatsLink)
  final bool off;
  const StatsScreen({super.key, this.only = '', this.off = false});
  @override
  State<StatsScreen> createState() => _StatsScreenState();
}

class _StatsScreenState extends State<StatsScreen> {
  final view = GlobalKey<StatsViewState>();

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final plus = Me.I.can('statsplus');
    final name = _onlyNames[widget.only] ?? widget.only;
    return SbPage(
      title: widget.only.isEmpty ? '📊 تحليلات متجري' : '📊 تحليلات $name',
      actions: [
        if (plus) IconButton(tooltip: 'نزّل Excel', icon: const Icon(Icons.download_rounded), onPressed: () => view.currentState?.excel()),
      ],
      body: StatsView(
        key: view,
        own: true,
        src: widget.only,
        linked: widget.off ? () => false : null,
        top: [
          Text(
            widget.only.isNotEmpty
                ? 'أرقام متجرك على $name بس: مبيعاتك وأوردراتك كل يوم أو أسبوع أو شهر، أكتر منتجات بتجيب فلوس، أحسن زباينك، وهدفك للشهر.'
                : plus
                    ? 'متجرك كسبان ولا خسران، بيبيع إيه، ومين أحسن زباينك، وأحسن وقت تبيع فيه.'
                    : 'متجرك بيبيع كام وإيه، والأوردرات جاية منين، ومين أحسن زباينك.',
            style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.6),
          ),
        ],
      ),
    );
  }
}

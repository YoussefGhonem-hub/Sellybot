// The merchant app: phases 8 (القنوات) + 9 (داتا المتجر والمساعد). See ../../../../MERCHANT-PHASES.md.
// lib/router.dart uses channelsRoutes and MDataScreen (the bar's «داتا المتجر» tab when «متجري» isn't open).
//   /m/wa            واتساب (whatsapp.ashx): the service card, linking by code or QR, on/off, a test message, unlinking
//   /m/wa-lines      أرقام الواتساب والفريق (wa-lines.ashx)
//   /m/growth        مميزات الواتساب (growth.ashx)
//   /m/meta          مسنجر وإنستجرام (meta.ashx): «ضيفنا على صفحتك» and the two channels
//   /m/tg            تيليجرام (telegram.ashx)
//   /m/data          داتا المتجر (knowledge.ashx); /m/data/:id one part (0 = a new text, ?tpl=ship = EasyOrders' shipping template)
//   /m/shopify       Shopify (knowledge.ashx shopify-*, chatorders.ashx)
//   /m/easyorders    EasyOrders (easyorders.ashx)
//   /m/assistant     المساعد (store.ashx, knowledge.ashx?action=suggest)
//   /m/chat-look     شكل الشات (store.ashx, logo.ashx)
//   /m/install       ضيفه لمتجرك (store.ashx allowedOrigins)
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import '../../ui/nav.dart';
import '../../ui/shell.dart' show TabBack;
import 'assistant_screen.dart';
import 'data_screen.dart';
import 'easyorders_screen.dart';
import 'growth_screen.dart';
import 'install_screen.dart';
import 'look_screen.dart';
import 'meta_screen.dart';
import 'shopify_screen.dart';
import 'tg_screen.dart';
import 'wa_lines_screen.dart';
import 'wa_screen.dart';

/// this folder's screens on top of the bar (mTop from ../../ui/nav.dart)
final channelsRoutes = <RouteBase>[
  mTop('/m/wa', (s) => const MWaScreen()),
  mTop('/m/wa-lines', (s) => const MWaLinesScreen()),
  mTop('/m/growth', (s) => const MGrowthScreen()),
  mTop('/m/meta', (s) => const MMetaScreen()),
  mTop('/m/tg', (s) => const MTgScreen()),
  mTop('/m/data', (s) => const SbPage(title: 'داتا المتجر', body: DataBody())),
  mTop('/m/data/:id', (s) => KnowledgeEditor(id: idOf(s), tpl: qp(s, 'tpl'))),
  mTop('/m/shopify', (s) => const MShopifyScreen()),
  mTop('/m/easyorders', (s) => const MEasyOrdersScreen()),
  mTop('/m/assistant', (s) => const MAssistantScreen()),
  mTop('/m/chat-look', (s) => const MChatLookScreen()),
  mTop('/m/install', (s) => const MInstallScreen()),
];

/// the bottom bar's tab «داتا المتجر» (when «متجري» isn't open)
class MDataScreen extends StatelessWidget {
  const MDataScreen({super.key});
  @override
  Widget build(BuildContext context) => const SbPage(title: 'داتا المتجر', leading: TabBack(), body: DataBody());
}

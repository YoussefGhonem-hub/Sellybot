// The merchant app: phases 8 (القنوات) + 9 (داتا المتجر والمساعد). See ../../../../MERCHANT-PHASES.md.
// lib/router.dart uses channelsRoutes and MDataScreen (the bar's «علّم مساعدك» tab when «متجري» isn't open).
//   /m/wa            واتساب (whatsapp.ashx): the service card, linking by code or QR, on/off, a test message, unlinking
//   /m/wa-lines      أرقام الواتساب والفريق (wa-lines.ashx)
//   /m/growth        مميزات الواتساب (growth.ashx)
//   /m/meta          مسنجر وإنستجرام (meta.ashx): «ضيفنا على صفحتك» and the two channels
//   /m/tg            تيليجرام (telegram.ashx)
//   /m/data          علّم مساعدك (knowledge.ashx) in tabs: ملفاتك · أسئلة · معلومات (?tab=items|ask|guide; add = ملفاتك + the «ضيف داتا» sheet); /m/data/:id one part (0 = a new
//                    text, ?tpl=ship = EasyOrders' shipping template)
//   /m/shopify       Shopify in tabs: the link · the chat on the store · orders · shipping (?tab=chat|orders|ship)
//   /m/easyorders    EasyOrders, the same tabs (easyorders.ashx)
//   /m/woocommerce   WooCommerce, the same tabs (woocommerce.ashx)
//   /m/salla         سلة: the link code, the bubble, the confirmation (salla.ashx), only when me.salla is there
//   /m/assistant     المساعد (store.ashx, knowledge.ashx?action=suggest)
//   /m/chat-look     شكل الشات (store.ashx, logo.ashx)
//   /m/install       🌐 موقع تاني: the chat on any other site + the chat link (?tab=link); was «ضيفه لمتجرك»
//   /m/claude        Claude يجهّز متجرك («ربط Claude», ai-apps.ashx): the connector link, the ready prompt, the signed-in apps + «الغي»
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/nav.dart';
import '../../ui/shell.dart' show TabBack;
import 'assistant_screen.dart';
import 'claude_screen.dart';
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
import '../crm/needs_screen.dart';
import 'salla_screen.dart';
import 'woocommerce_screen.dart';
import 'zid_screen.dart';

/// this folder's screens on top of the bar (mTop from ../../ui/nav.dart)
final channelsRoutes = <RouteBase>[
  mTop('/m/wa', (s) => const MWaScreen()),
  mTop('/m/wa-lines', (s) => const MWaLinesScreen()),
  // ?needs=<handoff id>: the 🔔 of «زبون محتاجك» (a route every installed app knows) opens «زباين محتاجينك» on that customer
  mTop('/m/growth', (s) => qp(s, 'needs').isEmpty ? const MGrowthScreen() : NeedsScreen(key: ValueKey('needs${qp(s, 'needs')}'), focus: int.tryParse(qp(s, 'needs')) ?? 0)),
  mTop('/m/meta', (s) => const MMetaScreen()),
  mTop('/m/tg', (s) => const MTgScreen()),
  mTop('/m/data', (s) => DataScreen(tab: qp(s, 'tab'))),
  mTop('/m/data/:id', (s) => KnowledgeEditor(id: idOf(s), tpl: qp(s, 'tpl'))),
  mTop('/m/shopify', (s) => MShopifyScreen(tab: qp(s, 'tab'))),
  mTop('/m/easyorders', (s) => MEasyOrdersScreen(tab: qp(s, 'tab'))),
  mTop('/m/woocommerce', (s) => MWooCommerceScreen(tab: qp(s, 'tab'))),
  mTop('/m/zid', (s) => MZidScreen(tab: qp(s, 'tab'))),
  mTop('/m/salla', (s) => MSallaScreen(tab: qp(s, 'tab'))),
  mTop('/m/assistant', (s) => MAssistantScreen(tab: qp(s, 'tab'))),
  mTop('/m/chat-look', (s) => const MChatLookScreen()),
  mTop('/m/install', (s) => MInstallScreen(tab: qp(s, 'tab'))),
  mTop('/m/claude', (s) => const MClaudeScreen()),
];

/// the bottom bar's tab «علّم مساعدك» (when «متجري» isn't open)
class MDataScreen extends StatelessWidget {
  const MDataScreen({super.key});
  @override
  Widget build(BuildContext context) => const DataScreen(leading: TabBack());
}

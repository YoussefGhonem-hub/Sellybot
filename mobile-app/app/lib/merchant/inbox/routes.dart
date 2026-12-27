// The merchant app: phase 4 (محادثاتي, SellyChat) of ../../../../MERCHANT-PHASES.md. The exported names are what lib/router.dart uses.
//   tab  MChatsScreen (chats_screen.dart): the list, shown by the router when the plan has «محادثاتي»
//   /m/chat?chan=<chan>&chat=<chat>[&text=<a first message>]  one conversation (chat_screen.dart), the same chan/chat as inbox.html;
//                                    text goes in an empty reply box (inbox.html #new/<number>/<text>: «💬 كلّمه في محادثاتي» on an order)
//   /m/inbox-team                    the owner's team of employees (team_screen.dart), «فريقك»
//   /m/sales-info                    «الزباين» ← «معلومات»: what each page there does (sales_info_screen.dart, the web's #salesinfo)
// Every screen shows the server's «مش متاح» words instead when the plan hides «محادثاتي» (common.dart InboxGate).
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/nav.dart';
import 'chat_screen.dart';
import 'sales_info_screen.dart';
import 'team_screen.dart';

export 'chats_screen.dart' show MChatsScreen;

/// this folder's screens on top of the bar
final inboxRoutes = <RouteBase>[
  mTop('/m/chat', (s) => ChatScreen(key: ValueKey('${qp(s, 'chan')}|${qp(s, 'chat')}'), chan: qp(s, 'chan'), chat: qp(s, 'chat'), draft: qp(s, 'text'))),
  mTop('/m/inbox-team', (s) => const InboxTeamScreen()),
  mTop('/m/sales-info', (s) => const SalesInfoScreen()),
];

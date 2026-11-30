// «الطلبات»: the daily work in one tab, plan requests (phase 2) and support tickets (phase 3), each with its count.
// RequestsScreen and TicketsScreen are the lists themselves (no app bar of their own).
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../ui/kit.dart';
import '../../ui/shell.dart' show TabBack;
import '../requests/requests_screen.dart';
import '../tickets/tickets_screen.dart';

class InboxScreen extends StatefulWidget {
  final String tab;
  const InboxScreen({super.key, required this.tab});
  @override
  State<InboxScreen> createState() => _InboxScreenState();
}

class _InboxScreenState extends State<InboxScreen> with SingleTickerProviderStateMixin {
  late final tabs = TabController(length: 2, vsync: this, initialIndex: widget.tab == 'tickets' ? 1 : 0);

  @override
  void didUpdateWidget(InboxScreen old) {
    super.didUpdateWidget(old);
    if (old.tab != widget.tab) tabs.animateTo(widget.tab == 'tickets' ? 1 : 0);
  }

  @override
  void dispose() {
    tabs.dispose();
    super.dispose();
  }

  Widget _tab(String t, int n) => Tab(child: Row(mainAxisSize: MainAxisSize.min, children: [Text(t), const SizedBox(width: 6), CountDot(n)]));

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Scaffold(
      appBar: AppBar(
        leading: const TabBack(),
        title: const Text('الطلبات'),
        actions: const [NotifBell()],
        bottom: PreferredSize(
          preferredSize: const Size.fromHeight(48),
          child: ValueListenableBuilder(
            valueListenable: Badges.I,
            builder: (_, _, _) => TabBar(
              controller: tabs,
              labelColor: s.brand,
              unselectedLabelColor: s.muted,
              indicatorColor: s.brand,
              labelStyle: const TextStyle(fontFamily: 'Plex', fontWeight: FontWeight.w700, fontSize: 15),
              tabs: [_tab('طلبات الاشتراك', Badges.I.n('requests')), _tab('الدعم الفني', Badges.I.n('tickets'))],
            ),
          ),
        ),
      ),
      body: TabBarView(controller: tabs, children: const [RequestsScreen(), TicketsScreen()]),
    );
  }
}

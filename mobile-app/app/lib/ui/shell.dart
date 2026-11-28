// The admin app's frame: the bar at the bottom with its four places and their counts (like the web's nav badges).
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../core/live.dart';
import 'kit.dart';

class AppShell extends StatefulWidget {
  final StatefulNavigationShell shell;
  const AppShell({super.key, required this.shell});
  @override
  State<AppShell> createState() => _AppShellState();
}

class _AppShellState extends State<AppShell> with WidgetsBindingObserver {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    super.dispose();
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.resumed) Live.I.resume();
  }

  Widget _icon(IconData i, int n) => Badge(isLabelVisible: n > 0, label: Text(fmt(n)), backgroundColor: Sb.of(context).err, child: Icon(i));

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      body: widget.shell,
      bottomNavigationBar: ValueListenableBuilder(
        valueListenable: Badges.I,
        builder: (context, _, _) {
          final b = Badges.I;
          return NavigationBar(
            selectedIndex: widget.shell.currentIndex,
            onDestinationSelected: (i) => widget.shell.goBranch(i, initialLocation: i == widget.shell.currentIndex),
            destinations: [
              const NavigationDestination(icon: Icon(Icons.space_dashboard_outlined), selectedIcon: Icon(Icons.space_dashboard_rounded), label: 'الرئيسية'),
              NavigationDestination(icon: _icon(Icons.inbox_outlined, b.inbox), selectedIcon: _icon(Icons.inbox_rounded, b.inbox), label: 'الطلبات'),
              const NavigationDestination(icon: Icon(Icons.storefront_outlined), selectedIcon: Icon(Icons.storefront_rounded), label: 'المتاجر'),
              NavigationDestination(icon: _icon(Icons.grid_view_outlined, b.more), selectedIcon: _icon(Icons.grid_view_rounded, b.more), label: 'المزيد'),
            ],
          );
        },
      ),
    );
  }
}

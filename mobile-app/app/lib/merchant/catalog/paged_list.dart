// A list the screen already has, 10 a page, one row under the other (the user, 2026-12-13: «كل الصفحات لو فيه حاجه فيها ليست ومافيهاش
// paggination 10 items اعملها»). PagedCards (ui/paged.dart) puts cards side by side; this one is for rows in a card or a sheet: a stock
// log, a card's moves, the team's log. PageNav under the rows when there are more than 10. Turning a page brings the list's top back
// into view when it went above the screen. A longer list than before (something was just added, newest first) goes back to page 1
// ([newFirst] false: a list that adds at the end stays where it is); to start again on page 1 after a search, give it a key that
// changes with the search (ValueKey(q)).
import 'dart:math' as math;

import 'package:material_ui/material_ui.dart';

import '../../core/json.dart';
import '../../features/wa/widgets.dart' show PageNav;

class PagedList extends StatefulWidget {
  final List<Json> items;
  final Widget Function(BuildContext context, Json item) row;

  /// names a count for the pager's line («١٣ حركة»)
  final String Function(int n) say;
  final int per;
  final double gap;
  final bool newFirst;
  const PagedList({super.key, required this.items, required this.row, required this.say, this.per = 10, this.gap = 10, this.newFirst = true});
  @override
  State<PagedList> createState() => _PagedListState();
}

class _PagedListState extends State<PagedList> {
  int page = 1;
  final top = GlobalKey();

  @override
  void didUpdateWidget(PagedList old) {
    super.didUpdateWidget(old);
    if (widget.newFirst && widget.items.length > old.items.length) page = 1;
  }

  void go(int k) {
    setState(() => page = k);
    WidgetsBinding.instance.addPostFrameCallback((_) {
      final c = top.currentContext;
      if (c != null && c.mounted) Scrollable.ensureVisible(c, duration: const Duration(milliseconds: 250), alignmentPolicy: ScrollPositionAlignmentPolicy.keepVisibleAtStart);
    });
  }

  @override
  Widget build(BuildContext context) {
    final n = widget.items.length, per = widget.per;
    final pages = math.max(1, (n / per).ceil()), p = page.clamp(1, pages);
    final shown = widget.items.sublist((p - 1) * per, math.min(n, p * per));
    return Column(key: top, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      for (var i = 0; i < shown.length; i++) ...[if (i > 0) SizedBox(height: widget.gap), widget.row(context, shown[i])],
      if (n > per) ...[
        const SizedBox(height: 6),
        PageNav(page: p, pages: pages, total: n, per: per, say: widget.say, onGo: go),
      ],
    ]);
  }
}

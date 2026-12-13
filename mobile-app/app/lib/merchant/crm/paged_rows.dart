// A list the screen already has, 10 rows a page one under the other, and PageNav under them when there are more than 10: the web's
// pgRows (dashboard.html; the user, 2026-12-13, «paggination 10 items»). PagedCards (ui/paged.dart) puts cards side by side on a
// tablet; this one keeps rows in one column (inside a card, a sheet, a list with dividers between the rows).
// The page stays when the same list comes again (an edit, a poll; give it a key where another list can take its place), and a page past
// the end moves back to the last one. A new first row goes back to page 1: idOf names it, and without idOf a longer list counts as one.
// Turning a page brings the list's top into view when it is above the screen. show(i) opens the page of items[i] (GlobalKey).
import 'dart:math' as math;

import 'package:material_ui/material_ui.dart';

import '../../features/wa/widgets.dart' show PageNav;

class PagedRows<T> extends StatefulWidget {
  final List<T> items;
  final Widget Function(BuildContext context, T item) row;

  /// names a count for the pager's line («١–١٠ من ٢٥ متابعة»)
  final String Function(int n) say;

  /// what names the first row: page 1 again when it changes. A constant keeps the page whatever comes in (a list sorted by name).
  final Object? Function(T item)? idOf;

  /// between two rows (a gap or a Divider)
  final Widget? sep;
  final int per;
  const PagedRows({super.key, required this.items, required this.row, required this.say, this.idOf, this.sep, this.per = 10});
  @override
  State<PagedRows<T>> createState() => PagedRowsState<T>();
}

class PagedRowsState<T> extends State<PagedRows<T>> {
  int page = 1;
  final _top = GlobalKey();

  /// opens the page that holds items[index] (a reply just saved, in a list sorted by name)
  void show(int index) {
    if (index >= 0 && mounted) setState(() => page = index ~/ widget.per + 1);
  }

  @override
  void didUpdateWidget(PagedRows<T> oldWidget) {
    super.didUpdateWidget(oldWidget);
    final id = widget.idOf;
    if (id != null) {
      final now = widget.items.isEmpty ? null : id(widget.items.first), was = oldWidget.items.isEmpty ? null : id(oldWidget.items.first);
      if (now != was) page = 1;
    } else if (widget.items.length > oldWidget.items.length) {
      page = 1;
    }
  }

  void _go(int p) {
    setState(() => page = p);
    WidgetsBinding.instance.addPostFrameCallback((_) {
      final c = _top.currentContext;
      if (c != null && c.mounted) {
        Scrollable.ensureVisible(c, duration: const Duration(milliseconds: 250), alignmentPolicy: ScrollPositionAlignmentPolicy.keepVisibleAtStart);
      }
    });
  }

  @override
  Widget build(BuildContext context) {
    final n = widget.items.length, per = widget.per;
    final pages = math.max(1, (n / per).ceil()), p = page.clamp(1, pages);
    final shown = widget.items.sublist((p - 1) * per, math.min(n, p * per));
    return Column(key: _top, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      for (var i = 0; i < shown.length; i++) ...[
        if (i > 0 && widget.sep != null) widget.sep!,
        widget.row(context, shown[i]),
      ],
      if (n > per) ...[
        const SizedBox(height: 8),
        PageNav(page: p, pages: pages, total: n, per: per, say: widget.say, onGo: _go),
      ],
    ]);
  }
}

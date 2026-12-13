// Rows a screen already has, 10 a page (the user, 2026-12-13, «paggination 10 items»): the web's rowsPage (dashboard.html). The rows
// stay as they were (one under the other; cards side by side are PagedCards in ui/paged.dart), with PageNav under them when there
// are more than 10. A longer list than before (something new on top: lists come newest first) or a new [reset] (a filter) goes back
// to page 1, and turning a page brings the list's top into view when it's above the screen. Kept alive inside a ListView, so the page
// stays open while the list scrolls away and back.
import 'dart:math' as math;

import 'package:material_ui/material_ui.dart';

import '../../features/wa/widgets.dart' show PageNav;

class PagedRows<T> extends StatefulWidget {
  final List<T> items;

  /// one row; i is its place in the whole list
  final Widget Function(BuildContext context, T item, int i) row;

  /// names a count for the pager's line («١٥ طلب»)
  final String Function(int n) say;
  final int per;

  /// the space between two rows
  final double gap;

  /// a change of this (a filter) goes back to page 1
  final Object? reset;
  const PagedRows({super.key, required this.items, required this.row, required this.say, this.per = 10, this.gap = 0, this.reset});
  @override
  State<PagedRows<T>> createState() => _PagedRowsState<T>();
}

class _PagedRowsState<T> extends State<PagedRows<T>> with AutomaticKeepAliveClientMixin {
  int page = 1;

  @override
  bool get wantKeepAlive => true;

  @override
  void didUpdateWidget(PagedRows<T> old) {
    super.didUpdateWidget(old);
    if (widget.items.length > old.items.length || widget.reset != old.reset) page = 1;
  }

  void _go(int k) {
    setState(() => page = k);
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (!mounted) return;
      final box = context.findRenderObject();
      if (box is RenderBox && box.attached && box.localToGlobal(Offset.zero).dy < 80) {
        Scrollable.ensureVisible(context, duration: const Duration(milliseconds: 300));
      }
    });
  }

  @override
  Widget build(BuildContext context) {
    super.build(context);
    final n = widget.items.length, per = widget.per;
    final pages = math.max(1, (n / per).ceil()), p = page.clamp(1, pages);
    final from = (p - 1) * per, to = math.min(n, from + per);
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      for (var i = from; i < to; i++) ...[
        if (i > from && widget.gap > 0) SizedBox(height: widget.gap),
        widget.row(context, widget.items[i], i),
      ],
      if (n > per) ...[
        const SizedBox(height: 6),
        PageNav(page: p, pages: pages, total: n, per: per, say: widget.say, onGo: _go),
      ],
    ]);
  }
}

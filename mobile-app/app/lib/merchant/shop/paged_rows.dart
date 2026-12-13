// A list the screen already has, 10 rows a page, one under the other (the user, 2026-12-13, «paggination 10 items»): «قايمة التجهيز»,
// «المرتجعات», the reports' full tables, «المدونات», «أوزان المنتجات». PageNav under the rows when there are more than 10, and a page
// turned brings the list's top into view when it's above the screen (the web's toTop in shop-admin/sell.js). A longer list than before
// (something was just added; these lists come newest first) goes back to page 1; a list that got shorter stays on its page, or the last
// one. A new key (a filter or a period changed) starts again on page 1. It keeps its page when the screen's list scrolls it out of sight.
import 'dart:math' as math;

import 'package:material_ui/material_ui.dart';

import '../../features/wa/widgets.dart' show PageNav;

/// after a page turn: brings [top]'s widget into view when it's above the screen, and leaves the scroll alone when it's in sight
void showTop(GlobalKey top) {
  WidgetsBinding.instance.addPostFrameCallback((_) {
    final c = top.currentContext, box = c?.findRenderObject();
    if (c == null || box is! RenderBox || !box.attached) return;
    final sc = Scrollable.maybeOf(c), view = sc?.context.findRenderObject();
    final y = box.localToGlobal(Offset.zero).dy, y0 = view is RenderBox ? view.localToGlobal(Offset.zero).dy : 0.0;
    if (y < y0) Scrollable.ensureVisible(c, duration: const Duration(milliseconds: 300), curve: Curves.easeOut);
  });
}

class PagedRows<T> extends StatefulWidget {
  final List<T> items;
  final Widget Function(BuildContext context, T item) row;

  /// names a count for the pager's line («١–١٠ من ٤٣ منتج»)
  final String Function(int n) say;

  /// the space between two rows (the screens' own Items() gap)
  final double gap;
  final int per;
  const PagedRows({super.key, required this.items, required this.row, required this.say, this.gap = 12, this.per = 10});
  @override
  State<PagedRows<T>> createState() => _PagedRowsState<T>();
}

class _PagedRowsState<T> extends State<PagedRows<T>> with AutomaticKeepAliveClientMixin {
  final top = GlobalKey();
  int page = 1;

  @override
  bool get wantKeepAlive => true;

  @override
  void didUpdateWidget(PagedRows<T> old) {
    super.didUpdateWidget(old);
    if (widget.items.length > old.items.length) page = 1;
  }

  void _go(int p) {
    setState(() => page = p);
    showTop(top);
  }

  @override
  Widget build(BuildContext context) {
    super.build(context);
    final n = widget.items.length, per = widget.per;
    final pages = math.max(1, (n / per).ceil()), p = page.clamp(1, pages);
    final shown = widget.items.sublist((p - 1) * per, math.min(n, p * per));
    return Column(key: top, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      for (var i = 0; i < shown.length; i++) ...[if (i > 0) SizedBox(height: widget.gap), widget.row(context, shown[i])],
      if (n > per) ...[
        const SizedBox(height: 6),
        PageNav(page: p, pages: pages, total: n, per: per, say: widget.say, onGo: _go),
      ],
    ]);
  }
}

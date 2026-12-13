// A list the screen already has, 10 a page: the web's cardsPaged (dashboard.html; the user, 2026-12-13, «paggination 10 items with
// cards جنب بعض»). Cards side by side when there's room (one column on a phone, 2 or 3 on a tablet), and PageNav under them when there
// are more than 10. A longer list than before (something was just added, and lists come newest first) goes back to page 1.
import 'dart:math' as math;

import 'package:material_ui/material_ui.dart';

import '../core/json.dart';
import '../features/wa/widgets.dart' show PageNav;

class PagedCards extends StatefulWidget {
  final List<Json> items;
  final Widget Function(BuildContext context, Json item) card;

  /// names a count for the pager's line («١٧ ملف ونص»)
  final String Function(int n) say;
  final int per;
  const PagedCards({super.key, required this.items, required this.card, required this.say, this.per = 10});
  @override
  State<PagedCards> createState() => _PagedCardsState();
}

class _PagedCardsState extends State<PagedCards> {
  int page = 1;

  @override
  void didUpdateWidget(PagedCards old) {
    super.didUpdateWidget(old);
    if (widget.items.length > old.items.length) page = 1;
  }

  @override
  Widget build(BuildContext context) {
    final n = widget.items.length, per = widget.per;
    final pages = math.max(1, (n / per).ceil()), p = page.clamp(1, pages);
    final shown = widget.items.sublist((p - 1) * per, math.min(n, p * per));
    return LayoutBuilder(builder: (context, c) {
      final cols = (c.maxWidth / 300).floor().clamp(1, 3);
      final rows = <Widget>[
        for (var i = 0; i < shown.length; i += cols)
          cols == 1
              ? widget.card(context, shown[i])
              : IntrinsicHeight(
                  child: Row(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                    for (var k = 0; k < cols; k++) ...[
                      if (k > 0) const SizedBox(width: 10),
                      Expanded(child: i + k < shown.length ? widget.card(context, shown[i + k]) : const SizedBox.shrink()),
                    ],
                  ]),
                ),
      ];
      return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        for (var i = 0; i < rows.length; i++) ...[if (i > 0) const SizedBox(height: 10), rows[i]],
        if (n > per) ...[
          const SizedBox(height: 6),
          PageNav(page: p, pages: pages, total: n, per: per, say: widget.say, onGo: (k) => setState(() => page = k)),
        ],
      ]);
    });
  }
}

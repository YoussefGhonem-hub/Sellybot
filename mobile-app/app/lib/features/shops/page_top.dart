// A page of a list was turned (the paging sweep, the user 2026-12-13: «paggination 10 items»): the list's top comes back into view when
// it is above the screen, and nothing moves when it is on screen already (the web's «scrollIntoView» only when top < 0).
// Used by the admin lists in features/shops and features/merchants.
import 'package:material_ui/material_ui.dart';

/// after the next frame (the new page drawn), scroll so [key]'s top shows when it went above the screen;
/// [fallback] goes back to the start when the list's top isn't built any more (far above, in a lazy list)
void pageTop(GlobalKey key, {ScrollController? fallback}) {
  WidgetsBinding.instance.addPostFrameCallback((_) {
    final c = key.currentContext;
    if (c != null && c.mounted) {
      Scrollable.ensureVisible(c, duration: const Duration(milliseconds: 250), curve: Curves.easeOut, alignmentPolicy: ScrollPositionAlignmentPolicy.keepVisibleAtStart);
    } else if (fallback != null && fallback.hasClients && fallback.offset > 0) {
      fallback.animateTo(0, duration: const Duration(milliseconds: 250), curve: Curves.easeOut);
    }
  });
}

/// the rows of page [page] (from 1) of [list], [per] a page; a page past the end shows the last one
List<T> pageOf<T>(List<T> list, int page, {int per = 10}) {
  final p = page.clamp(1, pagesOf(list.length, per: per));
  final from = (p - 1) * per;
  return list.sublist(from.clamp(0, list.length), (from + per).clamp(0, list.length));
}

/// how many pages [n] rows make, [per] a page (at least 1)
int pagesOf(int n, {int per = 10}) => n <= 0 ? 1 : (n + per - 1) ~/ per;

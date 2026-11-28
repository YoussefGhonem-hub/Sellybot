// Pieces the money and plans screens share (admin.html's money page and plan editor):
//   CalcBox / CalcRow   the web's .calc box: "label …… value" rows, .big (a line above, bigger), .good (green), .bad (red)
//   StatGrid            small boxes two per row (the web's .p-stat), for what a wide table row held
//   SegChips            the web's .seg: one choice of a few, wrapping to a second line when needed
//   MoneyKpi            a KPI tile like the kit's Kpi, with room for a longer line under it (the revenue split)
//   FnBar               the web's .fn-bar: how much of its balance a store used, red from 80%
//   signedText, egp2, jsRound, stableSorted   the web's signed(), egp2(), Math.round and Array.sort
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';

/// Math.round as the page does it: halves go up (2.5 -> 3, -2.5 -> -2)
int jsRound(num x) => (x + 0.5).floor();

/// fmt(n, 2) + " ج.م" (the web's egp2)
String egp2(num n) => '${fmt(n, 2)} ج.م';

/// a whole number without ".0", anything else as it is (for the fields the server reads back)
String plainNum(num v) => v == v.roundToDouble() ? v.round().toString() : v.toString();

/// sorted like the web's Array.sort, which keeps equal items in their order (Dart's sort may not)
List<T> stableSorted<T>(List<T> list, int Function(T a, T b) cmp) {
  final idx = [for (var i = 0; i < list.length; i++) i];
  idx.sort((a, b) {
    final c = cmp(list[a], list[b]);
    return c != 0 ? c : a - b;
  });
  return [for (final i in idx) list[i]];
}

/// the web's signed(): the amount in green when it's 0 or more, red below 0
Widget signedText(BuildContext context, num n, {double size = 14.5}) {
  final s = Sb.of(context);
  return Text(money(n), style: TextStyle(color: n >= 0 ? s.ok : s.err, fontWeight: FontWeight.w700, fontSize: size));
}

class CalcBox extends StatelessWidget {
  final List<Widget> children;
  const CalcBox(this.children, {super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Container(
      padding: const EdgeInsets.fromLTRB(14, 10, 14, 10),
      decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(14), border: Border.all(color: s.line)),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: children),
    );
  }
}

/// one row of a CalcBox. [labelSmall] and [small] are the web's <small> after the label and after the value.
/// A row with no [value] is a line of text across the box ([rich] lets a part of it be bold).
class CalcRow extends StatelessWidget {
  final String label;
  final String? labelSmall, value, small;
  final Widget? valueWidget;
  final InlineSpan? rich;
  final bool big, good, bad;
  const CalcRow(this.label, {super.key, this.value, this.valueWidget, this.labelSmall, this.small, this.big = false, this.good = false, this.bad = false}) : rich = null;
  const CalcRow.note(InlineSpan this.rich, {super.key})
      : label = '',
        labelSmall = null,
        value = null,
        valueWidget = null,
        small = null,
        big = false,
        good = false,
        bad = false;

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final size = big ? 15.0 : 13.5;
    final muted = TextStyle(color: s.muted, fontWeight: FontWeight.w400, fontSize: size - 1.5);
    Widget row;
    if (rich != null) {
      row = Text.rich(rich!, style: TextStyle(fontSize: 12.5, color: s.muted, height: 1.5));
    } else {
      final lbl = Text.rich(TextSpan(children: [TextSpan(text: label), if (labelSmall != null) TextSpan(text: ' $labelSmall', style: muted)]),
          style: TextStyle(fontSize: size, color: s.ink, height: 1.45));
      final c = good ? s.ok : bad ? s.err : s.ink;
      final val = valueWidget ??
          Text.rich(TextSpan(children: [TextSpan(text: value ?? ''), if (small != null) TextSpan(text: ' $small', style: muted)]),
              textAlign: TextAlign.end, style: TextStyle(fontSize: size, fontWeight: FontWeight.w700, color: c, height: 1.45));
      // the value takes what it needs (up to 55%), the label the rest
      row = value == null && valueWidget == null
          ? lbl
          : LayoutBuilder(
              builder: (_, box) => Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Expanded(child: lbl),
                const SizedBox(width: 12),
                ConstrainedBox(constraints: BoxConstraints(maxWidth: box.maxWidth * .55), child: val),
              ]),
            );
    }
    return Container(
      margin: EdgeInsets.only(top: big ? 4 : 0),
      padding: EdgeInsets.only(top: big ? 7 : 3, bottom: 3),
      decoration: big ? BoxDecoration(border: Border(top: BorderSide(color: s.line))) : null,
      child: row,
    );
  }
}

/// small "label / value" boxes, two per row (the web's .p-stat)
class StatGrid extends StatelessWidget {
  final List<(String, Widget)> items;
  const StatGrid(this.items, {super.key});

  /// a value as text
  static Widget v(String t, {Color? color}) => Builder(builder: (c) => Text(t, style: TextStyle(fontSize: 14.5, fontWeight: FontWeight.w700, color: color ?? Sb.of(c).ink)));

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    Widget box((String, Widget) it) => Container(
          padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 7),
          decoration: BoxDecoration(color: s.card, borderRadius: BorderRadius.circular(12), border: Border.all(color: s.line)),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            it.$2,
            Text(it.$1, style: TextStyle(fontSize: 11.5, color: s.muted, height: 1.35)),
          ]),
        );
    final rows = <Widget>[];
    for (var i = 0; i < items.length; i += 2) {
      rows.add(IntrinsicHeight(
        child: Row(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Expanded(child: box(items[i])),
          const SizedBox(width: 8),
          Expanded(child: i + 1 < items.length ? box(items[i + 1]) : const SizedBox.shrink()),
        ]),
      ));
    }
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      for (var i = 0; i < rows.length; i++) ...[if (i > 0) const SizedBox(height: 8), rows[i]],
    ]);
  }
}

/// one choice of a few that wraps (the web's .seg), for inside a card
class SegChips<T> extends StatelessWidget {
  final List<T> values;
  final T selected;
  final String Function(T) label;
  final ValueChanged<T> onSelect;
  const SegChips({super.key, required this.values, required this.selected, required this.label, required this.onSelect});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Wrap(spacing: 8, runSpacing: 8, children: [
      for (final v in values)
        ChoiceChip(
          selected: v == selected,
          showCheckmark: false,
          onSelected: (_) => onSelect(v),
          label: Text(label(v), style: TextStyle(fontWeight: v == selected ? FontWeight.w700 : FontWeight.w500, color: v == selected ? s.brand : s.ink)),
        ),
    ]);
  }
}

/// a KPI tile like the kit's Kpi, with up to 4 lines under the value
class MoneyKpi extends StatelessWidget {
  final String label, value;
  final String? sub, icon;
  final Color? color;
  const MoneyKpi({super.key, required this.label, required this.value, this.sub, this.icon, this.color});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return CardBox(
      padding: const EdgeInsets.all(12),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, mainAxisSize: MainAxisSize.min, children: [
        Row(children: [
          if (icon != null) Text(icon!, style: const TextStyle(fontSize: 16)),
          if (icon != null) const SizedBox(width: 6),
          Expanded(child: Text(label, maxLines: 2, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.3))),
        ]),
        const SizedBox(height: 6),
        FittedBox(
          fit: BoxFit.scaleDown,
          alignment: AlignmentDirectional.centerStart,
          child: Text(value, style: TextStyle(fontSize: 21, fontWeight: FontWeight.w700, color: color ?? s.ink)),
        ),
        if (sub != null) Text(sub!, maxLines: 4, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 12, height: 1.35)),
      ]),
    );
  }
}

/// how much of its Claude balance a store used (the web's .fn-bar, .hot from 80%)
class FnBar extends StatelessWidget {
  final double value;
  const FnBar(this.value, {super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return ClipRRect(
      borderRadius: BorderRadius.circular(6),
      child: LinearProgressIndicator(value: value.clamp(0, 100) / 100, minHeight: 6, color: value >= 80 ? s.err : s.brand, backgroundColor: s.line),
    );
  }
}

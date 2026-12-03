// The charts of «تحليلات متجري» (the web's stats.js draws the same in SVG), in the analytics' own colours (Sx):
//   TrendPanels  the sales (violet columns) and the orders (an orange line) on one time line: two panels, each its own axis
//                (never two scales on one chart)
//   MixBars      the products' sales over time, stacked: the 4 that brought the most money, then the rest in gray
//   MixRing      the products' share of the pieces sold, the total inside; tap a part for its numbers
//   StateBar     the orders' state as one split bar, its legend under it
//   MonthsBars   the 12 months: sales, and the profit (green) or loss (red) beside it when known
//   HourBars, HBars
// Axes step 1 · 2 · 2.5 · 5 × 10ⁿ (whole steps for counts and money); a value over the tallest and the last column only; tap for
// the numbers. Time runs left to right, like the web's charts.
import 'dart:math' as math;

import 'package:fl_chart/fl_chart.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';

/// the analytics' colours (the web's --sx-*): sales violet on a lighter violet, orders orange, 4 products and the rest in gray
class Sx {
  final Color v, vs, o, rest, axis;
  final List<Color> p;
  const Sx._(this.v, this.vs, this.o, this.rest, this.axis, this.p);
  static Sx of(BuildContext c) {
    final s = Sb.of(c);
    final dark = Theme.of(c).brightness == Brightness.dark;
    final v = dark ? const Color(0xFF9887EF) : const Color(0xFF6A4CE2);
    return Sx._(
      v,
      Color.alphaBlend(v.withValues(alpha: dark ? .22 : .16), s.card),
      const Color(0xFFE8774A),
      dark ? const Color(0xFF6D6157) : const Color(0xFFBDB3A9),
      Color.lerp(s.line, s.muted, .45)!,
      dark
          ? const [Color(0xFF338CED), Color(0xFF00A888), Color(0xFFD28E05), Color(0xFFE24D8B)]
          : const [Color(0xFF257DE0), Color(0xFF00B894), Color(0xFFF2A600), Color(0xFFEE7FAC)],
    );
  }
}

/// the orders' states: emoji, name, colour
(String, String, Color) statusLook(Sb s, String k) => switch (k) {
      'open' => ('⏳', 'لسه', const Color(0xFFD99A1C)),
      'shipped' => ('🚚', 'اتشحن', const Color(0xFF5B6BD6)),
      'delivered' => ('✅', 'اتسلّم', s.ok),
      'returned' => ('↩️', 'رجع', s.err),
      _ => ('❌', 'اتلغى', const Color(0xFF9A8F85)),
    };

/// in full under 10,000; «ألف» / «مليون» above (the web's short())
String shortNum(num v) {
  final r = v.round(), a = r.abs();
  if (a >= 1e6) return '${fmt(r / 1e6, 1)} مليون';
  if (a >= 1e4) return '${fmt(r / 1e3, 1)} ألف';
  return fmt(r);
}

/// an axis from lo (0 unless something is below it) to hi in round steps
class Ax {
  final double lo, hi, step;
  const Ax(this.lo, this.hi, this.step);
}

/// the web's axis(): [count] steps of 1 · 2 · 2.5 · 5 × 10ⁿ, whole ones when [whole] (counts, money)
Ax niceAxis(double min, double max, int count, {bool whole = false}) {
  min = math.min(0, min);
  max = math.max(max, whole ? 1 : 0);
  if (max - min <= 0) max = min + 1;
  final raw = (max - min) / count, p = math.pow(10, (math.log(raw) / math.ln10).floor()).toDouble(), f = raw / p;
  var step = (f <= 1 ? 1 : f <= 2 ? 2 : f <= 2.5 ? 2.5 : f <= 5 ? 5 : 10) * p;
  if (whole && step < 1) step = 1;
  if (whole && step % 1 != 0) step = step.ceilToDouble();
  return Ax((min / step).floor() * step, (max / step).ceil() * step, step);
}

TextStyle _axisStyle(Sb s) => TextStyle(fontSize: 10.5, color: s.muted, fontFamily: 'Plex');
const _tipStyle = TextStyle(color: Colors.white, fontFamily: 'Plex', fontSize: 12.5, fontWeight: FontWeight.w500, height: 1.55);
const _tipHead = TextStyle(color: Colors.white, fontFamily: 'Plex', fontSize: 13, fontWeight: FontWeight.w700, height: 1.55);
const _none = AxisTitles(sideTitles: SideTitles(showTitles: false));
const _left = 46.0, _right = 6.0;

/// a tooltip's lines: the first is its head; a colour puts a square before the line
typedef TipLines = List<(Color?, String)>;

List<TextSpan> _tipRest(TipLines t) => [
      for (final l in t.skip(1)) ...[
        const TextSpan(text: '\n'),
        if (l.$1 != null) TextSpan(text: '■ ', style: _tipStyle.copyWith(color: l.$1)),
        TextSpan(text: l.$2, style: _tipStyle),
      ],
    ];
BarTooltipItem _barTip(TipLines t) => BarTooltipItem(t.first.$2, _tipHead, textDirection: TextDirection.rtl, textAlign: TextAlign.start, children: _tipRest(t));
LineTooltipItem _lineTip(TipLines t) => LineTooltipItem(t.first.$2, _tipHead, textDirection: TextDirection.rtl, textAlign: TextAlign.start, children: _tipRest(t));

FlTitlesData _titles(Sb s, Ax ax, {Widget Function(double, TitleMeta)? bottom}) => FlTitlesData(
      rightTitles: _none,
      topTitles: _none,
      leftTitles: AxisTitles(
        sideTitles: SideTitles(
          showTitles: true,
          reservedSize: _left,
          interval: ax.step,
          getTitlesWidget: (v, meta) => SideTitleWidget(meta: meta, space: 6, child: Text(shortNum(v), style: _axisStyle(s))),
        ),
      ),
      bottomTitles: bottom == null ? _none : AxisTitles(sideTitles: SideTitles(showTitles: true, reservedSize: 22, interval: 1, getTitlesWidget: bottom)),
    );

FlGridData _grid(Sb s, Sx x, Ax ax) => FlGridData(
      show: true,
      drawVerticalLine: false,
      horizontalInterval: ax.step,
      getDrawingHorizontalLine: (v) => FlLine(color: v.abs() < ax.step / 1000 ? x.axis : s.line, strokeWidth: 1),
    );

/// the time line's names under the slots: one every [every]
Widget Function(double, TitleMeta) _xNames(Sb s, List<String> labels, int every) => (v, meta) {
      final i = v.round();
      if ((v - i).abs() > .01 || i < 0 || i >= labels.length || i % every != 0) return const SizedBox.shrink();
      return SideTitleWidget(meta: meta, space: 5, fitInside: SideTitleFitInsideData.fromTitleMeta(meta, distanceFromEdge: 0), child: Text(labels[i], style: _axisStyle(s)));
    };

/// a value over a column or a point (the chart's own coordinates: [x] from its left, [y] the mark's top)
Widget _valueAt(Sb s, double x, double y, String t) => Positioned(
      left: x - 45,
      top: y - 17,
      width: 90,
      child: IgnorePointer(child: Text(t, textAlign: TextAlign.center, style: TextStyle(fontSize: 10.5, fontWeight: FontWeight.w700, color: s.ink, fontFamily: 'Plex'))),
    );

Widget _caption(Sb s, String t) => Padding(
      padding: const EdgeInsets.only(bottom: 2),
      child: Align(alignment: Alignment.centerRight, child: Text(t, textDirection: TextDirection.rtl, style: TextStyle(fontSize: 12, color: s.muted, fontWeight: FontWeight.w600))),
    );

/// a column: 4 px round at its top (less on a thin one), square on the baseline; the whole slot answers a tap
BarChartRodData _col(double v, double w, Color c, double top, {List<BarChartRodStackItem> stack = const []}) => BarChartRodData(
      toY: v,
      color: c,
      width: w,
      borderRadius: BorderRadius.vertical(top: Radius.circular(math.min(4, w / 2))),
      rodStackItems: stack,
      backDrawRodData: BackgroundBarChartRodData(show: true, toY: top, color: Colors.transparent),
    );

/// the sales (columns) and the orders (a line) on one time line: two panels, each its own axis.
/// [rows]: [day, orders, sales, got]; [labels]: the slots' names; [tip]: what a tap on slot i says
class TrendPanels extends StatelessWidget {
  final List<List> rows;
  final List<String> labels;
  final TipLines Function(int i) tip;
  final String cur;
  final bool months;
  const TrendPanels({super.key, required this.rows, required this.labels, required this.tip, required this.cur, this.months = false});

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context), x = Sx.of(context);
    final n = rows.length;
    if (n == 0) return const SizedBox.shrink();
    double sales(int i) => (rows[i][2] as num).toDouble();
    double orders(int i) => (rows[i][1] as num).toDouble();
    var maxS = 0, maxO = 0;
    for (var i = 1; i < n; i++) {
      if (sales(i) > sales(maxS)) maxS = i;
      if (orders(i) > orders(maxO)) maxO = i;
    }
    final aS = niceAxis(0, n == 0 ? 0 : sales(maxS), 4, whole: true), aO = niceAxis(0, n == 0 ? 0 : orders(maxO), 2, whole: true);
    return LayoutBuilder(builder: (context, box) {
      const padS = 20.0, h1 = 150.0, padO = 18.0, h2 = 64.0;
      final w = box.maxWidth - _left - _right, bw = w / math.max(n, 1), cw = (bw * .62).clamp(2.0, 24.0);
      final every = (n / math.max(3, (w / (months ? 56 : 74)).floor())).ceil();
      double cx(int i) => _left + bw * i + bw / 2;
      return Directionality(
        textDirection: TextDirection.ltr,
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          _caption(s, 'المبيعات ($cur)'),
          SizedBox(
            height: padS + h1,
            child: Stack(clipBehavior: Clip.none, children: [
              Positioned.fill(
                top: padS,
                right: _right,
                child: BarChart(BarChartData(
                  minY: 0,
                  maxY: aS.hi,
                  alignment: BarChartAlignment.spaceAround,
                  gridData: _grid(s, x, aS),
                  borderData: FlBorderData(show: false),
                  titlesData: _titles(s, aS),
                  barTouchData: BarTouchData(
                    allowTouchBarBackDraw: true,
                    touchExtraThreshold: EdgeInsets.symmetric(horizontal: math.max(0, (bw - cw) / 2)),
                    touchTooltipData: BarTouchTooltipData(
                      getTooltipColor: (_) => s.side,
                      fitInsideHorizontally: true,
                      fitInsideVertically: true,
                      getTooltipItem: (g, gi, rod, ri) => _barTip(tip(g.x)),
                    ),
                  ),
                  barGroups: [for (var i = 0; i < n; i++) BarChartGroupData(x: i, barRods: [_col(sales(i), cw, x.v, aS.hi)])],
                )),
              ),
              for (final i in {maxS, n - 1})
                if (i >= 0 && sales(i) > 0) _valueAt(s, cx(i), padS + h1 * (1 - sales(i) / aS.hi), shortNum(sales(i))),
            ]),
          ),
          const SizedBox(height: 12),
          _caption(s, 'الأوردرات'),
          SizedBox(
            height: padO + h2 + 22,
            child: Stack(clipBehavior: Clip.none, children: [
              Positioned.fill(
                top: padO,
                right: _right,
                child: LineChart(LineChartData(
                  minX: -.5,
                  maxX: n - .5,
                  minY: 0,
                  maxY: aO.hi,
                  gridData: _grid(s, x, aO),
                  borderData: FlBorderData(show: false),
                  titlesData: _titles(s, aO, bottom: _xNames(s, labels, every)),
                  lineTouchData: LineTouchData(
                    touchSpotThreshold: math.max(10, bw / 2 + 2),
                    touchTooltipData: LineTouchTooltipData(
                      getTooltipColor: (_) => s.side,
                      fitInsideHorizontally: true,
                      fitInsideVertically: true,
                      getTooltipItems: (spots) => [for (final p in spots) _lineTip(tip(p.x.round()))],
                    ),
                  ),
                  lineBarsData: [
                    LineChartBarData(
                      spots: [for (var i = 0; i < n; i++) FlSpot(i.toDouble(), orders(i))],
                      color: x.o,
                      barWidth: 2,
                      isStrokeJoinRound: true,
                      isStrokeCapRound: true,
                      dotData: FlDotData(show: n <= 16, getDotPainter: (_, _, _, _) => FlDotCirclePainter(radius: 3.2, color: x.o, strokeWidth: 2, strokeColor: s.card)),
                    ),
                  ],
                )),
              ),
              for (final i in {maxO, n - 1})
                if (i >= 0 && orders(i) > 0) _valueAt(s, cx(i), padO + h2 * (1 - orders(i) / aO.hi) - 4, fmt(orders(i))),
            ]),
          ),
        ]),
      );
    });
  }
}

/// the products' sales over time, stacked with 2 px between the parts. [rows]: [day, v0, v1, …]; [colors]: one per part drawn
class MixBars extends StatelessWidget {
  final List<List> rows;
  final List<Color> colors;
  final List<String> labels;
  final TipLines Function(int i) tip;
  final bool months;
  const MixBars({super.key, required this.rows, required this.colors, required this.labels, required this.tip, this.months = false});

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context), x = Sx.of(context);
    final n = rows.length, k = colors.length;
    if (n == 0) return const SizedBox.shrink();
    double part(int i, int j) => j + 1 < rows[i].length ? (rows[i][j + 1] as num).toDouble() : 0;
    final tot = [for (var i = 0; i < n; i++) [for (var j = 0; j < k; j++) part(i, j)].fold(0.0, (a, b) => a + b)];
    var maxI = 0;
    for (var i = 1; i < n; i++) {
      if (tot[i] > tot[maxI]) maxI = i;
    }
    final ax = niceAxis(0, n == 0 ? 0 : tot[maxI], 4, whole: true);
    return LayoutBuilder(builder: (context, box) {
      const pad = 20.0, h = 180.0;
      final w = box.maxWidth - _left - _right, bw = w / math.max(n, 1), cw = (bw * .62).clamp(3.0, 24.0);
      final every = (n / math.max(3, (w / (months ? 56 : 74)).floor())).ceil();
      final gap = 2 * ax.hi / h;   // 2 px in the chart's units
      double cx(int i) => _left + bw * i + bw / 2;
      final marks = n <= 8 ? {for (var i = 0; i < n; i++) i} : {maxI, n - 1};
      BarChartGroupData group(int i) {
        final items = <BarChartRodStackItem>[];
        var at = 0.0;
        for (var j = 0; j < k; j++) {
          final v = part(i, j);
          if (v <= 0) continue;
          final from = at + (items.isEmpty ? 0 : gap);
          if (at + v > from) items.add(BarChartRodStackItem(from, at + v, colors[j]));
          at += v;
        }
        return BarChartGroupData(x: i, barRods: [_col(tot[i], cw, Colors.transparent, ax.hi, stack: items)]);
      }

      return Directionality(
        textDirection: TextDirection.ltr,
        child: SizedBox(
          height: pad + h + 22,
          child: Stack(clipBehavior: Clip.none, children: [
            Positioned.fill(
              top: pad,
              right: _right,
              child: BarChart(BarChartData(
                minY: 0,
                maxY: ax.hi,
                alignment: BarChartAlignment.spaceAround,
                gridData: _grid(s, x, ax),
                borderData: FlBorderData(show: false),
                titlesData: _titles(s, ax, bottom: _xNames(s, labels, every)),
                barTouchData: BarTouchData(
                  allowTouchBarBackDraw: true,
                  touchExtraThreshold: EdgeInsets.symmetric(horizontal: math.max(0, (bw - cw) / 2)),
                  touchTooltipData: BarTouchTooltipData(
                    getTooltipColor: (_) => s.side,
                    fitInsideHorizontally: true,
                    fitInsideVertically: true,
                    getTooltipItem: (g, gi, rod, ri) => _barTip(tip(g.x)),
                  ),
                ),
                barGroups: [for (var i = 0; i < n; i++) group(i)],
              )),
            ),
            for (final i in marks)
              if (tot[i] > 0) _valueAt(s, cx(i), pad + h * (1 - tot[i] / ax.hi), shortNum(tot[i])),
          ]),
        ),
      );
    });
  }
}

/// one part of the ring: its name, the pieces, the money, its colour
typedef RingPart = (String name, int qty, double sales, Color color);

/// the products' share of the pieces sold: a ring with the total inside, 2 px between the parts; a tap shows one part in the middle
class MixRing extends StatefulWidget {
  final List<RingPart> parts;
  final String Function(int) pieces;   // 12 -> "١٢ قطعة"
  final String Function(double) money;
  const MixRing({super.key, required this.parts, required this.pieces, required this.money});
  @override
  State<MixRing> createState() => _MixRingState();
}

class _MixRingState extends State<MixRing> {
  int on = -1;
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final parts = widget.parts;
    final tot = parts.fold<int>(0, (a, p) => a + p.$2);
    String share(int v) => tot > 0 ? pct(v * 100 / tot, 1) : '—';
    final sel = on >= 0 && on < parts.length ? parts[on] : null;
    final ring = SizedBox(
      width: 160,
      height: 160,
      child: Stack(alignment: Alignment.center, children: [
        PieChart(PieChartData(
          sectionsSpace: parts.length > 1 ? 2 : 0,
          centerSpaceRadius: 50,
          startDegreeOffset: -90,
          pieTouchData: PieTouchData(touchCallback: (e, r) {
            if (e is! FlTapUpEvent) return;
            final i = r?.touchedSection?.touchedSectionIndex ?? -1;
            setState(() => on = i == on ? -1 : i);
          }),
          sections: [
            for (var i = 0; i < parts.length; i++) PieChartSectionData(value: parts[i].$2.toDouble(), color: parts[i].$4, radius: i == on ? 27 : 22, showTitle: false),
          ],
        )),
        IgnorePointer(
          child: SizedBox(
            width: 90,
            child: sel == null
                ? Column(mainAxisSize: MainAxisSize.min, children: [
                    Text(fmt(tot), style: const TextStyle(fontSize: 24, fontWeight: FontWeight.w800, height: 1.2)),
                    Text('قطعة', style: TextStyle(fontSize: 12, color: s.muted)),
                  ])
                : Column(mainAxisSize: MainAxisSize.min, children: [
                    Text(share(sel.$2), style: const TextStyle(fontSize: 19, fontWeight: FontWeight.w800, height: 1.2)),
                    Text(sel.$1, maxLines: 2, overflow: TextOverflow.ellipsis, textAlign: TextAlign.center, style: const TextStyle(fontSize: 11.5, height: 1.3)),
                  ]),
          ),
        ),
      ]),
    );
    final list = Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      for (var i = 0; i < parts.length; i++)
        InkWell(
          borderRadius: BorderRadius.circular(8),
          onTap: () => setState(() => on = i == on ? -1 : i),
          child: Padding(
            padding: const EdgeInsets.symmetric(vertical: 5, horizontal: 2),
            child: Row(children: [
              Container(width: 10, height: 10, decoration: BoxDecoration(color: parts[i].$4, borderRadius: BorderRadius.circular(3))),
              const SizedBox(width: 8),
              Expanded(child: Text(parts[i].$1, maxLines: 1, overflow: TextOverflow.ellipsis, style: TextStyle(fontSize: 13.5, fontWeight: i == on ? FontWeight.w700 : FontWeight.w400))),
              const SizedBox(width: 8),
              Text(share(parts[i].$2), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 13.5)),
              SizedBox(width: 44, child: Text(fmt(parts[i].$2), textAlign: TextAlign.end, style: TextStyle(color: s.muted, fontSize: 12))),
            ]),
          ),
        ),
      if (sel != null)
        Padding(padding: const EdgeInsets.only(top: 4), child: Text('${sel.$1}: ${widget.pieces(sel.$2)} · مبيعات ${widget.money(sel.$3)}', style: TextStyle(color: s.muted, fontSize: 12.5))),
    ]);
    return LayoutBuilder(
      builder: (context, box) => box.maxWidth >= 420
          ? Row(children: [ring, const SizedBox(width: 18), Expanded(child: list)])
          : Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [Center(child: ring), const SizedBox(height: 12), list]),
    );
  }
}

/// the orders' state: one bar, its share on each part where it fits (a tap says its numbers), and the legend under it
class StateBar extends StatelessWidget {
  final List<Json> parts;   // [{k, n, egp}]
  final String Function(int) orders;
  final String Function(double) money;
  const StateBar({super.key, required this.parts, required this.orders, required this.money});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final on = parts.where((x) => x.i('n') > 0).toList();
    final tot = on.fold<int>(0, (a, x) => a + x.i('n'));
    if (tot == 0) return Text('مفيش أوردرات في الفترة دي.', style: TextStyle(color: s.muted));
    String share(int v) => pct(v * 100 / tot, 1);
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      ClipRRect(
        borderRadius: BorderRadius.circular(8),
        child: SizedBox(
          height: 28,
          child: Row(children: [
            for (var i = 0; i < on.length; i++) ...[
              if (i > 0) const SizedBox(width: 2),
              Expanded(
                flex: on[i].i('n'),
                child: Tooltip(
                  triggerMode: TooltipTriggerMode.tap,
                  message: '${statusLook(s, on[i].s('k')).$1} ${statusLook(s, on[i].s('k')).$2}: ${orders(on[i].i('n'))} (${share(on[i].i('n'))}) · قيمتهم ${money(on[i].n('egp'))}',
                  child: Container(
                    color: statusLook(s, on[i].s('k')).$3,
                    alignment: Alignment.center,
                    child: on[i].i('n') / tot >= .09
                        ? Text(share(on[i].i('n')), maxLines: 1, overflow: TextOverflow.clip, style: const TextStyle(color: Colors.white, fontSize: 11.5, fontWeight: FontWeight.w700))
                        : null,
                  ),
                ),
              ),
            ],
          ]),
        ),
      ),
      const SizedBox(height: 10),
      for (final x in on)
        Padding(
          padding: const EdgeInsets.symmetric(vertical: 4),
          child: Row(children: [
            Container(width: 10, height: 10, decoration: BoxDecoration(color: statusLook(s, x.s('k')).$3, borderRadius: BorderRadius.circular(3))),
            const SizedBox(width: 8),
            Text('${statusLook(s, x.s('k')).$1} ${statusLook(s, x.s('k')).$2}'),
            const SizedBox(width: 8),
            Expanded(child: Text(money(x.n('egp')), maxLines: 1, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 12.5))),
            Text(fmt(x.i('n')), style: const TextStyle(fontWeight: FontWeight.w700)),
          ]),
        ),
    ]);
  }
}

/// the colour keys of a chart
Widget legend(List<(Color, String)> keys) => Wrap(spacing: 14, runSpacing: 6, children: [
      for (final k in keys)
        ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: 220),
          child: Row(mainAxisSize: MainAxisSize.min, children: [
            Container(width: 10, height: 10, decoration: BoxDecoration(color: k.$1, borderRadius: BorderRadius.circular(3))),
            const SizedBox(width: 6),
            Flexible(child: Text(k.$2, maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontSize: 12.5))),
          ]),
        ),
    ]);

/// the 12 months: sales, and the profit (green) or loss (red) beside it when known
class MonthsBars extends StatelessWidget {
  final List<Json> months;
  final bool profit;
  final String cur;
  const MonthsBars({super.key, required this.months, required this.profit, required this.cur});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context), x = Sx.of(context);
    final vals = <double>[0];
    for (final m in months) {
      vals.add(m.n('sales'));
      if (profit && m.has('profit')) vals.add(m.n('profit'));
    }
    final ax = niceAxis(vals.reduce(math.min), vals.reduce(math.max), 4, whole: true);
    return LayoutBuilder(builder: (context, box) {
      final bw = (box.maxWidth - _left - _right) / math.max(months.length, 1);
      final one = math.min(profit ? 14.0 : 24.0, (bw - 6) / (profit ? 2 : 1)).clamp(3.0, 24.0);
      final r = Radius.circular(math.min(4, one / 2));
      return Directionality(
        textDirection: TextDirection.ltr,
        child: SizedBox(
          height: 218,
          child: Padding(
            padding: const EdgeInsets.only(right: _right, top: 8),
            child: BarChart(BarChartData(
              maxY: ax.hi,
              minY: ax.lo,
              alignment: BarChartAlignment.spaceAround,
              gridData: _grid(s, x, ax),
              borderData: FlBorderData(show: false),
              titlesData: _titles(s, ax, bottom: (v, meta) {
                final i = v.toInt();
                if (i < 0 || i >= months.length) return const SizedBox.shrink();
                return SideTitleWidget(meta: meta, child: Text(arDigits('${int.tryParse(months[i].s('m').split('-').last) ?? 0}'), style: _axisStyle(s)));
              }),
              barTouchData: BarTouchData(
                allowTouchBarBackDraw: true,
                touchTooltipData: BarTouchTooltipData(
                  getTooltipColor: (_) => s.side,
                  fitInsideHorizontally: true,
                  fitInsideVertically: true,
                  getTooltipItem: (g, gi, rod, ri) {
                    final m = months[g.x];
                    return _barTip([
                      (null, monthYear(m.s('m'))),
                      (x.v, 'المبيعات: ${fmt(m.n('sales').round())} $cur'),
                      if (profit && m.has('profit'))
                        (m.n('profit') < 0 ? s.err : s.ok, '${m.n('profit') < 0 ? 'خسارة' : 'مكسب'}: ${fmt(m.n('profit').abs().round())} $cur${m.b('sure') ? '' : ' (تقريبي)'}'),
                      (null, '${fmt(m.i('orders'))} أوردر'),
                    ]);
                  },
                ),
              ),
              barGroups: [
                for (var i = 0; i < months.length; i++)
                  BarChartGroupData(x: i, barsSpace: 2, barRods: [
                    BarChartRodData(
                      toY: months[i].n('sales'),
                      color: x.v,
                      width: one,
                      borderRadius: BorderRadius.vertical(top: r),
                      backDrawRodData: BackgroundBarChartRodData(show: true, fromY: ax.lo, toY: ax.hi, color: Colors.transparent),
                    ),
                    if (profit)
                      BarChartRodData(
                        toY: months[i].n('profit'),
                        color: months[i].n('profit') < 0 ? s.err : s.ok,
                        width: one,
                        borderRadius: months[i].n('profit') < 0 ? BorderRadius.vertical(bottom: r) : BorderRadius.vertical(top: r),
                      ),
                  ]),
              ],
            )),
          ),
        ),
      );
    });
  }
}

/// "2026-11" -> "نوفمبر ٢٠٢٦"
String monthYear(String ym) {
  final p = ym.split('-');
  final m = p.length > 1 ? int.tryParse(p[1]) ?? 0 : 0;
  return m >= 1 && m <= 12 ? arDigits('${months[m - 1]} ${p[0]}') : ym;
}

/// the orders by hour (Cairo time), 0 to 23
class HourBars extends StatelessWidget {
  final List<int> hours;
  const HourBars({super.key, required this.hours});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context), x = Sx.of(context);
    final top = math.max(1, hours.fold<int>(0, math.max)).toDouble();
    return SizedBox(
      height: 130,
      child: Directionality(
        textDirection: TextDirection.ltr,
        child: BarChart(BarChartData(
          maxY: top,
          alignment: BarChartAlignment.spaceBetween,
          gridData: const FlGridData(show: false),
          borderData: FlBorderData(show: false),
          titlesData: FlTitlesData(
            leftTitles: _none,
            rightTitles: _none,
            topTitles: _none,
            bottomTitles: AxisTitles(
              sideTitles: SideTitles(
                showTitles: true,
                reservedSize: 20,
                getTitlesWidget: (v, meta) => v.toInt() % 3 == 0 ? SideTitleWidget(meta: meta, child: Text(arDigits('${v.toInt()}'), style: _axisStyle(s))) : const SizedBox.shrink(),
              ),
            ),
          ),
          barTouchData: BarTouchData(
            allowTouchBarBackDraw: true,
            touchTooltipData: BarTouchTooltipData(
              getTooltipColor: (_) => s.side,
              fitInsideHorizontally: true,
              fitInsideVertically: true,
              getTooltipItem: (g, gi, rod, ri) => BarTooltipItem(arDigits('الساعة ${g.x}: ${rod.toY.round()} أوردر'), _tipHead, textDirection: TextDirection.rtl),
            ),
          ),
          barGroups: [
            for (var i = 0; i < hours.length; i++)
              BarChartGroupData(x: i, barRods: [
                BarChartRodData(
                  toY: hours[i].toDouble(),
                  color: x.v,
                  width: 7,
                  borderRadius: const BorderRadius.vertical(top: Radius.circular(3)),
                  backDrawRodData: BackgroundBarChartRodData(show: true, toY: top, color: Colors.transparent),
                ),
              ]),
          ],
        )),
      ),
    );
  }
}

/// a list as bars: name, the bar, the numbers (sources, cities, weekdays)
class HBars extends StatelessWidget {
  final List<(String, double, String, Color?)> rows;
  const HBars(this.rows, {super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context), x = Sx.of(context);
    final top = rows.fold<double>(1, (a, r) => math.max(a, r.$2));
    return Column(children: [
      for (final r in rows)
        Padding(
          padding: const EdgeInsets.symmetric(vertical: 5),
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Row(children: [
              Expanded(child: Text(r.$1, maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontSize: 14))),
              const SizedBox(width: 8),
              Text(r.$3, style: TextStyle(color: s.muted, fontSize: 12.5)),
            ]),
            const SizedBox(height: 4),
            ClipRRect(
              borderRadius: BorderRadius.circular(99),
              child: LinearProgressIndicator(value: r.$2 / top, minHeight: 9, backgroundColor: x.vs, color: r.$4 ?? x.v),
            ),
          ]),
        ),
    ]);
  }
}

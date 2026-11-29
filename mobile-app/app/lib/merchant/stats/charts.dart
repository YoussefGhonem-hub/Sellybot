// The charts of «تحليلات متجري» (the web draws the same in SVG): sales over time, the 12 months with profit, the hours,
// the statuses' ring, and plain bars for lists (sources, cities, weekdays). Tap a bar or a point to see its numbers.
import 'dart:math' as math;

import 'package:fl_chart/fl_chart.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';

/// 12500 -> "١٢٫٥ ألف" for the axes
String shortNum(double v) {
  final a = v.abs();
  if (a >= 1e6) return '${fmt(v / 1e6, 1)} م';
  if (a >= 1e4) return '${fmt((v / 1e3).round())} ألف';
  return fmt(v.round());
}

double _nice(double max) {
  if (max <= 0) return 1;
  final p = math.pow(10, (math.log(max) / math.ln10).floor()).toDouble(), f = max / p;
  return (f <= 1 ? 1 : f <= 2 ? 2 : f <= 5 ? 5 : 10) * p;
}

TextStyle _axis(Sb s) => TextStyle(fontSize: 10.5, color: s.muted, fontFamily: 'Plex');
const _tip = TextStyle(color: Colors.white, fontFamily: 'Plex', fontSize: 12.5, fontWeight: FontWeight.w600);

Widget legend(List<(Color, String)> keys) => Wrap(spacing: 14, runSpacing: 6, children: [
      for (final k in keys)
        Row(mainAxisSize: MainAxisSize.min, children: [
          Container(width: 10, height: 10, decoration: BoxDecoration(color: k.$1, borderRadius: BorderRadius.circular(3))),
          const SizedBox(width: 6),
          Text(k.$2, style: const TextStyle(fontSize: 12.5)),
        ]),
    ]);

/// sales (filled) and what was delivered (a line), one point per day / week / month
class SalesLine extends StatelessWidget {
  final List<String> labels, tips;
  final List<double> sales, got;
  const SalesLine({super.key, required this.labels, required this.sales, required this.got, required this.tips});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final top = _nice([...sales, ...got, 1.0].reduce(math.max));
    final every = math.max(1, (labels.length / 5).ceil());
    LineChartBarData line(List<double> v, Color c, bool fill) => LineChartBarData(
          spots: [for (var i = 0; i < v.length; i++) FlSpot(i.toDouble(), v[i])],
          isCurved: true,
          preventCurveOverShooting: true,
          color: c,
          barWidth: fill ? 2 : 2.6,
          dotData: FlDotData(show: v.length <= 14),
          belowBarData: BarAreaData(show: fill, color: c.withValues(alpha: .16)),
        );
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      SizedBox(
        height: 200,
        child: Directionality(
          textDirection: TextDirection.ltr,   // time runs left to right, like the web's chart
          child: LineChart(LineChartData(
            minY: 0,
            maxY: top,
            gridData: FlGridData(show: true, drawVerticalLine: false, horizontalInterval: top / 4, getDrawingHorizontalLine: (_) => FlLine(color: s.line, strokeWidth: 1)),
            borderData: FlBorderData(show: false),
            titlesData: FlTitlesData(
              rightTitles: const AxisTitles(sideTitles: SideTitles(showTitles: false)),
              topTitles: const AxisTitles(sideTitles: SideTitles(showTitles: false)),
              leftTitles: AxisTitles(
                sideTitles: SideTitles(
                  showTitles: true,
                  reservedSize: 44,
                  interval: top / 4,
                  getTitlesWidget: (v, meta) => SideTitleWidget(meta: meta, child: Text(shortNum(v), style: _axis(s))),
                ),
              ),
              bottomTitles: AxisTitles(
                sideTitles: SideTitles(
                  showTitles: true,
                  reservedSize: 24,
                  interval: 1,
                  getTitlesWidget: (v, meta) {
                    final i = v.toInt();
                    if (i < 0 || i >= labels.length || i % every != 0 || v != i.toDouble()) return const SizedBox.shrink();
                    return SideTitleWidget(meta: meta, child: Text(labels[i], style: _axis(s)));
                  },
                ),
              ),
            ),
            lineTouchData: LineTouchData(
              touchTooltipData: LineTouchTooltipData(
                getTooltipColor: (_) => s.side,
                fitInsideHorizontally: true,
                fitInsideVertically: true,
                getTooltipItems: (spots) => [
                  for (final p in spots) p.barIndex == 0 ? LineTooltipItem(tips[p.x.toInt()], _tip, textDirection: TextDirection.rtl) : null,
                ],
              ),
            ),
            lineBarsData: [line(sales, s.brand, true), line(got, s.ok, false)],
          )),
        ),
      ),
      const SizedBox(height: 8),
      legend([(s.brand, 'المبيعات'), (s.ok, 'اللي اتسلّم')]),
    ]);
  }
}

/// the 12 months: sales, and the profit (green) or loss (red) beside it when known
class MonthsBars extends StatelessWidget {
  final List<Json> months;
  final bool profit;
  final String cur;
  const MonthsBars({super.key, required this.months, required this.profit, required this.cur});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final vals = <double>[1];
    for (final m in months) {
      vals.add(m.n('sales'));
      if (profit) vals.add(m.n('profit'));
    }
    final top = _nice(vals.reduce(math.max)), low = vals.reduce(math.min) < 0 ? -_nice(-vals.reduce(math.min)) : 0.0;
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      SizedBox(
        height: 210,
        child: Directionality(
          textDirection: TextDirection.ltr,
          child: BarChart(BarChartData(
            maxY: top,
            minY: low,
            alignment: BarChartAlignment.spaceAround,
            gridData: FlGridData(show: true, drawVerticalLine: false, horizontalInterval: (top - low) / 4, getDrawingHorizontalLine: (_) => FlLine(color: s.line, strokeWidth: 1)),
            borderData: FlBorderData(show: false),
            titlesData: FlTitlesData(
              rightTitles: const AxisTitles(sideTitles: SideTitles(showTitles: false)),
              topTitles: const AxisTitles(sideTitles: SideTitles(showTitles: false)),
              leftTitles: AxisTitles(
                sideTitles: SideTitles(
                  showTitles: true,
                  reservedSize: 44,
                  interval: (top - low) / 4,
                  getTitlesWidget: (v, meta) => SideTitleWidget(meta: meta, child: Text(shortNum(v), style: _axis(s))),
                ),
              ),
              bottomTitles: AxisTitles(
                sideTitles: SideTitles(
                  showTitles: true,
                  reservedSize: 22,
                  getTitlesWidget: (v, meta) {
                    final i = v.toInt();
                    if (i < 0 || i >= months.length) return const SizedBox.shrink();
                    return SideTitleWidget(meta: meta, child: Text(arDigits('${int.tryParse(months[i].s('m').split('-').last) ?? 0}'), style: _axis(s)));
                  },
                ),
              ),
            ),
            barTouchData: BarTouchData(
              touchTooltipData: BarTouchTooltipData(
                getTooltipColor: (_) => s.side,
                fitInsideHorizontally: true,
                fitInsideVertically: true,
                getTooltipItem: (g, gi, rod, ri) {
                  final m = months[g.x];
                  final name = months[g.x].s('m');
                  final mn = monthYear(name);
                  final t = ri == 0
                      ? '$mn\nمبيعات ${fmt(m.n('sales').round())} $cur'
                      : '$mn\n${m.n('profit') < 0 ? 'خسارة' : 'مكسب'} ${fmt(m.n('profit').abs().round())} $cur${m.b('sure') ? '' : ' (تقريبي)'}';
                  return BarTooltipItem(t, _tip, textDirection: TextDirection.rtl);
                },
              ),
            ),
            barGroups: [
              for (var i = 0; i < months.length; i++)
                BarChartGroupData(x: i, barsSpace: 2, barRods: [
                  BarChartRodData(toY: months[i].n('sales'), color: s.brand, width: profit ? 8 : 14, borderRadius: const BorderRadius.vertical(top: Radius.circular(3))),
                  if (profit)
                    BarChartRodData(
                        toY: months[i].n('profit'),
                        color: months[i].n('profit') < 0 ? s.err : s.ok,
                        width: 8,
                        borderRadius: months[i].n('profit') < 0 ? const BorderRadius.vertical(bottom: Radius.circular(3)) : const BorderRadius.vertical(top: Radius.circular(3))),
                ]),
            ],
          )),
        ),
      ),
      const SizedBox(height: 8),
      legend([(s.brand, 'المبيعات'), if (profit) (s.ok, 'المكسب'), if (profit) (s.err, 'الخسارة')]),
    ]);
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
    final s = Sb.of(context);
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
            leftTitles: const AxisTitles(sideTitles: SideTitles(showTitles: false)),
            rightTitles: const AxisTitles(sideTitles: SideTitles(showTitles: false)),
            topTitles: const AxisTitles(sideTitles: SideTitles(showTitles: false)),
            bottomTitles: AxisTitles(
              sideTitles: SideTitles(
                showTitles: true,
                reservedSize: 20,
                getTitlesWidget: (v, meta) => v.toInt() % 3 == 0 ? SideTitleWidget(meta: meta, child: Text(arDigits('${v.toInt()}'), style: _axis(s))) : const SizedBox.shrink(),
              ),
            ),
          ),
          barTouchData: BarTouchData(
            touchTooltipData: BarTouchTooltipData(
              getTooltipColor: (_) => s.side,
              fitInsideHorizontally: true,
              fitInsideVertically: true,
              getTooltipItem: (g, gi, rod, ri) => BarTooltipItem(arDigits('الساعة ${g.x}: ${rod.toY.round()} أوردر'), _tip, textDirection: TextDirection.rtl),
            ),
          ),
          barGroups: [
            for (var i = 0; i < hours.length; i++)
              BarChartGroupData(x: i, barRods: [BarChartRodData(toY: hours[i].toDouble(), color: s.brand, width: 7, borderRadius: const BorderRadius.vertical(top: Radius.circular(3)))]),
          ],
        )),
      ),
    );
  }
}

/// the orders' statuses in a ring, the count in the middle
class StatusRing extends StatelessWidget {
  final List<(String, int, Color)> parts;
  const StatusRing({super.key, required this.parts});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final tot = parts.fold<int>(0, (a, p) => a + p.$2);
    return SizedBox(
      width: 130,
      height: 130,
      child: Stack(alignment: Alignment.center, children: [
        PieChart(PieChartData(
          sectionsSpace: 2,
          centerSpaceRadius: 42,
          startDegreeOffset: -90,
          sections: tot == 0
              ? [PieChartSectionData(value: 1, color: s.soft, radius: 20, showTitle: false)]
              : [for (final p in parts) if (p.$2 > 0) PieChartSectionData(value: p.$2.toDouble(), color: p.$3, radius: 20, showTitle: false)],
        )),
        Column(mainAxisSize: MainAxisSize.min, children: [
          Text(fmt(tot), style: const TextStyle(fontSize: 20, fontWeight: FontWeight.w700)),
          Text('أوردر', style: TextStyle(fontSize: 11.5, color: s.muted)),
        ]),
      ]),
    );
  }
}

/// a list as bars: name, the bar, the numbers (sources, cities, weekdays)
class HBars extends StatelessWidget {
  final List<(String, double, String, Color?)> rows;
  const HBars(this.rows, {super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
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
              child: LinearProgressIndicator(value: r.$2 / top, minHeight: 8, backgroundColor: s.soft, color: r.$4 ?? s.brand),
            ),
          ]),
        ),
    ]);
  }
}

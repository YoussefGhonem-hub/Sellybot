// Bars by month, two per month (like the web's «الإيرادات مقابل تكلفة Claude»). Tap a bar to see its value (no hover on a phone).
import 'package:fl_chart/fl_chart.dart';
import 'package:material_ui/material_ui.dart';

import 'kit.dart';

/// "2026-11" -> "نوفمبر"
String monthName(String ym) {
  final p = ym.split('-');
  final m = p.length > 1 ? int.tryParse(p[1]) ?? 0 : 0;
  return m >= 1 && m <= 12 ? months[m - 1] : ym;
}

class MonthBars extends StatelessWidget {
  final List<String> monthsYm;
  final List<double> a, b;
  final String aLabel, bLabel;
  final String Function(double) format;
  final Color? aColor, bColor;
  const MonthBars({super.key, required this.monthsYm, required this.a, required this.b, required this.aLabel, required this.bLabel, required this.format, this.aColor, this.bColor});

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final ca = aColor ?? s.brand, cb = bColor ?? s.muted.withValues(alpha: .55);
    var top = 1.0;
    for (final v in [...a, ...b]) {
      if (v > top) top = v;
    }
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      Row(children: [
        _key(ca, aLabel),
        const SizedBox(width: 14),
        _key(cb, bLabel),
      ]),
      const SizedBox(height: 12),
      SizedBox(
        height: 190,
        child: Directionality(
          // months run left to right like the web's chart, the oldest first
          textDirection: TextDirection.ltr,
          child: BarChart(BarChartData(
            maxY: top * 1.15,
            alignment: BarChartAlignment.spaceAround,
            gridData: FlGridData(show: true, drawVerticalLine: false, horizontalInterval: top / 3, getDrawingHorizontalLine: (_) => FlLine(color: s.line, strokeWidth: 1)),
            borderData: FlBorderData(show: false),
            titlesData: FlTitlesData(
              leftTitles: const AxisTitles(sideTitles: SideTitles(showTitles: false)),
              rightTitles: const AxisTitles(sideTitles: SideTitles(showTitles: false)),
              topTitles: const AxisTitles(sideTitles: SideTitles(showTitles: false)),
              bottomTitles: AxisTitles(
                sideTitles: SideTitles(
                  showTitles: true,
                  reservedSize: 26,
                  getTitlesWidget: (v, meta) {
                    final i = v.toInt();
                    if (i < 0 || i >= monthsYm.length) return const SizedBox.shrink();
                    return SideTitleWidget(meta: meta, child: Text(monthName(monthsYm[i]), style: TextStyle(fontSize: 11, color: s.muted, fontFamily: 'Plex')));
                  },
                ),
              ),
            ),
            barTouchData: BarTouchData(
              touchTooltipData: BarTouchTooltipData(
                getTooltipColor: (_) => s.side,
                tooltipBorderRadius: BorderRadius.circular(10),
                fitInsideHorizontally: true,
                fitInsideVertically: true,
                getTooltipItem: (g, gi, rod, ri) => BarTooltipItem('${ri == 0 ? aLabel : bLabel}\n${format(rod.toY)}',
                    const TextStyle(color: Colors.white, fontFamily: 'Plex', fontSize: 12.5, fontWeight: FontWeight.w600), textDirection: TextDirection.rtl),
              ),
            ),
            barGroups: [
              for (var i = 0; i < monthsYm.length; i++)
                BarChartGroupData(x: i, barsSpace: 4, barRods: [
                  BarChartRodData(toY: i < a.length ? a[i] : 0, color: ca, width: 11, borderRadius: const BorderRadius.vertical(top: Radius.circular(4))),
                  BarChartRodData(toY: i < b.length ? b[i] : 0, color: cb, width: 11, borderRadius: const BorderRadius.vertical(top: Radius.circular(4))),
                ]),
            ],
          )),
        ),
      ),
    ]);
  }

  Widget _key(Color c, String t) => Row(mainAxisSize: MainAxisSize.min, children: [
        Container(width: 10, height: 10, decoration: BoxDecoration(color: c, borderRadius: BorderRadius.circular(3))),
        const SizedBox(width: 6),
        Text(t, style: const TextStyle(fontSize: 12.5)),
      ]);
}

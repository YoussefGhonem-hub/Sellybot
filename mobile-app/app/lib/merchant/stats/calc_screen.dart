// /m/calc: «🧮 حاسبة المكسب», the web's calc.js (dashboard «حاسبة المكسب», calculator.html) on the phone, with the same sum (calc.dart).
// What one product really earns a store that sells cash on delivery: out of every 100 orders that come in, how many are delivered,
// returned or cancelled, where each pound of the price goes, the lowest price / the most ad cost / the lowest delivery rate before a loss,
// the month, and a what-if table. Everything is worked out on the phone; the numbers are kept on it (sb.calc).
//   «📥 املاها من أرقام متجري» (plans with "stats"): GET stats.ashx?p=3m → kpi (confirm and delivery rates, the average order, orders a month),
//   and with "statsplus" GET ?a=costs → conf {ship, ret, monthly} («⚙️ حساب المكسب»).
import 'dart:async';
import 'dart:convert';

import 'package:material_ui/material_ui.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../../core/me.dart';
import '../../core/sales.dart';
import '../../ui/kit.dart';
import 'calc.dart';

const _num = TextInputType.numberWithOptions(decimal: true);
String _plain(double n) => arDigits(n == n.roundToDouble() ? n.toInt().toString() : ((n * 100).round() / 100).toString());

/// the parts of a delivered order's price, in the order they're drawn: key, name, light colour, dark colour
const _parts = <(String, String, Color, Color)>[
  ('prod', 'المنتج', Color(0xFF8A6D55), Color(0xFFB8977C)),
  ('ship', 'الشحن والتغليف', Color(0xFFC9A27E), Color(0xFFE3C29F)),
  ('ret', 'المرتجعات', Color(0xFFD99A1C), Color(0xFFD99A1C)),
  ('ads', 'الإعلان', Color(0xFF5B6BD6), Color(0xFF8F9BFF)),
  ('fee', 'العمولة', Color(0xFF9B7FC4), Color(0xFFC2A8EC)),
];
const _retColor = Color(0xFFD99A1C);

class CalcScreen extends StatefulWidget {
  const CalcScreen({super.key});
  @override
  State<CalcScreen> createState() => _CalcScreenState();
}

class _CalcScreenState extends State<CalcScreen> {
  final v = <String, double>{...calcDefaults};
  final ctl = {for (final f in calcFields) f.$1: TextEditingController()};
  String note = '';
  Timer? _keep;

  @override
  void initState() {
    super.initState();
    _fill();
    _load();
  }

  @override
  void dispose() {
    _keep?.cancel();
    for (final c in ctl.values) {
      c.dispose();
    }
    super.dispose();
  }

  // the numbers this phone kept last time
  Future<void> _load() async {
    try {
      final raw = (await SharedPreferences.getInstance()).getString('sb.calc');
      if (raw == null || !mounted) return;
      final saved = jsonDecode(raw);
      if (saved is! Map) return;
      setState(() {
        for (final k in calcDefaults.keys) {
          final x = saved[k];
          if (x is num && x.isFinite) v[k] = x.toDouble();
        }
      });
      _fill();
    } catch (_) {}
  }

  void _save() {
    _keep?.cancel();
    _keep = Timer(const Duration(milliseconds: 300), () async {
      try {
        (await SharedPreferences.getInstance()).setString('sb.calc', jsonEncode(v));
      } catch (_) {}
    });
  }

  /// the boxes show v (after a reset, the store's numbers, or the slider)
  void _fill([String? only]) {
    for (final e in ctl.entries) {
      if (only == null || only == e.key) e.value.text = _plain(v[e.key]!);
    }
  }

  void _typed(String k, String text) {
    final x = readNumber(text) ?? 0;
    setState(() => v[k] = x < 0 ? 0 : x);
    _save();
  }

  void _reset() {
    setState(() {
      v
        ..clear()
        ..addAll(calcDefaults);
      note = '';
    });
    _fill();
    _save();
  }

  // «📥 املاها من أرقام متجري»: the web's calcMine (dashboard.html)
  Future<void> _mine() async {
    final d = asJson(await Api.I.get('stats.ashx', q: {'p': '3m', if (noSales) 'ns': '1'}));
    final k = d.m('kpi');
    if (k.i('orders') == 0) {
      setState(() => note = 'لسه مفيش أوردرات في آخر ٣ شهور نحسب منها. اكتب أرقامك بإيدك.');
      return;
    }
    final w = <String, double>{};
    final orders = k.n('orders'), fin = k.n('delivered') + k.n('returned');
    if (k.has('cancelled')) w['cf'] = ((1 - k.n('cancelled') / orders) * 100).roundToDouble();
    if (fin > 0) w['dl'] = (k.n('delivered') / fin * 100).roundToDouble();
    if (k.n('aov') > 0) w['p'] = k.n('aov').roundToDouble();
    final from = DateTime.tryParse(d.s('from')), to = DateTime.tryParse(d.s('to'));
    final days = from == null || to == null ? 90 : (to.difference(from).inDays + 1).clamp(1, 1000);
    w['m'] = (orders / days * 30).roundToDouble();
    var costs = false;
    if (Me.I.can('statsplus')) {
      try {
        final c = asJson(await Api.I.get('stats.ashx', q: {'a': 'costs'})).m('conf');
        if (c.has('ship')) w['s'] = c.n('ship').toDouble();
        if (c.has('ret')) w['r'] = c.n('ret').toDouble();
        if (c.has('monthly')) w['fx'] = c.n('monthly').toDouble();
        costs = c.has('ship');
      } catch (_) {}
    }
    if (!mounted) return;
    setState(() {
      w.forEach((key, x) {
        if (x.isFinite) v[key] = x < 0 ? 0 : x;
      });
      note = 'اتملت من ${ordersAr(orders)} في آخر ٣ شهور: نسبة التأكيد والتسليم، ومتوسط الأوردر كسعر بيع، وأوردرات الشهر'
          '${costs ? '، ومصاريف الشحن اللي كتبتها في «حساب المكسب»' : ''}. غيّر سعر البيع وتكلفة المنتج للمنتج اللي بتحسبه.';
    });
    _fill();
    _save();
  }

  static String ordersAr(num n) => n == 1 ? 'أوردر واحد' : n == 2 ? 'أوردرين' : '${fmt(n)} ${n <= 10 ? 'أوردرات' : 'أوردر'}';

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final o = calcWork(v);
    return SbPage(
      title: '🧮 حاسبة المكسب',
      actions: [IconButton(tooltip: 'رجّع المثال', icon: const Icon(Icons.restart_alt_rounded), onPressed: _reset)],
      body: Column(children: [
        Expanded(
          child: Items([
            Text('قبل ما تسعّر منتج أو تصرف على إعلان: من كل ١٠٠ أوردر بيجولك كام هيتسلّم، وكل جنيه في السعر بيروح فين.', style: TextStyle(color: s.muted, height: 1.5)),
            if (Me.I.can('stats')) BusyButton('📥 املاها من أرقام متجري', expand: true, onPressed: _mine),
            if (note.isNotEmpty) Note(note, icon: 'ℹ️'),
            for (final g in calcGroups) _group(context, g),
            _result(context, o),
            _dots(context, o),
            _ribbon(context, o),
            _answers(context, o),
            if (o.month != null) _month(context, o),
            _table(context),
            Text('الحساب كله على موبايلك، ومفيش رقم بيتبعت لحد.', textAlign: TextAlign.center, style: TextStyle(color: s.muted, fontSize: 12.5)),
          ]),
        ),
        _bar(context, o),
      ]),
    );
  }

  // ---------- the boxes ----------
  Widget _group(BuildContext context, (String, String) g) {
    final s = Sb.of(context);
    final fields = calcFields.where((f) => f.$5 == g.$1).toList();
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text(g.$2, style: TextStyle(color: s.muted, fontWeight: FontWeight.w600)),
        const SizedBox(height: 10),
        for (var i = 0; i < fields.length; i++) ...[
          if (i > 0) const SizedBox(height: 12),
          g.$1 == 'rate' ? _rate(context, fields[i]) : _box(fields[i]),
        ],
      ]),
    );
  }

  Widget _box((String, String, String, String, String) f) => TextField(
        key: ValueKey('calc-${f.$1}'),
        controller: ctl[f.$1],
        keyboardType: _num,
        textInputAction: TextInputAction.next,
        onChanged: (t) => _typed(f.$1, t),
        onTapOutside: (_) => FocusScope.of(context).unfocus(),
        decoration: InputDecoration(labelText: f.$2, helperText: f.$3, helperMaxLines: 2, suffixText: f.$4),
      );

  Widget _rate(BuildContext context, (String, String, String, String, String) f) {
    final s = Sb.of(context);
    final x = v[f.$1]!;
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      Text(f.$2, style: const TextStyle(fontWeight: FontWeight.w600)),
      Text(f.$3, style: TextStyle(color: s.muted, fontSize: 12.5)),
      Row(children: [
        Expanded(
          child: Slider(
            value: x.clamp(10, 100).toDouble(),
            min: 10,
            max: 100,
            divisions: 90,
            label: pct(x),
            onChanged: (n) {
              setState(() => v[f.$1] = n.roundToDouble());
              _fill(f.$1);
              _save();
            },
          ),
        ),
        SizedBox(
          width: 92,
          child: TextField(
            key: ValueKey('calc-${f.$1}'),
            controller: ctl[f.$1],
            keyboardType: _num,
            textAlign: TextAlign.center,
            onChanged: (t) => _typed(f.$1, t),
            onTapOutside: (_) => FocusScope.of(context).unfocus(),
            decoration: const InputDecoration(suffixText: '٪', isDense: true),
          ),
        ),
      ]),
    ]);
  }

  // ---------- the result ----------
  Widget _result(BuildContext context, CalcResult o) {
    final s = Sb.of(context);
    final c = o.good ? s.ok : s.err;
    Widget chip(String t, String b) => Container(
          padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
          decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(99), border: Border.all(color: s.line)),
          child: Text.rich(TextSpan(children: [TextSpan(text: '$t '), TextSpan(text: b, style: const TextStyle(fontWeight: FontWeight.w700))]), style: const TextStyle(fontSize: 13)),
        );
    return CardBox(
      color: Color.alphaBlend(c.withValues(alpha: .08), s.card),
      border: c.withValues(alpha: .35),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Text(o.del < .5 ? 'مفيش أوردرات بتتسلّم بالأرقام دي' : o.good ? 'هتكسب في كل أوردر يتسلّم' : 'هتخسر في كل أوردر يتسلّم', style: TextStyle(color: s.muted)),
        Text(o.perDel == null ? '—' : money(o.perDel), key: const ValueKey('calc-big'), style: TextStyle(fontSize: 34, fontWeight: FontWeight.w800, color: c, height: 1.25)),
        const SizedBox(height: 8),
        Wrap(spacing: 8, runSpacing: 8, children: [
          chip('هامش الربح', o.margin == null ? '—' : pct(o.margin! * 100, 1)),
          chip('من كل ١٠٠ أوردر', money(o.profit)),
          if (o.roas != null) chip('كل جنيه إعلان جاب', '${fmt(o.roas, 1)} ج.م'),
        ]),
      ]),
    );
  }

  // the 100 orders: delivered, returned, cancelled
  Widget _dots(BuildContext context, CalcResult o) {
    final s = Sb.of(context);
    final nd = o.del.round(), nc = o.conf.round(), nr = (nc - nd).clamp(0, calcN);
    final idle = s.muted.withValues(alpha: .3);
    Widget leg(Color c, String t, int n) => Row(mainAxisSize: MainAxisSize.min, children: [
          Container(width: 10, height: 10, decoration: BoxDecoration(color: c, borderRadius: BorderRadius.circular(3))),
          const SizedBox(width: 6),
          Flexible(
            child: Text.rich(TextSpan(children: [
              TextSpan(text: '$t ', style: TextStyle(color: s.muted)),
              TextSpan(text: fmt(n), style: const TextStyle(fontWeight: FontWeight.w700)),
            ]), style: const TextStyle(fontSize: 13)),
          ),
        ]);
    return Section(
      title: 'كل ١٠٠ أوردر بيجولك',
      sub: 'الإعلان بتدفعه على الـ ١٠٠ كلهم',
      children: [
        CardBox(
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Semantics(
              label: 'من ١٠٠ أوردر: ${fmt(nd)} اتسلّموا، ${fmt(nr)} رجعوا، ${fmt(calcN - nc)} اتلغوا أو ماتأكدوش',
              child: LayoutBuilder(builder: (context, box) {
                const per = 20, gap = 4.0;
                final side = (box.maxWidth - gap * (per - 1)) / per;
                return Wrap(spacing: gap, runSpacing: gap, children: [
                  for (var i = 0; i < calcN; i++)
                    AnimatedContainer(
                      duration: const Duration(milliseconds: 300),
                      width: side,
                      height: side,
                      decoration: BoxDecoration(color: i < nd ? s.ok : i < nd + nr ? _retColor : idle, borderRadius: BorderRadius.circular(side * .25)),
                    ),
                ]);
              }),
            ),
            const SizedBox(height: 10),
            Wrap(spacing: 14, runSpacing: 6, children: [leg(s.ok, 'اتسلّم', nd), leg(_retColor, 'رجع', nr), leg(idle, 'اتلغى أو ماتأكدش', calcN - nc)]),
          ]),
        ),
      ],
    );
  }

  // where the price of one delivered order goes
  Widget _ribbon(BuildContext context, CalcResult o) {
    final s = Sb.of(context);
    final dark = Theme.of(context).brightness == Brightness.dark;
    if (o.del <= 0) return const SizedBox.shrink();
    final per = {'prod': o.prod / o.del, 'ship': o.ship / o.del, 'ret': o.retc / o.del, 'ads': o.ads / o.del, 'fee': o.fee / o.del};
    final cost = per.values.fold<double>(0, (a, b) => a + b);
    final good = o.good;
    Widget row(Color c, String t, double x, {bool bold = false, Color? valueColor}) => Padding(
          padding: const EdgeInsets.symmetric(vertical: 4),
          child: Row(children: [
            Container(width: 10, height: 10, decoration: BoxDecoration(color: c, borderRadius: BorderRadius.circular(2))),
            const SizedBox(width: 8),
            Expanded(child: Text(t, style: TextStyle(fontWeight: bold ? FontWeight.w700 : FontWeight.w400))),
            Text(money(x), style: TextStyle(fontWeight: FontWeight.w700, color: valueColor)),
          ]),
        );
    return Section(
      title: 'سعر الأوردر المتسلّم بيروح فين',
      sub: good ? 'من ${money(o.pin)}' : 'المصاريف عدّت السعر، والمخطط هو خسارتك',
      children: [
        CardBox(
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            SizedBox(
              height: 44,
              child: CustomPaint(
                painter: _Ribbon(
                  parts: [for (final p in _parts) (per[p.$1]!, dark ? p.$4 : p.$3)],
                  price: o.pin,
                  cost: cost,
                  ok: s.ok,
                  bad: s.err,
                  mark: s.ink,
                  back: s.soft,
                  rtl: Directionality.of(context) == TextDirection.rtl,
                ),
              ),
            ),
            const SizedBox(height: 10),
            for (final p in _parts) row(dark ? p.$4 : p.$3, p.$2, per[p.$1]!),
            Divider(color: s.line),
            row(good ? s.ok : s.err, good ? 'مكسبك' : 'خسارتك', o.pin - cost, bold: true, valueColor: good ? s.ok : s.err),
          ]),
        ),
      ],
    );
  }

  // the three answers
  Widget _answers(BuildContext context, CalcResult o) {
    final s = Sb.of(context);
    final p = v['p']!, a = v['a']!, dl = v['dl']!;
    final beD = o.beD == null ? null : o.beD! * 100;
    Widget ans(String t, String b, String em) => CardBox(
          color: s.soft,
          child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(t, style: TextStyle(color: s.muted, fontSize: 13)),
                if (em.isNotEmpty) Text(em, style: TextStyle(color: s.muted, fontSize: 12)),
              ]),
            ),
            const SizedBox(width: 10),
            Text(b, style: const TextStyle(fontSize: 19, fontWeight: FontWeight.w800)),
          ]),
        );
    return Section(title: 'عشان متخسرش', children: [
      ans('أقل سعر تبيع بيه', o.beP == null || o.beP! <= 0 ? '—' : money(o.beP!.ceilToDouble()),
          o.beP == null ? '' : p >= o.beP! ? 'انت فوقه بـ ${money(p - o.beP!)}' : 'زوّد ${money(o.beP! - p)}'),
      ans('أقصى إعلان لكل أوردر', o.maxA <= 0 ? 'مفيش مكان لإعلان' : money(o.maxA.floorToDouble()),
          o.maxA <= 0 ? 'حتى من غير إعلان خسران' : a <= o.maxA ? 'لسه قدامك ${money(o.maxA - a)}' : 'انت فوقه بـ ${money(a - o.maxA)}'),
      ans('أقل نسبة تسليم', beD == null || beD > 100 ? 'مستحيل' : pct(beD.ceilToDouble()),
          beD == null || beD > 100 ? 'حتى لو كله اتسلّم' : dl >= beD ? 'انت فوقها بـ ${fmt(dl - beD)} نقطة' : 'محتاج ${fmt(beD - dl)} نقطة كمان'),
    ]);
  }

  Widget _month(BuildContext context, CalcResult o) {
    final s = Sb.of(context);
    final m = o.month!;
    return Container(
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(borderRadius: BorderRadius.circular(16), border: Border.all(color: s.line, width: 1.5)),
      child: Row(children: [
        Expanded(child: Text('في الشهر، بعد المصاريف الثابتة، من ${fmt(v['m'])} أوردر', style: TextStyle(color: s.muted))),
        const SizedBox(width: 10),
        Text(money(m), style: TextStyle(fontSize: 19, fontWeight: FontWeight.w800, color: m >= 0 ? s.ok : s.err)),
      ]),
    );
  }

  // what if: delivery rate (rows) × ad cost per order (columns)
  Widget _table(BuildContext context) {
    final s = Sb.of(context);
    final (rows, cols) = calcTableAxes(v);
    final cells = [
      for (final r in rows) [for (final a in cols) calcWork({...v, 'dl': r.toDouble(), 'a': a.toDouble()}).perDel],
    ];
    var max = 1.0;
    for (final line in cells) {
      for (final p in line) {
        if (p != null && p.abs() > max) max = p.abs();
      }
    }
    Widget head(String t) => Padding(padding: const EdgeInsets.all(6), child: Text(t, textAlign: TextAlign.center, style: TextStyle(color: s.muted, fontSize: 12, fontWeight: FontWeight.w600)));
    return Section(
      title: 'لو الأرقام اتغيّرت',
      sub: 'صافي مكسبك في الأوردر المتسلّم، لو نسبة التسليم أو تكلفة الإعلان بقت غير كده. المربع المحدد هو أرقامك دلوقتي.',
      children: [
        CardBox(
          padding: const EdgeInsets.all(8),
          child: SingleChildScrollView(
            scrollDirection: Axis.horizontal,
            child: Table(
              defaultColumnWidth: const IntrinsicColumnWidth(),
              defaultVerticalAlignment: TableCellVerticalAlignment.middle,
              children: [
                TableRow(children: [head('التسليم / الإعلان'), for (final a in cols) head(money(a))]),
                for (var i = 0; i < rows.length; i++)
                  TableRow(children: [
                    head(pct(rows[i])),
                    for (var j = 0; j < cols.length; j++)
                      () {
                        final p = cells[i][j];
                        final now = rows[i] == v['dl']!.round() && cols[j] == v['a']!.round();
                        final t = p == null ? 0.0 : (p.abs() / max).clamp(0.0, 1.0);
                        return Container(
                          margin: const EdgeInsets.all(2),
                          padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 9),
                          decoration: BoxDecoration(
                            color: p == null ? null : (p >= 0 ? s.ok : s.err).withValues(alpha: .12 + t * .5),
                            borderRadius: BorderRadius.circular(8),
                            border: now ? Border.all(color: s.ink, width: 2) : null,
                          ),
                          child: Text(p == null ? '—' : fmt(p), textAlign: TextAlign.center, style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 13.5)),
                        );
                      }(),
                  ]),
              ],
            ),
          ),
        ),
      ],
    );
  }

  // the bar at the bottom: the answer stays in sight while the boxes are typed in
  Widget _bar(BuildContext context, CalcResult o) {
    final s = Sb.of(context);
    return Material(
      color: s.card,
      elevation: 6,
      child: SafeArea(
        top: false,
        child: Container(
          decoration: BoxDecoration(border: Border(top: BorderSide(color: s.line))),
          padding: const EdgeInsets.fromLTRB(16, 10, 16, 10),
          child: Row(children: [
            Expanded(child: Text('صافي الأوردر المتسلّم', style: TextStyle(color: s.muted, fontSize: 13.5))),
            Text(o.perDel == null ? '—' : money(o.perDel), key: const ValueKey('calc-bar'), style: TextStyle(fontSize: 19, fontWeight: FontWeight.w800, color: o.good ? s.ok : s.err)),
          ]),
        ),
      ),
    );
  }
}

/// the price bar: the parts from the start side; when the costs pass the price, the part past it is striped red, with a dashed line at the price
class _Ribbon extends CustomPainter {
  final List<(double, Color)> parts;
  final double price, cost;
  final Color ok, bad, mark, back;
  final bool rtl;
  _Ribbon({required this.parts, required this.price, required this.cost, required this.ok, required this.bad, required this.mark, required this.back, required this.rtl});

  @override
  void paint(Canvas canvas, Size size) {
    final w = size.width, h = size.height;
    final scale = [price, cost, 1.0].reduce((a, b) => a > b ? a : b);
    final r = RRect.fromRectAndRadius(Offset.zero & size, const Radius.circular(12));
    canvas.save();
    canvas.clipRRect(r);
    canvas.drawRect(Offset.zero & size, Paint()..color = back);
    // x measured from the start side (the right in Arabic)
    Rect span(double from, double len) => rtl ? Rect.fromLTWH(w - (from + len), 0, len, h) : Rect.fromLTWH(from, 0, len, h);
    var at = 0.0;
    for (final (x, c) in parts) {
      final len = x / scale * w;
      if (len > 0) canvas.drawRect(span(at, len), Paint()..color = c);
      at += len;
    }
    final good = cost <= price;
    if (good) {
      canvas.drawRect(span(at, (price - cost) / scale * w), Paint()..color = ok);
    } else {
      final p = price / scale * w, over = span(p, w - p);
      canvas.drawRect(over, Paint()..color = bad.withValues(alpha: .18));
      final stripe = Paint()
        ..color = bad.withValues(alpha: .55)
        ..strokeWidth = 4;
      canvas.save();
      canvas.clipRect(over);
      for (var x = over.left - h; x < over.right + h; x += 10) {
        canvas.drawLine(Offset(x, h), Offset(x + h, 0), stripe);
      }
      canvas.restore();
      canvas.drawRRect(RRect.fromRectAndRadius(over.deflate(1), const Radius.circular(10)), Paint()
        ..color = bad
        ..style = PaintingStyle.stroke
        ..strokeWidth = 2);
      // the dashed line at the price
      final mx = rtl ? w - p : p;
      final dash = Paint()
        ..color = mark
        ..strokeWidth = 2;
      for (var y = 0.0; y < h; y += 7) {
        canvas.drawLine(Offset(mx, y), Offset(mx, (y + 4).clamp(0, h)), dash);
      }
    }
    canvas.restore();
  }

  @override
  bool shouldRepaint(_Ribbon o) => o.price != price || o.cost != cost || o.ok != ok || o.back != back || o.rtl != rtl || o.parts.length != parts.length || [for (var i = 0; i < parts.length; i++) parts[i] != o.parts[i]].contains(true);
}

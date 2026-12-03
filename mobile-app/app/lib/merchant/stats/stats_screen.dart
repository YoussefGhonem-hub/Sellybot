// /m/stats: «📊 تحليلات متجري», the web's stats.js on the phone, from the same api/stats.ashx.
//   GET stats.ashx?p=month|last|3m|6m|12m|x (&from&to for x) &src=shop|shopify|eo|excel|hand → the numbers
//   GET ?export=1 (+ the same) → Excel to the share sheet (statsplus)
// The full parts (profit, tips, cities, hours, slow products, a chosen period, Excel) come when the plan has "statsplus"; the server
// leaves them out otherwise. On the phone (noSales) ns=1: what was paid to Sellybot is counted inside «مصاريف ثابتة», no price shown.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../core/sales.dart';
import '../../ui/files.dart';
import '../../ui/kit.dart';
import 'charts.dart';

const _presets = {'month': 'الشهر ده', 'last': 'الشهر اللي فات', '3m': 'آخر ٣ شهور', '6m': 'آخر ٦ شهور', '12m': 'آخر سنة', 'x': '📅 فترة تختارها'};
const _srcNames = {'': 'كل المصادر', 'shop': '«متجري»', 'shopify': 'Shopify', 'eo': 'EasyOrders', 'excel': 'من ملف', 'hand': 'بإيدك'};
const _status = {'open': ('⏳', 'لسه', Color(0xFFD99A1C)), 'shipped': ('🚚', 'اتشحن', Color(0xFF5B6BD6)), 'delivered': ('✅', 'اتسلّم', Color(0xFF2E9D5B)), 'returned': ('↩️', 'رجع', Color(0xFFC0392B)), 'cancelled': ('❌', 'اتلغى', Color(0xFF9A8F85))};

String _plural(num n, String one, String two, String few, [String? many]) {
  final v = n.round();
  return v == 1 ? one : v == 2 ? two : '${fmt(v)} ${v <= 10 ? few : (many ?? few)}';
}

String ordN(num n) => n == 0 ? 'مفيش أوردرات' : _plural(n, 'أوردر واحد', 'أوردرين', 'أوردرات', 'أوردر');
String isoDay(DateTime d) => '${d.year.toString().padLeft(4, '0')}-${d.month.toString().padLeft(2, '0')}-${d.day.toString().padLeft(2, '0')}';
String localPhone(String p) => p.length == 12 && p.startsWith('20') ? '0${p.substring(2)}' : '+$p';

/// "2026-11-05" -> "٥ نوفمبر"
String dayName(String iso) {
  final p = iso.split('-');
  if (p.length < 3) return iso;
  final m = int.tryParse(p[1]) ?? 1;
  return arDigits('${int.tryParse(p[2]) ?? 0} ${months[(m - 1).clamp(0, 11)]}');
}

class StatsScreen extends StatefulWidget {
  /// one source only (/m/stats?src=shopify|eo, from the Shopify / EasyOrders screens): no source chips, its own title
  final String only;
  const StatsScreen({super.key, this.only = ''});
  @override
  State<StatsScreen> createState() => _StatsScreenState();
}

class _StatsScreenState extends State<StatsScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  String p = 'month', from = '', to = '', prodTab = 'qty', custTab = 'spend', slowTab = 'stopped';
  late String src = widget.only;
  bool get plus => Me.I.can('statsplus');

  Map<String, String> get q => {
        'p': p,
        if (src.isNotEmpty) 'src': src,
        if (p == 'x') 'from': from,
        if (p == 'x') 'to': to,
        if (noSales) 'ns': '1',
      };

  Future<Json> load() async => asJson(await Api.I.get('stats.ashx', q: q));
  void again() => key.currentState?.reload();

  Future<void> pickRange(Json d) async {
    final now = DateTime.now();
    final r = await showDateRangePicker(
      context: context,
      firstDate: DateTime(now.year - 3),
      lastDate: now,
      initialDateRange: from.isNotEmpty ? DateTimeRange(start: DateTime.parse(from), end: DateTime.parse(to)) : DateTimeRange(start: DateTime.parse(d.s('from')), end: DateTime.parse(d.s('to'))),
      helpText: 'اختار الفترة',
      saveText: 'اعرض',
    );
    if (r == null) return;
    setState(() {
      p = 'x';
      from = isoDay(r.start);
      to = isoDay(r.end);
    });
    again();
  }

  @override
  Widget build(BuildContext context) => SbPage(
        title: widget.only.isEmpty ? '📊 تحليلات متجري' : '📊 تحليلات ${_srcNames[widget.only] ?? widget.only}',
        actions: [
          if (plus)
            IconButton(
              tooltip: 'نزّل Excel',
              icon: const Icon(Icons.download_rounded),
              onPressed: () => shareDownload(context, Api.I.bytes('stats.ashx', q: {...q, 'export': '1'})),
            ),
        ],
        body: LoadView<Json>(key: key, load: load, builder: (context, d, reload) => Items(_items(context, d))),
      );

  List<Widget> _items(BuildContext context, Json d) {
    final s = Sb.of(context);
    final k = d.m('kpi'), ch = d.m('change'), cur = d.s('cur', 'ج.م');
    String mny(num v) => '${fmt(v.round())} $cur';
    final presets = ['month', 'last', '3m', '6m', '12m', if (plus) 'x'];
    final srcs = ['', ...d.ss('sources')];
    final out = <Widget>[
      SingleChildScrollView(
        scrollDirection: Axis.horizontal,
        child: Row(children: [
          for (final x in presets)
            Padding(
              padding: const EdgeInsetsDirectional.only(end: 6),
              child: ChoiceChip(
                label: Text(_presets[x]!),
                selected: p == x,
                onSelected: (_) {
                  if (x == 'x') {
                    pickRange(d);
                    return;
                  }
                  setState(() => p = x);
                  again();
                },
              ),
            ),
        ]),
      ),
      if (widget.only.isEmpty && srcs.length > 2)
        SingleChildScrollView(
          scrollDirection: Axis.horizontal,
          child: Row(children: [
            for (final x in srcs)
              Padding(
                padding: const EdgeInsetsDirectional.only(end: 6),
                child: ChoiceChip(
                  label: Text(_srcNames[x] ?? x),
                  selected: src == x,
                  onSelected: (_) {
                    setState(() => src = x);
                    again();
                  },
                ),
              ),
          ]),
        ),
      Text(
        'من ${dayName(d.s('from'))} لـ ${dayName(d.s('to'))}${d.b('fair') ? ' · مقارنة بـ ${dayName(d.s('prevFrom'))} لـ ${dayName(d.s('prevTo'))}' : ' · مفيش أوردرات كفاية قبلها عشان نقارن'}'
        '${d.i('otherCur') > 0 ? ' · ${ordN(d.i('otherCur'))} بعملة تانية مش محسوبين' : ''}',
        style: TextStyle(color: s.muted, fontSize: 12.5),
      ),
    ];
    if (d.i('everOrders') == 0) {
      out.add(EmptyState('أول ما أوردرات متجرك تيجي من «متجري» أو Shopify أو EasyOrders هتظهر هنا لوحدها.\nعندك أوردرات قديمة؟ ارفعها من «زبايني».', icon: '📊',
          action: Me.I.can('crm') ? OutlinedButton(onPressed: () => context.push('/m/crm'), child: const Text('👥 افتح «زبايني»')) : null));
      return out;
    }
    // the tips
    final tips = d.ls('tips');
    if (plus && tips.isNotEmpty) {
      out.add(Column(children: [
        for (final t in tips)
          Padding(
            padding: const EdgeInsets.only(bottom: 8),
            child: CardBox(
              color: t.s('kind') == 'bad'
                  ? Color.alphaBlend(s.err.withValues(alpha: .07), s.card)
                  : t.s('kind') == 'good'
                      ? Color.alphaBlend(s.ok.withValues(alpha: .08), s.card)
                      : null,
              border: t.s('kind') == 'bad' ? s.err.withValues(alpha: .35) : t.s('kind') == 'good' ? s.ok.withValues(alpha: .35) : null,
              padding: const EdgeInsets.all(12),
              child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(t.s('icon'), style: const TextStyle(fontSize: 20)),
                const SizedBox(width: 10),
                Expanded(child: Text(arDigits(t.s('text')), style: const TextStyle(fontSize: 14, height: 1.5))),
              ]),
            ),
          ),
      ]));
    }
    // the numbers
    final fin = k.i('delivered') + k.i('returned');
    String pctOf(num a, num b) => b > 0 ? pct(a * 100 / b, 1) : '—';
    out.add(KpiGrid([
      Kpi(icon: '💰', label: 'المبيعات', value: mny(k.n('sales')), sub: '${_chg(ch, 'sales')}من غير الملغي والمرتجع', color: s.brand),
      Kpi(icon: '✅', label: 'اللي اتسلّم فعلًا', value: mny(k.n('got')), sub: '${_chg(ch, 'got')}${ordN(k.i('delivered'))}'),
      Kpi(icon: '🧾', label: 'الأوردرات', value: fmt(k.i('orders')), sub: '${_chg(ch, 'orders')}${fmt(k.i('open'))} لسه شغالة'),
      Kpi(icon: '🧺', label: 'متوسط الأوردر', value: mny(k.n('aov')), sub: _chg(ch, 'aov').trim()),
      Kpi(icon: '🚚', label: 'نسبة التسليم', value: pctOf(k.i('delivered'), fin), sub: 'من اللي خرج للشحن'),
      Kpi(icon: '↩️', label: 'المرتجع', value: fmt(k.i('returned')), sub: fin > 0 ? '${pctOf(k.i('returned'), fin)} من اللي خرج' : null),
      Kpi(icon: '❌', label: 'الملغي', value: fmt(k.i('cancelled')), sub: '${pctOf(k.i('cancelled'), k.i('orders'))} من الأوردرات'),
      Kpi(icon: '👥', label: 'الزباين', value: fmt(k.i('customers')), sub: '${_chg(ch, 'customers')}${fmt(k.i('new'))} جداد · ${fmt(k.i('back'))} رجعوا'),
    ]));
    if (plus && d.has('money')) out.add(_money(context, d, mny));
    // «🧮 احسبها الأول» (/m/calc): one product's real earning, filled from these same numbers
    out.add(CardBox(
      key: const ValueKey('stats-calc'),
      onTap: () => context.push('/m/calc'),
      child: Row(children: [
        const Text('🧮', style: TextStyle(fontSize: 24)),
        const SizedBox(width: 12),
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            const Text('احسبها الأول', style: TextStyle(fontWeight: FontWeight.w700)),
            Text('منتج واحد هيكسّبك كام بجد: أقل سعر، وأقصى إعلان، وأقل نسبة تسليم، من أرقام متجرك.', style: TextStyle(color: s.muted, fontSize: 12.5)),
          ]),
        ),
        Icon(Icons.chevron_left_rounded, color: s.muted),
      ]),
    ));
    // sales over time
    final series = d.l('series').whereType<List>().toList();
    final unit = d.s('unit');
    String lab(String iso) => unit == 'month' ? monthYear(iso.substring(0, 7)).split(' ').first : dayName(iso);
    out.add(Section(title: '📈 المبيعات ${unit == 'day' ? 'كل يوم' : unit == 'week' ? 'كل أسبوع' : 'كل شهر'}', children: [
      CardBox(
        child: SalesLine(
          labels: [for (final r in series) lab('${r[0]}')],
          sales: [for (final r in series) (r[2] as num).toDouble()],
          got: [for (final r in series) (r[3] as num).toDouble()],
          tips: [for (final r in series) '${unit == 'week' ? 'أسبوع ' : ''}${lab('${r[0]}')}\n${ordN(r[1] as num)}\nمبيعات ${mny(r[2] as num)}\nاتسلّم ${mny(r[3] as num)}'],
        ),
      ),
    ]));
    // the months
    final ms = d.ls('months');
    final withProfit = plus && ms.any((m) => m.has('profit'));
    out.add(Section(
      title: '🗓️ آخر 12 شهر',
      sub: withProfit ? 'المبيعات والمكسب كل شهر${ms.any((m) => m.has('profit') && !m.b('sure')) ? ' (تقريبي)' : ''}' : 'المبيعات كل شهر',
      children: [CardBox(child: MonthsBars(months: ms, profit: withProfit, cur: cur))],
    ));
    // statuses and sources
    final st = d.ls('statuses');
    out.add(Section(title: '📦 حالة الأوردرات', children: [
      CardBox(
        child: Wrap(spacing: 16, runSpacing: 12, crossAxisAlignment: WrapCrossAlignment.center, children: [
          StatusRing(parts: [for (final x in st) (x.s('k'), x.i('n'), _status[x.s('k')]!.$3)]),
          ConstrainedBox(
            constraints: const BoxConstraints(minWidth: 170, maxWidth: 260),
            child: Column(children: [
              for (final x in st)
                Padding(
                  padding: const EdgeInsets.symmetric(vertical: 3),
                  child: Row(children: [
                    Container(width: 10, height: 10, decoration: BoxDecoration(color: _status[x.s('k')]!.$3, shape: BoxShape.circle)),
                    const SizedBox(width: 8),
                    Expanded(child: Text('${_status[x.s('k')]!.$1} ${_status[x.s('k')]!.$2}')),
                    Text(fmt(x.i('n')), style: const TextStyle(fontWeight: FontWeight.w700)),
                    const SizedBox(width: 8),
                    Text(mny(x.n('egp')), style: TextStyle(color: s.muted, fontSize: 12)),
                  ]),
                ),
            ]),
          ),
        ]),
      ),
    ]));
    final bs = d.ls('bySource');
    if (bs.isNotEmpty) {
      out.add(Section(
        title: '🧭 الأوردرات جاية منين',
        trailing: d.b('hasShop') && Me.I.hasShop ? TextButton(onPressed: () => context.push('/m/reports'), child: const Text('زيارات «متجري» ←')) : null,
        children: [CardBox(child: HBars([for (final x in bs) (x.s('name'), x.n('orders'), '${ordN(x.i('orders'))} · ${mny(x.n('sales'))}', null)]))],
      ));
    }
    out.add(_products(context, d, mny));
    out.add(_customers(context, d, mny));
    if (plus) {
      final cities = d.ls('cities');
      out.add(Section(title: '📍 الأوردرات من أنهي مدينة', sub: 'الأحمر = مدينة المرتجع فيها كتير.', children: [
        CardBox(
          child: cities.isEmpty
              ? Text('الأوردرات مفيهاش مدينة.', style: TextStyle(color: s.muted))
              : HBars([
                  for (final c in cities.take(10))
                    () {
                      final f = c.i('delivered') + c.i('returned');
                      return (c.s('name'), c.n('orders'), '${ordN(c.i('orders'))}${f >= 3 ? ' · رجع ${pctOf(c.i('returned'), f)}' : ''}', f >= 3 && c.i('returned') / f >= .25 ? s.err : null);
                    }(),
                ]),
        ),
      ]));
      final hours = [for (final h in d.l('hours')) (h as num).toInt()];
      out.add(Section(title: '⏰ أحسن وقت للبيع', sub: 'الساعة (بتوقيت مصر) واليوم اللي بييجي فيهم أوردرات أكتر.', children: [
        CardBox(
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            if (d.i('timed') > 0) HourBars(hours: hours) else Text('الأوردرات مفيهاش ساعة.', style: TextStyle(color: s.muted)),
            const SizedBox(height: 14),
            HBars([for (final w in d.ls('weekdays')) (w.s('name'), w.n('orders'), ordN(w.i('orders')), null)]),
          ]),
        ),
      ]));
      out.add(_slow(context, d, mny));
    }
    if (d.i('guessed') > 0) {
      out.add(Text('ℹ️ ${ordN(d.i('guessed'))} من غير تفاصيل منتجات (من ملف أو قديمة)، فقسّمنا مبلغهم على المنتجات المكتوبة فيهم بالتقريب.', style: TextStyle(color: s.muted, fontSize: 12.5)));
    }
    return out;
  }

  /// "▲ ١٢٪ · " or "" (no fair comparison)
  String _chg(Json ch, String k) {
    if (!ch.has(k)) return '';
    final v = ch.n(k);
    if (v.abs() < .5) return 'زي ما هو · ';
    return '${v > 0 ? '▲' : '▼'} ${pct(v.abs())} · ';
  }

  Widget _money(BuildContext context, Json d, String Function(num) mny) {
    final s = Sb.of(context);
    final m = d.m('money');
    final verdict = m.s('verdict');
    final profit = m.n('profit');
    final title = {'win': '🎉 متجرك كسبان', 'loss': '⚠️ متجرك خسران', 'even': 'متجرك على الحركرك', 'none': 'لسه مفيش أوردرات اتسلّمت'}[verdict] ?? '';
    final color = verdict == 'win' ? s.ok : verdict == 'loss' ? s.err : s.muted;
    Widget row(String t, num v, {bool minus = false, String? note}) => Padding(
          padding: const EdgeInsets.symmetric(vertical: 5),
          child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Expanded(
              child: Text.rich(TextSpan(children: [
                TextSpan(text: t),
                if (note != null) TextSpan(text: ' $note', style: TextStyle(color: s.muted, fontSize: 12)),
              ])),
            ),
            Text('${minus && v != 0 ? '− ' : ''}${mny(v)}', style: TextStyle(color: minus && v != 0 ? s.err : s.ink, fontWeight: FontWeight.w600)),
          ]),
        );
    final missing = m.ss('missing');
    return Section(
      title: '💵 كسبان ولا خسران؟',
      sub: 'المكسب من الأوردرات اللي اتسلّمت بس، بعد تمن المنتجات والشحن والمرتجع ومصاريفك.',
      trailing: TextButton(onPressed: () async {
        await context.push('/m/stats/costs');
        again();
      }, child: const Text('⚙️ حساب المكسب')),
      children: [
        CardBox(
          color: Color.alphaBlend(color.withValues(alpha: .09), s.card),
          border: color.withValues(alpha: .35),
          child: Column(children: [
            Row(mainAxisAlignment: MainAxisAlignment.center, children: [
              Text(title, style: TextStyle(color: s.muted)),
              if (!m.b('sure')) ...[const SizedBox(width: 8), Pill('تقريبي', color: s.warn)],
            ]),
            const SizedBox(height: 4),
            Text(verdict == 'none' ? '—' : '${profit < 0 ? '−' : ''}${mny(profit.abs())}', style: TextStyle(fontSize: 28, fontWeight: FontWeight.w800, color: color)),
            if (verdict != 'none' && m.n('revenue') > 0) Text('${verdict == 'loss' ? 'الخسارة' : 'صافي مكسبك'} · ${pct(m.n('pct'), 1)} من اللي اتسلّم', style: TextStyle(color: s.muted, fontSize: 12.5)),
            if (m.has('prevProfit') && verdict != 'none')
              Text('الفترة اللي قبلها: ${m.n('prevProfit') < 0 ? 'خسارة ' : ''}${mny(m.n('prevProfit').abs())}', style: TextStyle(color: s.muted, fontSize: 12.5)),
          ]),
        ),
        CardBox(
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            row('✅ اللي اتسلّم للزباين', m.n('revenue')),
            row('📦 سعر شرا المنتجات', m.n('cogs'), minus: true, note: m.n('unknown') > 0 ? '(ناقص ${mny(m.n('unknown'))} مبيعات مالهاش سعر شرا)' : m.b('marginUsed') ? '(من نسبة مكسبك)' : null),
            row('🚚 الشحن', m.n('ship'), minus: true, note: m.m('conf').has('ship') ? null : '(مش مكتوب)'),
            row('↩️ المرتجع', m.n('returns'), minus: true, note: m.b('returnGuess') ? '(حسبناه زي الشحن)' : null),
            if (m.n('sellybot') > 0) row('🤖 اشتراكك في Sellybot', m.n('sellybot'), minus: true),
            if (m.n('fixed') > 0) row('🏠 مصاريف ثابتة', m.n('fixed'), minus: true),
            const Divider(),
            Row(children: [
              Expanded(child: Text(profit < 0 ? 'الخسارة' : 'صافي المكسب', style: const TextStyle(fontWeight: FontWeight.w700))),
              Text('${profit < 0 ? '−' : ''}${mny(profit.abs())}', style: TextStyle(fontWeight: FontWeight.w800, color: profit < 0 ? s.err : s.ok)),
            ]),
            if (m.i('openOrders') > 0) ...[
              const SizedBox(height: 8),
              Text('⏳ لسه ${ordN(m.i('openOrders'))} شغالة بقيمة ${mny(m.n('expected'))}، هتتحسب أول ما تتسلّم.', style: TextStyle(color: s.muted, fontSize: 12.5)),
            ],
            if (missing.isNotEmpty) ...[
              const SizedBox(height: 8),
              Note('✍️ ناقصنا: ${arDigits(missing.join('، '))}. اكتبها والرقم يبقى أدق.', action: TextButton(onPressed: () async {
                await context.push('/m/stats/costs');
                again();
              }, child: const Text('اكتبها'))),
            ],
          ]),
        ),
      ],
    );
  }

  Widget _seg(String on, Map<String, String> tabs, ValueChanged<String> pick) => SingleChildScrollView(
        scrollDirection: Axis.horizontal,
        child: SegmentedButton<String>(
          showSelectedIcon: false,
          segments: [for (final e in tabs.entries) ButtonSegment(value: e.key, label: Text(e.value, style: const TextStyle(fontSize: 13)))],
          selected: {on},
          onSelectionChanged: (x) => setState(() => pick(x.first)),
        ),
      );

  Widget _products(BuildContext context, Json d, String Function(num) mny) {
    final s = Sb.of(context);
    final list = d.ls(prodTab == 'sales' ? 'topSales' : 'topQty');
    return Section(
      title: '🏆 المنتجات',
      sub: '${_plural(d.i('prodCount'), 'منتج واحد', 'منتجين', 'منتجات', 'منتج')} اتباعوا في الفترة دي.',
      children: [
        _seg(prodTab, const {'qty': 'الأكتر بيعًا', 'sales': 'الأكتر فلوس'}, (v) => prodTab = v),
        if (list.isEmpty) Text('مفيش منتجات اتباعت في الفترة دي.', style: TextStyle(color: s.muted)),
        for (var i = 0; i < list.length; i++)
          CardBox(
            padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
            child: Row(children: [
              Text(arDigits('${i + 1}'), style: TextStyle(color: s.muted, fontWeight: FontWeight.w700)),
              const SizedBox(width: 10),
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text('${list[i].s('name')}${list[i].b('guess') ? ' ≈' : ''}', maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w600)),
                  Text('${fmt(list[i].i('qty'))} قطعة · ${mny(list[i].n('sales'))}${list[i].i('back') > 0 ? ' · رجع ${fmt(list[i].i('back'))}' : ''}', style: TextStyle(color: s.muted, fontSize: 12.5)),
                ]),
              ),
            ]),
          ),
      ],
    );
  }

  Widget _customers(BuildContext context, Json d, String Function(num) mny) {
    final s = Sb.of(context);
    final list = d.ls(custTab == 'orders' ? 'topOrders' : 'topSpend');
    final canOffer = Me.I.can('broadcast') && Me.I.can('crmgroups');
    return Section(
      title: '⭐ أحسن زباينك',
      sub: d.n('top10Share') > 0 && list.length >= 3 ? 'أحسن 10 زباين جابوا ${pct(d.n('top10Share'))} من مبيعاتك.' : null,
      children: [
        _seg(custTab, const {'spend': 'الأعلى شراءً', 'orders': 'الأكتر أوردرات'}, (v) => custTab = v),
        if (list.isEmpty) Text('مفيش زباين في الفترة دي.', style: TextStyle(color: s.muted)),
        for (final c in list)
          CardBox(
            onTap: Me.I.can('crm') ? () => context.push('/m/crm/${c.s('phone')}') : null,
            padding: const EdgeInsets.fromLTRB(12, 8, 6, 8),
            child: Row(children: [
              Avatar(c.s('name').isEmpty ? localPhone(c.s('phone')) : c.s('name'), size: 36),
              const SizedBox(width: 10),
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Row(children: [
                    Flexible(child: Text(c.s('name').isEmpty ? arDigits(localPhone(c.s('phone'))) : c.s('name'), maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w600))),
                    if (c.b('isNew')) ...[const SizedBox(width: 6), Pill('جديد', color: s.ok)],
                  ]),
                  Text('${ordN(c.i('orders'))} · ${mny(c.n('sales'))}${c.i('returned') > 0 ? ' · ↩️${fmt(c.i('returned'))}' : ''} · آخر أوردر ${dayName(c.s('last'))}', style: TextStyle(color: s.muted, fontSize: 12.5)),
                ]),
              ),
              IconButton(tooltip: 'كلّمه على الواتساب', icon: const Text('💬', style: TextStyle(fontSize: 18)), onPressed: () => openWhatsApp(context, c.s('phone'))),
            ]),
          ),
        if (canOffer && list.isNotEmpty)
          Align(
            alignment: AlignmentDirectional.centerStart,
            child: FilledButton.icon(onPressed: () => context.push('/m/offers/new?group=vip'), icon: const Text('📣'), label: const Text('ابعت عرض لأحسن زباينك')),
          ),
      ],
    );
  }

  Widget _slow(BuildContext context, Json d, String Function(num) mny) {
    final s = Sb.of(context);
    final tabs = <String, String>{'stopped': 'كانت بتتباع ووقفت', if (d.has('idle')) 'idle': 'في المخزن ومحدش اشتراها', 'slowest': 'الأقل بيعًا', 'returned': 'الأكتر مرتجع'};
    final t = tabs.containsKey(slowTab) ? slowTab : 'stopped';
    final list = d.ls(t == 'returned' ? 'returnedProds' : t);
    String line(Json x) => switch (t) {
          'idle' => '${x.b('track') ? 'في المخزن ${fmt(x.i('stock'))}' : 'مفتوح'} · اتشاف ${fmt(x.i('views'))} مرة · في السلة ${fmt(x.i('carts'))}',
          'returned' => 'خرج ${fmt(x.i('out'))} · رجع ${fmt(x.i('back'))} (${pct(x.n('backPct'))})',
          'slowest' => '${fmt(x.i('qty'))} قطعة · ${mny(x.n('sales'))}',
          _ => '${fmt(x.i('qty'))} قطعة في الـ ٩٠ يوم اللي قبل',
        };
    const empty = {'stopped': 'مفيش منتج كان بيتباع ووقف. 👌', 'slowest': 'مفيش منتجات اتباعت.', 'returned': 'مفيش منتج بيترجع كتير. 👌', 'idle': 'كل منتجاتك اللي في المخزن اتباع منها.'};
    return Section(title: '🐢 المنتجات اللي محتاجة نظرة', children: [
      _seg(t, tabs, (v) => slowTab = v),
      if (list.isEmpty) Text(empty[t]!, style: TextStyle(color: s.muted)),
      for (final x in list)
        CardBox(
          padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(x.s('name'), maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w600)),
            Text(line(x), style: TextStyle(color: t == 'returned' && x.n('backPct') >= 25 ? s.err : s.muted, fontSize: 12.5)),
          ]),
        ),
    ]);
  }
}

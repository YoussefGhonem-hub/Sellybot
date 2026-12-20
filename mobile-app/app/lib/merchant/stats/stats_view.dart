// «📊 التحليلات» as a dashboard (the web's stats.js), from api/stats.ashx, drawn by StatsScreen (/m/stats):
//   - /m/stats?src=shopify|eo, from the Shopify / EasyOrders screens' «📊 التحليلات» (StatsLink): [StatsView.src], that source only
//   - /m/stats: every source («متجري», Shopify, EasyOrders, a file, by hand), with the source chips (old links)
// Each keeps its own period, grouping and numbers.
//   GET stats.ashx?p=30d|month|last|3m|6m|12m|x (&from&to for x, statsplus) &src= &g=day|week|month, ns=1 on the phone (noSales)
//   GET ?export=1 (+ the same) → Excel (statsplus)
//   POST stats.ashx?action=goal {goal, src}: the month's goal for this source (every plan with "stats"); empty = no goal
// Layout: the filters (a period sheet, by day / week / month, the sources); «💚 صحة متجرك»: one line that says what the numbers
// mean, the period's sales as the hero number with two comparisons, the month's goal, the sales and the orders over time (two panels
// on one time line, never two scales on one chart), the tiles; «🔍 بالتفصيل»: the products' share and their sales over time, the
// orders' state, products, customers; and the plan's full parts (statsplus: tips, profit, cities, hours, slow products, a chosen
// period, Excel). On the phone what was paid to Sellybot is counted inside «مصاريف ثابتة», no price shown (ns=1).
import 'dart:math' as math;

import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../core/sales.dart';
import '../../ui/files.dart';
import '../../ui/kit.dart';
import 'charts.dart';

const _presets = {'30d': 'آخر ٣٠ يوم', 'month': 'الشهر ده', 'last': 'الشهر اللي فات', '3m': 'آخر ٣ شهور', '6m': 'آخر ٦ شهور', '12m': 'آخر سنة'};
const _srcNames = {'': 'كل المصادر', 'shop': '«متجري»', 'shopify': 'Shopify', 'eo': 'EasyOrders', 'wc': 'WooCommerce', 'zid': 'Zid', 'salla': 'سلة', 'excel': 'من ملف', 'hand': 'بإيدك'};
const _units = {'day': 'يوم', 'week': 'أسبوع', 'month': 'شهر'};

String _plural(num n, String one, String two, String few, [String? many]) {
  final v = n.round();
  return v == 1 ? one : v == 2 ? two : '${fmt(v)} ${v <= 10 ? few : (many ?? few)}';
}

String ordN(num n) => n == 0 ? 'مفيش أوردرات' : _plural(n, 'أوردر واحد', 'أوردرين', 'أوردرات', 'أوردر');
String pcsN(num n) => n == 0 ? 'ولا قطعة' : _plural(n, 'قطعة واحدة', 'قطعتين', 'قطع', 'قطعة');
String isoDay(DateTime d) => '${d.year.toString().padLeft(4, '0')}-${d.month.toString().padLeft(2, '0')}-${d.day.toString().padLeft(2, '0')}';
String localPhone(String p) => p.length == 12 && p.startsWith('20') ? '0${p.substring(2)}' : '+$p';

/// "2026-11-05" -> "٥ نوفمبر"
String dayName(String iso) {
  final p = iso.split('-');
  if (p.length < 3) return iso;
  final m = int.tryParse(p[1]) ?? 1;
  return arDigits('${int.tryParse(p[2]) ?? 0} ${months[(m - 1).clamp(0, 11)]}');
}

/// "2026-11…" -> "نوفمبر"
String _monthOnly(String iso) {
  final p = iso.split('-');
  final m = p.length > 1 ? int.tryParse(p[1]) ?? 0 : 0;
  return m >= 1 && m <= 12 ? months[m - 1] : '';
}

/// a number that may be missing (no fair comparison)
double? _nv(Json j, String k) => j.has(k) ? j.n(k) : null;

/// a / b as "١٢٫٥٪", "—" when b is 0
String _share(num a, num b) => b > 0 ? pct(a * 100 / b, 1) : '—';

class StatsView extends StatefulWidget {
  /// '' = every source (the source chips); 'shopify' | 'eo' = that source only
  final String src;
  /// true: the screen's own scrolling list with pull to refresh (/m/stats); false: a column inside a tab's list
  final bool own;
  /// lines on top of the filters (the page's own words)
  final List<Widget> top;
  /// a store system's tab: is it linked? (the empty state sends to «🔗 الربط» when not)
  final bool Function()? linked;
  const StatsView({super.key, this.src = '', this.own = false, this.top = const [], this.linked});
  @override
  State<StatsView> createState() => StatsViewState();
}

class StatsViewState extends State<StatsView> {
  late String src = widget.src;
  String p = '30d', g = '', from = '', to = '', prodTab = 'qty', custTab = 'spend', slowTab = 'stopped';
  bool busy = true, goalEdit = false;
  Json? d;
  Object? err;
  int _ask = 0;
  final goalIn = TextEditingController();

  bool get fixed => widget.src.isNotEmpty;
  bool get plus => Me.I.can('statsplus');
  String get cur => d?.s('cur', 'ج.م') ?? 'ج.م';
  String mny(num v) => '${fmt(v.round())} $cur';

  Map<String, String> get q => {
        'p': p,
        if (src.isNotEmpty) 'src': src,
        if (g.isNotEmpty) 'g': g,
        if (p == 'x') 'from': from,
        if (p == 'x') 'to': to,
        if (noSales) 'ns': '1',
      };

  @override
  void initState() {
    super.initState();
    reload();
  }

  @override
  void dispose() {
    goalIn.dispose();
    super.dispose();
  }

  /// the numbers again (pull to refresh, a new period, the goal saved); the last ask wins
  Future<void> reload() async {
    final ask = ++_ask;
    if (mounted) setState(() => busy = true);
    try {
      final r = asJson(await Api.I.get('stats.ashx', q: q));
      if (!mounted || ask != _ask) return;
      setState(() {
        d = r;
        err = null;
        busy = false;
        if (r.has('unit')) g = g.isNotEmpty && r.ss('units').contains(g) ? g : '';
      });
    } catch (e) {
      if (!mounted || ask != _ask) return;
      setState(() {
        busy = false;
        if (d == null) err = e;
      });
      if (d != null) toast(context, errText(e), error: true);
    }
  }

  /// «📥 نزّل Excel» (statsplus): the same period and source
  void excel() => shareDownload(context, Api.I.bytes('stats.ashx', q: {...q, 'export': '1'}));

  Future<void> _pickPeriod() async {
    final s = Sb.of(context);
    final pick = await showModalBottomSheet<String>(
      context: context,
      showDragHandle: true,
      isScrollControlled: true,
      builder: (c) => SafeArea(
        child: SingleChildScrollView(
          child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            const Padding(padding: EdgeInsets.fromLTRB(20, 0, 20, 6), child: Text('📅 الفترة', style: TextStyle(fontSize: 16.5, fontWeight: FontWeight.w700))),
            for (final e in _presets.entries)
              ListTile(
                title: Text(e.value, style: TextStyle(fontWeight: p == e.key ? FontWeight.w700 : FontWeight.w500)),
                trailing: p == e.key ? Icon(Icons.check_rounded, color: s.brand) : null,
                onTap: () => Navigator.pop(c, e.key),
              ),
            if (plus) ...[
              const Divider(height: 1),
              ListTile(
                title: Text('📅 فترة تختارها', style: TextStyle(fontWeight: p == 'x' ? FontWeight.w700 : FontWeight.w500)),
                subtitle: p == 'x' && from.isNotEmpty ? Text('${dayName(from)} ← ${dayName(to)}') : const Text('من يوم لليوم اللي إنت عايزه'),
                trailing: p == 'x' ? Icon(Icons.check_rounded, color: s.brand) : const Icon(Icons.chevron_left_rounded),
                onTap: () => Navigator.pop(c, 'x'),
              ),
            ],
            const SizedBox(height: 8),
          ]),
        ),
      ),
    );
    if (pick == null || !mounted) return;
    if (pick == 'x') {
      await _pickRange();
      return;
    }
    setState(() => p = pick);
    reload();
  }

  Future<void> _pickRange() async {
    final now = DateTime.now();
    final r = await showDateRangePicker(
      context: context,
      firstDate: DateTime(now.year - 3),
      lastDate: now,
      initialDateRange: from.isNotEmpty
          ? DateTimeRange(start: DateTime.parse(from), end: DateTime.parse(to))
          : d != null && d!.s('from').isNotEmpty
              ? DateTimeRange(start: DateTime.parse(d!.s('from')), end: DateTime.parse(d!.s('to')))
              : null,
      helpText: 'اختار الفترة',
      saveText: 'اعرض',
    );
    if (r == null || !mounted) return;
    setState(() {
      p = 'x';
      from = isoDay(r.start);
      to = isoDay(r.end);
    });
    reload();
  }

  Future<void> _saveGoal(String v) async {
    await Api.I.post('stats.ashx', {'goal': v, 'src': src}, q: {'action': 'goal'});
    if (!mounted) return;
    setState(() => goalEdit = false);
    toast(context, v.isEmpty ? 'اتشال الهدف' : 'اتحفظ الهدف ✓');
    await reload();
  }

  /// «شيل الهدف»
  Future<void> _dropGoal() async {
    try {
      await _saveGoal('');
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    final items = _items(context);
    if (widget.own) return RefreshIndicator(onRefresh: reload, child: Items(items));
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      for (var i = 0; i < items.length; i++) ...[if (i > 0) const SizedBox(height: 12), items[i]],
    ]);
  }

  // ---------------- the page ----------------
  List<Widget> _items(BuildContext context) {
    final s = Sb.of(context);
    final d = this.d;
    final out = <Widget>[...widget.top, ..._filters(context)];
    if (d == null) {
      out.add(err != null
          ? CardBox(
              child: Column(children: [
                const Text('مقدرناش نجيب الأرقام', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 15.5)),
                const SizedBox(height: 4),
                Text(errText(err!), textAlign: TextAlign.center, style: TextStyle(color: s.muted)),
                const SizedBox(height: 10),
                OutlinedButton.icon(onPressed: reload, icon: const Icon(Icons.refresh_rounded), label: const Text('جرّب تاني')),
              ]),
            )
          : const Center(child: Padding(padding: EdgeInsets.all(40), child: CircularProgressIndicator())));
      return out;
    }
    if (d.i('everOrders') == 0) {
      out.add(_empty(context));
      return out;
    }
    out.addAll(_health(context, d));
    out.addAll(_detail(context, d));
    return out;
  }

  /// the period, by day / week / month, Excel; the sources; the dates
  List<Widget> _filters(BuildContext context) {
    final s = Sb.of(context);
    final d = this.d;
    final label = p == 'x' && from.isNotEmpty ? '${dayName(from)} ← ${dayName(to)}' : _presets[p] ?? _presets['30d']!;
    final units = [for (final u in _units.keys) if (d?.ss('units').contains(u) ?? false) u];
    final srcs = ['', ...?d?.ss('sources')];
    const tight = ButtonStyle(visualDensity: VisualDensity.compact, tapTargetSize: MaterialTapTargetSize.shrinkWrap);
    return [
      Wrap(spacing: 8, runSpacing: 8, crossAxisAlignment: WrapCrossAlignment.center, children: [
        OutlinedButton(
          key: const ValueKey('stats-period'),
          style: tight,
          onPressed: _pickPeriod,
          child: Row(mainAxisSize: MainAxisSize.min, children: [
            const Text('📅 '),
            Text(label, style: const TextStyle(fontWeight: FontWeight.w700)),
            const SizedBox(width: 2),
            const Icon(Icons.expand_more_rounded, size: 18),
          ]),
        ),
        if (units.length > 1)
          SegmentedButton<String>(
            key: const ValueKey('stats-units'),
            style: tight,
            showSelectedIcon: false,
            segments: [for (final u in units) ButtonSegment(value: u, label: Text('بالـ${_units[u]}', style: const TextStyle(fontSize: 13)))],
            selected: {d!.s('unit')},
            onSelectionChanged: (x) {
              setState(() => g = x.first);
              reload();
            },
          ),
        if (!widget.own && plus && (d?.i('everOrders') ?? 0) > 0) IconButton(tooltip: 'نزّل Excel', icon: const Icon(Icons.download_rounded), onPressed: excel),
      ]),
      if (!fixed && srcs.length > 2)
        SingleChildScrollView(
          scrollDirection: Axis.horizontal,
          child: Row(children: [
            for (final x in srcs)
              Padding(
                padding: const EdgeInsetsDirectional.only(end: 6),
                child: ChoiceChip(
                  label: Text(_srcNames[x] ?? x),
                  selected: src == x,
                  showCheckmark: false,
                  onSelected: (_) {
                    setState(() {
                      src = x;
                      goalEdit = false;
                    });
                    reload();
                  },
                ),
              ),
          ]),
        ),
      if (d != null)
        Text(
          'من ${dayName(d.s('from'))} لـ ${dayName(d.s('to'))}${d.b('fair') ? ' · مقارنة بـ ${dayName(d.s('prevFrom'))} لـ ${dayName(d.s('prevTo'))}' : ''}'
          '${d.i('otherCur') > 0 ? ' · ${ordN(d.i('otherCur'))} بعملة تانية مش محسوبين' : ''}',
          style: TextStyle(color: s.muted, fontSize: 12.5),
        ),
      if (busy && d != null) const LinearProgressIndicator(minHeight: 2),
    ];
  }

  Widget _empty(BuildContext context) {
    if (src == 'shopify' || src == 'eo' || src == 'wc' || src == 'zid' || src == 'salla') {
      final nm = _srcNames[src]!, linked = widget.linked?.call() ?? true;
      return EmptyState(
        'لسه مفيش أوردرات من $nm\n${linked ? 'أول ما أوردر يوصل من متجرك على $nm هتلاقي مبيعاتك وأحسن منتجاتك وزباينك هنا لوحدها.' : 'اربط متجرك الأول من «🔗 الربط»، وأول ما الأوردرات توصل هتلاقي أرقامها هنا.'}',
        icon: '📊',
        action: linked || !fixed ? null : FilledButton(onPressed: () { final tabs = DefaultTabController.maybeOf(context); if (tabs != null) { tabs.animateTo(0); } else { context.go(src == 'eo' ? '/m/easyorders' : src == 'wc' ? '/m/woocommerce' : src == 'shopify' ? '/m/shopify' : '/m/$src'); } }, child: const Text('🔗 روح للربط ←')),
      );
    }
    if (src.isNotEmpty) {
      return EmptyState('مفيش أوردرات من ${_srcNames[src] ?? ''}', icon: '📊', action: OutlinedButton(onPressed: () {
        setState(() => src = '');
        reload();
      }, child: const Text('شوف كل المصادر ←')));
    }
    return EmptyState('أول ما أوردرات متجرك تيجي من «متجري» أو Shopify أو EasyOrders أو WooCommerce هتظهر هنا لوحدها.\nعندك أوردرات قديمة؟ ارفعها من «زبايني».',
        icon: '📊', action: Me.I.can('crm') ? OutlinedButton(onPressed: () => context.push('/m/crm'), child: const Text('👥 افتح «زبايني»')) : null);
  }

  String get _on => src.isNotEmpty ? ' على ${_srcNames[src] ?? src}' : '';
  String get _unitWord => const {'day': 'كل يوم', 'week': 'كل أسبوع', 'month': 'كل شهر'}[d?.s('unit')] ?? '';
  String _xLabel(String iso) => d?.s('unit') == 'month' ? _monthOnly(iso) : dayName(iso);
  String _xLong(String iso) => switch (d?.s('unit')) {
        'month' => monthYear(iso.length >= 7 ? iso.substring(0, 7) : iso),
        'week' => 'الأسبوع اللي بيبدأ ${dayName(iso)}',
        _ => dayName(iso),
      };

  Widget _sec(String t) => Padding(padding: const EdgeInsets.only(top: 8), child: Text(t, style: const TextStyle(fontSize: 19, fontWeight: FontWeight.w800)));
  Widget _say(BuildContext context, List<InlineSpan> spans) => Text.rich(TextSpan(children: spans), style: TextStyle(color: Sb.of(context).muted, fontSize: 14, height: 1.65));

  /// a card with a title (and a line under it) over its chart
  Widget _card(BuildContext context, String title, Widget child, {String? sub, Widget? trailing, Key? key}) {
    final s = Sb.of(context);
    return CardBox(
      key: key,
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          Expanded(child: Text(title, style: const TextStyle(fontSize: 15.5, fontWeight: FontWeight.w700))),
          ?trailing,
        ]),
        if (sub != null) Padding(padding: const EdgeInsets.only(top: 2), child: Text(sub, style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5))),
        const SizedBox(height: 10),
        child,
      ]),
    );
  }

  /// ▲ 12٪ green / ▼ 8٪ red (for what's better lower, [bad]); «زي ما هو»; "—" when there's nothing to compare
  Widget _chg(BuildContext context, double? v, {bool bad = false, int digits = 0}) {
    final s = Sb.of(context);
    Widget chip(Color fg, Color bg, String t) => Container(
          padding: const EdgeInsets.symmetric(horizontal: 7, vertical: 1),
          decoration: BoxDecoration(color: bg, borderRadius: BorderRadius.circular(999)),
          child: Text(t, style: TextStyle(color: fg, fontSize: 11.5, fontWeight: FontWeight.w700, height: 1.5)),
        );
    if (v == null) return chip(s.muted, s.soft, '—');
    if (v.abs() < .5) return chip(s.muted, s.soft, 'زي ما هو');
    final up = v > 0, c = (bad ? !up : up) ? s.ok : s.err;
    return chip(c, c.withValues(alpha: .13), '${up ? '▲' : '▼'} ${digits == 0 ? pct(v.abs().round()) : pct(v.abs(), digits)}');
  }

  // ---------------- «💚 صحة متجرك» ----------------
  List<Widget> _health(BuildContext context, Json d) {
    final s = Sb.of(context), x = Sx.of(context);
    final k = d.m('kpi'), ch = d.m('change');
    final series = d.l('series').whereType<List>().toList();
    final fin = k.i('delivered') + k.i('returned');
    Widget tile(String t, String v, {double? chg, String? sub}) => CardBox(
          padding: const EdgeInsets.fromLTRB(12, 10, 12, 10),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, mainAxisSize: MainAxisSize.min, children: [
            Text(t, maxLines: 1, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 12.5)),
            const SizedBox(height: 3),
            FittedBox(fit: BoxFit.scaleDown, alignment: AlignmentDirectional.centerStart, child: Text(v, style: const TextStyle(fontSize: 20, fontWeight: FontWeight.w700))),
            const SizedBox(height: 3),
            Row(children: [
              if (chg != null) ...[_chg(context, chg), const SizedBox(width: 6)],
              if (sub != null) Flexible(child: Text(sub, maxLines: 2, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 11.5, height: 1.35))),
            ]),
          ]),
        );
    final tiles = [
      tile('🧾 الأوردرات', fmt(k.i('orders')), chg: _nv(ch, 'orders'), sub: '${fmt(k.i('open'))} لسه شغالة'),
      tile('🧺 متوسط الأوردر', mny(k.n('aov')), chg: _nv(ch, 'aov')),
      tile('✅ اللي اتسلّم فعلًا', mny(k.n('got')), chg: _nv(ch, 'got'), sub: ordN(k.i('delivered'))),
      tile('🚚 نسبة التسليم', _share(k.i('delivered'), fin), sub: 'من اللي خرج للشحن'),
      tile('↩️ المرتجع', fmt(k.i('returned')), sub: fin > 0 ? '${_share(k.i('returned'), fin)} من اللي خرج' : '—'),
      tile('❌ الملغي', fmt(k.i('cancelled')), sub: '${_share(k.i('cancelled'), k.i('orders'))} من الأوردرات'),
      tile('👥 الزباين', fmt(k.i('customers')), chg: _nv(ch, 'customers'), sub: '${fmt(k.i('new'))} جداد · ${fmt(k.i('back'))} رجعوا'),
      tile('🔁 اشتروا تاني', _share(k.i('back'), k.i('customers')), sub: 'من زباين الفترة اشتروا قبل كده'),
    ];
    final tips = d.ls('tips');
    return [
      _sec('💚 صحة متجرك$_on'),
      _say(context, _sayLine(d)),
      _hero(context, d),
      _goal(context, d),
      _card(
        context,
        '📈 المبيعات والأوردرات $_unitWord',
        key: const ValueKey('stats-trend'),
        Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          legend([(x.v, 'المبيعات'), (x.o, 'الأوردرات')]),
          const SizedBox(height: 8),
          TrendPanels(
            rows: series,
            labels: [for (final r in series) _xLabel('${r[0]}')],
            cur: cur,
            months: d.s('unit') == 'month',
            tip: (i) => [
              (null, _xLong('${series[i][0]}')),
              (x.v, 'المبيعات: ${mny(series[i][2] as num)}'),
              (s.ok, 'اتسلّم منها: ${mny(series[i][3] as num)}'),
              (x.o, ordN(series[i][1] as num)),
            ],
          ),
        ]),
      ),
      Column(children: [
        for (var i = 0; i < tiles.length; i += 2) ...[
          if (i > 0) const SizedBox(height: 10),
          IntrinsicHeight(
            child: Row(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              Expanded(child: tiles[i]),
              const SizedBox(width: 10),
              Expanded(child: i + 1 < tiles.length ? tiles[i + 1] : const SizedBox.shrink()),
            ]),
          ),
        ],
      ]),
      if (plus && tips.isNotEmpty) ...[
        _sec('💡 نصايح من أرقامك'),
        for (final t in tips)
          CardBox(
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
      ],
      if (plus && d.has('money')) _money(context, d),
      // «🧮 احسبها الأول» (/m/calc): one product's real earning, filled from these same numbers
      CardBox(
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
      ),
    ];
  }

  /// one line that says what the numbers mean (the web's say())
  List<InlineSpan> _sayLine(Json d) {
    final s = Sb.of(context);
    final c = d.m('change'), k = d.m('kpi');
    final sv = _nv(c, 'sales'), ov = _nv(c, 'orders');
    String pp(double v) => pct(v.abs().round());
    TextSpan t(String x) => TextSpan(text: x);
    TextSpan b(String x) => TextSpan(text: x, style: TextStyle(color: s.ink, fontWeight: FontWeight.w700));
    if (k.i('orders') == 0) return [t('مفيش أوردرات في الفترة دي${d.b('fair') ? '، والفترة اللي قبلها كان فيها ${ordN(d.m('prev').i('orders'))}.' : '.'}')];
    if (!d.b('fair') || sv == null || ov == null) {
      return [t('دي أول فترة نقدر نحسبها لمتجرك$_on، فمفيش فترة قبلها نقارن بيها: ${ordN(k.i('orders'))} بمبيعات '), b(mny(k.n('sales'))), t('.')];
    }
    if (sv.abs() < 3 && ov.abs() < 3) return [t('المبيعات والأوردرات '), b('زي الفترة اللي قبلها تقريبًا'), t('.')];
    if (sv >= 3 && ov >= 3) return [t('متجرك '), b('ماشي كويس'), t(': المبيعات زادت ${pp(sv)} والأوردرات زادت ${pp(ov)} عن الفترة اللي قبلها.')];
    if (sv >= 3) return [t('المبيعات زادت ${pp(sv)}${ov <= -3 ? ' مع إن الأوردرات قلّت ${pp(ov)}' : ''}: '), b('الزبون بقى بيشتري بمبلغ أكبر'), t(' في الأوردر.')];
    if (ov >= 3) return [t('الأوردرات زادت ${pp(ov)} بس المبيعات ${sv <= -3 ? 'قلّت ${pp(sv)}' : 'زي ما هي'}: '), b('الأوردر بقى أصغر'), t('، جرّب عرض على قطعتين أو هدية فوق مبلغ معيّن.')];
    // the sales went down (or one of the two did, the other barely moved)
    String moved(double v) => v.abs() < .5 ? 'زي ما هي' : v > 0 ? 'زادت ${pp(v)}' : 'قلّت ${pp(v)}';
    final y = d.m('yoy'), yc = _nv(y.m('change'), 'sales');
    return [
      t('المبيعات '),
      b(moved(sv)),
      t(' والأوردرات ${moved(ov)} عن الفترة اللي قبلها${y.b('fair') && yc != null && yc > 0 ? '، بس لسه أعلى من نفس الفترة السنة اللي فاتت بـ ${pp(yc)}' : ''}.'),
    ];
  }

  /// the period's sales: the one big number, against the period before and the same period last year
  Widget _hero(BuildContext context, Json d) {
    final s = Sb.of(context);
    final k = d.m('kpi'), y = d.m('yoy');
    final small = TextStyle(color: s.muted, fontSize: 13, height: 1.45);
    Widget line(double? v, String label, String was) => Row(children: [
          _chg(context, v, digits: 1),
          const SizedBox(width: 7),
          Expanded(child: Text.rich(TextSpan(children: [TextSpan(text: '$label: '), TextSpan(text: was, style: TextStyle(color: s.ink, fontWeight: FontWeight.w600))]), style: small)),
        ]);
    Widget none(String t) => Row(children: [_chg(context, null), const SizedBox(width: 7), Expanded(child: Text(t, style: small))]);
    return CardBox(
      key: const ValueKey('stats-hero'),
      padding: const EdgeInsets.all(16),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Text('💰 مبيعات الفترة$_on', style: TextStyle(color: s.muted, fontSize: 13.5, fontWeight: FontWeight.w600)),
        const SizedBox(height: 4),
        FittedBox(
          fit: BoxFit.scaleDown,
          alignment: AlignmentDirectional.centerStart,
          child: Text.rich(
            TextSpan(children: [TextSpan(text: fmt(k.n('sales').round())), TextSpan(text: '  $cur', style: TextStyle(fontSize: 15, fontWeight: FontWeight.w600, color: s.muted))]),
            style: TextStyle(fontSize: 38, fontWeight: FontWeight.w800, height: 1.2, color: s.ink),
          ),
        ),
        Text('من غير الملغي والمرتجع · ${ordN(k.i('orders'))}', style: TextStyle(color: s.muted, fontSize: 12.5)),
        const SizedBox(height: 10),
        Divider(height: 1, color: s.line),
        const SizedBox(height: 10),
        d.b('fair') ? line(_nv(d.m('change'), 'sales'), 'عن الفترة اللي قبلها', mny(d.m('prev').n('sales'))) : none('مفيش فترة قبلها نقارن بيها'),
        const SizedBox(height: 7),
        y.b('fair') ? line(_nv(y.m('change'), 'sales'), 'عن نفس الفترة السنة اللي فاتت', mny(y.n('sales'))) : none('مكانش فيه أوردرات من سنة نقارن بيها'),
      ]),
    );
  }

  /// the month's goal: how far, where you should be by today, and where the month ends at this pace
  Widget _goal(BuildContext context, Json d) {
    final gl = d.mOrNull('goal');
    if (gl == null) return const SizedBox.shrink();
    final s = Sb.of(context), x = Sx.of(context);
    final mon = _monthOnly(gl.s('month'));
    final goal = gl.n('goal'), sales = gl.n('sales'), pace = gl.n('pace'), last = gl.n('lastMonth');
    final day = gl.i('day'), days = math.max(1, gl.i('days'));
    final has = goal > 0, edit = goalEdit || !has;
    final sugg = last > 0 ? math.max(1000, (last * 1.1 / 500).round() * 500) : 0;
    if (edit) {
      return _card(
        context,
        '🎯 هدف $mon',
        key: const ValueKey('stats-goal'),
        sub: has ? 'اكتب هدفك الجديد للمبيعات $mon.' : 'حط رقم عايز توصله في مبيعات $mon، وتابع وصلت لفين كل يوم.${sugg > 0 ? ' الشهر اللي فات بعت بـ ${mny(last)}.' : ''}',
        Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Row(crossAxisAlignment: CrossAxisAlignment.center, children: [
            Expanded(
              child: TextField(
                key: const ValueKey('stats-goal-in'),
                controller: goalIn,
                keyboardType: const TextInputType.numberWithOptions(decimal: true),
                decoration: InputDecoration(isDense: true, hintText: 'مثلًا ${fmt(sugg > 0 ? sugg : 50000)}', suffixText: cur),
              ),
            ),
            const SizedBox(width: 8),
            BusyButton('💾 احفظ', onPressed: () async {
              final t = goalIn.text.trim(), v = readNumber(t);
              if (t.isEmpty && !has) {
                toast(context, 'اكتب رقم الهدف الأول.', error: true);
                return;
              }
              if (t.isNotEmpty && (v == null || v < 0)) {
                toast(context, 'اكتب الهدف أرقام بس، مثلًا ٥٠٠٠٠.', error: true);
                return;
              }
              await _saveGoal(v == null ? '' : '${v.round()}');
            }),
          ]),
          if (has)
            Wrap(spacing: 4, children: [
              TextButton(onPressed: () => setState(() => goalEdit = false), child: const Text('إلغاء')),
              TextButton(style: TextButton.styleFrom(foregroundColor: s.err), onPressed: _dropGoal, child: const Text('شيل الهدف')),
            ]),
        ]),
      );
    }
    final share = (sales / goal).clamp(0.0, 1.0), at = (day / days).clamp(0.0, 1.0), ok = pace >= goal, done = sales >= goal;
    final b = TextStyle(color: s.ink, fontWeight: FontWeight.w700);
    return _card(
      context,
      '🎯 هدف $mon',
      key: const ValueKey('stats-goal'),
      sub: '${_share(sales, goal)} من الهدف · يوم ${arDigits('$day')} من ${arDigits('$days')}',
      trailing: TextButton(
        style: const ButtonStyle(visualDensity: VisualDensity.compact),
        onPressed: () => setState(() {
          goalEdit = true;
          goalIn.text = '${goal.round()}';
        }),
        child: const Text('✏️ غيّر'),
      ),
      Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        LayoutBuilder(builder: (context, box) {
          final w = box.maxWidth, now = w * (share * 100).clamp(8, 92) / 100;
          return SizedBox(
            height: 22 + 30 + 6,
            child: Stack(clipBehavior: Clip.none, children: [
              PositionedDirectional(start: 0, end: 0, top: 22, height: 30, child: DecoratedBox(decoration: BoxDecoration(color: x.vs, borderRadius: BorderRadius.circular(8)))),
              PositionedDirectional(start: 0, top: 22, height: 30, width: w * share, child: DecoratedBox(decoration: BoxDecoration(color: x.v, borderRadius: BorderRadius.circular(8)))),
              PositionedDirectional(
                start: w * at - 1,
                top: 17,
                height: 40,
                width: 2,
                child: Tooltip(message: 'المفروض توصله النهارده', child: DecoratedBox(decoration: BoxDecoration(color: s.ink.withValues(alpha: .55), borderRadius: BorderRadius.circular(2)))),
              ),
              PositionedDirectional(start: now - 50, width: 100, top: 0, child: Text(fmt(sales.round()), textAlign: TextAlign.center, style: const TextStyle(fontSize: 12.5, fontWeight: FontWeight.w700))),
            ]),
          );
        }),
        Row(mainAxisAlignment: MainAxisAlignment.spaceBetween, children: [
          Text('٠', style: TextStyle(color: s.muted, fontSize: 12.5)),
          Text('الهدف ${mny(goal)}', style: TextStyle(color: s.muted, fontSize: 12.5)),
        ]),
        const SizedBox(height: 8),
        Text.rich(
          TextSpan(
            children: done
                ? [const TextSpan(text: '🎉 '), TextSpan(text: 'وصلت لهدفك', style: b), TextSpan(text: ' وفاضل ${_plural(days - day, 'يوم', 'يومين', 'أيام', 'يوم')} في الشهر.')]
                : [
                    TextSpan(text: ok ? '✅ ' : '⚠️ '),
                    TextSpan(text: ok ? 'ماشي كويس:' : 'محتاج تسرّع شوية:', style: b),
                    TextSpan(text: ' بنفس السرعة هتقفل الشهر على ${mny(pace)} (${_share(pace, goal)} من الهدف). الخط الغامق = المفروض توصله النهارده.'),
                  ],
          ),
          style: TextStyle(fontSize: 13.5, height: 1.6, color: s.muted),
        ),
      ]),
    );
  }

  // ---------------- «🔍 بالتفصيل» ----------------
  List<Widget> _detail(BuildContext context, Json d) {
    final s = Sb.of(context), x = Sx.of(context);
    final m = d.mOrNull('mix');
    final names = m?.ss('names') ?? const <String>[];
    final k = names.length;
    final sales = [for (final v in m?.l('sales') ?? const []) (v as num).toDouble()];
    final qty = [for (final v in m?.l('qty') ?? const []) (v as num).toInt()];
    final tq = qty.fold<int>(0, (a, v) => a + v);
    final hasRest = sales.length > k && sales[k] > 0;
    final mixRows = m?.l('series').whereType<List>().toList() ?? const <List>[];
    final bs = d.ls('bySource');
    final sources = !fixed && bs.length > 1;
    final out = <Widget>[_sec('🔍 بالتفصيل'), _say(context, _sayMix(d))];
    if (m != null && tq > 0) {
      final colors = [for (var j = 0; j < k; j++) x.p[j % x.p.length], if (hasRest) x.rest];
      String partName(int j) => j < k ? names[j] : 'الباقي';
      out.add(_card(
        context,
        '🧩 القطع اللي اتباعت حسب المنتج',
        key: const ValueKey('stats-ring'),
        sub: 'أكتر ${k == 1 ? 'منتج' : _plural(k, 'منتج', 'منتجين', 'منتجات')} جابوا فلوس، والباقي مع بعض.',
        MixRing(
          parts: [
            for (var j = 0; j <= k && j < qty.length; j++)
              if (qty[j] > 0) (partName(j), qty[j], j < sales.length ? sales[j] : 0.0, j < k ? x.p[j % x.p.length] : x.rest),
          ],
          pieces: pcsN,
          money: mny,
        ),
      ));
      out.add(_card(
        context,
        '📦 مبيعات المنتجات $_unitWord',
        key: const ValueKey('stats-mix'),
        sub: m.b('guess') ? 'فيها أوردرات من غير سعر لكل منتج، فاتقسّمت بالتقريب.' : null,
        Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          legend([for (var j = 0; j < colors.length; j++) (colors[j], partName(j))]),
          const SizedBox(height: 8),
          MixBars(
            rows: mixRows,
            colors: colors,
            labels: [for (final r in mixRows) _xLabel('${r[0]}')],
            months: d.s('unit') == 'month',
            tip: (i) {
              final r = mixRows[i];
              double v(int j) => j + 1 < r.length ? (r[j + 1] as num).toDouble() : 0;
              final tot = [for (var j = 0; j < colors.length; j++) v(j)].fold(0.0, (a, b) => a + b);
              return [
                (null, '${_xLong('${r[0]}')} · ${mny(tot)}'),
                for (var j = colors.length - 1; j >= 0; j--)
                  if (v(j) > 0) (colors[j], '${partName(j)}: ${mny(v(j))}'),
              ];
            },
          ),
        ]),
      ));
    }
    out.add(_card(context, '📋 حالة الأوردرات', key: const ValueKey('stats-state'), StateBar(parts: d.ls('statuses'), orders: ordN, money: mny)));
    if (sources) {
      out.add(_card(
        context,
        '🧭 الأوردرات جاية منين',
        trailing: d.b('hasShop') && Me.I.hasShop ? TextButton(onPressed: () => context.push('/m/reports'), child: const Text('زيارات «متجري» ←')) : null,
        HBars([for (final x in bs) (x.s('name'), x.n('orders'), '${ordN(x.i('orders'))} · ${mny(x.n('sales'))}', null)]),
      ));
    }
    out.add(_products(context, d));
    out.add(_customers(context, d));
    if (plus) {
      final cities = d.ls('cities');
      out.add(_card(
        context,
        '📍 الأوردرات من أنهي مدينة',
        sub: 'الأحمر = مدينة المرتجع فيها كتير.',
        cities.isEmpty
            ? Text('الأوردرات مفيهاش مدينة.', style: TextStyle(color: s.muted))
            : HBars([
                for (final c in cities.take(10))
                  () {
                    final f = c.i('delivered') + c.i('returned');
                    return (c.s('name'), c.n('orders'), '${ordN(c.i('orders'))}${f >= 3 ? ' · رجع ${_share(c.i('returned'), f)}' : ''}', f >= 3 && c.i('returned') / f >= .25 ? s.err : null);
                  }(),
              ]),
      ));
      final hours = [for (final h in d.l('hours')) (h as num).toInt()];
      out.add(_card(
        context,
        '⏰ أحسن وقت للبيع',
        sub: 'الساعة (بتوقيت مصر) واليوم اللي بييجي فيهم أوردرات أكتر، عشان تعرف تنزّل البوست أو تبعت العرض إمتى.',
        Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          if (d.i('timed') > 0) HourBars(hours: hours) else Text('الأوردرات مفيهاش ساعة.', style: TextStyle(color: s.muted)),
          const SizedBox(height: 14),
          HBars([for (final w in d.ls('weekdays')) (w.s('name'), w.n('orders'), ordN(w.i('orders')), null)]),
        ]),
      ));
      out.add(_slow(context, d));
    }
    // the months
    final ms = d.ls('months');
    final withProfit = plus && ms.any((m) => m.has('profit'));
    out.add(_card(
      context,
      '🗓️ آخر 12 شهر',
      key: const ValueKey('stats-months'),
      sub: withProfit ? 'المبيعات والمكسب كل شهر${ms.any((m) => m.has('profit') && !m.b('sure')) ? ' (تقريبي)' : ''}' : 'المبيعات كل شهر، عشان تشوف شهرك ده جنب اللي قبله',
      Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        legend([(x.v, 'المبيعات'), if (withProfit) (s.ok, 'المكسب'), if (withProfit) (s.err, 'الخسارة')]),
        const SizedBox(height: 6),
        MonthsBars(months: ms, profit: withProfit, cur: cur),
      ]),
    ));
    if (d.i('guessed') > 0) {
      out.add(Text('ℹ️ ${ordN(d.i('guessed'))} من غير تفاصيل منتجات (من ملف أو قديمة)، فقسّمنا مبلغهم على المنتجات المكتوبة فيهم بالتقريب.', style: TextStyle(color: s.muted, fontSize: 12.5)));
    }
    return out;
  }

  /// the products' line (the web's sayMix())
  List<InlineSpan> _sayMix(Json d) {
    final s = Sb.of(context);
    final m = d.mOrNull('mix');
    final names = m?.ss('names') ?? const <String>[];
    if (m == null || names.isEmpty) return const [TextSpan(text: 'مفيش منتجات اتباعت في الفترة دي نقدر نقسّمها.')];
    final sales = [for (final v in m.l('sales')) (v as num).toDouble()];
    final k = names.length, all = sales.fold(0.0, (a, b) => a + b), four = sales.take(k).fold(0.0, (a, b) => a + b);
    return [
      const TextSpan(text: '«'),
      TextSpan(text: names.first, style: TextStyle(color: s.ink, fontWeight: FontWeight.w700)),
      TextSpan(text: '» جاب ${_share(sales.first, all)} من مبيعات المنتجات${k > 1 && sales.length > k && sales[k] > 0 ? '، وأكتر ${_plural(k, 'منتج', 'منتجين', 'منتجات')} جابوا ${_share(four, all)}' : ''}.'),
    ];
  }

  Widget _money(BuildContext context, Json d) {
    final s = Sb.of(context);
    final m = d.m('money');
    final verdict = m.s('verdict');
    final profit = m.n('profit');
    final title = {'win': '🎉 متجرك كسبان', 'loss': '⚠️ متجرك خسران', 'even': 'متجرك على الحركرك', 'none': 'لسه مفيش أوردرات اتسلّمت'}[verdict] ?? '';
    final color = verdict == 'win' ? s.ok : verdict == 'loss' ? s.err : s.muted;
    Future<void> costs() async {
      await context.push('/m/stats/costs');
      reload();
    }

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
      trailing: TextButton(onPressed: costs, child: const Text('⚙️ حساب المكسب')),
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
            if (src.isNotEmpty) ...[
              const SizedBox(height: 8),
              Text('ℹ️ اشتراكك والمصاريف الثابتة محسوبين كاملين هنا، مش متقسّمين على المصادر.', style: TextStyle(color: s.muted, fontSize: 12.5)),
            ],
            if (missing.isNotEmpty) ...[
              const SizedBox(height: 8),
              Note('✍️ ناقصنا: ${arDigits(missing.join('، '))}. اكتبها والرقم يبقى أدق.', action: TextButton(onPressed: costs, child: const Text('اكتبها'))),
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

  Widget _products(BuildContext context, Json d) {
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

  Widget _customers(BuildContext context, Json d) {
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

  Widget _slow(BuildContext context, Json d) {
    final s = Sb.of(context);
    // «في المخزن ومحدش اشتراها» is about «متجري»'s stock: not on a store system's tab
    final tabs = <String, String>{'stopped': 'كانت بتتباع ووقفت', if (d.has('idle') && !fixed) 'idle': 'في المخزن ومحدش اشتراها', 'slowest': 'الأقل بيعًا', 'returned': 'الأكتر مرتجع'};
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

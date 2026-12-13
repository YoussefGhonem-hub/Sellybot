// The shipping extras (deliver.js «بوصّل بنفسي», ship2.js): each its own switch in settings.ship2, off until the owner turns it on.
//   self {on, who: [{n, p}], line}   dday {on, wd, govs, from, to, cut, max, parts, must}   pick {on, opts: [...]}
//   srate {on, w, inc, per, zones, cities} (+ GET/POST ?a=srate-w, the products' weights)   sback {on}   scash {on, days}
// Saved with POST {a:"settings", settings: {ship2: {<part>: ...}}} (ShopShip2.Clean); «الأيام الجاية» is GET ?a=sday.
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import 'common.dart';
import 'paged_rows.dart';

Future<void> saveShip2(String k, Json v) async {
  await shopPost('settings', {
    'settings': {
      'ship2': {k: v},
    },
  });
}

Json _s2(String k) => ShopState.I.settings.m('ship2').m(k);

const _wd = ['الأحد', 'الاتنين', 'التلات', 'الأربع', 'الخميس', 'الجمعة', 'السبت'];

/// the ways the customer picks from, by name (ship2.js pickNames)
List<String> pickNames(Json pk, Json? tab) => [
      for (final o in pk.ls('opts').where((o) => o.b('on'))) _pkName(o, tab),
    ];

String _pkName(Json o, Json? tab) {
  final n = o.ss('n').firstOrNull ?? '';
  if (n.isNotEmpty) return n;
  if (o.s('k') == 'self') return 'توصيل المتجر';
  final c = (tab?.ls('list') ?? ShopState.I.carriers?.ls('list') ?? const <Json>[]).where((x) => x.s('id') == o.s('k')).firstOrNull;
  return c?.s('name') ?? o.s('k');
}

// ---------------------------------------------------------------- «بوصّل بنفسي»

class SelfScreen extends StatefulWidget {
  const SelfScreen({super.key});
  @override
  State<SelfScreen> createState() => _SelfScreenState();
}

class _SelfScreenState extends State<SelfScreen> {
  late final self = _s2('self');
  late final who0 = self.ls('who').where((w) => w.s('n').isNotEmpty).toList();
  late bool on = self['on'] != false || who0.isEmpty;
  late final rows = [
    for (final w in who0) (n: TextEditingController(text: w.s('n')), p: TextEditingController(text: w.s('p'))),
    if (who0.isEmpty) (n: TextEditingController(), p: TextEditingController()),
  ];
  late final line = twoOf(self['line']);
  bool dirty = false;

  void mark() {
    if (!dirty) setState(() => dirty = true);
  }

  Future<void> save() async {
    final l = [for (final r in rows) (n: r.n.text.trim(), p: latinDigits(r.p.text.trim()))].where((w) => w.n.isNotEmpty || w.p.isNotEmpty).toList();
    final bad = l.where((w) => w.n.length < 2 || !isMobile(w.p)).firstOrNull;
    if (bad != null) throw ApiError(400, 'who', bad.n.length < 2 ? 'اكتب اسم كل واحد (حرفين على الأقل).' : 'رقم ${bad.n} مش موبايل مصري صح.');
    if (on && l.isEmpty) throw ApiError(400, 'who', 'اكتب اسم ورقم واحد على الأقل.');
    await saveShip2('self', {
      'on': on,
      'who': [for (final w in l) {'n': w.n, 'p': w.p}],
      'line': twoText(line),
    });
    await ShopState.I.load().catchError((Object _) => <String, dynamic>{});
    if (!mounted) return;
    dirty = false;
    toast(context, 'اتحفظ ✅');
    Navigator.pop(context);
  }

  @override
  Widget build(BuildContext context) => LeaveGuard(
        dirty: dirty,
        child: SbPage(
          title: 'بوصّل بنفسي',
          body: Items([
            SwitchRow(title: 'شغّال', sub: 'لما يبقى مقفول مفيش حاجة بتظهر للزبون', value: on, onChanged: (v) => setState(() {
                  on = v;
                  dirty = true;
                })),
            const SubHead('مين بيوصّل'),
            for (var i = 0; i < rows.length; i++)
              CardBox(
                child: Column(children: [
                  Field(rows[i].n, 'الاسم', maxLength: 40, onChanged: (_) => mark()),
                  Row(children: [
                    Expanded(child: Field(rows[i].p, 'الموبايل', dir: TextDirection.ltr, keyboard: TextInputType.phone, maxLength: 20, onChanged: (_) => mark())),
                    TextButton(
                      onPressed: () => setState(() {
                        rows.removeAt(i);
                        if (rows.isEmpty) rows.add((n: TextEditingController(), p: TextEditingController()));
                        dirty = true;
                      }),
                      child: const Text('شيل'),
                    ),
                  ]),
                ]),
              ),
            if (rows.length < 10)
              Align(
                alignment: AlignmentDirectional.centerStart,
                child: OutlinedButton(
                    onPressed: () => setState(() {
                          rows.add((n: TextEditingController(), p: TextEditingController()));
                          dirty = true;
                        }),
                    child: const Text('+ ضيف حد')),
              )
            else
              const Hint('أقصى عدد 10.'),
            Two(line, 'سطر يشوفه الزبون (اختياري)', hint: 'مثلًا: التوصيل من 2 الضهر لـ 10 بالليل', maxLength: 120, onChanged: (_) => mark()),
            const Hint('الزبون بيشوف اسم اللي هيوصّله ورقمه والسطر ده بس، ولما الأوردر يخرج بس. أول واحد في القايمة هو اللي بيظهر لو ماخترتش في الأوردر.'),
            BusyButton('احفظ', expand: true, onPressed: save),
          ]),
        ),
      );
}

// ---------------------------------------------------------------- «ميعاد التوصيل»

List<(int, String)> get _cuts => [(24, 'مفيش، أي وقت'), for (var i = 0; i < 24; i++) (i, 'قبل ${i % 12 == 0 ? 12 : i % 12} ${i < 12 ? 'الصبح' : 'بالليل'}')];

class DayScreen extends StatefulWidget {
  const DayScreen({super.key});
  @override
  State<DayScreen> createState() => _DayScreenState();
}

class _DayScreenState extends State<DayScreen> {
  late final d0 = _s2('dday');
  late bool on = d0.b('on'), parts = d0.b('parts'), must = d0.b('must');
  late final wd = (d0['wd'] is List ? d0.l('wd').map((x) => x is num ? x.toInt() : 0) : const [6, 0, 1, 2, 3, 4]).toSet();
  late final govs = d0.l('govs').map((x) => x is num ? x.toInt() : 0).toSet();
  late bool all = govs.isEmpty;
  late final from = TextEditingController(text: '${d0['from'] == null ? 1 : d0.i('from')}');
  late final to = TextEditingController(text: '${d0['to'] == null ? 7 : d0.i('to')}');
  late final max = TextEditingController(text: '${d0.i('max')}');
  late int cut = d0['cut'] == null ? 24 : d0.i('cut');
  List<Json> geo = [];
  bool dirty = false;

  @override
  void initState() {
    super.initState();
    geoList().then((g) {
      if (mounted) setState(() => geo = g);
    }).catchError((Object _) {});
  }

  void ch(VoidCallback f) => setState(() {
        f();
        dirty = true;
      });

  Future<void> save() async {
    final f = numOf(from).round(), t = numOf(to).round();
    if (on && wd.isEmpty) throw ApiError(400, 'wd', 'اختار يوم واحد على الأقل.');
    if (t < f) throw ApiError(400, 'to', '«لحد» لازم يكون بعد «من».');
    await saveShip2('dday', {'on': on, 'wd': (wd.toList()..sort()), 'from': f, 'to': t, 'cut': cut, 'max': numOf(max).round(), 'parts': parts, 'must': must, 'govs': all ? <int>[] : govs.toList()});
    if (!mounted) return;
    dirty = false;
    toast(context, 'اتحفظ ✅');
    Navigator.pop(context);
  }

  @override
  Widget build(BuildContext context) => LeaveGuard(
        dirty: dirty,
        child: SbPage(
          title: 'ميعاد التوصيل',
          body: Items([
            SwitchRow(title: 'الزبون يختار يوم التوصيل', sub: 'بيظهرله في صفحة الطلب، من الأيام اللي هنا بس', value: on, onChanged: (v) => ch(() => on = v)),
            const SubHead('بتوصّل أيام إيه؟'),
            Wrap(spacing: 6, runSpacing: 6, children: [
              for (var i = 0; i < 7; i++) FilterChip(label: Text(_wd[i]), selected: wd.contains(i), onSelected: (v) => ch(() => v ? wd.add(i) : wd.remove(i))),
            ]),
            NumField(from, 'من بعد كام يوم', helper: '0 = النهارده، 1 = بكرة', onChanged: (_) => ch(() {})),
            NumField(to, 'لحد كام يوم قدام', onChanged: (_) => ch(() {})),
            Pick<int>(label: 'آخر ميعاد للطلب عشان أقرب يوم', value: cut, items: _cuts, onChanged: (v) => ch(() => cut = v)),
            NumField(max, 'أكتر عدد أوردرات في اليوم', helper: '0 = من غير حد. اليوم اللي يتملى مابيظهرش', onChanged: (_) => ch(() {})),
            SwitchRow(title: 'الزبون يختار الصبح ولا بالليل', value: parts, onChanged: (v) => ch(() => parts = v)),
            SwitchRow(title: 'لازم يختار يوم', sub: 'لو مقفولة يقدر يسيبها والمتجر يحدد', value: must, onChanged: (v) => ch(() => must = v)),
            const SubHead('لأنهي محافظات؟'),
            SwitchRow(title: 'كل المحافظات', value: all, onChanged: (v) => ch(() => all = v)),
            if (!all)
              Wrap(spacing: 6, runSpacing: 6, children: [
                for (final g in geo) FilterChip(label: Text(g.ss('n').firstOrNull ?? ''), selected: govs.contains(g.i('id')), onSelected: (v) => ch(() => v ? govs.add(g.i('id')) : govs.remove(g.i('id')))),
              ]),
            BusyButton('احفظ', expand: true, onPressed: save),
          ]),
        ),
      );
}

/// «الأيام الجاية» (ship2.js s2Next)
Future<void> nextDays(BuildContext context) async {
  Json r;
  try {
    r = await shopGet('sday');
  } catch (e) {
    if (context.mounted) toast(context, errText(e), error: true);
    return;
  }
  if (!context.mounted) return;
  final seen = r.ss('seen'), next = r.ls('next');
  await showModalBottomSheet<void>(
    context: context,
    isScrollControlled: true,
    builder: (c) => SafeArea(
      child: Padding(
        padding: const EdgeInsets.fromLTRB(20, 0, 20, 16),
        child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Text('الأيام الجاية', style: Theme.of(c).textTheme.titleMedium),
          const SizedBox(height: 6),
          Hint('اللي الزبون شايفه دلوقتي: ${seen.isEmpty ? 'مفيش أيام متاحة' : seen.join('، ')}'),
          const SizedBox(height: 8),
          if (next.isEmpty)
            const EmptyState('لسه مفيش أوردرات ليها يوم.', icon: '📅')
          else
            for (final x in next)
              ListTile(contentPadding: EdgeInsets.zero, title: Text(x.s('t')), trailing: Text(plural(x.i('n'), 'أوردر واحد', 'أوردرين', 'أوردرات', 'أوردر'), style: const TextStyle(fontWeight: FontWeight.w600))),
        ]),
      ),
    ),
  );
}

// ---------------------------------------------------------------- «الزبون يختار شركة الشحن» (ShopShipPick.cs)

class PickScreen extends StatefulWidget {
  final Json? tab;
  const PickScreen({super.key, this.tab});
  @override
  State<PickScreen> createState() => _PickScreenState();
}

class _Opt {
  String k, pm, dm;
  bool on, free;
  final List<TextEditingController> n;
  final TextEditingController pa, pf, d1, d2;
  _Opt(Json o)
      : k = o.s('k'),
        on = o.b('on'),
        pm = o.s('pm', 'gov').isEmpty ? 'gov' : o.s('pm', 'gov'),
        dm = o.s('dm', 'gov').isEmpty ? 'gov' : o.s('dm', 'gov'),
        free = o['free'] != false,
        n = twoOf(o['n']),
        pa = TextEditingController(text: numText(o.n('pa'))),
        pf = TextEditingController(text: numText(o.n('pf'))),
        d1 = TextEditingController(text: '${o['d1'] == null ? 1 : o.i('d1')}'),
        d2 = TextEditingController(text: '${o['d2'] == null ? 3 : o.i('d2')}');
}

class _PickScreenState extends State<PickScreen> {
  late final ln = (widget.tab?.ls('list') ?? ShopState.I.carriers?.ls('list') ?? const <Json>[]).where((x) => x.b('linked') && !x.b('soon')).toList();
  late bool on = _s2('pick').b('on');
  late final opts = <_Opt>[];
  List<Json> geo = [];
  bool dirty = false;

  @override
  void initState() {
    super.initState();
    final have = _s2('pick').ls('opts').map(_Opt.new).toList();
    for (final w in ['self', ...ln.map((x) => x.s('id'))]) {
      if (!have.any((o) => o.k == w)) have.add(_Opt({'k': w, 'on': false, 'n': ['', ''], 'pm': 'gov', 'pa': 0, 'pf': 0, 'dm': 'gov', 'd1': 1, 'd2': 3, 'free': true}));
    }
    opts.addAll(have);
    geoList().then((g) {
      if (mounted) setState(() => geo = g);
    }).catchError((Object _) {});
  }

  bool usable(_Opt o) => o.k == 'self' || ln.any((x) => x.s('id') == o.k);
  String nameOf(_Opt o) => o.n[0].text.trim().isNotEmpty ? o.n[0].text.trim() : _pkName({'k': o.k}, widget.tab);

  void ch(VoidCallback f) => setState(() {
        f();
        dirty = true;
      });

  Future<void> save() async {
    if (on && opts.where((o) => o.on && usable(o)).length < 2) throw ApiError(400, 'opts', 'شغّل اختيارين على الأقل، أو اقفل الخاصية.');
    await saveShip2('pick', {
      'on': on,
      'opts': [
        for (final o in opts)
          {
            'k': o.k,
            'on': o.on && usable(o),
            'n': twoText(o.n),
            'pm': o.pm,
            'pa': numOf(o.pa),
            'pf': numOf(o.pf),
            'dm': o.dm,
            'd1': numOf(o.d1).round(),
            'd2': numOf(o.d2).round() < numOf(o.d1).round() ? numOf(o.d1).round() : numOf(o.d2).round(),
            'free': o.free,
          },
      ],
    });
    await ShopState.I.load().catchError((Object _) => <String, dynamic>{});
    if (!mounted) return;
    dirty = false;
    toast(context, 'اتحفظ ✅');
    Navigator.pop(context);
  }

  @override
  Widget build(BuildContext context) {
    final st = ShopState.I.value;
    final sh = st.m('settings').m('ship');
    final z = sh.s('mode') == 'zones' ? st.ls('zones').where((x) => x['f'] != null && !x.b('off')).firstOrNull : null;
    final gName = z != null ? govName(geo, z.i('g')).ifBlank('المحافظة') : 'أي محافظة';
    final baseF = z != null ? z.n('f') : sh.n('fee');
    final baseD = (z != null && z.s('d').isNotEmpty) ? z.s('d') : sh.s('days');
    double feeOf(_Opt o) => o.pm == 'flat' ? numOf(o.pf) : (baseF + numOf(o.pa)).clamp(0, double.infinity).toDouble();
    String daysOf(_Opt o) => o.dm == 'own' ? (numOf(o.d1) >= numOf(o.d2) ? fmt(numOf(o.d1)) : '${fmt(numOf(o.d1))}-${fmt(numOf(o.d2))}') : baseD;
    final s = Sb.of(context);
    return LeaveGuard(
      dirty: dirty,
      child: SbPage(
        title: 'الزبون يختار شركة الشحن',
        body: Items([
          SwitchRow(title: 'الزبون يختار هيستلم مع مين', sub: 'في صفحة الطلب، بعد المحافظة والمدينة، بيظهرله كل اختيار بسعره ومدته. بيظهر بس لو فيه اختيارين شغالين على الأقل.', value: on, onChanged: (v) => ch(() => on = v)),
          const Hint('الترتيب مهم: الأول بيبقى متعلّم عليه لوحده لحد ما الزبون يغيّره. اللي يختاره الزبون بيظهر في الأوردر، و«ابعت للشحن» بيبدأ بيه.'),
          Hint('سعر المحافظة هو اللي في «سعر الشحن» (${z != null ? '$gName ${money(baseF)}' : 'دلوقتي ${money(baseF)}'}${baseD.isNotEmpty ? '، $baseD يوم' : ''})، ومعاه حساب المدينة والوزن لو شغّال.'),
          for (var i = 0; i < opts.length; i++)
            Builder(builder: (context) {
              final o = opts[i];
              final ok = usable(o);
              return CardBox(
                child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  Row(children: [
                    Expanded(child: Text('${i + 1}. ${nameOf(o)}', style: const TextStyle(fontWeight: FontWeight.w700))),
                    if (!ok) Pill('مش مربوطة', color: s.muted),
                    IconButton(tooltip: 'لفوق', icon: const Icon(Icons.keyboard_arrow_up_rounded), onPressed: i == 0 ? null : () => ch(() => opts.insert(i - 1, opts.removeAt(i)))),
                    IconButton(tooltip: 'لتحت', icon: const Icon(Icons.keyboard_arrow_down_rounded), onPressed: i == opts.length - 1 ? null : () => ch(() => opts.insert(i + 1, opts.removeAt(i)))),
                  ]),
                  SwitchRow(title: 'الزبون يقدر يختارها', sub: ok ? null : 'اربط الشركة الأول من «هتوصّل الأوردرات إزاي؟»', value: o.on && ok, onChanged: ok ? (v) => ch(() => o.on = v) : null),
                  Two(o.n, 'الاسم اللي الزبون يشوفه', hint: o.k == 'self' ? 'توصيل المتجر' : _pkName({'k': o.k}, widget.tab), maxLength: 40, onChanged: (_) => ch(() {})),
                  const SizedBox(height: 8),
                  Pick<String>(label: 'السعر', value: o.pm, items: const [('gov', 'زي أسعار المحافظات'), ('flat', 'سعر واحد لكل مكان')], onChanged: (v) => ch(() => o.pm = v)),
                  const SizedBox(height: 8),
                  if (o.pm == 'flat')
                    NumField(o.pf, 'السعر', suffix: 'ج', decimal: true, onChanged: (_) => ch(() {}))
                  else
                    Field(o.pa, 'زيادة أو نقص على سعر المحافظة', suffix: 'ج', dir: TextDirection.ltr, keyboard: const TextInputType.numberWithOptions(decimal: true, signed: true), helper: '10 = أغلى بـ 10، و-10 = أرخص بـ 10، و0 = نفس السعر', onChanged: (_) => ch(() {})),
                  const SizedBox(height: 8),
                  Pick<String>(label: 'المدة', value: o.dm, items: const [('gov', 'زي أيام المحافظات'), ('own', 'من كام لكام يوم')], onChanged: (v) => ch(() => o.dm = v)),
                  if (o.dm == 'own')
                    Row(children: [
                      Expanded(child: NumField(o.d1, 'من', onChanged: (_) => ch(() {}))),
                      const SizedBox(width: 10),
                      Expanded(child: NumField(o.d2, 'لحد', onChanged: (_) => ch(() {}))),
                    ]),
                  SwitchRow(title: '«شحن مجاني فوق» بيتطبّق عليها', sub: 'لو مقفولة، الزبون بيدفع شحنها حتى لو عدّى المبلغ', value: o.free, onChanged: (v) => ch(() => o.free = v)),
                  Hint('مثال من أسعارك: لـ$gName الزبون يشوفها بـ ${money(feeOf(o))}${daysOf(o).isNotEmpty ? ' وبتوصل في ${daysOf(o)} يوم' : ''}.'),
                ]),
              );
            }),
          BusyButton('احفظ', expand: true, onPressed: save),
        ]),
      ),
    );
  }
}

extension _Blank on String {
  String ifBlank(String or) => isEmpty ? or : this;
}

// ---------------------------------------------------------------- «الشحن بالوزن أو المدينة»

class RateScreen extends StatefulWidget {
  const RateScreen({super.key});
  @override
  State<RateScreen> createState() => _RateScreenState();
}

class _RateScreenState extends State<RateScreen> {
  late final r0 = _s2('srate');
  late bool on = r0.b('on');
  late final inc = TextEditingController(text: numText(r0.n('inc'))), per = TextEditingController(text: numText(r0.n('per'))), w = TextEditingController(text: numText(r0.n('w')));
  late final zones = [for (final z in r0.ls('zones')) (g: z.i('g'), inc: TextEditingController(text: numText(z.n('inc'))), per: TextEditingController(text: numText(z.n('per'))))];
  late final cities = [for (final x in r0.ls('cities')) (g: x.i('g'), c: TextEditingController(text: x.s('c')), f: TextEditingController(text: numText(x.n('f'))))];
  List<Json> geo = [];
  bool dirty = false;

  @override
  void initState() {
    super.initState();
    geoList().then((g) {
      if (mounted) setState(() => geo = g);
    }).catchError((Object _) {});
  }

  void ch(VoidCallback f) => setState(() {
        f();
        dirty = true;
      });

  List<(int, String)> get govItems => [(0, 'المحافظة'), for (final g in geo) (g.i('id'), g.ss('n').firstOrNull ?? '')];

  Future<void> save() async {
    await saveShip2('srate', {
      'on': on,
      'w': numOf(w),
      'inc': numOf(inc),
      'per': numOf(per),
      'zones': [for (final z in zones.where((z) => z.g > 0)) {'g': z.g, 'inc': numOf(z.inc), 'per': numOf(z.per)}],
      'cities': [for (final x in cities.where((x) => x.g > 0 && x.c.text.trim().isNotEmpty)) {'g': x.g, 'c': x.c.text.trim(), 'f': numOf(x.f)}],
    });
    if (!mounted) return;
    dirty = false;
    toast(context, 'اتحفظ ✅');
    Navigator.pop(context);
  }

  @override
  Widget build(BuildContext context) => LeaveGuard(
        dirty: dirty,
        child: SbPage(
          title: 'الشحن بالوزن أو المدينة',
          body: Items([
            SwitchRow(title: 'شغّل الحساب ده', sub: 'مقفول = سعر المحافظة زي ما هو. «شحن مجاني فوق» شغّال في الحالتين', value: on, onChanged: (v) => ch(() => on = v)),
            const SubHead('الوزن'),
            NumField(inc, 'السعر شامل لحد', suffix: 'كجم', decimal: true, onChanged: (_) => ch(() {})),
            NumField(per, 'كل كيلو زيادة بـ', suffix: 'ج', decimal: true, helper: '0 = الوزن مابيفرقش', onChanged: (_) => ch(() {})),
            NumField(w, 'وزن القطعة لو ماكتبتوش', suffix: 'كجم', decimal: true, onChanged: (_) => ch(() {})),
            const Hint('مثال: شامل لحد 2 كجم وكل كيلو زيادة بـ 10: طلب 3.4 كجم بياخد سعر المحافظة + 20.'),
            const SubHead('وزن مختلف لمحافظات'),
            for (var i = 0; i < zones.length; i++)
              CardBox(
                child: Column(children: [
                  Row(children: [
                    Expanded(child: Pick<int>(label: 'المحافظة', value: zones[i].g, items: govItems, onChanged: (v) => ch(() => zones[i] = (g: v, inc: zones[i].inc, per: zones[i].per)))),
                    IconButton(tooltip: 'شيل', icon: const Icon(Icons.close_rounded), onPressed: () => ch(() => zones.removeAt(i))),
                  ]),
                  const SizedBox(height: 8),
                  Row(children: [
                    Expanded(child: NumField(zones[i].inc, 'شامل لحد', suffix: 'كجم', decimal: true, onChanged: (_) => ch(() {}))),
                    const SizedBox(width: 10),
                    Expanded(child: NumField(zones[i].per, 'الكيلو الزيادة', suffix: 'ج', decimal: true, onChanged: (_) => ch(() {}))),
                  ]),
                ]),
              ),
            Align(
              alignment: AlignmentDirectional.centerStart,
              child: OutlinedButton.icon(
                  onPressed: () => ch(() => zones.add((g: 0, inc: TextEditingController(text: inc.text), per: TextEditingController(text: per.text)))), icon: const Icon(Icons.add_rounded), label: const Text('محافظة')),
            ),
            const SubHead('مدن ليها سعر لوحدها'),
            for (var i = 0; i < cities.length; i++)
              CardBox(
                child: Column(children: [
                  Row(children: [
                    Expanded(child: Pick<int>(label: 'المحافظة', value: cities[i].g, items: govItems, onChanged: (v) => ch(() => cities[i] = (g: v, c: cities[i].c, f: cities[i].f)))),
                    IconButton(tooltip: 'شيل', icon: const Icon(Icons.close_rounded), onPressed: () => ch(() => cities.removeAt(i))),
                  ]),
                  const SizedBox(height: 8),
                  Row(children: [
                    Expanded(
                      child: Field(cities[i].c, 'المدينة', maxLength: 60, onChanged: (_) => ch(() {}), suffix: null),
                    ),
                    IconButton(
                      tooltip: 'اختار من القايمة',
                      icon: const Icon(Icons.list_rounded),
                      onPressed: () async {
                        final g = geo.where((x) => x.i('id') == cities[i].g).firstOrNull;
                        final l = g?.ss('c') ?? const <String>[];
                        if (l.isEmpty) return toast(context, 'اختار المحافظة الأول.');
                        final v = await pickFrom<String>(context, title: 'المدينة', items: l, label: (x) => x);
                        if (v != null) ch(() => cities[i].c.text = v);
                      },
                    ),
                  ]),
                  NumField(cities[i].f, 'السعر', suffix: 'ج', decimal: true, onChanged: (_) => ch(() {})),
                ]),
              ),
            Align(
              alignment: AlignmentDirectional.centerStart,
              child: OutlinedButton.icon(onPressed: () => ch(() => cities.add((g: 0, c: TextEditingController(), f: TextEditingController()))), icon: const Icon(Icons.add_rounded), label: const Text('مدينة')),
            ),
            BusyButton('احفظ', expand: true, onPressed: save),
          ]),
        ),
      );
}

// ---------------------------------------------------------------- «أوزان المنتجات» (?a=srate-w)
// 10 products a page and a search box past 10 (ship2.js A.s2W); the boxes live in p / v by id, so a weight typed on one page is kept
// on the others, and «احفظ» sends every product's and every size's weight.

class WeightsScreen extends StatefulWidget {
  const WeightsScreen({super.key});
  @override
  State<WeightsScreen> createState() => _WeightsScreenState();
}

class _WeightsScreenState extends State<WeightsScreen> {
  final p = <int, TextEditingController>{}, v = <int, TextEditingController>{};
  bool dirty = false;
  String q = '';   // «دوّر على منتج»: the product's name or a size's

  Future<Json> load() async {
    final r = await shopGet('srate-w');
    for (final x in r.ls('list')) {
      p[x.i('p')] = TextEditingController(text: numText(x.n('w'), blankZero: true));
      for (final y in x.ls('vars')) {
        v[y.i('v')] = TextEditingController(text: numText(y.n('w'), blankZero: true));
      }
    }
    return r;
  }

  Future<void> save() async {
    await Api.I.post('shop.ashx', {
      'a': 'srate-w',
      'items': [
        for (final e in p.entries) {'p': e.key, 'w': numOf(e.value)},
        for (final e in v.entries) {'v': e.key, 'w': numOf(e.value)},
      ],
    });
    if (!mounted) return;
    dirty = false;
    toast(context, 'اتحفظ ✅');
    Navigator.pop(context);
  }

  @override
  Widget build(BuildContext context) => LeaveGuard(
        dirty: dirty,
        child: SbPage(
          title: 'أوزان المنتجات',
          fab: SaveFab(onSave: save),
          body: LoadView<Json>(
            load: load,
            builder: (context, r, reload) {
              final all = r.ls('list'), k = q.toLowerCase();
              final l = k.isEmpty ? all : all.where((x) => x.s('n').toLowerCase().contains(k) || x.ls('vars').any((y) => y.s('l').toLowerCase().contains(k))).toList();
              void mark(String _) {
                if (!dirty) setState(() => dirty = true);
              }

              return Items([
                const Hint('بالكيلو، للقطعة الواحدة. المقاس أو اللون اللي وزنه مختلف اكتبله وزنه، والفاضي بياخد وزن المنتج.'),
                if (all.length > 10) SearchBox(initial: q, hint: 'دوّر على منتج', onChanged: (s) => setState(() => q = s.trim())),
                if (all.isEmpty)
                  const EmptyState('لسه مفيش منتجات.', icon: '📦')
                else if (l.isEmpty)
                  const EmptyState('مفيش منتج بالاسم ده.', icon: '🔎'),
                if (l.isNotEmpty)
                  PagedRows<Json>(
                    key: ValueKey('w-$q'),
                    items: l,
                    say: (n) => plural(n, 'منتج واحد', 'منتجين', 'منتجات', 'منتج'),
                    row: (context, x) => CardBox(
                    child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                      Row(children: [
                        Expanded(child: Text(x.s('n'), style: const TextStyle(fontWeight: FontWeight.w600))),
                        SizedBox(width: 110, child: NumField(p[x.i('p')]!, 'الوزن', suffix: 'كجم', decimal: true, hint: '0', onChanged: mark)),
                      ]),
                      for (final y in x.ls('vars'))
                        Padding(
                          padding: const EdgeInsets.only(top: 6),
                          child: Row(children: [
                            Expanded(child: Text(y.s('l'), style: TextStyle(color: Sb.of(context).muted))),
                            SizedBox(width: 110, child: NumField(v[y.i('v')]!, 'الوزن', suffix: 'كجم', decimal: true, hint: '—', onChanged: mark)),
                          ]),
                        ),
                    ]),
                    ),
                  ),
              ]);
            },
          ),
        ),
      );
}

// ---------------------------------------------------------------- «مراجعة فلوس التحصيل»: its switch

class CashSetScreen extends StatefulWidget {
  const CashSetScreen({super.key});
  @override
  State<CashSetScreen> createState() => _CashSetScreenState();
}

class _CashSetScreenState extends State<CashSetScreen> {
  late final c0 = _s2('scash');
  late bool on = c0.b('on');
  late final days = TextEditingController(text: '${c0.i('days') > 0 ? c0.i('days') : 14}');

  @override
  Widget build(BuildContext context) => SbPage(
        title: 'مراجعة فلوس التحصيل',
        body: Items([
          SwitchRow(title: 'شغّل المراجعة', value: on, onChanged: (v) => setState(() => on = v)),
          NumField(days, 'الشحنة تبقى متأخرة لو مااتدفعتش بعد', suffix: 'يوم'),
          const DeskNote('مطابقة ملف شركة الشحن واختيار الأعمدة.'),
          BusyButton('احفظ', expand: true, onPressed: () async {
            final n = numOf(days).round();
            await saveShip2('scash', {'on': on, 'days': n > 0 ? n : 14});
            if (!context.mounted) return;
            toast(context, 'اتحفظ ✅');
            Navigator.pop(context);
          }),
        ]),
      );
}

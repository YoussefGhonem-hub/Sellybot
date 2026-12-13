// /m/ship: «الشحن» (app.js V.ship + ship.js SB.shipTab + deliver.js SB.selfCard + ship2.js SB.ship2Tab):
//   «هتوصّل الأوردرات إزاي؟»: «بوصّل بنفسي» and a card per shipping company (Bosta, ShipBlu, J&T, Aramex; only when state.carriers is
//   sent and the plan doesn't hide «carriers»), «سعر الشحن» (one price or one per governorate: POST {a:"zones", zones, ship}),
//   «الشحنات» (GET ?a=ship-list {f, page}: 10 a page with the pages' numbers; a page past the end comes back as the last one), and «مواعيد التوصيل وحساب الشحن» (the extras in settings.ship2).
// Sending orders to a company, the labels, cancelling and «وصلتني» are in the orders (the orders folder).
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../features/wa/widgets.dart' show PageNav;
import '../../ui/kit.dart';
import 'common.dart';
import 'paged_rows.dart' show showTop;
import 'ship_carriers.dart';
import 'ship_more.dart';
import 'ship_size.dart';

class ShipScreen extends StatefulWidget {
  const ShipScreen({super.key});
  @override
  State<ShipScreen> createState() => _ShipScreenState();
}

const carrierEmoji = {'bosta': '🔴', 'shipblu': '🔵', 'jt': '🟥', 'aramex': '🟧'};
const _tone = {'made': 'b', 'picked': 'b', 'transit': 'b', 'out': 'b', 'attempt': 'bad', 'delivered': 'ok', 'returning': 'y', 'returned': 'y', 'cancelled': 'g', 'lost': 'bad', 'hold': 'y'};

String parcels(int n) => plural(n, 'شحنة واحدة', 'شحنتين', 'شحنات', 'شحنة');

extension IfEmpty on String {
  String ifEmpty(String or) => isEmpty ? or : this;
}

class _ShipScreenState extends State<ShipScreen> {
  bool ready = false, dirty = false;
  Object? error;
  List<Json> geo = [];
  Json? tab; // GET ?a=ship (Carriers.Tab)
  String mode = 'flat';
  final fee = TextEditingController(), freeOver = TextEditingController(), days = TextEditingController();
  List<TextEditingController> note = twoOf(null);
  final zones = <int, Json>{};
  // the shipments
  String lf = 'open';
  int lp = 0;
  Json? ll;
  bool listBusy = false;
  final _shipTop = GlobalKey();   // «الشحنات»' card: a page turned brings it into view

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => error = null);
    try {
      await ShopState.I.load();
      geo = await geoList();
      _fromState();
      if (ShopState.I.hasCarriers) {
        tab = await shopGet('ship');
        lf = tab!.i('look') > 0 ? 'look' : 'open';
        lp = 0;
        _list();
      }
      if (mounted) setState(() => ready = true);
    } catch (e) {
      if (mounted) setState(() => error = e);
    }
  }

  void _fromState() {
    final s = ShopState.I.settings.m('ship');
    mode = s.s('mode', 'flat');
    fee.text = numText(s.n('fee'));
    freeOver.text = numText(s.n('freeOver'), blankZero: true);
    days.text = s.s('days');
    note = twoOf(s['note']);
    zones
      ..clear()
      ..addEntries(ShopState.I.value.ls('zones').map((z) => MapEntry(z.i('g'), z)));
    dirty = false;
  }

  Future<void> _list() async {
    setState(() => listBusy = true);
    final f = lf, p = lp;
    try {
      final r = await shopGet('ship-list', {'f': f, 'page': '$p'});
      if (mounted && f == lf && p == lp) {
        setState(() {
          ll = r;
          lp = r.i('page');
        });
      }
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    } finally {
      if (mounted) setState(() => listBusy = false);
    }
  }

  /// a company was linked, changed or unlinked: the answer is the tab again (ship.js fresh())
  Future<void> fresh(Json t) async {
    setState(() => tab = t);
    await ShopState.I.load().catchError((Object _) => <String, dynamic>{});
    if (mounted) setState(() {});
    _list();
  }

  Future<void> save() async {
    final ship = {'fee': numOf(fee), 'freeOver': numOf(freeOver), 'days': days.text.trim(), 'note': twoText(note), 'mode': mode};
    await shopPost('zones', {'zones': mode == 'zones' ? zones.values.toList() : <Json>[], 'ship': ship});
    if (!mounted) return;
    setState(_fromState);
    toast(context, 'اتحفظ ✅');
  }

  void mark() {
    if (!dirty) setState(() => dirty = true);
  }

  @override
  Widget build(BuildContext context) => LeaveGuard(
        dirty: dirty,
        child: SbPage(
          title: 'الشحن',
          fab: dirty ? SaveFab(onSave: save) : null,
          body: !ready
              ? error != null
                  ? ErrorState(message: errText(error!), onRetry: _load)
                  : const Center(child: CircularProgressIndicator())
              : RefreshIndicator(
                  onRefresh: () async {
                    if (!dirty) await _load();
                  },
                  child: Items([
                    _how(context),
                    _price(context),
                    if (mode == 'zones') _zones(context),
                    if (tab != null) _shipments(context),
                    if (tab != null && (tab!.ls('list')).any((k) => k.b('linked'))) const ShipSizeEntry(src: 'shop'),   // «📏 حجم الشحنات»
                    _more(context),
                  ]),
                ),
        ),
      );

  // ---------- «هتوصّل الأوردرات إزاي؟» ----------
  Widget _how(BuildContext context) => FormCard(
        title: 'هتوصّل الأوردرات إزاي؟',
        sub: 'اختار اللي يناسبك، وينفع أكتر من طريقة: كل أوردر تبعته بالطريقة اللي تحبها.',
        children: [
          _selfCard(context),
          if (tab != null) for (final k in tab!.ls('list')) _carrierCard(context, k),
        ],
      );

  Widget _box(BuildContext context, {required String title, required bool on, String? onText, String? offText, required List<Widget> children}) {
    final s = Sb.of(context);
    return Container(
      padding: const EdgeInsets.all(12),
      decoration: BoxDecoration(borderRadius: BorderRadius.circular(14), border: Border.all(color: s.line)),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          Expanded(child: Text(title, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15))),
          Pill(on ? (onText ?? 'شغّال') : (offText ?? 'مقفول'), color: on ? s.ok : s.muted),
        ]),
        for (final c in children) Padding(padding: const EdgeInsets.only(top: 8), child: c),
      ]),
    );
  }

  Widget _selfCard(BuildContext context) {
    final self = ShopState.I.settings.m('ship2').m('self');
    final who = self.ls('who').where((w) => w.s('n').isNotEmpty).toList();
    final on = self.b('on') && who.isNotEmpty;
    final line = self.ss('line').firstOrNull ?? '';
    return _box(context, title: '🛵 بوصّل بنفسي', on: on, children: [
      const Hint('إنت أو حد من عندك بيوصّل الأوردرات. اكتب مين بيوصّل ورقمه، ولما الأوردر يخرج الزبون يعرف مين جايله ورقمه، في صفحة متابعة الطلب وعلى الواتساب.'),
      if (on) Text('${who.map((w) => w.s('n')).join('، ')}${line.isNotEmpty ? ' · $line' : ''}', style: const TextStyle(fontSize: 13.5)),
      Align(
        alignment: AlignmentDirectional.centerStart,
        child: on
            ? OutlinedButton(onPressed: () => _open(const SelfScreen()), child: const Text('الإعدادات'))
            : FilledButton(onPressed: () => _open(const SelfScreen()), child: const Text('مين بيوصّل؟')),
      ),
    ]);
  }

  /// an editor on top; a company's answer ({list, look}) is the tab again, anything else = the state again
  Future<void> _open(Widget w) async {
    final r = await openPage<Object>(context, w);
    if (!mounted) return;
    if (r is Map) {
      await fresh(asJson(r));
    } else {
      await ShopState.I.load().catchError((Object _) => <String, dynamic>{});
      if (mounted) setState(() {});
    }
  }

  Widget _carrierCard(BuildContext context, Json k) {
    final s = Sb.of(context);
    final id = k.s('id');
    final linked = k.b('linked');
    final x = k.m('x');
    final set = k.m('set');
    final keyName = id == 'jt' ? 'الباسورد' : id == 'aramex' ? 'الحساب' : 'المفتاح';
    final info = [
      if (k.s('acc').isNotEmpty) k.s('acc'),
      if (k.s('last4').isNotEmpty) '$keyName ••••${k.s('last4')}',
      if (x.s('keys').isNotEmpty) 'مفاتيحك ••••${x.s('keys')}',
      if (k.i('open') > 0) '${parcels(k.i('open'))} في الطريق',
    ].join(' · ');
    final pick = set.m('pickup');
    return _box(
      context,
      title: '${carrierEmoji[id] ?? '🚚'} ${k.s('name')}',
      on: linked && k.s('err').isEmpty,
      onText: 'مربوط',
      offText: linked ? 'الربط وقف' : 'مش مربوط',
      children: linked
          ? [
              if (info.isNotEmpty) Hint(info),
              if (k.s('err').isNotEmpty) Text(k.s('err'), style: TextStyle(color: s.err, fontSize: 13.5)),
              if (k.s('need').isNotEmpty) Text(k.s('need'), style: TextStyle(color: s.warn, fontSize: 13.5)),
              if (k.i('areas') == 0) Text('بنجيب ${id == 'aramex' ? 'مدن' : 'مناطق'} ${k.s('name')}، بياخد دقيقة أو اتنين.', style: TextStyle(color: s.warn, fontSize: 13.5)),
              if (id == 'jt') ..._jtPush(context, k),
              if (pick.s('date').isNotEmpty) Hint('آخر مندوب اتطلب: ${dayWords(pick.s('date'))} (${parcels(pick.i('n'))})${pick.s('no').isNotEmpty ? ' · رقم ${pick.s('no')}' : ''}'),
              Btns([
                if (k.b('pickup')) FilledButton(onPressed: () => _open(PickupScreen(k: k)), child: Text('اطلب مندوب${k.i('wait') > 0 ? ' (${fmt(k.i('wait'))})' : ''}')),
                OutlinedButton(onPressed: () => _open(CarrierSetScreen(k: k)), child: const Text('الإعدادات')),
                OutlinedButton(onPressed: () => _link(k), child: Text(id == 'jt' || id == 'aramex' ? 'غيّر البيانات' : 'غيّر المفتاح')),
                TextButton(onPressed: () => _off(k), style: TextButton.styleFrom(foregroundColor: s.err), child: const Text('افصله')),
              ]),
            ]
          : [
              for (final t in carrierAbout[id] ?? const <String>[]) Hint(t, color: s.ink),
              const Hint(carrierWhy),
              Align(alignment: AlignmentDirectional.centerStart, child: FilledButton(onPressed: () => _link(k), child: const Text('اربطها'))),
            ],
    );
  }

  List<Widget> _jtPush(BuildContext context, Json k) {
    final x = k.m('x');
    if (!x.b('own') || x.s('addr').isEmpty) return const [];
    final s = Sb.of(context);
    if (x.b('heard')) return [Text('✅ التحديثات بتوصل لحظتها', style: TextStyle(color: s.ok, fontSize: 13.5)), CopyLine(x.s('addr'), label: 'عنوان الإشعارات')];
    return [
      Text('⏳ لسه بنسأل كل ساعتين. سجّل عنوان الإشعارات ده في حسابك على J&T عشان التحديثات توصل لحظتها:', style: TextStyle(color: s.warn, fontSize: 13.5)),
      CopyLine(x.s('addr'), label: 'عنوان الإشعارات'),
      const Expand(title: 'إزاي أسجّله؟', child: Hint(jtSteps)),
    ];
  }

  Future<void> _link(Json k) async {
    final t = await openPage<Json>(context, CarrierLinkScreen(k: k));
    if (t == null || !mounted) return;
    await fresh(t);
    // linked but something is missing (the pickup address, …): its settings next (ship.js shLink)
    final n = tab!.ls('list').where((x) => x.s('id') == k.s('id')).firstOrNull;
    if (n != null && n.s('need').isNotEmpty && mounted) _open(CarrierSetScreen(k: n));
  }

  Future<void> _off(Json k) async {
    final open = k.i('open');
    if (!await confirm(context, title: 'تفصل ${k.s('name')}؟', body: open > 0 ? 'عندك ${parcels(open)} في الطريق، ومش هنعرف حالتهم بعد كده.' : null, ok: 'افصلها', danger: true)) return;
    try {
      final t = asJson(await Api.I.post('shop.ashx', {'a': 'ship-unlink', 'c': k.s('id')}));
      if (!mounted) return;
      toast(context, 'اتفصلت.');
      await fresh(t);
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  // ---------- «سعر الشحن» ----------
  Widget _price(BuildContext context) => FormCard(
        title: 'سعر الشحن',
        sub: 'الزبون بيشوف السعر والمدة لمحافظته قبل ما يأكد، والبوت بيقولهم كمان.',
        children: [
          Seg<String>(items: const [('flat', 'سعر واحد لكل مصر'), ('zones', 'سعر لكل محافظة'), ('ask', 'بيتحدد مع التأكيد')], value: mode, onChanged: (v) => setState(() {
                mode = v;
                dirty = true;
              })),
          // «بيتحدد مع التأكيد» (ship.mode "ask", app.js V.ship): no fee in the store, the owner says it when confirming
          if (mode == 'ask')
            const Note('مفيش سعر شحن في المتجر: السلة والمساعد بيقولوا للزبون «مصاريف الشحن بتتحدد معاك لما نأكد الطلب»، والإجمالي بيبان من غير الشحن. وانت بتأكد الأوردر، اكتب سعر الشحن من «عدّل الأوردر».'),
          if (mode != 'ask') NumField(fee, mode == 'flat' ? 'سعر الشحن' : 'السعر العادي', suffix: 'ج', decimal: true, helper: mode == 'zones' ? 'للمحافظات اللي تسيبها فاضية تحت' : null, onChanged: (_) => mark()),
          NumField(freeOver, 'شحن مجاني فوق', suffix: 'ج', decimal: true, helper: 'فاضي = مفيش', onChanged: (_) => mark()),
          Field(days, 'مدة التوصيل', hint: '2-4', suffix: 'يوم', maxLength: 30, onChanged: (_) => mark()),
          Two(note, 'ملاحظة عن التوصيل', hint: 'مثلًا: بنوصّل من السبت للخميس', maxLength: 200, onChanged: (_) => mark()),
        ],
      );

  Widget _zones(BuildContext context) {
    final s = Sb.of(context);
    return FormCard(title: 'المحافظات', sub: 'دوس على المحافظة تغيّر سعرها أو مدتها، أو تقفل التوصيل ليها.', children: [
      for (final g in geo)
        Builder(builder: (context) {
          final z = zones[g.i('id')] ?? {};
          final off = z.b('off');
          final parts = [
            z['f'] == null ? 'السعر: ${money(numOf(fee))}' : 'السعر: ${money(z.n('f'))}',
            if (z.s('d').isNotEmpty) '${z.s('d')} يوم' else if (days.text.trim().isNotEmpty) '${days.text.trim()} يوم',
            if (z['m'] != null && z.n('m') > 0) 'أقل طلب ${money(z.n('m'))}',
          ];
          return InkWell(
            onTap: () => _zone(g),
            child: Padding(
              padding: const EdgeInsets.symmetric(vertical: 6),
              child: Row(children: [
                Expanded(
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Text(g.ss('n').firstOrNull ?? '', style: TextStyle(fontWeight: FontWeight.w600, color: off ? s.muted : s.ink, decoration: off ? TextDecoration.lineThrough : null)),
                    Text(off ? 'مابنوصّلهاش' : parts.join(' · '), style: TextStyle(color: s.muted, fontSize: 12.5)),
                  ]),
                ),
                Icon(Icons.edit_outlined, size: 18, color: s.muted),
              ]),
            ),
          );
        }),
    ]);
  }

  Future<void> _zone(Json g) async {
    final id = g.i('id');
    final z = Map<String, dynamic>.of(zones[id] ?? {'g': id});
    final f = TextEditingController(text: z['f'] == null ? '' : numText(z.n('f')));
    final d = TextEditingController(text: z.s('d'));
    final m = TextEditingController(text: z['m'] == null ? '' : numText(z.n('m')));
    var on = !z.b('off');
    final ok = await showModalBottomSheet<bool>(
      context: context,
      isScrollControlled: true,
      builder: (c) => StatefulBuilder(
        builder: (c, set) => Padding(
          padding: EdgeInsets.fromLTRB(20, 0, 20, MediaQuery.of(c).viewInsets.bottom + 20),
          child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Text(g.ss('n').firstOrNull ?? '', style: Theme.of(c).textTheme.titleMedium),
            SwitchRow(title: 'بنوصّلها', value: on, onChanged: (v) => set(() => on = v)),
            NumField(f, 'السعر', suffix: 'ج', decimal: true, hint: fee.text),
            const SizedBox(height: 8),
            Field(d, 'المدة (يوم)', hint: days.text, maxLength: 20),
            NumField(m, 'أقل طلب', suffix: 'ج', decimal: true),
            const SizedBox(height: 12),
            FilledButton(onPressed: () => Navigator.pop(c, true), child: const Text('تمام')),
          ]),
        ),
      ),
    );
    if (ok != true || !mounted) return;
    setState(() {
      z['f'] = f.text.trim().isEmpty ? null : readNumber(f.text);
      z['d'] = d.text.trim();
      z['m'] = m.text.trim().isEmpty ? null : readNumber(m.text);
      z['off'] = !on;
      z['g'] = id;
      zones[id] = z;
      dirty = true;
    });
  }

  // ---------- «الشحنات» ----------
  void _page(int p) {
    setState(() => lp = p);
    showTop(_shipTop);
    _list();
  }

  Widget _shipments(BuildContext context) {
    final s = Sb.of(context);
    final l = ll?.ls('list') ?? const <Json>[];
    final pages = ll == null || ll!.i('size') == 0 ? 1 : (ll!.i('total') / ll!.i('size')).ceil();
    return FormCard(key: _shipTop, title: 'الشحنات', children: [
      Seg<String>(
        items: [('look', 'محتاجة تبص عليها${tab!.i('look') > 0 ? ' ${fmt(tab!.i('look'))}' : ''}'), ('open', 'في الطريق'), ('', 'الكل')],
        value: lf,
        onChanged: (v) {
          setState(() {
            lf = v;
            lp = 0;
            ll = null;
          });
          _list();
        },
      ),
      if (ll == null)
        const Center(child: Padding(padding: EdgeInsets.all(12), child: CircularProgressIndicator()))
      else if (l.isEmpty)
        EmptyState(lf == 'look' ? 'مفيش شحنة محتاجاك. كله ماشي.' : 'مفيش شحنات هنا.', icon: '📦')
      else ...[
        for (final x in l)
          InkWell(
            onTap: () => context.push('/m/orders/${x.i('order')}'),
            child: Padding(
              padding: const EdgeInsets.symmetric(vertical: 6),
              child: Row(children: [
                Expanded(
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Text('أوردر ${x.s('name')} · ${x.s('cName')}${x.s('tracking').isNotEmpty ? ' · ${x.s('tracking')}' : ''}', style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 14)),
                    Text(
                      [
                        x.s('why'),
                        if (x.i('n') > 0) plural(x.i('n'), 'محاولة واحدة', 'محاولتين', 'محاولات', 'محاولة'),
                        if (x.b('back') && !x.b('got')) 'مستنية «وصلتني»',
                        if (x.s('answered').isNotEmpty) 'الزبون ردّ' else if (x.s('rescued').isNotEmpty) 'اتبعتله رسالة',
                        if (x.s('state') == 'unsure') x.s('err'),
                        if (x.mOrNull('size') != null) shipSizeLine(x.m('size'), x.s('cName')),
                        ago(x.s('last').isNotEmpty ? x.s('last') : x.s('at')),
                      ].where((t) => t.isNotEmpty).join(' · '),
                      style: TextStyle(color: s.muted, fontSize: 12.5),
                    ),
                  ]),
                ),
                const SizedBox(width: 6),
                Column(crossAxisAlignment: CrossAxisAlignment.end, children: [
                  Text(money(x.n('cod')), style: const TextStyle(fontWeight: FontWeight.w700)),
                  const SizedBox(height: 2),
                  Pill(x.s('text'), color: toneColor(context, _pillTone(x))),
                ]),
              ]),
            ),
          ),
        const SizedBox(height: 6),
        PageNav(page: lp + 1, pages: pages < 1 ? 1 : pages, total: ll!.i('total'), per: ll!.i('size') > 0 ? ll!.i('size') : 10, say: parcels, onGo: (p) {
          if (!listBusy) _page(p - 1);
        }),
      ],
    ]);
  }

  String _pillTone(Json x) {
    final st = x.s('state');
    if (st == 'unsure' || st == 'failed') return 'bad';
    if (st == 'off') return 'g';
    if (st == 'making') return 'y';
    return _tone[x.s('ours')] ?? 'b';
  }

  // ---------- «مواعيد التوصيل وحساب الشحن» (ship2.js) ----------
  Widget _more(BuildContext context) {
    final s2 = ShopState.I.settings.m('ship2');
    final d = s2.m('dday'), r = s2.m('srate'), b = s2.m('sback'), c = s2.m('scash'), pk = s2.m('pick');
    const wd = ['الأحد', 'الاتنين', 'التلات', 'الأربع', 'الخميس', 'الجمعة', 'السبت'];
    final hasCar = tab != null;
    final names = pickNames(pk, tab);
    final days = d.l('wd').map((i) => wd[(i is num ? i.toInt() : 0).clamp(0, 6)]).join('، ');
    return FormCard(title: 'مواعيد التوصيل وحساب الشحن', sub: 'كل حاجة هنا مقفولة لحد ما تفتحها، ولما تبقى مقفولة مفيش حاجة بتتغيّر عند الزبون.', children: [
      _box(context, title: '📅 ميعاد التوصيل', on: d.b('on'), children: [
        Hint(d.b('on') ? 'الزبون بيختار يوم من: ${days.ifEmpty('مفيش أيام')}' : 'الزبون يختار يوم التوصيل وهو بيطلب، من الأيام اللي تحددها.'),
        Btns([
          FilledButton(onPressed: () => _open(const DayScreen()), child: const Text('الإعدادات')),
          if (d.b('on')) OutlinedButton(onPressed: () => nextDays(context), child: const Text('الأيام الجاية')),
        ]),
      ]),
      _box(context, title: '🚚 الزبون يختار شركة الشحن', on: pk.b('on'), children: [
        Hint(pk.b('on') ? 'الزبون بيختار: ${names.join('، ').ifEmpty('مفيش طرق شغالة')}' : 'لو بتوصّل بنفسك وبشركة شحن، أو بأكتر من شركة: كل واحدة بسعرها ومدتها، والزبون يختار.'),
        Align(alignment: AlignmentDirectional.centerStart, child: FilledButton(onPressed: () => _open(PickScreen(tab: tab)), child: const Text('الإعدادات'))),
      ]),
      _box(context, title: '⚖️ الشحن بالوزن أو المدينة', on: r.b('on'), children: [
        const Hint('سعر تاني لمدن معيّنة، وزيادة على كل كيلو فوق اللي السعر شامله.'),
        Btns([
          FilledButton(onPressed: () => _open(const RateScreen()), child: const Text('الإعدادات')),
          OutlinedButton(onPressed: () => _open(const WeightsScreen()), child: const Text('أوزان المنتجات')),
        ]),
      ]),
      if (hasCar)
        _box(context, title: '↩️ المندوب يجيب المرتجع', on: b.b('on'), children: [
          const Hint('من طلب الاسترجاع أو الاستبدال، دوسة واحدة وشركة الشحن تبعت مندوب للزبون.'),
          Align(
            alignment: AlignmentDirectional.centerStart,
            child: BusyButton(b.b('on') ? 'اقفلها' : 'شغّلها', ghost: b.b('on'), onPressed: () async {
              final on = !b.b('on');
              await saveShip2('sback', {'on': on});
              if (!mounted) return;
              toast(this.context, on ? 'اتشغّلت. هتلاقي الزرار في «المرتجعات» ✅' : 'اتقفلت.');
              setState(() {});
            }),
          ),
        ]),
      if (hasCar)
        _box(context, title: '💵 مراجعة فلوس التحصيل', on: c.b('on'), children: [
          const Hint('اللي المندوب حصّله قصاد اللي الشركة حوّلتهولك، وإيه اللي ناقص.'),
          Align(alignment: AlignmentDirectional.centerStart, child: OutlinedButton(onPressed: () => _open(const CashSetScreen()), child: Text(c.b('on') ? 'الإعدادات' : 'شغّلها'))),
          if (c.b('on')) const DeskNote('المراجعة نفسها: ملف شركة الشحن واختيار الأعمدة.'),
        ]),
    ]);
  }
}

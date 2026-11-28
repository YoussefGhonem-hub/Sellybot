// Sending orders to the linked shipping companies and what follows on an order (ship.js):
//   ShipSendScreen   «ابعت للشحن»: ship-check -> the orders whose area isn't clear pick it (ship-areas) -> ship-send, 3 at a time with progress,
//                    then the company's labels (ship-labels)
//   PickupScreen     «اطلب مندوب»: ship-pickup (GET ship gives the companies, their pickup places and what waits)
//   ShipCard         the carrier card on an order: the shipment's state and moves, refresh (ship-ask), cancel (ship-cancel, the companies
//                    that allow it: canCancel), «وصلتني» (ship-got), a number found by hand (ship-fix), «اتأكدت إنها مش عندهم» (ship-drop);
//                    or «ابعت لـ ...», and the company and tracking typed by hand (order-ship)
import 'package:material_ui/material_ui.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../../core/live.dart';
import '../../ui/kit.dart';
import 'common.dart';
import 'print.dart';

const _em = {'bosta': '🔴', 'shipblu': '🔵', 'jt': '🟥', 'aramex': '🟧'};
const _tone = {'made': 'b', 'picked': 'b', 'transit': 'b', 'out': 'b', 'attempt': 'bad', 'delivered': 'ok', 'returning': 'y', 'returned': 'y', 'cancelled': 'g', 'lost': 'bad', 'hold': 'y'};

/// ship.js pillOf: a shipment's state
Widget shipPill(BuildContext context, Json x) {
  final st = x.s('state');
  final tone = st == 'unsure' || st == 'failed' ? 'bad' : st == 'off' ? 'g' : st == 'making' ? 'y' : _tone[x.s('ours')] ?? 'b';
  return Pill(x.s('text'), color: toneColor(context, tone));
}

/// opens «ابعت للشحن» for these orders; true when at least one was sent
Future<bool> openShipSend(BuildContext context, List<int> ids) async {
  final ks = ShopState.I.linkedCarriers;
  if (ks.isEmpty) {
    toast(context, 'اربط شركة شحن الأول من «الشحن».', error: true);
    return false;
  }
  final r = await Navigator.of(context, rootNavigator: true).push<bool>(MaterialPageRoute(builder: (_) => ShipSendScreen(ids: ids)));
  return r == true;
}

class ShipSendScreen extends StatefulWidget {
  final List<int> ids;
  const ShipSendScreen({super.key, required this.ids});
  @override
  State<ShipSendScreen> createState() => _ShipSendScreenState();
}

class _ShipSendScreenState extends State<ShipSendScreen> {
  late final ks = ShopState.I.linkedCarriers;
  late String c = ks.first.s('id');
  Json? L;
  String? err;
  bool busy = false, first = true;
  int done = 0, total = 0;
  final sent = <int>[];

  String get name => ks.firstWhere((k) => k.s('id') == c, orElse: () => ks.first).s('name');
  /// the rows as the owner changes them (an area picked, a result): kept, since ls() gives fresh copies
  List<Json> rows = [];
  List<Json> get list => rows;
  List<Json> get ready => list.where((o) => o.s('err').isEmpty && o.s('tracking').isEmpty && o.s('key').isNotEmpty).toList();
  List<Json> get wants => list.where((o) => o.s('err').isEmpty && o.s('tracking').isEmpty && o.s('key').isEmpty).toList();

  @override
  void initState() {
    super.initState();
    _start();
  }

  Future<void> _start() async {
    try {
      final p = await SharedPreferences.getInstance();
      final x = p.getString('sm-ship');
      if (x != null && ks.any((k) => k.s('id') == x)) c = x;
    } catch (_) {}
    _load();
  }

  Future<void> _load() async {
    setState(() {
      L = null;
      err = null;
    });
    try {
      final r = asJson(await Api.I.post('shop.ashx', {'a': 'ship-check', 'c': c, 'ids': widget.ids}));
      if (!mounted) return;
      // «الزبون يختار شركة الشحن»: start on the company the customer chose, when they all chose the same linked one
      if (first) {
        first = false;
        final pk = r.ls('list').map((o) => o.s('pick')).where((x) => x.isNotEmpty).toSet();
        if (pk.length == 1 && pk.first != c && ks.any((k) => k.s('id') == pk.first)) {
          c = pk.first;
          await _load();
          return;
        }
      }
      setState(() {
        L = r;
        rows = r.ls('list');
      });
      if (r.b('empty')) {
        Future.delayed(const Duration(seconds: 6), () {
          if (mounted && L != null && L!.b('empty') && !busy) _load();
        });
      }
    } catch (e) {
      if (!mounted) return;
      toast(context, errText(e), error: true);
      setState(() => err = errText(e));
    }
  }

  Future<void> _company(String v) async {
    if (busy || v == c) return;
    c = v;
    try {
      (await SharedPreferences.getInstance()).setString('sm-ship', c);
    } catch (_) {}
    _load();
  }

  /// the same city in the other rows takes the same area, until the owner says otherwise
  void _set(Json o, Json m) {
    setState(() {
      o['key'] = m.s('k');
      o['area'] = m.s('t');
      o['fail'] = '';
      for (final x in list) {
        if (!identical(x, o) && x.s('key').isEmpty && x.s('err').isEmpty && x.s('place') == o.s('place')) {
          x['key'] = m.s('k');
          x['area'] = m.s('t');
        }
      }
    });
  }

  Future<void> _search(Json o) async {
    final m = await pickArea(context, c, o.i('gov'), 'منطقة أوردر #${o.i('no')}', o.ls('more'));
    if (m != null) _set(o, m);
  }

  Future<void> _go() async {
    if (busy) return;
    final l = ready;
    setState(() {
      busy = true;
      done = 0;
      total = l.length;
    });
    try {
      for (var i = 0; i < l.length; i += 3) {
        final part = l.sublist(i, i + 3 > l.length ? l.length : i + 3);
        final r = asJson(await Api.I.post('shop.ashx', {
          'a': 'ship-send',
          'c': c,
          'items': [for (final o in part) {'id': o.i('id'), 'area': o.s('key')}],
        }));
        final res = r.ls('list');
        setState(() {
          for (final x in res) {
            final o = list.firstWhere((y) => y.i('id') == x.i('id'), orElse: () => <String, dynamic>{});
            if (o.isEmpty) continue;
            if (x.b('ok')) {
              o['tracking'] = x.s('tracking');
              o['had'] = x.b('had');
              o['fail'] = '';
              sent.add(o.i('id'));
            } else {
              o['fail'] = x.s('err');
              if (x.s('code') == 'area') o['key'] = '';
            }
            done++;
          }
        });
        if (res.any((x) => x.s('code') == 'net' || x.s('code') == 'badkey')) break;
      }
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    } finally {
      if (mounted) setState(() => busy = false);
      ShopState.I.refresh();
      Badges.I.refresh();
    }
    if (mounted && sent.isNotEmpty && list.every((o) => o.s('tracking').isNotEmpty || o.s('err').isNotEmpty)) toast(context, '${ordersN(sent.length)} اتبعت لـ $name ✅');
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return PopScope(
      canPop: !busy,
      onPopInvokedWithResult: (did, _) {
        if (!did && busy) toast(context, 'استنى لحد ما الإرسال يخلص.');
      },
      child: Scaffold(
        appBar: AppBar(
          title: const Text('ابعت للشحن'),
          leading: BackButton(onPressed: busy ? null : () => Navigator.pop(context, sent.isNotEmpty)),
        ),
        body: SafeArea(
          top: false,
          child: Column(children: [
            if (busy) LinearProgressIndicator(value: total == 0 ? null : done / total, minHeight: 3),
            Expanded(
              child: ListView(padding: const EdgeInsets.fromLTRB(16, 12, 16, 24), children: [
                if (ks.length > 1 && sent.isEmpty) ...[
                  SingleChildScrollView(
                    scrollDirection: Axis.horizontal,
                    child: Row(children: [
                      for (final k in ks)
                        Padding(
                          padding: const EdgeInsetsDirectional.only(end: 8),
                          child: ChoiceChip(label: Text('${_em[k.s('id')] ?? '🚚'} ${k.s('name')}'), selected: k.s('id') == c, showCheckmark: false, onSelected: busy ? null : (_) => _company(k.s('id'))),
                        ),
                    ]),
                  ),
                  const SizedBox(height: 12),
                ],
                if (L == null && err == null)
                  const Padding(padding: EdgeInsets.all(30), child: Center(child: CircularProgressIndicator()))
                else if (L == null)
                  ErrorState(message: err!, onRetry: _load)
                else ...[
                  if (L!.s('need').isNotEmpty) ...[Risk(L!.s('need')), const SizedBox(height: 10)],
                  if (L!.b('empty')) ...[Note('لسه بنجيب مناطق $name. استنى شوية وهتظهر لوحدها.', color: s.warn), const SizedBox(height: 10)],
                  for (final o in list) Padding(padding: const EdgeInsets.only(bottom: 10), child: _row(s, o)),
                ],
              ]),
            ),
            if (L != null) _foot(s),
          ]),
        ),
      ),
    );
  }

  Widget _row(Sb s, Json o) {
    final ok = o.s('tracking').isNotEmpty, bad = o.s('err').isNotEmpty || o.s('fail').isNotEmpty, need = !ok && !bad && o.s('key').isEmpty;
    final pick = o.s('pick');
    return CardBox(
      border: ok ? s.ok.withValues(alpha: .5) : bad ? s.err.withValues(alpha: .5) : need ? s.warn.withValues(alpha: .6) : null,
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Row(children: [
          Expanded(child: Text('#${o.i('no')} ${o.s('name')}', style: const TextStyle(fontWeight: FontWeight.w700))),
          Text(o.n('cod') > 0 ? egp(o.n('cod')) : 'مدفوع', style: const TextStyle(fontWeight: FontWeight.w700)),
        ]),
        const SizedBox(height: 2),
        Hint('${o.s('place')} · ${o.s('addr')}'),
        if (pick.isNotEmpty && pick != c && !ok)
          Hint('الزبون اختار ${ks.where((k) => k.s('id') == pick).firstOrNull?.s('name') ?? (pick == 'self' ? 'توصيل المتجر' : pick)}', color: s.warn),
        if (ok)
          Wrap(crossAxisAlignment: WrapCrossAlignment.center, children: [Text('✅ ${o.b('had') ? 'كان متبعت' : 'اتبعت'} · ', style: TextStyle(color: s.ok)), Ltr(o.s('tracking'), style: TextStyle(color: s.ok, fontWeight: FontWeight.w600))])
        else if (o.s('err').isNotEmpty)
          Text(o.s('err'), style: TextStyle(color: s.err))
        else ...[
          if (o.s('fail').isNotEmpty) Text(o.s('fail'), style: TextStyle(color: s.err)),
          for (final w in o.ss('warn')) Hint('⚠️ $w', color: s.warn),
          const SizedBox(height: 6),
          if (o.s('key').isNotEmpty)
            Wrap(spacing: 8, crossAxisAlignment: WrapCrossAlignment.center, children: [
              Pill(o.s('area'), color: s.info),
              TextButton(onPressed: busy ? null : () => _search(o), child: const Text('غيّرها')),
            ])
          else ...[
            Hint('اختار منطقته عند $name:', color: s.warn),
            const SizedBox(height: 4),
            Wrap(spacing: 6, runSpacing: 6, children: [
              for (final m in o.ls('more').take(5))
                ActionChip(label: Text(m.s('t').split(' › ').reversed.take(2).toList().reversed.join(' › ')), onPressed: busy ? null : () => _set(o, m)),
              ActionChip(avatar: const Icon(Icons.search_rounded, size: 16), label: const Text('دوّر'), onPressed: busy ? null : () => _search(o)),
            ]),
          ],
        ],
      ]),
    );
  }

  Widget _foot(Sb s) {
    final r = ready;
    return Material(
      color: s.card,
      elevation: 8,
      child: Padding(
        padding: const EdgeInsets.fromLTRB(16, 10, 16, 10),
        child: sent.isNotEmpty && r.isEmpty && !busy
            ? Row(children: [
                Expanded(child: FilledButton(onPressed: () => carrierLabels(context, sent), child: Text('اطبع ${fmt(sent.length)} ${sent.length > 2 && sent.length < 11 ? 'بوليصات' : 'بوليصة'}'))),
                const SizedBox(width: 8),
                OutlinedButton(onPressed: () => Navigator.pop(context, true), child: const Text('تمام')),
              ])
            : Column(mainAxisSize: MainAxisSize.min, children: [
                if (wants.isNotEmpty || done > 0)
                  Padding(
                    padding: const EdgeInsets.only(bottom: 6),
                    child: Hint([if (wants.isNotEmpty) '${fmt(wants.length)} محتاج منطقة', if (done > 0) '${fmt(done)} خلصوا'].join(' · ')),
                  ),
                SizedBox(
                  width: double.infinity,
                  child: FilledButton(
                    onPressed: !busy && r.isNotEmpty && L!.s('need').isEmpty && !L!.b('empty') ? _go : null,
                    child: busy ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2.4, color: Colors.white)) : Text('ابعت ${r.isNotEmpty ? ordersN(r.length) : ''} لـ $name'),
                  ),
                ),
              ]),
      ),
    );
  }
}

// ---------------------------------------------------------------- an area of the company

/// ship.js pickArea: one of the company's areas, by typing ({k, t, off}); [first] are the suggestions already known
Future<Json?> pickArea(BuildContext context, String c, int gov, String title, [List<Json> first = const []]) => showModalBottomSheet<Json>(
      context: context,
      isScrollControlled: true,
      useSafeArea: true,
      showDragHandle: true,
      builder: (_) => _AreaSheet(c: c, gov: gov, title: title, first: first),
    );

class _AreaSheet extends StatefulWidget {
  final String c, title;
  final int gov;
  final List<Json> first;
  const _AreaSheet({required this.c, required this.gov, required this.title, required this.first});
  @override
  State<_AreaSheet> createState() => _AreaSheetState();
}

class _AreaSheetState extends State<_AreaSheet> {
  late List<Json> l = widget.first;
  late int g = widget.gov;
  String q = '';
  int n = 0;
  bool loading = false;

  @override
  void initState() {
    super.initState();
    if (l.isEmpty) _load(first: true);
  }

  Future<void> _load({bool first = false}) async {
    final k = ++n;
    if (first) {
      loading = true;
    } else {
      setState(() => loading = true);
    }
    try {
      final r = asJson(await Api.I.get('shop.ashx', q: {'a': 'ship-areas', 'c': widget.c, 'gov': '$g', 'q': q}));
      if (k != n || !mounted) return;
      setState(() {
        l = r.ls('list');
        loading = false;
      });
    } catch (e) {
      if (!mounted) return;
      setState(() => loading = false);
      toast(context, errText(e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return SizedBox(
      height: MediaQuery.of(context).size.height * .8,
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Padding(padding: const EdgeInsets.fromLTRB(20, 0, 20, 8), child: Text(widget.title, style: Theme.of(context).textTheme.titleMedium)),
        Padding(
          padding: const EdgeInsets.symmetric(horizontal: 16),
          child: SearchBox(
              hint: 'المدينة أو الحي',
              delay: const Duration(milliseconds: 220),
              onChanged: (v) {
                q = v;
                _load();
              }),
        ),
        if (widget.gov > 0)
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: 16),
            child: SwitchRow(
                title: 'دوّر في كل المحافظات',
                value: g == 0,
                onChanged: (on) {
                  g = on ? 0 : widget.gov;
                  _load();
                }),
          ),
        if (loading) const LinearProgressIndicator(minHeight: 2),
        Expanded(
          child: l.isEmpty && !loading
              ? const EmptyState('مالقيناش. جرّب كلمة تانية.', icon: '🔎')
              : ListView(children: [
                  for (final x in l)
                    ListTile(
                      enabled: !x.b('off'),
                      title: Text(x.s('t')),
                      subtitle: x.b('off') ? Text('مابيوصّلوش هنا', style: TextStyle(color: s.err)) : null,
                      onTap: () => Navigator.pop(context, x),
                    ),
                ]),
        ),
      ]),
    );
  }
}

// ---------------------------------------------------------------- the courier

/// «اطلب مندوب»: the linked companies that take a pickup call; one of them, then its form
Future<void> openPickup(BuildContext context) async {
  Json t;
  try {
    t = asJson(await Api.I.get('shop.ashx', q: {'a': 'ship'}));
  } catch (e) {
    if (context.mounted) toast(context, errText(e), error: true);
    return;
  }
  if (!context.mounted) return;
  final ks = t.ls('list').where((k) => k.b('linked') && k.b('pickup')).toList();
  if (ks.isEmpty) {
    toast(context, t.ls('list').any((k) => k.b('linked')) ? 'مندوب J&T بييجي مع الأوردر نفسه، في الميعاد اللي في الإعدادات.' : 'اربط شركة شحن الأول من «الشحن».', error: true);
    return;
  }
  final k = ks.length == 1
      ? ks.first
      : await pickFrom<Json>(context, title: 'اطلب مندوب', items: ks, label: (k) => '${_em[k.s('id')] ?? '🚚'} ${k.s('name')}', sub: (k) => k.i('wait') > 0 ? '${parcelsN(k.i('wait'))} مستنية' : '');
  if (k == null || !context.mounted) return;
  await Navigator.of(context, rootNavigator: true).push(MaterialPageRoute(builder: (_) => PickupScreen(k: k)));
}

class PickupScreen extends StatefulWidget {
  final Json k;
  const PickupScreen({super.key, required this.k});
  @override
  State<PickupScreen> createState() => _PickupScreenState();
}

class _PickupScreenState extends State<PickupScreen> {
  Json get k => widget.k;
  String get id => k.s('id');
  late DateTime day = _first();
  late final n = TextEditingController(text: '${k.i('wait') > 0 ? k.i('wait') : 1}');
  final note = TextEditingController();
  late String place = _place();

  static DateTime _first() {
    var d = DateTime.now();
    if (d.hour >= 13) d = d.add(const Duration(days: 1));
    if (d.weekday == DateTime.friday) d = d.add(const Duration(days: 1));
    return DateTime(d.year, d.month, d.day);
  }

  String _place() {
    final ps = k.ls('places');
    if (ps.isEmpty) return '';
    final set = k.m('set').s('place');
    if (set.isNotEmpty) return set;
    return (ps.where((x) => x.b('def')).firstOrNull ?? ps.first).s('id');
  }

  @override
  void dispose() {
    n.dispose();
    note.dispose();
    super.dispose();
  }

  Future<void> _day() async {
    final now = DateTime.now();
    final d = await showDatePicker(
        context: context,
        initialDate: day,
        firstDate: DateTime(now.year, now.month, now.day),
        lastDate: now.add(Duration(days: id == 'aramex' ? 7 : 30)),
        selectableDayPredicate: (d) => d.weekday != DateTime.friday,
        helpText: 'اليوم');
    if (d != null) setState(() => day = d);
  }

  @override
  Widget build(BuildContext context) {
    final ps = k.ls('places');
    final last = k.m('set').m('pickup');
    final waitN = k.i('wait');
    return SbPage(
      title: 'اطلب مندوب ${k.s('name')}',
      body: Items([
        if (last.isNotEmpty) Hint('آخر مندوب اتطلب: ${dayAr('${last.s('date')}T12:00:00')} (${parcelsN(last.i('n'))})${last.s('no').isNotEmpty ? ' · رقم ${last.s('no')}' : ''}'),
        if (id == 'bosta' && ps.length > 1)
          InkWell(
            onTap: () async {
              final x = await pickFrom<Json>(context, title: 'ييجي فين', items: ps, label: (x) => '${x.s('n')}${x.s('ad').isNotEmpty ? ' · ${x.s('ad')}' : ''}', selected: ps.where((x) => x.s('id') == place).firstOrNull);
              if (x != null) setState(() => place = x.s('id'));
            },
            child: InputDecorator(
              decoration: const InputDecoration(labelText: 'ييجي فين', suffixIcon: Icon(Icons.expand_more_rounded)),
              child: Text(() {
                final x = ps.where((x) => x.s('id') == place).firstOrNull;
                return x == null ? '—' : '${x.s('n')}${x.s('ad').isNotEmpty ? ' · ${x.s('ad')}' : ''}';
              }()),
            ),
          ),
        if (id != 'shipblu') ...[
          InkWell(
            onTap: _day,
            child: InputDecorator(decoration: const InputDecoration(labelText: 'اليوم', suffixIcon: Icon(Icons.calendar_today_rounded)), child: Text(dayAr(day.toIso8601String()))),
          ),
          Field(n, 'عدد الشحنات', keyboard: TextInputType.number),
        ],
        Field(note, 'ملاحظة', maxLength: 200),
        Hint(id == 'shipblu'
            ? 'هيستلم ${parcelsN(waitN)} مستنية عندك.'
            : id == 'aramex'
                ? 'من النهارده لحد 7 أيام، ومفيش يوم الجمعة. المندوب ييجي في المواعيد اللي في إعدادات أرامكس.'
                : 'مفيش يوم الجمعة، ومرة واحدة في اليوم لكل عنوان.'),
        BusyButton('اطلبه', expand: true, onPressed: () async {
          final r = asJson(await Api.I.post('shop.ashx', {
            'a': 'ship-pickup',
            'c': id,
            'n': id == 'shipblu' ? (waitN > 0 ? waitN : 1) : (readNumber(n.text)?.round() ?? (waitN > 0 ? waitN : 1)),
            if (place.isNotEmpty && id == 'bosta' && ps.length > 1) 'place': place,
            'note': note.text.trim(),
            'date': isoDay(day),
          }));
          if (!context.mounted) return;
          toast(context, r.s('warn').isNotEmpty ? r.s('warn') : 'المندوب اتطلب ✅${r.s('no').isNotEmpty ? ' رقم ${r.s('no')}' : ''}', error: r.s('warn').isNotEmpty);
          Navigator.pop(context);
        }),
      ]),
    );
  }
}

// ---------------------------------------------------------------- on an order

/// ship.js SB.shipCard: the order's shipment, or how to send it; [again] reloads the order
class ShipCard extends StatefulWidget {
  final Json o;
  final Future<void> Function() again;
  const ShipCard({super.key, required this.o, required this.again});
  @override
  State<ShipCard> createState() => _ShipCardState();
}

class _ShipCardState extends State<ShipCard> {
  late final carrier = TextEditingController(text: widget.o.s('carrier'));
  late final tracking = TextEditingController(text: widget.o.s('tracking'));
  final fix = TextEditingController();

  @override
  void didUpdateWidget(ShipCard old) {
    super.didUpdateWidget(old);
    if (old.o.s('carrier') != widget.o.s('carrier')) carrier.text = widget.o.s('carrier');
    if (old.o.s('tracking') != widget.o.s('tracking')) tracking.text = widget.o.s('tracking');
  }

  @override
  void dispose() {
    carrier.dispose();
    tracking.dispose();
    fix.dispose();
    super.dispose();
  }

  Json get o => widget.o;

  Future<void> _redo([String? done]) async {
    await widget.again();
    ShopState.I.refresh();
    Badges.I.refresh();
    if (done != null && mounted) toast(context, done);
  }

  Future<void> _act(String a, Json x, {String? done, Json extra = const {}}) async {
    try {
      await Api.I.post('shop.ashx', {'a': a, 'id': x.i('id'), ...extra});
      await _redo(done);
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  Future<void> _got(Json x, bool canStock) async {
    final restock = await showModalBottomSheet<bool>(
      context: context,
      showDragHandle: true,
      builder: (c) {
        var on = true;
        return StatefulBuilder(
          builder: (c, set) => Padding(
            padding: const EdgeInsets.fromLTRB(20, 0, 20, 20),
            child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, mainAxisSize: MainAxisSize.min, children: [
              Text('المرتجع وصل', style: Theme.of(c).textTheme.titleMedium),
              const SizedBox(height: 8),
              if (canStock) SwitchRow(title: 'رجّع الكمية للمخزون', sub: 'شيلها لو المنتج راجع تالف', value: on, onChanged: (v) => set(() => on = v)) else const Hint('الكمية رجعت للمخزون قبل كده.'),
              const SizedBox(height: 10),
              FilledButton(onPressed: () => Navigator.pop(c, on), child: const Text('وصلتني')),
            ]),
          ),
        );
      },
    );
    if (restock == null) return;
    await _act('ship-got', x, done: 'اتسجّل ✅', extra: {'restock': restock});
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final q = o.mOrNull('parcel');
    final manual = Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      Field(carrier, 'شركة الشحن', hint: 'بوسطة، J&T...', maxLength: 30),
      Field(tracking, 'رقم البوليصة', maxLength: 60, dir: TextDirection.ltr),
      Align(
        alignment: AlignmentDirectional.centerStart,
        child: BusyButton('احفظ', ghost: true, onPressed: () async {
          await Api.I.post('shop.ashx', {'a': 'order-ship', 'id': o.i('id'), 'carrier': carrier.text.trim(), 'tracking': tracking.text.trim()});
          await widget.again();
          if (context.mounted) toast(context, 'اتحفظ ✅');
        }),
      ),
    ]);
    // no company linked (or the plan hides them): only the company and number by hand
    if (q == null) return Box(title: 'الشحن', children: [manual]);
    final x = q.mOrNull('ship'), links = q.ls('links');
    final st = x?.s('state') ?? '';
    final live = st == 'live' || st == 'done', no = x == null || st == 'off' || st == 'failed';
    final cName = x?.s('cName') ?? '';
    return Box(
      title: 'الشحن',
      trailing: x != null && st != 'failed' ? shipPill(context, x) : null,
      children: [
        if (x != null && (live || st == 'unsure' || st == 'making')) ...[
          Hint('$cName${x.s('area').isNotEmpty ? ' · ${x.s('area')}' : ''}'),
          if (x.s('tracking').isNotEmpty)
            Row(children: [
              Ltr(x.s('tracking'), style: const TextStyle(fontSize: 17, fontWeight: FontWeight.w700)),
              IconButton(tooltip: 'انسخ رقم التتبع', icon: const Icon(Icons.copy_rounded, size: 18), onPressed: () => copyText(context, x.s('tracking'))),
            ]),
          Hint([
            x.n('cod') > 0 ? 'بتحصّل ${egp(x.n('cod'))}' : 'من غير تحصيل',
            if (x.i('n') > 0) plural(x.i('n'), 'محاولة واحدة', 'محاولتين', 'محاولات', 'محاولة'),
            if (x.s('why').isNotEmpty) x.s('why'),
          ].join(' · ')),
          if (q['diff'] != null)
            Risk('المبلغ اتغيّر بعد ما بعتّه: عند $cName ${egp(x.n('cod'))} والأوردر بقى ${egp(q.n('diff'))}. ${x.b('canCancel') ? 'الغي الشحنة وابعتها تاني، أو عدّلها من حسابك عندهم.' : 'عدّله من حسابك عندهم.'}'),
          if (x.s('answered').isNotEmpty)
            Hint('💬 الزبون ردّ على رسالة الإنقاذ، شوف ردّه تحت.', color: s.warn)
          else if (x.s('rescued').isNotEmpty)
            Hint('اتبعتله رسالة إنقاذ ${agoAr(x.s('rescued'))}.')
          else if (x.s('due').isNotEmpty)
            Hint('رسالة الإنقاذ هتتبعت ${dateTime(x.s('due'))}.'),
          if (o.s('status') == 'cancelled' && st == 'live') Risk('الأوردر ملغي والشحنة لسه عند $cName.'),
          if (st == 'unsure') Risk(x.s('err')),
          if (st == 'unsure' && (x.s('c') == 'aramex' || x.s('c') == 'jt')) ...[
            const SizedBox(height: 6),
            Row(children: [
              Expanded(child: Field(fix, 'رقم الشحنة عند $cName', dir: TextDirection.ltr, keyboard: x.s('c') == 'aramex' ? TextInputType.number : null, maxLength: 30)),
              const SizedBox(width: 8),
              BusyButton('لقيتها', onPressed: () async {
                await Api.I.post('shop.ashx', {'a': 'ship-fix', 'id': x.i('id'), 'tracking': fix.text.trim()});
                await _redo('اتسجّلت برقمها ✅');
              }),
            ]),
            Hint('دوّر في حسابك على $cName بالمرجع ${x.s('ref')}'),
          ],
          const SizedBox(height: 8),
          Buttons([
            if (x.b('back') && !x.b('got')) FilledButton(onPressed: () => _got(x, q.b('stock')), child: const Text('وصلتني')),
            if (x.s('tracking').isNotEmpty) OutlinedButton(onPressed: () => carrierLabels(context, [o.i('id')]), child: const Text('البوليصة')),
            if (st == 'live' || st == 'unsure')
              BusyButton(st == 'unsure' ? 'اسأل الشركة' : 'حدّث الحالة', ghost: true, onPressed: () async {
                await Api.I.post('shop.ashx', {'a': 'ship-ask', 'id': x.i('id')});
                await _redo('اتحدّثت ✅');
              }),
            if (st == 'unsure')
              OutlinedButton(
                onPressed: () async {
                  if (!await confirm(context, title: 'الشحنة مش عندهم؟', body: 'متأكد إن الشحنة مش موجودة في حسابك عند $cName؟ لو موجودة هيبقى عندك شحنتين.', ok: 'أيوه، مش موجودة', danger: true)) return;
                  await _act('ship-drop', x);
                },
                child: const Text('اتأكدت إنها مش عندهم'),
              ),
            if (x.b('canCancel'))
              OutlinedButton(
                style: OutlinedButton.styleFrom(foregroundColor: s.err, side: BorderSide(color: s.err.withValues(alpha: .5))),
                onPressed: () async {
                  if (!await confirm(context, title: 'تلغي الشحنة؟', body: 'تلغي الشحنة عند $cName؟ الأوردر هيفضل متأكد وتقدر تبعته تاني.', ok: 'الغي الشحنة', danger: true)) return;
                  await _act('ship-cancel', x, done: 'اتلغت.');
                },
                child: const Text('الغي الشحنة'),
              ),
          ]),
          if (!x.b('canCancel') && x.b('noCancel') && st == 'live' && x.s('ours') == 'made') Padding(padding: const EdgeInsets.only(top: 6), child: Hint('الإلغاء من حسابك على $cName، وهنعرف لوحدنا خلال ساعة.')),
          if (st == 'unsure' && x.s('c') == 'shipblu')
            const Padding(
                padding: EdgeInsets.only(top: 6),
                child: Hint('ShipBlu مابتقولش لوحدها إن الشحنة اتسجّلت. افتح حسابك عليها ودوّر على رقم الأوردر: لو لقيتها دوس «اسأل الشركة»، ولو مش موجودة دوس «اتأكدت إنها مش عندهم» وابعتها تاني.')),
          if (x.ls('events').isNotEmpty) ...[
            const SizedBox(height: 10),
            Expand(
              title: 'حركة الشحنة',
              open: x.i('n') > 0 || x.s('answered').isNotEmpty,
              child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                for (final e in x.ls('events'))
                  Padding(
                    padding: const EdgeInsets.symmetric(vertical: 4),
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text(e.s('t'), style: const TextStyle(fontWeight: FontWeight.w600)), Hint(dateTime(e.s('at')))]),
                  ),
              ]),
            ),
          ],
        ],
        if (no) ...[
          if (x != null && st == 'failed') Risk(x.s('err')) else if (x != null && st == 'off') Hint('شحنة $cName اتلغت.'),
          if (links.isNotEmpty) ...[
            const SizedBox(height: 6),
            if (q.s('can').isNotEmpty)
              (['confirmed', 'new', 'noreply'].contains(o.s('status')) ? Hint(q.s('can')) : const SizedBox.shrink())
            else
              FilledButton(
                onPressed: () async {
                  final sent = await openShipSend(context, [o.i('id')]);
                  if (sent) await _redo();
                },
                child: Text('ابعت لـ ${links.length == 1 ? links.first.s('name') : 'شركة الشحن'}'),
              ),
          ],
          const SizedBox(height: 8),
          Expand(title: 'اكتب شركة ورقم بإيدك', open: links.isEmpty, child: manual),
        ],
      ],
    );
  }
}

// «متجري» > الأوردرات (sell.js V.orders): the list with its tabs and counts, the search (number, name, the phone's last digits, a product),
// the dates and the delivery day, 10 a page with the pages' numbers (PageNav; the user, 2026-12-13), the new ones lit up, and marking several to change their status, print them, merge two or send
// them to the shipping company.
//   GET  orders {st, q, from, to, day, page}          -> {total, sum, page, size, counts, list}
//   POST order-status {ids, to, reason, restock}      -> {done, errors}
//   POST order-merge {ids: [a, b]}                    -> {id}
//   GET  export {what: orders|shipping, st, from, to, q, day}  (an Excel file)
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../core/me.dart';
import '../../features/wa/widgets.dart' show PageNav;
import '../../ui/files.dart';
import '../../ui/kit.dart';
import '../../ui/shell.dart' show TabBack;
import 'actions.dart';
import 'common.dart';
import 'print.dart';
import 'ship.dart';

class OrdersScreen extends StatefulWidget {
  final String st, q;
  final bool tab;
  const OrdersScreen({super.key, this.st = 'todo', this.q = '', this.tab = false});
  @override
  State<OrdersScreen> createState() => _OrdersScreenState();
}

class _OrdersScreenState extends State<OrdersScreen> {
  late String st = widget.st, q = widget.q;
  String from = '', to = '', day = '', car = '', via = '', aff = '';
  int page = 0, seq = 0;
  Json? L;
  Object? err;
  bool loading = false;
  final picked = <int>{};
  final scroll = ScrollController();

  @override
  void initState() {
    super.initState();
    ShopState.I.load().then((_) {
      if (mounted) setState(() {});
    }).catchError((_) {});
    _load(first: true);
  }

  @override
  void dispose() {
    scroll.dispose();
    super.dispose();
  }

  Future<void> _load({bool state = false, bool first = false}) async {
    final n = ++seq;
    if (!first) {
      setState(() {
        loading = true;
        if (L == null) err = null;
      });
    }
    try {
      if (state) await ShopState.I.refresh();
      final r = asJson(await Api.I.get('shop.ashx', q: {'a': 'orders', 'st': st, 'q': q, 'from': from, 'to': to, 'day': day, 'car': car, 'via': via, 'aff': aff, 'page': '$page'}));
      if (n != seq || !mounted) return;
      setState(() {
        L = r;
        page = r.i('page');   // a page past the end comes back as the last one
        err = null;
        loading = false;
      });
    } catch (e) {
      if (n != seq || !mounted) return;
      setState(() {
        err = e;
        loading = false;
      });
      if (L != null) toast(context, errText(e), error: true);
    }
  }

  void _filter(String v) {
    st = v;
    page = 0;
    picked.clear();
    _load();
  }

  Future<void> _open(int id) async {
    await context.push('/m/orders/$id');
    if (!mounted) return;
    _load();
  }

  Future<void> _date(bool isFrom) async {
    final cur = DateTime.tryParse(isFrom ? from : to) ?? DateTime.now();
    final d = await showDatePicker(context: context, initialDate: cur, firstDate: DateTime(2024), lastDate: DateTime.now().add(const Duration(days: 60)), helpText: isFrom ? 'من' : 'لـ');
    if (d == null) return;
    setState(() => isFrom ? from = isoDay(d) : to = isoDay(d));
    page = 0;
    _load();
  }

  Future<void> _dayPick() async {
    final cur = DateTime.tryParse(day) ?? DateTime.now();
    final d = await showDatePicker(context: context, initialDate: cur, firstDate: DateTime.now().subtract(const Duration(days: 60)), lastDate: DateTime.now().add(const Duration(days: 60)), helpText: 'يوم التوصيل');
    if (d == null) return;
    setState(() => day = isoDay(d));
    page = 0;
    _load();
  }

  Future<void> _export(String what) => shareDownload(context, Api.I.bytes('shop.ashx', q: {'a': 'export', 'what': what, 'st': st, 'from': from, 'to': to, 'q': q, 'day': day, 'car': car, 'via': via, 'aff': aff}));

  // ---------- «جه منين» (?via=, 2026-12-09): the assistant's orders, or one channel ----------
  static const _via = {'': '📍 كل المصادر', 'bot': '🤖 أوردرات البوت', 'nobot': '🛍️ من غير البوت', 'wa': '🤖 واتساب', 'msgr': '🤖 مسنجر', 'ig': '🤖 إنستجرام', 'tg': '🤖 تيليجرام', 'chat': '🤖 شات الموقع', 'web': '🛍️ صفحة المتجر', 'owner': '✍️ أوردر يدوي'};
  // ---------- «المسوّقين» (?aff=): one marketer's orders, or every order a marketer brought; only when the store has marketers ----------
  List<Json> get _affs => L?.ls('affs') ?? const [];
  String _affName() => aff.isEmpty ? '🤝 المسوّق' : aff == 'any' ? '🤝 أي مسوّق' : _affs.where((a) => '${a.i('id')}' == aff).map((a) => '🤝 ${a.s('name')}').firstWhere((_) => true, orElse: () => '🤝 المسوّق');
  Future<void> _affPick() async {
    final items = ['', 'any', ..._affs.map((a) => '${a.i('id')}')];
    String lab(String k) => k.isEmpty ? 'كل الأوردرات' : k == 'any' ? 'أي مسوّق' : _affs.where((a) => '${a.i('id')}' == k).map((a) => '${a.s('name')} (${a.s('code')})').firstWhere((_) => true, orElse: () => k);
    final v = await pickFrom<String>(context, title: 'المسوّق', items: items, label: lab, selected: aff);
    if (v == null || v == aff) return;
    setState(() => aff = v);
    page = 0;
    picked.clear();
    _load();
  }

  Future<void> _viaPick() async {
    final v = await pickFrom<String>(context, title: 'مصدر الأوردر', items: _via.keys.toList(), label: (k) => _via[k] ?? k, selected: via);
    if (v == null || v == via) return;
    setState(() => via = v);
    page = 0;
    picked.clear();
    _load();
  }

  // ---------- the company (?car=, 2026-12-03): the one an order went to, else the one its customer chose ----------
  static const _carEm = {'bosta': '🔴', 'shipblu': '🔵', 'jt': '🟥', 'aramex': '🟧'};
  String _carName(String k) => k == 'self' ? 'توصيل المتجر' : k == 'none' ? 'من غير شركة' : ShopState.I.linkedCarriers.where((x) => x.s('id') == k).firstOrNull?.s('name') ?? k;
  Future<void> _carPick() async {
    final ks = ShopState.I.linkedCarriers;
    final v = await pickFrom<String>(context, title: 'شركة الشحن', items: ['', ...ks.map((k) => k.s('id')), 'self', 'none'], label: (k) => k.isEmpty ? 'كل الشركات' : '${_carEm[k] ?? ''} ${_carName(k)}'.trim(), selected: car);
    if (v == null || v == car) return;
    setState(() => car = v);
    page = 0;
    picked.clear();
    _load();
  }

  // ---------- «علّم على الكل»: every order under the filter, on every page (order-ids), as many as one bulk action takes ----------
  Future<void> _all(bool on) async {
    if (!on) {
      setState(picked.clear);
      return;
    }
    try {
      final r = asJson(await Api.I.get('shop.ashx', q: {'a': 'order-ids', 'st': st, 'q': q, 'from': from, 'to': to, 'day': day, 'car': car, 'via': via, 'aff': aff}));
      if (!mounted) return;
      setState(() => picked
        ..clear()
        ..addAll(r.l('ids').map((x) => (x as num).toInt())));
      if (r.i('total') > r.i('max')) toast(context, 'اتعلّم على أحدث ${fmt(r.i('max'))} أوردر. خلّص عليهم، وبعدين علّم على الباقي.');
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  // ---------- several at once ----------
  Future<void> _many(String to) async {
    if (await setStatus(context, picked.toList(), to)) {
      picked.clear();
      _load(state: true);
    }
  }

  Future<void> _merge() async {
    if (!await confirm(context, title: 'تدمج الأوردرين؟', body: 'تدمج الأوردرين في شحنة واحدة؟ الشحن بيتحسب مرة واحدة.', ok: 'ادمجهم')) return;
    try {
      final r = asJson(await Api.I.post('shop.ashx', {'a': 'order-merge', 'ids': picked.toList()}));
      picked.clear();
      Badges.I.refresh();
      if (!mounted) return;
      toast(context, 'اتدمجوا ✅');
      await _open(r.i('id'));
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  Future<void> _statusSheet() async {
    final to = await pickFrom<String>(context, title: 'غيّر حالة ${ordersN(picked.length)}', items: const ['confirmed', 'shipped', 'out', 'delivered'], label: (s) => doLabel[s] ?? s);
    if (to != null) _many(to);
  }

  Future<void> _printSheet() async {
    final k = await pickFrom<String>(context, title: 'اطبع', items: const ['label', 'invoice'], label: (k) => k == 'label' ? 'بوليصات' : 'فواتير');
    if (k != null && mounted) printPage(context, k, picked.toList());
  }

  Future<void> _shipSheet() async {
    final k = await pickFrom<String>(context, title: 'شركة الشحن', items: const ['send', 'labels'], label: (k) => k == 'send' ? '🚚 ابعت للشحن' : '🧾 بوليصات الشركة');
    if (k == null || !mounted) return;
    if (k == 'labels') {
      carrierLabels(context, picked.toList());
      return;
    }
    final sent = await openShipSend(context, picked.toList());
    if (sent && mounted) {
      picked.clear();
      _load(state: true);
    }
  }

  // ---------- the screen ----------
  List<(String, String, int)> _tabs() {
    final c = L?.m('counts') ?? <String, dynamic>{};
    int n(String k) => c.i(k);
    final pays = ShopState.I.waiting('pays');
    final all = c.values.fold<int>(0, (a, b) => a + (b is num ? b.toInt() : 0));
    const known = {'todo', 'ship', 'pay', 'shipped', 'out', 'delivered', 'cancelled', 'returned', ''};
    return [
      ('todo', 'محتاجة رد', n('new') + n('noreply')),
      // a filter opened from elsewhere (/m/orders?st=new) shows as its own chip
      if (!known.contains(st)) (st, statusName(st), n(st)),
      ('ship', 'تتشحن', n('confirmed')),
      if (pays > 0 || st == 'pay') ('pay', 'تحويلات', pays),
      ('shipped', 'اتشحنت', n('shipped')),
      ('out', 'للتوصيل', n('out')),
      ('delivered', 'اتسلمت', n('delivered')),
      ('cancelled', 'ملغية', n('cancelled')),
      ('returned', 'مرتجعة', n('returned')),
      ('', 'الكل', all),
    ];
  }

  Future<void> _menu(String v) async {
    switch (v) {
      case 'prep':
        context.push('/m/prep');
      case 'xls':
        _export('orders');
      case 'ship':
        _export('shipping');
      case 'returns':
        await context.push('/m/returns');
        if (mounted) _load(state: true);
      case 'reviews':
        await context.push('/m/reviews');
        if (mounted) _load(state: true);
      case 'pickup':
        openPickup(context);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final ss = ShopState.I;
    final hasCars = Me.I.can('carriers') && ss.linkedCarriers.isNotEmpty;
    final rets = ss.waiting('returns'), revs = ss.waiting('reviews');
    return SbPage(
      title: 'الطلبات',
      leading: widget.tab ? const TabBack() : null,
      actions: [
        IconButton(tooltip: 'أوردر بالتليفون', icon: const Icon(Icons.add_call), onPressed: () async {
          await context.push('/m/orders/new');
          if (mounted) _load(state: true);
        }),
        IconButton(tooltip: 'المتجر', icon: const Text('🏪', style: TextStyle(fontSize: 20)), onPressed: () => context.push('/m/shop-home')),
        PopupMenuButton<String>(
          tooltip: 'المزيد',
          onSelected: _menu,
          itemBuilder: (_) => [
            const PopupMenuItem(value: 'prep', child: Text('📦 قايمة التجهيز')),
            PopupMenuItem(value: 'returns', child: Row(mainAxisSize: MainAxisSize.min, children: [const Text('↩️ المرتجعات'), const SizedBox(width: 8), CountDot(rets)])),
            PopupMenuItem(value: 'reviews', child: Row(mainAxisSize: MainAxisSize.min, children: [const Text('⭐ التقييمات'), const SizedBox(width: 8), CountDot(revs)])),
            if (hasCars) const PopupMenuItem(value: 'pickup', child: Text('🚚 اطلب مندوب')),
            const PopupMenuItem(value: 'xls', child: Text('📊 Excel')),
            const PopupMenuItem(value: 'ship', child: Text('📄 شيت الشحن')),
          ],
        ),
      ],
      body: Column(children: [
        if (loading && L != null) const LinearProgressIndicator(minHeight: 2) else const SizedBox(height: 2),
        Expanded(child: _body(s)),
        if (picked.isNotEmpty) _selBar(s, hasCars),
      ]),
    );
  }

  Widget _body(Sb s) {
    if (L == null && err != null) return ErrorState(message: errText(err!), onRetry: _load);
    if (L == null) return const Center(child: CircularProgressIndicator());
    final list = L!.ls('list');
    final total = L!.i('total'), size = L!.i('size', 10), pages = (total / size).ceil();
    final ddayOn = ShopState.I.ship2('dday').b('on') || day.isNotEmpty;
    final cars = Me.I.can('carriers') && ShopState.I.linkedCarriers.isNotEmpty;
    final allN = total < 100 ? total : 100, allOn = list.isNotEmpty && list.every((o) => picked.contains(o.i('id'))) && picked.length >= allN;
    return RefreshIndicator(
      onRefresh: () => _load(state: true),
      child: ListView(controller: scroll, physics: const AlwaysScrollableScrollPhysics(), padding: const EdgeInsets.only(top: 8, bottom: 96), children: [
        Chips<(String, String, int)>(
          values: _tabs(),
          selected: _tabs().firstWhere((t) => t.$1 == st, orElse: () => _tabs().first),
          label: (t) => t.$2,
          count: (t) => t.$3,
          onSelect: (t) => _filter(t.$1),
        ),
        Padding(
          padding: const EdgeInsets.fromLTRB(16, 10, 16, 0),
          child: SearchBox(
              initial: q,
              hint: 'رقم الأوردر، اسم، موبايل، منتج',
              onChanged: (v) {
                q = v;
                page = 0;
                _load();
              }),
        ),
        SingleChildScrollView(
          scrollDirection: Axis.horizontal,
          padding: const EdgeInsets.fromLTRB(16, 8, 16, 0),
          child: Row(children: [
            _dateChip('من', from, () => _date(true), () {
              from = '';
              page = 0;
              _load();
            }),
            const SizedBox(width: 8),
            _dateChip('لـ', to, () => _date(false), () {
              to = '';
              page = 0;
              _load();
            }),
            if (ddayOn) ...[
              const SizedBox(width: 8),
              _dateChip('📅 يوم التوصيل', day, _dayPick, () {
                day = '';
                page = 0;
                _load();
              }),
            ],
            if (cars || car.isNotEmpty) ...[
              const SizedBox(width: 8),
              InputChip(
                label: Text(car.isEmpty ? '🚚 كل الشركات' : '${_carEm[car] ?? '🚚'} ${_carName(car)}'),
                selected: car.isNotEmpty,
                showCheckmark: false,
                onPressed: _carPick,
                onDeleted: car.isEmpty
                    ? null
                    : () {
                        setState(() => car = '');
                        page = 0;
                        picked.clear();
                        _load();
                      },
              ),
            ],
            const SizedBox(width: 8),
            InputChip(
              label: Text(_via[via] ?? '📍 كل المصادر'),
              selected: via.isNotEmpty,
              showCheckmark: false,
              onPressed: _viaPick,
              onDeleted: via.isEmpty
                  ? null
                  : () {
                      setState(() => via = '');
                      page = 0;
                      picked.clear();
                      _load();
                    },
            ),
            if (_affs.isNotEmpty || aff.isNotEmpty) ...[
              const SizedBox(width: 8),
              InputChip(
                label: Text(_affName()),
                selected: aff.isNotEmpty,
                showCheckmark: false,
                onPressed: _affPick,
                onDeleted: aff.isEmpty
                    ? null
                    : () {
                        setState(() => aff = '');
                        page = 0;
                        picked.clear();
                        _load();
                      },
              ),
            ],
          ]),
        ),
        const SizedBox(height: 10),
        if (total > 1)
          Padding(
            padding: const EdgeInsets.fromLTRB(8, 0, 16, 4),
            child: InkWell(
              borderRadius: BorderRadius.circular(10),
              onTap: () => _all(!allOn),
              child: Row(children: [
                Checkbox(value: allOn, onChanged: (v) => _all(v == true)),
                Text('علّم على الكل ', style: const TextStyle(fontWeight: FontWeight.w600)),
                Text(fmt(allN), style: const TextStyle(fontWeight: FontWeight.w700)),
                if (total > 100) Flexible(child: Text('  (أحدث ${fmt(100)} من ${fmt(total)})', overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 12.5))),
              ]),
            ),
          ),
        if (list.isEmpty)
          EmptyState(st == 'todo' && q.isEmpty ? 'مفيش أوردرات مستنياك. كله تمام.' : 'مفيش أوردرات هنا.', icon: '🧾')
        else
          for (final o in list)
            Padding(padding: const EdgeInsets.fromLTRB(16, 0, 16, 10), child: _row(s, o)),
        if (total > 0)
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: 16),
            child: PageNav(
              page: page + 1,
              pages: pages < 1 ? 1 : pages,
              total: total,
              per: size,
              say: (n) => '${ordersN(n)} بإجمالي ${egp(L!.n('sum'))}',
              onGo: (p) {
                page = p - 1;
                _load();
                scroll.animateTo(0, duration: const Duration(milliseconds: 300), curve: Curves.easeOut);
              },
            ),
          ),
      ]),
    );
  }

  Widget _dateChip(String label, String v, VoidCallback onTap, VoidCallback onClear) => InputChip(
        label: Text(v.isEmpty ? label : '$label ${arDigits(v)}'),
        avatar: const Icon(Icons.calendar_today_rounded, size: 16),
        onPressed: onTap,
        onDeleted: v.isEmpty ? null : onClear,
      );

  Widget _row(Sb s, Json o) {
    final id = o.i('id'), on = picked.contains(id), fresh = !o.b('seen');
    final bits = <String>[
      o.s('first'),
      if (o.i('items') > 1) plural(o.i('items'), 'قطعة', 'قطعتين', 'قطع', 'قطعة'),
      o.s('govName'),
      agoAr(o.s('at')),
      if (o.s('channel').isNotEmpty && o.s('channel') != 'web') srcOf(o.s('channel')),
      if (o.s('ps') == 'sent') '💸 صورة تحويل' else if (o.s('ps') == 'wait') 'مستني التحويل' else if (o.s('ps') == 'paid') 'مدفوع',
      if (o.b('pick')) '🛍️ استلام',
      if (o.b('gift')) '🎁',
      if (o.s('dday').isNotEmpty) '📅 ${deliveryDay(o.s('dday'), o.s('dpart'))}',
      if (o.s('car').isNotEmpty) '🚚 ${o.s('car')}',
    ].where((x) => x.isNotEmpty).toList();
    return CardBox(
      padding: const EdgeInsets.fromLTRB(4, 10, 12, 10),
      color: on ? s.brand.withValues(alpha: .08) : fresh ? s.info.withValues(alpha: .06) : null,
      border: on ? s.brand : fresh ? s.info.withValues(alpha: .5) : null,
      onTap: () => picked.isNotEmpty ? setState(() => on ? picked.remove(id) : picked.add(id)) : _open(id),
      child: GestureDetector(
        onLongPress: () => setState(() => on ? picked.remove(id) : picked.add(id)),
        child: Row(children: [
          Checkbox(value: on, onChanged: (v) => setState(() => v == true ? picked.add(id) : picked.remove(id))),
          PicThumb(o.s('img'), size: 44),
          const SizedBox(width: 10),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text.rich(
                TextSpan(children: [
                  if (fresh) WidgetSpan(alignment: PlaceholderAlignment.middle, child: Padding(padding: const EdgeInsetsDirectional.only(end: 6), child: Container(width: 8, height: 8, decoration: BoxDecoration(color: s.info, shape: BoxShape.circle)))),
                  TextSpan(text: o.s('name'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
                  // the number left to right inside the Arabic line
                  TextSpan(text: '  \u2066#${o.i('no')}\u2069', style: TextStyle(color: s.muted, fontSize: 13)),
                ]),
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
              ),
              const SizedBox(height: 2),
              Text(bits.join(' · '), maxLines: 2, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.4)),
              if (o.b('dup')) Text('ممكن يكون متكرر', style: TextStyle(color: s.err, fontSize: 12.5, fontWeight: FontWeight.w600)),
            ]),
          ),
          const SizedBox(width: 8),
          Column(crossAxisAlignment: CrossAxisAlignment.end, children: [
            Text(egp(o.n('total')), style: const TextStyle(fontWeight: FontWeight.w700)),
            const SizedBox(height: 4),
            StatusPill(o.s('status'), prep: o.b('prep')),
          ]),
        ]),
      ),
    );
  }

  Widget _selBar(Sb s, bool hasCars) => Material(
        color: s.card,
        elevation: 8,
        child: SafeArea(
          top: false,
          child: Padding(
            padding: const EdgeInsets.fromLTRB(8, 8, 8, 8),
            child: SingleChildScrollView(
              scrollDirection: Axis.horizontal,
              child: Row(children: [
                IconButton(tooltip: 'شيل التعليم', onPressed: () => setState(picked.clear), icon: const Icon(Icons.close_rounded)),
                Text('${fmt(picked.length)} متعلّم', style: const TextStyle(fontWeight: FontWeight.w700)),
                const SizedBox(width: 10),
                FilledButton(onPressed: _statusSheet, child: const Text('غيّر الحالة')),
                const SizedBox(width: 8),
                if (hasCars) ...[OutlinedButton(onPressed: _shipSheet, child: const Text('🚚 الشحن')), const SizedBox(width: 8)],
                OutlinedButton(onPressed: _printSheet, child: const Text('اطبع')),
                if (picked.length == 2) ...[const SizedBox(width: 8), OutlinedButton(onPressed: _merge, child: const Text('ادمجهم'))],
              ]),
            ),
          ),
        ),
      );
}

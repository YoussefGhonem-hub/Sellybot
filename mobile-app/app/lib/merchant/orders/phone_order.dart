// «أوردر بالتليفون» (desk.js SB.newOrder): an order the owner takes by phone or chat. The products from the store, the customer and the
// address (the governorates of geo, their cities as suggestions), the shipping and a discount agreed by phone, how it's paid, picking it up
// from a branch, «مدفوع خلاص», «متأكد», «ابعتله رسالة التأكيد». ck makes pressing twice one order.
//   POST order-new {items: [{v, q}], name, phone, gov, city, address, note, pay, branch, paid, confirmed, tell, ck, ship?, off?} -> {id, no}
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../ui/kit.dart';
import 'common.dart';
import 'pickers.dart';

class PhoneOrderScreen extends StatefulWidget {
  const PhoneOrderScreen({super.key});
  @override
  State<PhoneOrderScreen> createState() => _PhoneOrderScreenState();
}

class _PhoneOrderScreenState extends State<PhoneOrderScreen> {
  final items = <Json>[];
  final name = TextEditingController(), phone = TextEditingController(), city = TextEditingController(), address = TextEditingController(), note = TextEditingController();
  final ship = TextEditingController(), off = TextEditingController();
  final ck = freshKey('own-');
  int gov = 1;
  String pay = 'cod', branch = '';
  bool paid = false, confirmed = true, tell = false, dirty = false;
  List<Json> geo = const [];
  bool ready = false;
  String? err;

  @override
  void initState() {
    super.initState();
    _start();
  }

  Future<void> _start() async {
    try {
      final r = await Future.wait([ShopState.I.load(), ShopState.I.geo()]);
      if (!mounted) return;
      setState(() {
        geo = r[1] as List<Json>;
        ready = true;
        err = null;
      });
    } catch (e) {
      if (mounted) setState(() => err = errText(e));
    }
  }

  @override
  void dispose() {
    for (final c in [name, phone, city, address, note, ship, off]) {
      c.dispose();
    }
    super.dispose();
  }

  List<Json> get _branches => ShopState.I.settings.ls('branches').where((b) => b['pickup'] != false).toList();
  List<Json> get _ways => ShopState.I.settings.m('pay').ls('ways').where((w) => w.b('on') && payWays.containsKey(w.s('k'))).toList();
  num get _sum => items.fold<num>(0, (a, i) => a + i.n('price') * i.i('q'));

  void _touch() {
    if (!dirty) setState(() => dirty = true);
  }

  Future<void> _add() async {
    final x = await pickLine(context, title: 'ضيف منتج');
    if (x == null || !mounted) return;
    setState(() {
      dirty = true;
      final e = items.where((i) => i.i('v') == x.i('v')).firstOrNull;
      if (e != null) {
        e['q'] = e.i('q') + 1;
      } else {
        items.add(x);
      }
    });
  }

  void _q(int k, int d) => setState(() {
        items[k]['q'] = items[k].i('q') + d;
        if (items[k].i('q') < 1) items.removeAt(k);
      });

  Future<void> _go() async {
    final shipT = ship.text.trim(), offV = readNumber(off.text) ?? 0;
    final r = asJson(await Api.I.post('shop.ashx', {
      'a': 'order-new',
      'items': [for (final i in items) {'v': i.i('v'), 'q': i.i('q')}],
      'name': name.text.trim(),
      'phone': phone.text.trim(),
      'gov': gov,
      'city': city.text.trim(),
      'address': address.text.trim(),
      'note': note.text.trim(),
      'pay': pay,
      'branch': branch,
      'paid': paid,
      'confirmed': confirmed,
      'tell': tell,
      'ck': ck,
      if (shipT.isNotEmpty) 'ship': readNumber(shipT) ?? 0,
      if (offV > 0) 'off': offV,
    }));
    dirty = false;
    ShopState.I.refresh();
    Badges.I.refresh();
    if (!mounted) return;
    toast(context, 'اتسجّل أوردر #${r.i('no')} ✅');
    context.pushReplacement('/m/orders/${r.i('id')}');
  }

  @override
  Widget build(BuildContext context) {
    return PopScope(
      canPop: !dirty,
      onPopInvokedWithResult: (did, _) async {
        if (did) return;
        if (await confirm(context, title: 'تسيب الأوردر؟', body: 'الأوردر لسه ماتسجّلش.', ok: 'سيبه', danger: true) && context.mounted) {
          dirty = false;
          Navigator.pop(context);
        }
      },
      child: SbPage(
        title: 'أوردر جديد',
        body: err != null
            ? ErrorState(message: err!, onRetry: _start)
            : !ready
                ? const Center(child: CircularProgressIndicator())
                : _form(),
      ),
    );
  }

  Widget _form() {
    final cities = geo.where((g) => g.i('id') == gov).firstOrNull?.ss('c') ?? const <String>[];
    final br = _branches, ways = _ways;
    return Items([
      Box(
        title: 'المنتجات',
        trailing: TextButton.icon(onPressed: _add, icon: const Icon(Icons.add_rounded, size: 18), label: const Text('منتج')),
        children: [
          if (items.isEmpty) const Hint('ضيف أول منتج.'),
          for (var k = 0; k < items.length; k++)
            Padding(
              padding: const EdgeInsets.symmetric(vertical: 6),
              child: Row(children: [
                PicThumb(items[k].s('img'), size: 44),
                const SizedBox(width: 10),
                Expanded(
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Text(items[k].s('name'), style: const TextStyle(fontWeight: FontWeight.w600)),
                    if (items[k].s('opts').isNotEmpty) Hint(items[k].s('opts')),
                    Text(egp(items[k].n('price') * items[k].i('q')), style: const TextStyle(fontWeight: FontWeight.w700)),
                  ]),
                ),
                Stepper1(value: items[k].i('q'), onLess: () => _q(k, -1), onMore: () => _q(k, 1)),
              ]),
            ),
          if (items.isNotEmpty) Align(alignment: AlignmentDirectional.centerEnd, child: Text('المنتجات: ${egp(_sum)}', style: const TextStyle(fontWeight: FontWeight.w700))),
        ],
      ),
      Box(title: 'الزبون', children: [
        Field(name, 'اسم الزبون (مطلوب)', maxLength: 80, onChanged: (_) => _touch()),
        Field(phone, 'الموبايل (مطلوب)', hint: '01xxxxxxxxx', keyboard: TextInputType.phone, dir: TextDirection.ltr, onChanged: (_) => _touch()),
        if (br.isNotEmpty) ...[
          const SizedBox(height: 8),
          TapField(
            label: 'الاستلام',
            value: branch.isEmpty ? 'توصيل' : 'من ${br.where((b) => b.s('id') == branch).firstOrNull?.s('n') ?? ''}',
            onTap: () async {
              final v = await pickFrom<String>(context, title: 'الاستلام', items: ['', ...br.map((b) => b.s('id'))], label: (v) => v.isEmpty ? 'توصيل' : 'من ${br.firstWhere((b) => b.s('id') == v).s('n')}', selected: branch);
              if (v != null) setState(() => branch = v);
            },
          ),
        ],
        const SizedBox(height: 8),
        TapField(
          label: 'المحافظة',
          value: govName(geo, gov),
          onTap: () async {
            final g = await pickGov(context, geo, gov);
            if (g != null) setState(() => gov = g);
          },
        ),
        const SizedBox(height: 8),
        _CityField(controller: city, cities: cities, onChanged: _touch),
        Field(address, 'العنوان بالتفصيل (مطلوب)', multiline: true, maxLength: 300, onChanged: (_) => _touch()),
        Field(note, 'ملاحظة', maxLength: 400, onChanged: (_) => _touch()),
      ]),
      Box(title: 'الحساب', children: [
        Row(children: [
          Expanded(child: Field(ship, 'سعر الشحن', helper: 'فاضي = سعر المحافظة', keyboard: const TextInputType.numberWithOptions(decimal: true), suffix: 'ج')),
          const SizedBox(width: 10),
          Expanded(child: Field(off, 'خصم', keyboard: const TextInputType.numberWithOptions(decimal: true), suffix: 'ج')),
        ]),
        const SizedBox(height: 8),
        TapField(
          label: 'الدفع',
          value: pay == 'cod' ? 'كاش عند الاستلام' : payWays[pay] ?? pay,
          onTap: () async {
            final v = await pickFrom<String>(context, title: 'الدفع', items: ['cod', ...ways.map((w) => w.s('k'))], label: (k) => k == 'cod' ? 'كاش عند الاستلام' : payWays[k] ?? k, selected: pay);
            if (v != null) setState(() => pay = v);
          },
        ),
        SwitchRow(title: 'مدفوع خلاص', value: paid, onChanged: (v) => setState(() => paid = v)),
        SwitchRow(title: 'متأكد', sub: 'لو شلتها بيبقى «جديد»', value: confirmed, onChanged: (v) => setState(() => confirmed = v)),
        SwitchRow(title: 'ابعتله رسالة التأكيد على الواتساب', sub: 'للأوردر اللي لسه مش متأكد', value: tell, onChanged: (v) => setState(() => tell = v)),
      ]),
      BusyButton('سجّل الأوردر', expand: true, onPressed: _go),
    ]);
  }
}

/// the city: typed, with the governorate's cities as suggestions (geo's "c")
class _CityField extends StatefulWidget {
  final TextEditingController controller;
  final List<String> cities;
  final VoidCallback onChanged;
  const _CityField({required this.controller, required this.cities, required this.onChanged});
  @override
  State<_CityField> createState() => _CityFieldState();
}

class _CityFieldState extends State<_CityField> {
  final focus = FocusNode();
  @override
  void dispose() {
    focus.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => RawAutocomplete<String>(
        textEditingController: widget.controller,
        focusNode: focus,
        optionsBuilder: (v) {
          final t = v.text.trim();
          if (t.isEmpty) return const Iterable<String>.empty();
          return widget.cities.where((c) => c.contains(t) && c != t).take(8);
        },
        fieldViewBuilder: (context, c, f, submit) => TextField(
          controller: c,
          focusNode: f,
          maxLength: 60,
          onChanged: (_) => widget.onChanged(),
          decoration: const InputDecoration(labelText: 'المدينة أو الحي'),
        ),
        optionsViewBuilder: (context, select, options) => Align(
          alignment: AlignmentDirectional.topStart,
          child: Material(
            elevation: 4,
            borderRadius: BorderRadius.circular(12),
            child: ConstrainedBox(
              constraints: const BoxConstraints(maxHeight: 240, maxWidth: 320),
              child: ListView(padding: EdgeInsets.zero, shrinkWrap: true, children: [
                for (final o in options) ListTile(dense: true, title: Text(o), onTap: () => select(o)),
              ]),
            ),
          ),
        ),
      );
}

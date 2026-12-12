// «عدّل الأوردر» (sell.js eOn / eSave): the sizes and quantities, a product added, the discount and the shipping, the customer and the
// address. Not after it's delivered, cancelled or returned (the server says so too).
//   POST order-edit {id, name, phone, phone2, gov, city, area, address, landmark, note, off, ship, items: [{v, q, x}]} -> {order}
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../ui/kit.dart';
import 'actions.dart' show fmtPlain;
import 'common.dart';
import 'pickers.dart';

class OrderEditScreen extends StatefulWidget {
  final Json o;
  const OrderEditScreen({super.key, required this.o});
  @override
  State<OrderEditScreen> createState() => _OrderEditScreenState();
}

class _OrderEditScreenState extends State<OrderEditScreen> {
  Json get o => widget.o;
  late final lines = o.ls('lines').map((l) => <String, dynamic>{...l}).toList();
  late final name = TextEditingController(text: o.s('name'));
  late final phone = TextEditingController(text: o.s('phone'));
  late final phone2 = TextEditingController(text: o.s('phone2'));
  late final city = TextEditingController(text: o.s('city'));
  late final area = TextEditingController(text: o.s('area'));
  late final address = TextEditingController(text: o.s('address'));
  late final landmark = TextEditingController(text: o.s('landmark'));
  late final note = TextEditingController(text: o.s('note'));
  late final off = TextEditingController(text: fmtPlain(o.n('off')));
  late final ship = TextEditingController(text: fmtPlain(o.n('ship')));
  late int gov = o.i('gov');
  List<Json> geo = const [];
  bool dirty = false;

  @override
  void initState() {
    super.initState();
    ShopState.I.geo().then((g) {
      if (mounted) setState(() => geo = g);
    }).catchError((_) {});
  }

  @override
  void dispose() {
    for (final c in [name, phone, phone2, city, area, address, landmark, note, off, ship]) {
      c.dispose();
    }
    super.dispose();
  }

  void _q(int i, int d) => setState(() {
        dirty = true;
        final l = lines[i];
        l['q'] = (l.i('q') + d).clamp(0, 999);
        if (l.i('q') == 0) lines.removeAt(i);
      });

  Future<void> _add() async {
    final x = await pickLine(context, title: 'ضيف منتج للأوردر', forEdit: true);
    if (x == null || !mounted) return;
    setState(() {
      dirty = true;
      final e = lines.where((l) => l.i('v') == x.i('v')).firstOrNull;
      if (e != null) {
        e['q'] = e.i('q') + 1;
      } else {
        lines.add(x);
      }
    });
  }

  Future<void> _save() async {
    await Api.I.post('shop.ashx', {
      'a': 'order-edit',
      'id': o.i('id'),
      'name': name.text.trim(),
      'phone': phone.text.trim(),
      'phone2': phone2.text.trim(),
      'gov': gov,
      'city': city.text.trim(),
      'area': area.text.trim(),
      'address': address.text.trim(),
      'landmark': landmark.text.trim(),
      'note': note.text.trim(),
      'off': readNumber(off.text) ?? 0,
      'ship': readNumber(ship.text) ?? 0,
      'items': [for (final l in lines) {'v': l.i('v'), 'q': l.i('q'), 'x': l.s('x')}],
    });
    dirty = false;
    ShopState.I.refresh();
    Badges.I.refresh();
    if (!mounted) return;
    toast(context, 'اتعدّل ✅');
    Navigator.pop(context, true);
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    void touched(_) {
      if (!dirty) setState(() => dirty = true);
    }
    return PopScope(
      canPop: !dirty,
      onPopInvokedWithResult: (did, _) async {
        if (did) return;
        if (await confirm(context, title: 'تسيب التعديل؟', body: 'اللي غيّرته مش هيتحفظ.', ok: 'سيبه', danger: true) && context.mounted) {
          dirty = false;
          Navigator.pop(context, false);
        }
      },
      child: SbPage(
        title: 'تعديل أوردر #${o.i('no')}',
        body: Items([
          Box(
            title: 'المنتجات',
            trailing: TextButton.icon(onPressed: _add, icon: const Icon(Icons.add_rounded, size: 18), label: const Text('منتج')),
            children: [
              for (var i = 0; i < lines.length; i++)
                Padding(
                  padding: const EdgeInsets.symmetric(vertical: 6),
                  child: Row(children: [
                    PicThumb(lines[i].s('img'), size: 44),
                    const SizedBox(width: 10),
                    Expanded(
                      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        Text(lines[i].s('name'), style: const TextStyle(fontWeight: FontWeight.w600)),
                        if (lines[i].s('opts').isNotEmpty || lines[i].s('x').isNotEmpty) Hint([lines[i].s('opts'), if (lines[i].s('x').isNotEmpty) 'كتب: ${lines[i].s('x')}'].where((x) => x.isNotEmpty).join(' · ')),
                        Text(egp(lines[i].n('price') * lines[i].i('q')), style: const TextStyle(fontWeight: FontWeight.w700)),
                      ]),
                    ),
                    Stepper1(value: lines[i].i('q'), onLess: () => _q(i, -1), onMore: () => _q(i, 1)),
                  ]),
                ),
              if (lines.isEmpty) Hint('الأوردر لازم يفضل فيه منتج واحد على الأقل. لو عايز تلغيه، غيّر حالته لملغي.', color: s.err),
              const SizedBox(height: 8),
              Row(children: [
                Expanded(child: Field(off, 'الخصم', keyboard: const TextInputType.numberWithOptions(decimal: true), suffix: 'ج', onChanged: touched)),
                const SizedBox(width: 10),
                Expanded(child: Field(ship, 'الشحن', keyboard: const TextInputType.numberWithOptions(decimal: true), suffix: 'ج', onChanged: touched)),
              ]),
              if (o.m('ex').b('ask') && o.n('ship') == 0) const Hint('الزبون طلب والشحن «بيتحدد مع التأكيد»: اكتب في «الشحن» السعر اللي قلته له.'),
              const Hint('المنتج اللي كان في الأوردر بيفضل بسعره. الجديد بسعر النهارده.'),
            ],
          ),
          Box(title: 'الزبون', children: [
            Field(name, 'الاسم', maxLength: 80, onChanged: touched),
            Field(phone, 'الموبايل', keyboard: TextInputType.phone, dir: TextDirection.ltr, onChanged: touched),
            Field(phone2, 'رقم تاني', keyboard: TextInputType.phone, dir: TextDirection.ltr, onChanged: touched),
            const SizedBox(height: 8),
            TapField(
              label: 'المحافظة',
              value: govName(geo, gov),
              onTap: () async {
                if (geo.isEmpty) return;
                final g = await pickGov(context, geo, gov);
                if (g != null) {
                  setState(() {
                    gov = g;
                    dirty = true;
                  });
                }
              },
            ),
            const SizedBox(height: 8),
            Field(city, 'المدينة', maxLength: 60, onChanged: touched),
            Field(area, 'المنطقة', maxLength: 80, onChanged: touched),
            Field(address, 'العنوان', multiline: true, maxLength: 300, onChanged: touched),
            Field(landmark, 'علامة مميزة', maxLength: 120, onChanged: touched),
            Field(note, 'ملاحظة الزبون', multiline: true, maxLength: 500, onChanged: touched),
          ]),
          BusyButton('احفظ التعديل', expand: true, onPressed: _save),
        ]),
      ),
    );
  }
}

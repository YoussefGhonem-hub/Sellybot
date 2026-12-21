// /m/affiliates: «المسوّقين» (aff.js, ShopAff.cs): people who market the store for a commission. Each one has a link (?aff=code on
// any page of the store) and a private page of his orders and commission; the commission counts when the order is delivered and goes
// when it's cancelled or returned; the owner pays them himself and writes it down here.
//   GET ?a=aff → {set: {on, kind, value, days}, url, sum: {affs, clicks, orders, done, wait, sales, earned, pending, paid, due}, list, max}
//   GET ?a=aff-one {id} → the same row + {sales, pays, wa}
//   POST {a:"settings", settings: {aff}} · aff-save {id, name, phone, code, kind, value, note} · aff-stop {id, stop} · aff-del {id}
//        aff-token {id} · aff-pay {id, amount, note} · aff-pay-del {id, pay}
//   The lists 10 a page (PagedList).
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import '../catalog/paged_list.dart';
import 'common.dart';

const _st = {'pending': ('مستني يتسلّم', 'y'), 'earned': ('العمولة اتحسبت', 'ok'), 'void': ('اتلغى أو رجع', 'g')};
String _rule(String kind, num v) => kind == 'amt' ? '${money(v)} على كل أوردر' : '${fmt(v, 2)}% من المنتجات';

class AffiliatesScreen extends StatefulWidget {
  const AffiliatesScreen({super.key});
  @override
  State<AffiliatesScreen> createState() => _AffiliatesScreenState();
}

class _AffiliatesScreenState extends State<AffiliatesScreen> {
  Json? r;
  Object? error;
  bool dirty = false;
  late bool on;
  late String kind;
  late TextEditingController value, days;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => error = null);
    try {
      await ShopState.I.ensure();
      final x = await shopGet('aff');
      final s = x.m('set');
      on = s.b('on');
      kind = s.s('kind', 'pct').isEmpty ? 'pct' : s.s('kind', 'pct');
      value = TextEditingController(text: numText(s.n('value')));
      days = TextEditingController(text: numText(s.n('days')));
      dirty = false;
      if (mounted) setState(() => r = x);
    } catch (e) {
      if (mounted) setState(() => error = e);
    }
  }

  void ch(VoidCallback f) => setState(() {
        f();
        dirty = true;
      });
  void mark(String _) => setState(() => dirty = true);

  Future<void> save() async {
    if (numOf(value) <= 0) throw ApiError(400, 'value', 'اكتب عمولة المتجر.');
    await shopPost('settings', {
      'settings': {
        'aff': {'on': on, 'kind': kind, 'value': numOf(value), 'days': numOf(days) > 0 ? numOf(days) : 30},
      },
    });
    if (!mounted) return;
    toast(context, 'اتحفظ ✅');
    await _load();
  }

  Future<void> openOne(int id) async {
    await openPage(context, _OneScreen(id: id));
    if (mounted) _load();
  }

  Future<void> add() async {
    final id = await openPage<int>(context, _EditScreen(set: r!.m('set')));
    if (id != null && mounted) {
      await _load();
      if (mounted) openOne(id);
    }
  }

  @override
  Widget build(BuildContext context) => LeaveGuard(
        dirty: dirty,
        child: SbPage(
          title: 'المسوّقين',
          fab: dirty ? SaveFab(onSave: save) : null,
          body: r == null
              ? error != null
                  ? ErrorState(message: errText(error!), onRetry: _load)
                  : const Center(child: CircularProgressIndicator())
              : Items(_items(context, r!)),
        ),
      );

  List<Widget> _items(BuildContext context, Json r) {
    final s = Sb.of(context), m = r.m('sum'), l = r.ls('list');
    final v = numOf(value), d = numOf(days) > 0 ? numOf(days) : 30, c = kind == 'amt' ? (v < 900 ? v : 900) : 900 * v / 100;
    final ex = 'مثال: زبون فتح لينك مسوّق، وطلب خلال ${fmt(d)} يوم منتجات بـ ${money(1000)} عليها خصم ${money(100)} وشحن ${money(50)}. العمولة على ${money(900)} = ${money(c)}، وبتتحسب لما الأوردر يتسلّم.';
    return [
      FormCard(
        title: '🤝 المسوّقين',
        sub: 'ناس بتسوّق منتجاتك بعمولة. كل مسوّق ليه لينك خاص (ينفع على أي صفحة في متجرك)، وأي حد يطلب منه بيتحسب عليه. العمولة على المنتجات بعد الخصم (من غير الشحن)، وبتتحسب لما الأوردر يتسلّم بس، ولو اتلغى أو رجع بتتشال. الفلوس بينك وبينه: انت بتدفعله وتسجّل اللي دفعته هنا، وهو بيشوف أوردراته وعمولته في صفحة خاصة بيه من غير أسماء ولا أرقام الزباين.',
        children: [
          SwitchRow(title: 'المسوّقين في متجري', sub: on ? 'شغال: اللينكات بتتحسب' : 'مقفول: اللينكات مش بتتحسب وصفحات المسوّقين واقفة', value: on, onChanged: (x) => ch(() => on = x)),
          Pick<String>(label: 'عمولة المتجر', value: kind, items: const [('pct', 'نسبة من المنتجات %'), ('amt', 'مبلغ ثابت على كل أوردر')], onChanged: (x) => ch(() => kind = x)),
          NumField(value, kind == 'amt' ? 'المبلغ' : 'النسبة', suffix: kind == 'amt' ? 'ج' : '%', decimal: true, onChanged: mark),
          NumField(days, 'اللينك بيتحسب لمدة', suffix: 'يوم', helper: 'من أول ما الزبون يفتح اللينك', onChanged: mark),
          Note(ex, icon: '🧮'),
        ],
      ),
      KpiGrid([
        Kpi(label: 'مسوّقين', value: fmt(m.i('affs')), sub: '${fmt(m.i('clicks'))} زيارة من لينكاتهم'),
        Kpi(label: 'أوردرات جت منهم', value: fmt(m.i('orders')), sub: '${fmt(m.i('done'))} اتسلّم · ${fmt(m.i('wait'))} لسه'),
        Kpi(label: 'مبيعات المنتجات', value: money(m.n('sales'))),
        Kpi(label: 'عمولة اتحسبت', value: money(m.n('earned')), sub: 'وجاية ${money(m.n('pending'))} لما الباقي يتسلّم'),
        Kpi(label: 'دفعتلهم', value: money(m.n('paid'))),
        Kpi(label: 'الباقي عليك', value: money(m.n('due'))),
      ]),
      FormCard(
        title: 'المسوّقين',
        children: [
          if (!on) Hint('ينفع تضيفهم دلوقتي، بس اللينكات مش هتتحسب غير لما تشغّل «المسوّقين في متجري».'),
          Align(
            alignment: AlignmentDirectional.centerStart,
            child: FilledButton.icon(onPressed: l.length >= r.i('max') ? null : add, icon: const Icon(Icons.add_rounded, size: 18), label: const Text('ضيف مسوّق')),
          ),
          if (l.isEmpty) const EmptyState('لسه مفيش مسوّقين. ضيف أول واحد، وابعتله لينكه على واتساب.', icon: '🤝'),
          if (l.isNotEmpty)
            PagedList(items: l, gap: 12, say: (n) => '${fmt(n)} مسوّق', row: (_, a) => Opacity(
              opacity: a.s('st') == 'active' ? 1 : .6,
              child: InkWell(
                onTap: () => openOne(a.i('id')),
                child: Padding(
                  padding: const EdgeInsets.symmetric(vertical: 6),
                  child: Row(children: [
                    CircleAvatar(radius: 18, child: Text(a.s('name').trim().isEmpty ? '?' : a.s('name').trim().substring(0, 1))),
                    const SizedBox(width: 10),
                    Expanded(
                      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        Row(children: [
                          Flexible(child: Text(a.s('name'), style: const TextStyle(fontWeight: FontWeight.w600), overflow: TextOverflow.ellipsis)),
                          if (a.s('st') != 'active') ...[const SizedBox(width: 6), Pill('موقوف', color: s.muted)],
                        ]),
                        Text('${a.s('code')} · ${a.s('rule')}', style: TextStyle(color: s.muted, fontSize: 12.5)),
                        Text('${fmt(a.i('clicks'))} زيارة · ${fmt(a.i('orders'))} أوردر', style: TextStyle(color: s.muted, fontSize: 12.5)),
                      ]),
                    ),
                    Column(crossAxisAlignment: CrossAxisAlignment.end, children: [
                      Text(money(a.n('due')), style: const TextStyle(fontWeight: FontWeight.w700)),
                      Text('الباقي ليه', style: TextStyle(color: s.muted, fontSize: 12)),
                    ]),
                  ]),
                ),
              ),
            )),
        ],
      ),
    ];
  }
}

// ---------------------------------------------------------------- one marketer: his numbers, links, orders, payments

class _OneScreen extends StatefulWidget {
  final int id;
  const _OneScreen({required this.id});
  @override
  State<_OneScreen> createState() => _OneScreenState();
}

class _OneScreenState extends State<_OneScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  Json? cur;

  Future<void> _post(String a, Json b, String done) async {
    try {
      final r = await shopPost(a, {'id': widget.id, ...b});
      if (!mounted) return;
      toast(context, done);
      if (r['one'] == null) {
        Navigator.pop(context);
      } else {
        key.currentState?.reload();
      }
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) => SbPage(
        title: cur?.s('name') ?? 'مسوّق',
        body: LoadView<Json>(
          key: key,
          load: () async {
            final a = await shopGet('aff-one', {'id': '${widget.id}'});
            if (mounted && cur?.s('name') != a.s('name')) WidgetsBinding.instance.addPostFrameCallback((_) => setState(() => cur = a));
            return a;
          },
          builder: (context, a, reload) {
            final s = Sb.of(context);
            final active = a.s('st') == 'active';
            final sales = a.ls('sales'), pays = a.ls('pays');
            final base = sales.where((x) => x.s('st') != 'void').fold<num>(0, (t, x) => t + x.n('base'));
            return Items([
              if (!active) Note('موقوف: لينكه مش بيتحسب، بس أوردراته اللي فاتت وعمولتها بتفضل.', icon: '⏸️', color: s.warn),
              KpiGrid([
                Kpi(label: 'زيارات من لينكه', value: fmt(a.i('clicks'))),
                Kpi(label: 'أوردرات', value: fmt(a.i('orders')), sub: '${fmt(a.i('done'))} اتسلّم · ${fmt(a.i('wait'))} لسه'),
                Kpi(label: 'مبيعات المنتجات', value: money(base)),
                Kpi(label: 'عمولة اتحسبت', value: money(a.n('earned')), sub: 'وجاية ${money(a.n('pending'))}'),
                Kpi(label: 'دفعتله', value: money(a.n('paid'))),
                Kpi(label: 'الباقي ليه', value: money(a.n('due'))),
              ]),
              FormCard(title: 'عمولته', children: [
                Text(a.s('rule'), style: const TextStyle(fontWeight: FontWeight.w700)),
                if (a.s('kind').isEmpty) Hint('زي عمولة المتجر'),
                if (a.s('phone').isNotEmpty) Text(a.s('phone'), textDirection: TextDirection.ltr, textAlign: TextAlign.start),
                if (a.s('note').isNotEmpty) Hint(a.s('note')),
                Btns([
                  FilledButton(onPressed: () => a.s('phone').isNotEmpty ? openWhatsApp(context, a.s('phone'), a.s('wa')) : openUrl(context, 'https://wa.me/?text=${Uri.encodeComponent(a.s('wa'))}'), child: const Text('ابعتله على واتساب')),
                  OutlinedButton.icon(
                    onPressed: () async {
                      final id = await openPage<int>(context, _EditScreen(set: const {}, a: a));
                      if (id != null) reload();
                    },
                    icon: const Icon(Icons.edit_rounded, size: 18),
                    label: const Text('عدّل'),
                  ),
                ]),
              ]),
              FormCard(title: 'لينكاته', children: [
                _link(context, 'لينكه للزباين', a.s('link')),
                Hint('ينفع يحط ?aff=${a.s('code')} في آخر لينك أي منتج.'),
                _link(context, 'صفحته (أوردراته وعمولته)', a.s('page')),
                Hint('الصفحة دي ليه بس. لو اتبعتت لحد تاني، اعمله لينك جديد والقديم يقف.'),
                Align(
                  alignment: AlignmentDirectional.centerStart,
                  child: BusyButton('لينك صفحة جديد', ghost: true, onPressed: () async {
                    if (!await confirm(context, title: 'تعمل لينك صفحة جديد؟', body: 'القديم هيقف، ولازم تبعتله الجديد.', ok: 'اعمل لينك جديد')) return;
                    await _post('aff-token', {}, 'اتعمل لينك جديد ✅ ابعتهوله.');
                  }),
                ),
              ]),
              const SubHead('أوردراته'),
              if (sales.isEmpty) Hint('لسه مفيش أوردرات من لينكه.'),
              if (sales.isNotEmpty)
                PagedList(items: sales, gap: 12, say: (n) => '${fmt(n)} أوردر', row: (_, x) {
                  final st = _st[x.s('st')] ?? _st['void']!;
                  return InkWell(
                    onTap: () => context.push('/m/orders/${x.i('order')}'),
                    child: Padding(
                      padding: const EdgeInsets.symmetric(vertical: 4),
                      child: Row(children: [
                        Expanded(
                          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                            Text('أوردر #${x.i('no')}${x.s('how') == 'hand' ? ' · حطّيته بإيدك' : ''}', style: const TextStyle(fontWeight: FontWeight.w600)),
                            Text('${date(x.s('at'))}${x.s('st') == 'void' ? '' : ' · منتجات ${money(x.n('base'))}'}', style: TextStyle(color: s.muted, fontSize: 12.5)),
                          ]),
                        ),
                        Column(crossAxisAlignment: CrossAxisAlignment.end, children: [
                          Text(x.s('st') == 'void' ? '—' : money(x.n('amt')), style: const TextStyle(fontWeight: FontWeight.w700)),
                          Pill(st.$1, color: toneColor(context, st.$2)),
                        ]),
                      ]),
                    ),
                  );
                }),
              Row(children: [
                const Expanded(child: SubHead('اللي دفعتهوله')),
                OutlinedButton.icon(
                  onPressed: a.n('due') > 0
                      ? () async {
                          final ok = await openPage<bool>(context, _PayScreen(id: widget.id, name: a.s('name'), due: a.n('due')));
                          if (ok == true) reload();
                        }
                      : null,
                  icon: const Icon(Icons.add_rounded, size: 18),
                  label: const Text('سجّل دفعة'),
                ),
              ]),
              if (pays.isEmpty) Hint('لسه ماسجّلتش دفعات.'),
              if (pays.isNotEmpty)
                PagedList(items: pays, gap: 12, say: (n) => '${fmt(n)} دفعة', row: (_, p) => Row(children: [
                  Expanded(
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Text(money(p.n('amt')), style: const TextStyle(fontWeight: FontWeight.w700)),
                      Text('${date(p.s('at'))}${p.s('note').isNotEmpty ? ' · ${p.s('note')}' : ''}', style: TextStyle(color: s.muted, fontSize: 12.5)),
                    ]),
                  ),
                  IconButton(
                    tooltip: 'امسح الدفعة',
                    icon: const Icon(Icons.delete_outline_rounded),
                    onPressed: () async {
                      if (!await confirm(context, title: 'تمسح الدفعة دي؟', body: 'المبلغ هيرجع في «الباقي ليه».', ok: 'امسحها', danger: true)) return;
                      await _post('aff-pay-del', {'pay': p.i('id')}, 'اتمسحت');
                    },
                  ),
                ])),
              Btns([
                BusyButton(active ? 'وقّفه' : 'رجّعه', ghost: true, danger: active, onPressed: () async {
                  if (active && !await confirm(context, title: 'توقّف ${a.s('name')}؟', body: 'لينكه مش هيتحسب لحد ما ترجّعه، وأوردراته اللي فاتت بتفضل.', ok: 'وقّفه', danger: true)) return;
                  await _post('aff-stop', {'stop': active}, active ? 'اتوقف' : 'رجع ✅');
                }),
                if (a.i('orders') == 0 && pays.isEmpty && sales.isEmpty)
                  BusyButton('امسحه', ghost: true, danger: true, onPressed: () async {
                    if (!await confirm(context, title: 'تمسح ${a.s('name')}؟', ok: 'امسحه', danger: true)) return;
                    await _post('aff-del', {}, 'اتمسح');
                  }),
              ]),
            ]);
          },
        ),
      );

  Widget _link(BuildContext context, String label, String v) => Padding(
        padding: const EdgeInsets.only(top: 6),
        child: Row(children: [
          Expanded(
            child: InputDecorator(
              decoration: InputDecoration(labelText: label),
              child: Text(v, textDirection: TextDirection.ltr, maxLines: 1, overflow: TextOverflow.ellipsis),
            ),
          ),
          const SizedBox(width: 8),
          OutlinedButton.icon(onPressed: () => copyText(context, v), icon: const Icon(Icons.copy_rounded, size: 18), label: const Text('انسخ')),
        ]),
      );
}

// ---------------------------------------------------------------- add / edit

class _EditScreen extends StatefulWidget {
  final Json set;
  final Json? a;
  const _EditScreen({required this.set, this.a});
  @override
  State<_EditScreen> createState() => _EditScreenState();
}

class _EditScreenState extends State<_EditScreen> {
  late final name = TextEditingController(text: widget.a?.s('name') ?? '');
  late final phone = TextEditingController(text: widget.a?.s('phone') ?? '');
  late final code = TextEditingController(text: widget.a?.s('code') ?? '');
  late final value = TextEditingController(text: widget.a == null || widget.a!['value'] == null ? '' : numText(widget.a!.n('value')));
  late final note = TextEditingController(text: widget.a?.s('note') ?? '');
  late String kind = widget.a?.s('kind') ?? '';

  @override
  Widget build(BuildContext context) {
    final id = widget.a?.i('id') ?? 0;
    final st = widget.set;
    final storeRule = st.isEmpty ? 'عمولة المتجر' : 'زي عمولة المتجر (${_rule(st.s('kind'), st.n('value'))})';
    return SbPage(
      title: id > 0 ? 'عدّل ${widget.a!.s('name')}' : 'مسوّق جديد',
      body: Items([
        Field(name, 'الاسم', maxLength: 80),
        Field(phone, 'موبايل المسوّق', hint: '01001234567', dir: TextDirection.ltr, keyboard: TextInputType.phone, helper: 'عشان تبعتله على واتساب، وعشان أوردر بنفس رقمه مايتحسبش عمولة.'),
        Field(code, 'الكود في اللينك', dir: TextDirection.ltr, maxLength: 16, helper: 'حروف وأرقام إنجليزي، زي AHMED أو SARA10. فاضي = كود لوحده.${id > 0 ? ' لو غيّرته اللينك القديم يقف.' : ''}'),
        Pick<String>(label: 'عمولته', value: kind, items: [('', storeRule), ('pct', 'نسبة خاصة بيه %'), ('amt', 'مبلغ ثابت خاص بيه')], onChanged: (v) => setState(() => kind = v)),
        if (kind.isNotEmpty) NumField(value, kind == 'amt' ? 'المبلغ على كل أوردر' : 'النسبة من المنتجات', suffix: kind == 'amt' ? 'ج' : '%', decimal: true),
        Field(note, 'ملاحظة ليك', maxLength: 200, helper: 'محدش بيشوفها غيرك، زي: بيسوّق على تيك توك.'),
        BusyButton(id > 0 ? 'احفظ' : 'ضيفه', onPressed: () async {
          final r = await shopPost('aff-save', {'id': id, 'name': name.text.trim(), 'phone': phone.text.trim(), 'code': code.text.trim(), 'kind': kind, 'value': kind.isEmpty ? null : numOf(value), 'note': note.text.trim()});
          if (!context.mounted) return;
          toast(context, id > 0 ? 'اتحفظ ✅' : 'اتضاف ✅ ابعتله لينكه على واتساب.');
          Navigator.pop(context, r.i('id'));
        }),
      ]),
    );
  }
}

// ---------------------------------------------------------------- a payment

class _PayScreen extends StatefulWidget {
  final int id;
  final String name;
  final num due;
  const _PayScreen({required this.id, required this.name, required this.due});
  @override
  State<_PayScreen> createState() => _PayScreenState();
}

class _PayScreenState extends State<_PayScreen> {
  late final amount = TextEditingController(text: numText(widget.due));
  final note = TextEditingController();
  @override
  Widget build(BuildContext context) => SbPage(
        title: 'دفعة لـ ${widget.name}',
        body: Items([
          NumField(amount, 'المبلغ اللي دفعته', suffix: 'ج', decimal: true, helper: 'الباقي ليه دلوقتي ${money(widget.due)}'),
          Field(note, 'ملاحظة', hint: 'فودافون كاش، إنستاباي، كاش...', maxLength: 200),
          BusyButton('سجّلها', onPressed: () async {
            await shopPost('aff-pay', {'id': widget.id, 'amount': numOf(amount), 'note': note.text.trim()});
            if (!context.mounted) return;
            toast(context, 'اتسجّلت ✅');
            Navigator.pop(context, true);
          }),
        ]),
      );
}

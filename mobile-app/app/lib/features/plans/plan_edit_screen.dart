// Phase 9: one plan, new (id 0) or to change: admin.html's planForm. POST superadmin.ashx?action=plan-save with the same body,
// «حذف» = plan-delete (the server only hides it: old subscriptions keep their history). The plan and usdRate come from
// GET action=plans; the box under the form is the page's calc(), worked out as you type, and its estimated messages use
// api/plans.ashx's units like the page's unitsP.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import '../money/widgets.dart';

class PlanEditScreen extends StatefulWidget {
  final int id;
  const PlanEditScreen({super.key, required this.id});
  @override
  State<PlanEditScreen> createState() => _PlanEditScreenState();
}

class _PlanEditScreenState extends State<PlanEditScreen> {
  Json? plan;   // null = a new plan
  List<Json> plans = [];
  double rate = 0;
  Json units = {'small': 3700, 'medium': 7000, 'large': 26000};   // the page's fallback when api/plans.ashx doesn't answer
  bool ready = false;

  final nameC = TextEditingController(), descC = TextEditingController(), priceC = TextEditingController(), usdC = TextEditingController();
  final daysC = TextEditingController(text: '30'), featC = TextEditingController(), sortC = TextEditingController();
  final dValC = TextEditingController(), dLabelC = TextEditingController();
  bool active = true, featured = false, waIn = false, fixedPrice = false;
  bool once = false, noAppGift = false;   // «عرض الشهرين»: bought once per merchant, never renewed / the app gift code doesn't apply
  String dType = '';   // '' / percent / amount
  String dEnd = '';    // yyyy-MM-dd, '' = no end

  @override
  void dispose() {
    for (final c in [nameC, descC, priceC, usdC, daysC, featC, sortC, dValC, dLabelC]) {
      c.dispose();
    }
    super.dispose();
  }

  Future<bool> _load() async {
    final r = await Future.wait([
      Api.I.sa('plans'),
      Api.I.get('plans.ashx').then((v) => asJson(v).m('units')).catchError((_) => <String, dynamic>{}),
    ]);
    final o = r[0];
    plans = o.ls('plans');
    rate = o.n('usdRate');
    if (r[1].isNotEmpty) units = r[1];
    final p = widget.id == 0 ? null : plans.where((x) => x.i('id') == widget.id).firstOrNull;
    if (widget.id != 0 && p == null) return false;
    if (!ready) {
      plan = p;
      if (p != null) {
        final d = p.m('discountRaw');
        nameC.text = p.s('name');
        descC.text = p.s('description');
        priceC.text = plainNum(p.n('priceEgp'));
        usdC.text = plainNum(p.n('usdBudget'));
        daysC.text = '${p.i('durationDays', 30)}';
        featC.text = p.ss('features').join('\n');
        sortC.text = '${p.i('sortOrder')}';
        active = p.b('isActive');
        featured = p.b('isFeatured');
        waIn = p.b('includesWa');
        fixedPrice = p.b('noDiscounts');
        once = p.b('once');
        noAppGift = p.b('noAppGift');
        dType = d.s('type');
        final v = d['value'];
        dValC.text = v is num ? plainNum(v) : d.s('value');
        dEnd = d.s('endsAt');
        dLabelC.text = d.s('label');
      } else {
        sortC.text = '${plans.length + 1}';
      }
      ready = true;
      if (mounted) setState(() {});   // the title says the plan's name
    }
    return true;
  }

  double _n(TextEditingController c) => readNumber(c.text) ?? 0;

  /// the number typed (Arabic digits too) for the server, or the text as it is so the server says what's wrong
  static Object _out(TextEditingController c) {
    final t = c.text.trim();
    final v = readNumber(t);
    return v == null ? t : (v == v.roundToDouble() ? v.round() : v);
  }

  int _lines() => featC.text.split('\n').where((x) => x.trim().isNotEmpty).length;

  @override
  Widget build(BuildContext context) {
    final p = plan;
    return SbPage(
      title: widget.id == 0 ? 'باقة جديدة' : p == null ? 'الباقة' : 'تعديل ${p.s('name')}',
      body: LoadView<bool>(
        load: _load,
        refresh: false,
        builder: (context, found, reload) => found ? _form(context) : const EmptyState('الباقة مش موجودة.', icon: '💎'),
      ),
    );
  }

  Widget _form(BuildContext context) {
    final p = plan;
    final n = _lines();
    const dec = TextInputType.numberWithOptions(decimal: true);
    void redo(_) => setState(() {});
    return ListView(padding: const EdgeInsets.fromLTRB(16, 8, 16, 96), children: [
      Field(nameC, 'اسم الباقة', maxLength: 100),
      const SizedBox(height: 4),
      Field(descC, 'وصف قصير', maxLength: 400),
      const SizedBox(height: 4),
      Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Expanded(child: Field(priceC, 'السعر (ج.م)', keyboard: TextInputType.number, dir: TextDirection.ltr, onChanged: redo)),
        const SizedBox(width: 10),
        Expanded(child: Field(usdC, once ? 'رصيد Claude للمدة كلها (\$)' : 'رصيد Claude الشهري (\$)', keyboard: dec, dir: TextDirection.ltr, onChanged: redo, helper: 'من ٠٫٠١ لـ ٢٠٠')),
      ]),
      const SizedBox(height: 12),
      Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Expanded(child: Field(daysC, 'المدة (يوم)', keyboard: TextInputType.number, dir: TextDirection.ltr, onChanged: redo, helper: '= ${planDur((readNumber(daysC.text) ?? 30).round())}')),
        const SizedBox(width: 10),
        Expanded(child: Field(sortC, 'الترتيب', keyboard: TextInputType.number, dir: TextDirection.ltr)),
      ]),
      const SizedBox(height: 12),
      Field(featC, 'المميزات (كل ميزة في سطر)', multiline: true, onChanged: redo,
          helper: n > 12 ? 'كاتب ${fmt(n)} ميزة: أول ١٢ بس اللي هيتحفظوا' : 'لحد ١٢ ميزة · كاتب ${fmt(n)}'),
      const SizedBox(height: 6),
      SwitchRow(title: 'ظاهرة للعملاء', value: active, onChanged: (v) => setState(() => active = v)),
      SwitchRow(title: '⭐ الأكثر طلبًا', value: featured, onChanged: (v) => setState(() => featured = v)),
      SwitchRow(title: '📱 الواتساب جوه الباقة', sub: 'من غير اشتراك لوحده', value: waIn, onChanged: (v) => setState(() => waIn = v)),
      SwitchRow(
          title: '💰 سعر ثابت',
          sub: 'من غير خصم مدة ولا سعر قديم ولا «دعوة تاجر» ولا كوبونات${noAppGift ? '' : ' (غير كود هدية الأبلكيشن)'}. خصم الباقة نفسها اللي تحت بيفضل شغال',
          value: fixedPrice,
          onChanged: (v) => setState(() => fixedPrice = v)),
      SwitchRow(title: '🔁 مرة واحدة لكل تاجر (مدة واحدة، مابتتجددش)', value: once, onChanged: (v) => setState(() => once = v)),
      SwitchRow(title: '📲 من غير كود هدية الأبلكيشن', value: noAppGift, onChanged: (v) => setState(() => noAppGift = v)),
      // the plan's own offer stays with «سعر ثابت» too: only coupons, period discounts, the old price and invites are refused
      const SizedBox(height: 10),
      const Text('🏷️ الخصم', style: TextStyle(fontSize: 16.5, fontWeight: FontWeight.w700)),
      const SizedBox(height: 8),
      SegChips<String>(
        values: const ['', 'percent', 'amount'],
        selected: dType,
        label: (v) => v == 'percent' ? 'نسبة %' : v == 'amount' ? 'مبلغ ثابت' : 'بدون خصم',
        onSelect: (v) => setState(() => dType = v),
      ),
      if (dType.isNotEmpty) ...[
        const SizedBox(height: 12),
        Field(dValC, 'قيمة الخصم', keyboard: TextInputType.number, dir: TextDirection.ltr, onChanged: redo, suffix: dType == 'percent' ? '%' : 'ج.م'),
        const SizedBox(height: 12),
        _endPicker(context),
        const SizedBox(height: 12),
        Field(dLabelC, 'نص الشارة (اختياري)', hint: 'عرض رمضان', maxLength: 60),
      ],
      const SizedBox(height: 12),
      _calc(context),
      const SizedBox(height: 18),
      BusyButton(p != null ? 'حفظ التعديلات' : 'إنشاء الباقة', onPressed: _save, expand: true),
      if (p != null) ...[
        const SizedBox(height: 10),
        BusyButton('حذف', onPressed: _delete, danger: true, ghost: true, expand: true, icon: Icons.delete_outline_rounded),
      ],
    ]);
  }

  Widget _endPicker(BuildContext context) {
    final s = Sb.of(context);
    return InkWell(
      borderRadius: BorderRadius.circular(12),
      onTap: () async {
        final now = DateTime.now();
        final cur = DateTime.tryParse(dEnd);
        final picked = await showDatePicker(
          context: context,
          initialDate: cur ?? now,
          firstDate: DateTime(now.year - 1),
          lastDate: DateTime(now.year + 5, 12, 31),
          helpText: 'ينتهي يوم',
        );
        if (picked != null) {
          setState(() => dEnd = '${picked.year.toString().padLeft(4, '0')}-${picked.month.toString().padLeft(2, '0')}-${picked.day.toString().padLeft(2, '0')}');
        }
      },
      child: InputDecorator(
        decoration: InputDecoration(
          labelText: 'ينتهي يوم (اختياري)',
          suffixIcon: dEnd.isEmpty
              ? const Icon(Icons.calendar_month_outlined)
              : IconButton(tooltip: 'من غير تاريخ', icon: const Icon(Icons.close_rounded), onPressed: () => setState(() => dEnd = '')),
        ),
        child: Text(dEnd.isEmpty ? 'من غير تاريخ نهاية' : date(dEnd), style: TextStyle(color: dEnd.isEmpty ? s.muted : s.ink, fontSize: 15)),
      ),
    );
  }

  // the page's calc(): the price after the discount, the allowance, the messages, the most Claude can cost, the lowest profit
  Widget _calc(BuildContext context) {
    final s = Sb.of(context);
    final price = _n(priceC), usdV = _n(usdC), dv = _n(dValC);
    var fin = dType == 'percent'
            ? price * (1 - (dv > 100 ? 100 : dv) / 100)
            : dType == 'amount'
                ? price - dv
                : price;
    fin = jsRound(fin).toDouble();
    if (fin < 0) fin = 0;
    // a plan that includes WhatsApp also pays for the store's number (typed in «💰 المكسب والتكلفة»)
    final waNum = waIn ? (plans.isNotEmpty ? plans.first.n('waNumberEgp') : 0.0) : 0.0;
    final unitsV = usdV * 10000000, profit = fin - (usdV * rate + waNum);
    // small data is written in whole thousands, as on the plan cards (Billing.Round)
    num shown(String k, num n) => k == 'small' && n >= 1000 ? (n / 1000).floor() * 1000 : n;
    String msgs(String k) => units.n(k) > 0 ? '~${fmt(shown(k, unitsV / units.n(k)))}' : '~—';
    return CalcBox([
      CalcRow('السعر للعميل${fin != price ? ' بعد الخصم' : ''}',
          valueWidget: Text.rich(
            TextSpan(children: [
              TextSpan(text: money(fin)),
              if (fin != price) TextSpan(text: ' ${money(price)}', style: TextStyle(color: s.muted, fontWeight: FontWeight.w400, decoration: TextDecoration.lineThrough)),
            ]),
            textAlign: TextAlign.end,
            style: const TextStyle(fontSize: 13.5, fontWeight: FontWeight.w700),
          )),
      CalcRow('حد الاستهلاك', value: '${fmt(unitsV)} وحدة'),
      CalcRow('تقريبًا كام رسالة', labelSmall: '(داتا صغيرة / متوسطة / كبيرة)', value: '${msgs('small')} / ${msgs('medium')} / ${msgs('large')}'),
      CalcRow('أقصى تكلفة Claude عليك', labelSmall: '(الدولار ${fmt(rate, 2)})', value: money(usdV * rate)),
      if (waIn) CalcRow('رقم الواتساب في الشهر', labelSmall: waNum != 0 ? null : '(اكتبه في «💰 المكسب والتكلفة»)', value: money(waNum)),
      CalcRow('أقل ربح لو العميل استهلك الرصيد كله', value: '${money(profit)} (${pct(fin > 0 ? jsRound(profit * 100 / fin) : 0)})', big: true, good: profit >= 0, bad: profit < 0),
    ]);
  }

  Future<void> _save() async {
    final p = plan;
    final days = (readNumber(daysC.text) ?? 0).round();
    await Api.I.sa('plan-save', body: {
      'id': p?.i('id'),
      'name': nameC.text,
      'description': descC.text,
      'priceEgp': _out(priceC),
      'usdBudget': _out(usdC),
      'durationDays': days == 0 ? 30 : days,   // +field || 30
      'features': featC.text,
      'isActive': active,
      'isFeatured': featured,
      'sortOrder': (readNumber(sortC.text) ?? 0).round(),
      'discountType': dType,   // kept with «سعر ثابت» too (the plan's own offer)
      'discountValue': _out(dValC),
      'discountEndsAt': dEnd,
      'discountLabel': dLabelC.text,
      'includesWa': waIn,
      'noDiscounts': fixedPrice,
      'once': once,
      'noAppGift': noAppGift,
    });
    if (!mounted) return;
    toast(context, p != null ? 'اتحفظت الباقة ✓' : 'اتعملت الباقة 🎉');
    context.pop(true);
  }

  Future<void> _delete() async {
    final p = plan!;
    final ok = await confirm(context,
        title: 'حذف باقة ${p.s('name')}؟',
        body: 'الباقة هتختفي من صفحة الأسعار ومن الاشتراكات الجديدة. المتاجر المشتركة فيها هتكمّل لحد نهاية اشتراكها، وسجل الإيرادات مش هيتأثر.',
        ok: 'حذف الباقة',
        danger: true);
    if (!ok) return;
    await Api.I.sa('plan-delete', body: {'id': p.i('id')});
    if (!mounted) return;
    toast(context, 'اتحذفت الباقة');
    context.pop(true);
  }
}

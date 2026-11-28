// Phase 8: «🧾 الاشتراكات والإيرادات», GET superadmin.ashx?action=subscriptions (the last 500), like admin.html's subs page:
// the search (store name, slug, plan) and the month are worked out here, and the 3 KPIs are counted on what's shown.
// A card per subscription instead of the table row; «المتجر» opens the store's history. No screenshots of this screen on Android.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/lock.dart';
import '../../ui/charts.dart';
import '../../ui/kit.dart';

class SubsScreen extends StatefulWidget {
  /// a store's name or slug to start the search with (from /subs?store=…)
  final String store;
  const SubsScreen({super.key, required this.store});
  @override
  State<SubsScreen> createState() => _SubsScreenState();
}

class _SubsScreenState extends State<SubsScreen> {
  late String q = widget.store.trim().toLowerCase();
  String mo = '';   // "2026-11", "" = كل الشهور

  @override
  void initState() {
    super.initState();
    AppLock.secure(true);
  }

  @override
  void dispose() {
    AppLock.secure(false);
    super.dispose();
  }

  /// subLen(): what the subscription was for, in the page's words
  static String subLen(Json x) {
    final k = x.s('kind', 'plan');
    if (k == 'council') return 'شحن «فكّر معانا»';
    if (k == 'topup') return 'رصيد إضافي';
    if (k == 'upgrade') return 'ترقية (فرق السعر)';
    return x.i('months') == 1 ? 'شهر' : '${fmt(x.i('months'))} شهور';
  }

  static String monthLabel(String ym) => '${monthName(ym)} ${arDigits(ym.split('-').first)}';

  @override
  Widget build(BuildContext context) {
    return SbPage(
      title: 'الاشتراكات والإيرادات',
      body: LoadView<List<Json>>(
        load: () async => (await Api.I.sa('subscriptions')).ls('subscriptions'),
        builder: (context, all, reload) {
          final s = Sb.of(context);
          final monthsList = {for (final x in all) if (x.s('at').length >= 7) x.s('at').substring(0, 7)}.toList()..sort((a, b) => b.compareTo(a));
          final month = monthsList.contains(mo) ? mo : '';
          final list = all.where((x) {
            if (month.isNotEmpty && !x.s('at').startsWith(month)) return false;
            return q.isEmpty || '${x.s('store')} ${x.s('slug')} ${x.s('plan')}'.toLowerCase().contains(q);
          }).toList();
          double total = 0, disc = 0;
          for (final x in list) {
            total += x.n('paid');
            disc += x.n('discount');
          }
          return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Padding(
              padding: const EdgeInsets.fromLTRB(16, 8, 16, 8),
              child: SearchBox(hint: 'دوّر باسم المتجر أو الباقة', initial: widget.store, onChanged: (v) => setState(() => q = v.toLowerCase())),
            ),
            if (monthsList.isNotEmpty)
              Chips<String>(
                values: ['', ...monthsList],
                selected: month,
                label: (v) => v.isEmpty ? 'كل الشهور' : monthLabel(v),
                onSelect: (v) => setState(() => mo = v),
              ),
            Expanded(
              child: ListView.separated(
                physics: const AlwaysScrollableScrollPhysics(),
                padding: const EdgeInsets.fromLTRB(16, 10, 16, 96),
                itemCount: list.length + 1,
                separatorBuilder: (_, _) => const SizedBox(height: 10),
                itemBuilder: (context, i) {
                  if (i == 0) {
                    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                      Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        Expanded(child: Kpi(icon: '💰', label: 'إجمالي المدفوع', value: money(total), color: s.brand)),
                        const SizedBox(width: 8),
                        Expanded(child: Kpi(icon: '🧾', label: 'عدد الاشتراكات', value: fmt(list.length))),
                        const SizedBox(width: 8),
                        Expanded(child: Kpi(icon: '🏷️', label: 'إجمالي الخصومات', value: money(disc))),
                      ]),
                      if (list.isEmpty) const EmptyState('مفيش اشتراكات', icon: '🧾'),
                    ]);
                  }
                  return _card(context, list[i - 1]);
                },
              ),
            ),
          ]);
        },
      ),
    );
  }

  Widget _card(BuildContext context, Json x) {
    final s = Sb.of(context);
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(x.s('store'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
              Text(x.s('slug'), textDirection: TextDirection.ltr, style: TextStyle(color: s.muted, fontSize: 12.5)),
            ]),
          ),
          const SizedBox(width: 8),
          Text(money(x.n('paid')), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
        ]),
        const SizedBox(height: 6),
        Wrap(spacing: 6, runSpacing: 4, crossAxisAlignment: WrapCrossAlignment.center, children: [
          Pill(x.s('plan').isEmpty ? '—' : x.s('plan'), color: s.info),
          Pill(subLen(x)),
        ]),
        const SizedBox(height: 6),
        InfoRow('السعر', value: money(x.n('price'))),
        InfoRow('الخصم', value: x.n('discount') != 0 ? null : '—', child: x.n('discount') != 0 ? Pill(money(x.n('discount')), color: s.brand) : null),
        InfoRow('طريقة الدفع', value: x.s('method').isEmpty ? '—' : x.s('method')),
        if (x.s('notes').isNotEmpty) Text(x.s('notes'), style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
        InfoRow('من → لحد', value: '${date(x.s('startsAt'))} ← ${date(x.s('endsAt'))}'),
        Align(
          alignment: AlignmentDirectional.centerEnd,
          child: TextButton.icon(
            onPressed: () => context.push('/stores/${x.i('storeId')}?tab=history'),
            icon: const Icon(Icons.storefront_rounded, size: 18),
            label: const Text('المتجر'),
          ),
        ),
      ]),
    );
  }
}

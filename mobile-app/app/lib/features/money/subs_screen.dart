// Phase 8: «🧾 الاشتراكات والإيرادات», GET superadmin.ashx?action=subscriptions&page=&f=<month>&q=, like admin.html's subs page:
// 10 a page from the server (the user's rule for admin lists, 2026-12-13); the search (store name, slug, plan) and the month are
// worked out there, the 3 KPIs (sum) count everything they find, and months = every month that has a payment.
// A card per subscription instead of the table row; «المتجر» opens the store's history. No screenshots of this screen on Android.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/lock.dart';
import '../../ui/charts.dart';
import '../../ui/kit.dart';
import '../wa/widgets.dart' show PageNav;

class SubsScreen extends StatefulWidget {
  /// a store's name or slug to start the search with (from /subs?store=…)
  final String store;
  const SubsScreen({super.key, required this.store});
  @override
  State<SubsScreen> createState() => _SubsScreenState();
}

class _SubsScreenState extends State<SubsScreen> {
  late String q = widget.store.trim();
  String mo = '';   // "2026-11", "" = كل الشهور
  int page = 1, seq = 0;
  Json? data;
  Object? error;
  bool loading = false;
  final scroll = ScrollController();

  @override
  void initState() {
    super.initState();
    AppLock.secure(true);
    load();
  }

  @override
  void dispose() {
    AppLock.secure(false);
    scroll.dispose();
    super.dispose();
  }

  /// this search, this month, this page; the old page stays on screen while the next one loads; [top]: a new page goes back up
  Future<void> load({bool top = false}) async {
    final my = ++seq;
    setState(() => loading = true);
    try {
      final d = await Api.I.sa('subscriptions', q: {'page': '$page', 'f': mo, if (q.trim().isNotEmpty) 'q': q.trim()});
      if (!mounted || my != seq) return;
      setState(() {
        data = d;
        page = d.i('page', 1);
        error = null;
        loading = false;
      });
      if (top && scroll.hasClients) scroll.animateTo(0, duration: const Duration(milliseconds: 250), curve: Curves.easeOut);
    } catch (e) {
      if (!mounted || my != seq) return;
      setState(() {
        error = e;
        loading = false;
      });
      if (data != null) toast(context, errText(e), error: true);
    }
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
    return SbPage(title: 'الاشتراكات والإيرادات', body: _body(context));
  }

  Widget _body(BuildContext context) {
    final d = data;
    if (d == null) {
      if (error != null && !loading) return ErrorState(message: errText(error!), onRetry: load);
      return const Center(child: Padding(padding: EdgeInsets.all(40), child: CircularProgressIndicator()));
    }
    final s = Sb.of(context);
    final monthsList = [for (final m in d.l('months')) '$m'];
    final month = monthsList.contains(mo) ? mo : '';
    final list = d.ls('subscriptions'), sum = d.m('sum');
    final kids = <Widget>[
      Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Expanded(child: Kpi(icon: '💰', label: 'إجمالي المدفوع', value: money(sum.n('paid')), color: s.brand)),
          const SizedBox(width: 8),
          Expanded(child: Kpi(icon: '🧾', label: 'عدد الاشتراكات', value: fmt(sum.i('count')))),
          const SizedBox(width: 8),
          Expanded(child: Kpi(icon: '🏷️', label: 'إجمالي الخصومات', value: money(sum.n('discount')))),
        ]),
        if (list.isEmpty) EmptyState(q.trim().isNotEmpty || month.isNotEmpty ? 'مفيش اشتراكات مطابقة' : 'مفيش اشتراكات', icon: '🧾'),
      ]),
      for (final x in list) _card(context, x),
      PageNav(
        page: d.i('page', 1),
        pages: d.i('pages', 1),
        total: d.i('total'),
        say: (k) => '${fmt(k)} اشتراك',
        onGo: (p) {
          page = p;
          load(top: true);
        },
      ),
    ];
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      Padding(
        padding: const EdgeInsets.fromLTRB(16, 8, 16, 8),
        child: SearchBox(
          hint: 'دوّر باسم المتجر أو الباقة',
          initial: widget.store,
          delay: const Duration(milliseconds: 350),
          onChanged: (v) {
            q = v;
            page = 1;
            load(top: true);
          },
        ),
      ),
      if (monthsList.isNotEmpty)
        Chips<String>(
          values: ['', ...monthsList],
          selected: month,
          label: (v) => v.isEmpty ? 'كل الشهور' : monthLabel(v),
          onSelect: (v) {
            if (v == mo) return;
            mo = v;
            page = 1;
            load(top: true);
          },
        ),
      SizedBox(height: 3, child: loading ? const LinearProgressIndicator(minHeight: 2) : null),
      Expanded(
        child: RefreshIndicator(
          onRefresh: load,
          child: ListView.separated(
            controller: scroll,
            physics: const AlwaysScrollableScrollPhysics(),
            padding: const EdgeInsets.fromLTRB(16, 10, 16, 96),
            itemCount: kids.length,
            separatorBuilder: (_, _) => const SizedBox(height: 10),
            itemBuilder: (_, i) => kids[i],
          ),
        ),
      ),
    ]);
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

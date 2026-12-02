// Phase 4: «المتاجر», the bottom tab. GET superadmin.ashx?action=stores (stores[] + plans[]), like admin.html's stores page:
// the search (name, slug, email, mobile), the filters (الكل، مشترك، هتخلص قريب، خلص اشتراكه، بدون باقة، 🏪 متجري من غير باقة، موقوف)
// with their counts, each store's «متجري» (shopPill),
// and each row of the web's table as a card. «＋ متجر جديد» opens /stores/new, a card opens /stores/<id>.
// The list loads again whenever the admin comes back to it (after a store was changed, added or deleted).
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import '../../ui/shell.dart' show TabBack;
import 'widgets.dart';

class StoresScreen extends StatefulWidget {
  const StoresScreen({super.key});
  @override
  State<StoresScreen> createState() => _StoresScreenState();
}

const _filters = ['all', 'active', 'expiring', 'expired', 'none', 'shoponly', 'suspended'];
const _filterNames = {'all': 'الكل', 'active': 'مشترك', 'expiring': 'هتخلص قريب', 'expired': 'خلص اشتراكه', 'none': 'بدون باقة', 'shoponly': '🏪 متجري من غير باقة', 'suspended': 'موقوف'};

class _StoresScreenState extends State<StoresScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  String q = '', filter = 'all';
  GoRouter? _router;
  bool _away = false;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    final r = GoRouter.of(context);
    if (!identical(r, _router)) {
      _router?.routerDelegate.removeListener(_route);
      _router = r..routerDelegate.addListener(_route);
    }
  }

  @override
  void dispose() {
    _router?.routerDelegate.removeListener(_route);
    super.dispose();
  }

  // back on /stores after another page (a store, a new store, another tab): load the list again
  void _route() {
    final path = _router?.routerDelegate.currentConfiguration.uri.path ?? '';
    if (path == '/stores') {
      if (_away) {
        _away = false;
        key.currentState?.reload();
      }
    } else {
      _away = true;
    }
  }

  bool _search(Json s) {
    if (q.isEmpty) return true;
    final t = '${s.s('name')} ${s.s('slug')} ${s.s('email')} ${s.s('phone')}'.toLowerCase();
    return t.contains(q.toLowerCase());
  }

  // the web's storeMatches (a plan with no end date counts as "soon", as it does there)
  bool _is(Json s, String f) {
    final d = daysLeft(s.s('planEndsAt')) ?? 0;
    final plan = hasPlan(s), expired = s.b('planExpired');
    switch (f) {
      case 'active':
        return plan && !expired;
      case 'expiring':
        return plan && !expired && d <= 7;
      case 'expired':
        return plan && expired;
      case 'none':
        return !plan;
      case 'shoponly':   // rents «متجري», no plan running (admin.html storeMatches)
        return s.mOrNull('shop')?.s('state') == 'on' && !(plan && !expired);
      case 'suspended':
        return s.s('status') != 'active';
    }
    return true;
  }

  @override
  Widget build(BuildContext context) {
    return SbPage(
      leading: const TabBack(),
      title: 'المتاجر',
      actions: [
        TextButton(onPressed: () => context.push('/stores/new'), child: const Text('＋ متجر جديد')),
        const SizedBox(width: 6),
      ],
      body: LoadView<Json>(
        key: key,
        load: () => Api.I.sa('stores'),
        builder: (context, d, reload) {
          final all = d.ls('stores');
          final found = all.where(_search).toList();
          final list = found.where((s) => _is(s, filter)).toList();
          return Column(children: [
            Padding(
              padding: const EdgeInsets.fromLTRB(16, 8, 16, 10),
              child: SearchBox(hint: 'دوّر بالاسم أو المعرّف أو الإيميل أو الموبايل', initial: q, onChanged: (v) => setState(() => q = v)),
            ),
            Chips<String>(
              values: _filters,
              selected: filter,
              label: (f) => _filterNames[f]!,
              count: (f) => found.where((s) => _is(s, f)).length,
              onSelect: (f) => setState(() => filter = f),
            ),
            const SizedBox(height: 8),
            Expanded(
              child: list.isEmpty
                  ? ListView(physics: const AlwaysScrollableScrollPhysics(), children: const [EmptyState('مفيش متاجر مطابقة', icon: '🔍')])
                  : ListView.separated(
                      physics: const AlwaysScrollableScrollPhysics(),
                      padding: const EdgeInsets.fromLTRB(16, 4, 16, 96),
                      itemCount: list.length,
                      separatorBuilder: (_, _) => const SizedBox(height: 10),
                      itemBuilder: (context, i) => _StoreCard(s: list[i], all: all, onTap: () => context.push('/stores/${list[i].i('id')}')),
                    ),
            ),
          ]);
        },
      ),
    );
  }
}

// «متجري» on a store (SuperAdmin.AddShops, admin.html shopPill): rented or not, until when
Widget _shopPill(BuildContext context, Json s) {
  final c = Sb.of(context), h = s.mOrNull('shop');
  if (h == null) return Pill('🏪 مالوش متجر', color: c.muted);
  final u = h.s('until').isNotEmpty ? ' · لحد ${date(h.s('until'))}' : '';
  switch (h.s('state')) {
    case 'own':
      return Pill('🏪 متجر Sellybot', color: c.brand);
    case 'on':
      return Pill('🏪 مشترك$u', color: c.ok);
    case 'gift':
      return Pill('🎁 هدية الباقة$u', color: c.ok);
    case 'plan':
      return Pill('🏪 جوه الباقة', color: c.ok);
    case 'free':
      return Pill('🏪 أيام ببلاش$u', color: c.warn);
    case 'grace':
      return Pill('🏪 خلص · مهلة', color: c.err);
    case 'ended':
      return Pill('🏪 خلص$u', color: c.err);
  }
  return Pill('🏪 مش مشترك${h.s('status') == 'review' ? ' · مستني مراجعتك' : ''}', color: c.muted);
}

class _StoreCard extends StatelessWidget {
  final Json s;
  final List<Json> all;
  final VoidCallback onTap;
  const _StoreCard({required this.s, required this.all, required this.onTap});

  @override
  Widget build(BuildContext context) {
    final c = Sb.of(context);
    final p = usePct(s);
    final parent = groupParent(s, all);
    final grp = groupPill(context, s, all);
    return CardBox(
      onTap: onTap,
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Avatar(s.s('name'), size: 38),
          const SizedBox(width: 10),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Wrap(spacing: 6, runSpacing: 4, crossAxisAlignment: WrapCrossAlignment.center, children: [
                Text(s.s('name'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15.5)),
                if (s.b('isAdmin')) Pill('أدمن', color: c.brand),
                if (s.i('openTickets') > 0) Pill('🎧 ${fmt(s.i('openTickets'))}', color: c.info),
                ?grp,
              ]),
              const SizedBox(height: 2),
              // a merchant's second store shows its main store's email (the owner signs in from there), like the web
              Align(
                alignment: AlignmentDirectional.centerStart,
                child: Ltr('${s.s('slug')} · ${s.i('parentId') != 0 && parent != null ? parent.s('email') : s.s('email')}',
                    style: TextStyle(color: c.muted, fontSize: 12.5)),
              ),
            ]),
          ),
          Icon(Icons.chevron_left_rounded, color: c.muted),
        ]),
        const SizedBox(height: 10),
        Wrap(spacing: 6, runSpacing: 6, children: [planPill(context, s), _shopPill(context, s), statusPill(context, s)]),
        const SizedBox(height: 10),
        Text('الاستهلاك الشهر ده', style: TextStyle(color: c.muted, fontSize: 12.5)),
        const SizedBox(height: 4),
        UsageBar(p.toDouble()),
        const SizedBox(height: 4),
        Text('${pct(p)} من ${fmt(s.n('limitUsd'), 2)}\$', style: TextStyle(color: c.muted, fontSize: 12.5)),
        const SizedBox(height: 8),
        Row(children: [
          Expanded(child: Text('${fmt(s.i('messages'))} رسالة · ${fmt(s.n('costEgp'), 2)} ج.م', style: const TextStyle(fontSize: 13.5, fontWeight: FontWeight.w500))),
          Text('اتسجل ${date(s.s('created'))}', style: TextStyle(color: c.muted, fontSize: 12)),
        ]),
      ]),
    );
  }
}

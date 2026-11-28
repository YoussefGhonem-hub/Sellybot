// Phase 9: «🔒 المميزات حسب الباقة», GET api/locks.ashx?admin=1 (LocksHandler.AdminState): a row per feature, in groups, and every
// plan by rank. admin.html's renderGates draws it as a table (a column per plan); here it's a card per feature with what it says
// now, the plans that have it, and «أول باقة فيها» to pick from. Picking sends POST api/locks.ashx?admin=1 {feature, minPlan}
// ("0" = «للكل») and the answer is the whole state again. A row a switch on another page overrides (f.force) shows ⚠️ and its note.
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';

class LocksScreen extends StatefulWidget {
  const LocksScreen({super.key});
  @override
  State<LocksScreen> createState() => _LocksScreenState();
}

/// what «للكل» (no plan picked) means for a feature (f.zero)
const _zeroTip = {'all': 'كل الباقات والتجربة', 'open': 'كل متجر، بباقة أو من غير', 'closed': 'مقفولة لكل المتاجر', 'follow': 'زي ربط Shopify', 'none': 'الميزة دي لازم تبدأ من باقة'};

class _Gates {
  final Json d;
  final List<Json> plans, features;
  late final List<(Json, int)> cols;   // the plans shown (active, or a feature starts from it) with their rank
  _Gates(this.d)
      : plans = d.ls('plans'),
        features = d.ls('features') {
    final used = {for (final f in features) if (f.i('minPlan') > 0) f.i('minPlan')};
    cols = [for (var i = 0; i < plans.length; i++) if (plans[i].b('active') || used.contains(plans[i].i('id'))) (plans[i], i)];
  }

  int rank(int id) => plans.indexWhere((p) => p.i('id') == id);
  bool zeroOn(Json f) => !f.b('set') && f.s('zero') != 'none';

  /// the first plan rank that has it: -1 = every plan, a big number = none
  int from(Json f) {
    if (zeroOn(f) && f.s('zero') == 'closed') return 1 << 30;
    return f.i('minPlan') > 0 ? rank(f.i('minPlan')) : -1;
  }

  bool has(Json f, int r) => f.s('force') == 'closed' ? false : f.s('force') == 'all' ? true : from(f) <= r;

  /// says(f, own): what the feature's row says now ([own] = what the plan pick alone says, for the toast)
  String says(Json f, {bool own = false}) {
    if (!own && f.s('force') == 'closed') return 'مقفولة دلوقتي لكل المتاجر';
    if (!own && f.s('force') == 'all') return 'مفتوحة دلوقتي لكل الباقات والتجربة';
    final s = from(f);
    final first = cols.where((c) => c.$2 >= s).firstOrNull;
    final last = cols.isEmpty ? null : cols.last;
    final plan = s < 0
        ? 'في كل الباقات'
        : first == null
            ? 'مش في أي باقة'
            : first == last
                ? 'في «${first.$1.s('name')}» بس'
                : 'من «${first.$1.s('name')}» وأعلى';
    final z = zeroOn(f);
    if (z && f.s('zero') == 'open') return 'مفتوحة لكل متجر، بباقة أو من غير';
    if (z && f.s('zero') == 'closed') return 'مقفولة لكل المتاجر لحد ما تختار باقة';
    if (z && f.s('zero') == 'follow') return 'ماشية زي ربط Shopify: $plan';
    return plan;
  }

  /// the row's line in red (.gm-s.no)
  bool saysNo(Json f) => f.s('force') == 'closed' || (from(f) >= 1 << 30 && f.s('force') != 'all');

  /// what's picked now: 0 = «للكل», else the plan its band starts from (null = nothing matches)
  int? picked(Json f) {
    if (zeroOn(f)) return 0;
    final s = from(f);
    return cols.where((c) => c.$2 >= s).firstOrNull?.$1.i('id');
  }

  int countFor(int r) => features.where((f) => has(f, r)).length;
}

class _LocksScreenState extends State<LocksScreen> {
  Json? d;   // the state on the screen: the last GET, or what the last POST sent back
  String busy = '';

  Future<Json> _load() async {
    final o = asJson(await Api.I.get('locks.ashx', q: {'admin': '1'}));
    d = null;
    return o;
  }

  Future<void> _pick(_Gates g, Json f) async {
    final now = g.picked(f);
    final zero = f.s('zero');
    final items = <int>[if (zero != 'none') 0, for (final c in g.cols) c.$1.i('id')];
    Json? planOf(int id) => g.cols.where((c) => c.$1.i('id') == id).firstOrNull?.$1;
    final v = await pickFrom<int>(
      context,
      title: 'أول باقة فيها: ${f.s('name')}',
      items: items,
      selected: now,
      label: (id) => id == 0 ? 'للكل: من غير باقة محددة' : 'من «${planOf(id)?.s('name') ?? ''}» وأعلى',
      sub: (id) {
        if (id == 0) return _zeroTip[zero] ?? '';
        final p = planOf(id);
        return p == null ? '' : '${money(p.n('price'))}${p.b('active') ? '' : ' · مخفية'}';
      },
    );
    if (v == null || v == now || !mounted) return;
    setState(() => busy = f.s('key'));
    try {
      final nd = asJson(await Api.I.post('locks.ashx', {'feature': f.s('key'), 'minPlan': '$v'}, q: {'admin': '1'}));
      if (!mounted) return;
      final ng = _Gates(nd);
      final nf = ng.features.where((x) => x.s('key') == f.s('key')).firstOrNull;
      setState(() {
        d = nd;
        busy = '';
      });
      toast(context, 'اتحفظ ✓ ${nf != null ? '${nf.s('name')}: ${ng.says(nf, own: true)}' : ''}');
    } catch (e) {
      if (!mounted) return;
      setState(() => busy = '');
      toast(context, errText(e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    return SbPage(
      title: 'المميزات حسب الباقة',
      body: LoadView<Json>(
        load: _load,
        builder: (context, data, reload) {
          final s = Sb.of(context);
          final g = _Gates(d ?? data);
          final groups = [...g.d.ls('groups')];
          return Items([
            Text('دوس على الميزة واختار أول باقة تبدأ منها، والباقات اللي أعلى منها بتاخدها معاها. المتجر اللي باقته أقل مش بيشوف الميزة، ولو كان بيستخدمها ونزل لباقة أقل بتتقفل لحد ما يرقّي. التجربة المجانية فيها كل حاجة.',
                style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.55)),
            if (g.cols.isNotEmpty)
              CardBox(
                child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  const Text('كل باقة فيها كام ميزة', style: TextStyle(fontWeight: FontWeight.w700)),
                  const SizedBox(height: 4),
                  for (final c in g.cols)
                    InfoRow(
                      c.$1.s('name'),
                      child: Wrap(spacing: 6, crossAxisAlignment: WrapCrossAlignment.center, children: [
                        if (!c.$1.b('active')) Pill('مخفية', color: s.err),
                        Text('${fmt(g.countFor(c.$2))} من ${fmt(g.features.length)}', style: const TextStyle(fontWeight: FontWeight.w600)),
                        Text(money(c.$1.n('price')), style: TextStyle(color: s.muted, fontSize: 12.5)),
                      ]),
                    ),
                ]),
              ),
            if (g.features.isEmpty) const CardBox(child: EmptyState('مفيش مميزات', icon: '🔒')),
            for (final gr in groups)
              if (g.features.any((f) => f.s('group') == gr.s('key')))
                Section(
                  title: gr.s('name'),
                  sub: gr.s('hint').isEmpty ? null : gr.s('hint'),
                  children: [for (final f in g.features.where((f) => f.s('group') == gr.s('key'))) _row(context, g, f)],
                ),
            Text('الواتساب نفسه ليه إعداده في صفحة «الواتساب».', style: TextStyle(color: s.muted, fontSize: 12.5)),
          ]);
        },
      ),
    );
  }

  Widget _row(BuildContext context, _Gates g, Json f) {
    final s = Sb.of(context);
    final forced = f.s('force').isNotEmpty;
    final isBusy = busy == f.s('key');
    final now = g.picked(f);
    final nowPlan = now == null || now == 0 ? null : g.cols.where((c) => c.$1.i('id') == now).firstOrNull?.$1;
    final zero = f.s('zero');
    final pickText = now == 0
        ? (zero == 'follow' ? 'للكل: زي Shopify' : zero == 'closed' ? 'للكل: مقفولة' : 'للكل')
        : nowPlan != null
            ? nowPlan.s('name')
            : '—';
    return CardBox(
      onTap: isBusy || busy.isNotEmpty ? null : () => _pick(g, f),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text(f.s('icon'), style: const TextStyle(fontSize: 20)),
          const SizedBox(width: 10),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(f.s('name'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
              Text(g.says(f), style: TextStyle(color: g.saysNo(f) ? s.err : s.ok, fontSize: 13, fontWeight: FontWeight.w600)),
              if (f.s('hint').isNotEmpty) Text(f.s('hint'), style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.45)),
              if (f.s('note').isNotEmpty)
                Padding(
                  padding: const EdgeInsets.only(top: 3),
                  child: Text('⚠️ ${f.s('note')}', style: TextStyle(color: s.warn, fontSize: 12.5, fontWeight: FontWeight.w600, height: 1.5)),
                ),
            ]),
          ),
        ]),
        const SizedBox(height: 10),
        Opacity(
          opacity: forced ? .5 : 1,
          child: Wrap(spacing: 6, runSpacing: 6, children: [
            for (final c in g.cols)
              g.has(f, c.$2) ? Pill('✓ ${c.$1.s('name')}', color: s.ok) : Pill('🔒 ${c.$1.s('name')}'),
          ]),
        ),
        const SizedBox(height: 10),
        Row(children: [
          Text('أول باقة فيها', style: TextStyle(color: s.muted, fontSize: 13)),
          const Spacer(),
          if (isBusy)
            const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2.4))
          else
            Opacity(
              opacity: forced ? .6 : 1,
              child: Container(
                padding: const EdgeInsetsDirectional.fromSTEB(12, 6, 6, 6),
                decoration: BoxDecoration(borderRadius: BorderRadius.circular(10), border: Border.all(color: s.line), color: s.soft),
                child: Row(mainAxisSize: MainAxisSize.min, children: [
                  Text(pickText, style: TextStyle(fontWeight: FontWeight.w700, color: s.brand)),
                  Icon(Icons.expand_more_rounded, color: s.muted, size: 20),
                ]),
              ),
            ),
        ]),
      ]),
    );
  }
}

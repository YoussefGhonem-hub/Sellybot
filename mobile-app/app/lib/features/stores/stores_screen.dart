// Phase 4: «المتاجر», the bottom tab. GET superadmin.ashx?action=stores (stores[] + plans[]), like admin.html's stores page:
// the search (name, slug, email, mobile), the filters (الكل، مشترك، هتخلص قريب، خلص اشتراكه، بدون باقة، 🏪 متجري من غير باقة، موقوف),
// and the plan row under them (كل الباقات، 🎁 المجانية = the free trial running now، every plan) — the web's stPlanF, both rows together
// with their counts, each store's «متجري» (shopPill),
// and each row of the web's table as a card. «＋ متجر جديد» opens /stores/new, a card opens /stores/<id>.
// The list loads again whenever the admin comes back to it (after a store was changed, added or deleted).
// 2026-12-02 (like the web): 10 a page with a pager, a tick on each store, «علّم على الكل» (everyone in the filter and search with a
// number, on every page), and a bar under the list: «شيل العلامات» and «✉️ ابعتلهم» → «رسالة للتجار» (/merchants/phones?ids=) with them ticked.
// 2026-12-15 (like the web): any store but an admin's can be ticked, «⏸️ وقّفهم» / «▶️ رجّعهم» and «🗑️ احذفهم» for the ticked ones
// (stores_bulk.dart), and 10 / 20 / 30 / 50 rows a page, kept on the phone.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../../ui/kit.dart';
import '../../ui/shell.dart' show TabBack;
import 'stores_bulk.dart';
import 'widgets.dart';

class StoresScreen extends StatefulWidget {
  const StoresScreen({super.key});
  @override
  State<StoresScreen> createState() => _StoresScreenState();
}

const _filters = ['all', 'active', 'expiring', 'expired', 'none', 'shoponly', 'shopprod', 'suspended', 'own'];
const _filterNames = {'all': 'الكل', 'active': 'مشترك', 'expiring': 'هتخلص قريب', 'expired': 'خلص اشتراكه', 'none': 'بدون باقة', 'shoponly': '🏪 متجري من غير باقة', 'shopprod': '🛍️ متجر فيه منتجات', 'suspended': 'موقوف', 'own': 'حسابات Sellybot'};
const _pers = [10, 20, 30, 50];
const _perKey = 'sb.stPer';

/// the merchants «رسالة للتجار» can send to: a number, not an admin account, not a merchant's second store (it goes to the main one)
bool _can(Json s) => s.s('phone').isNotEmpty && !s.b('isAdmin') && s.i('parentId') == 0;
/// the stores that can be ticked, to stop or delete: all but an admin's
bool _tick(Json s) => !s.b('isAdmin');

// the search by the owner's phone however it's typed (admin.html stHit, the user 2026-12-06: «عايز اعمل سيرش برقم التليفون بردو»):
// 010…, +20 10…, 0020…, spaces or dashes, Arabic digits all find the 2010… kept on the store
String _digits(String v) => v
    .replaceAllMapped(RegExp('[٠-٩]'), (m) => '${m[0]!.codeUnitAt(0) - 0x660}')
    .replaceAllMapped(RegExp('[۰-۹]'), (m) => '${m[0]!.codeUnitAt(0) - 0x6F0}')
    .replaceAll(RegExp(r'\D'), '');
String _localNo(String d) {
  d = d.replaceFirst(RegExp(r'^00'), '');
  return d.startsWith('20') && d.length >= 11 ? '0${d.substring(2)}' : d;
}

bool _phoneHit(String phone, String q) {
  final d = _digits(q);
  if (d.length < 4 || phone.isEmpty || RegExp('[^0-9\\s+\\-()٠-٩۰-۹]').hasMatch(q.trim())) return false;
  final p = _localNo(_digits(phone)), n = _localNo(d);
  return p.contains(n) || p.contains(n.replaceFirst(RegExp(r'^0'), ''));
}

class _StoresScreenState extends State<StoresScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  String q = '', filter = 'all', planF = 'all';
  int page = 1, _per = 10;
  final pick = <int>{};
  final scroll = ScrollController();
  GoRouter? _router;
  bool _away = false;

  @override
  void initState() {
    super.initState();
    SharedPreferences.getInstance().then((p) {
      final n = p.getInt(_perKey);
      if (mounted && n != null && _pers.contains(n)) setState(() => _per = n);
    });
  }

  // another size keeps the first store on the screen in view
  void _setPer(int n) {
    setState(() {
      page = (page - 1) * _per ~/ n + 1;
      _per = n;
    });
    SharedPreferences.getInstance().then((p) => p.setInt(_perKey, n));
  }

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
    scroll.dispose();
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
    return t.contains(q.toLowerCase()) || _phoneHit(s.s('phone'), q);
  }

  // the plan row (the web's planOf): all / free (the trial running now) / a plan's id, its stores whether it runs or ended
  bool _plan(Json s, String p) => p == 'all' ? true : p == 'free' ? onFreeTrial(s) : s.i('planId').toString() == p;

  // the web's stStatus: each status = what the card's planPill says (the user, 2026-12-07: «بدون باقة» showed stores on «🎁 المجانية»)
  // 'own' = the sample stores (demo) and the admin accounts; every other filter, «الكل» too, is the merchants only (the user, 2026-12-17)
  bool _is(Json s, String f) {
    if (f == 'own') return s.b('isAdmin');
    if (s.b('isAdmin')) return false;
    final d = daysLeft(s.s('planEndsAt'));
    final plan = hasPlan(s), expired = s.b('planExpired');
    switch (f) {
      case 'active':
        return plan && !expired;
      case 'expiring':   // a plan with no end date isn't "soon"
        return plan && !expired && d != null && d <= 7;
      case 'expired':
        return plan && expired;
      case 'none':   // not the free trial running now
        return !plan && !onFreeTrial(s);
      case 'shoponly':   // rents «متجري», no plan running (admin.html storeMatches)
        return s.mOrNull('shop')?.s('state') == 'on' && !(plan && !expired);
      case 'shopprod':   // made «متجري» and put products on it (admin.html stStatus)
        return (s.mOrNull('shop')?.i('products') ?? 0) > 0;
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
          // every plan (and those that ended that someone is still on), after «كل الباقات» and «🎁 المجانية»
          final planNames = <String, String>{'all': 'كل الباقات', 'free': '🎁 المجانية'};
          for (final p in d.ls('plans')) {
            if (p.b('isActive') || all.any((s) => s.i('planId') == p.i('id'))) planNames[p.i('id').toString()] = p.s('name');
          }
          final pf = planNames.containsKey(planF) ? planF : 'all';
          final list = found.where((s) => _is(s, filter) && _plan(s, pf)).toList();
          final pages = list.isEmpty ? 1 : (list.length + _per - 1) ~/ _per;
          if (page > pages) page = pages;
          final shown = list.skip((page - 1) * _per).take(_per).toList();
          final can = list.where(_tick).toList();
          final allOn = can.isNotEmpty && can.every((s) => pick.contains(s.i('id')));
          final chosen = all.where((s) => pick.contains(s.i('id')) && _tick(s)).toList();
          final c = Sb.of(context);
          return Column(children: [
            Padding(
              padding: const EdgeInsets.fromLTRB(16, 8, 16, 10),
              child: SearchBox(hint: 'دوّر بالاسم أو المعرّف أو الإيميل أو الموبايل', initial: q, onChanged: (v) => setState(() { q = v; page = 1; })),
            ),
            Chips<String>(
              values: _filters,
              selected: filter,
              label: (f) => _filterNames[f]!,
              count: (f) => found.where((s) => _plan(s, pf) && _is(s, f)).length,
              onSelect: (f) => setState(() { filter = f; page = 1; }),
            ),
            const SizedBox(height: 8),
            Chips<String>(
              values: planNames.keys.toList(),
              selected: pf,
              label: (p) => planNames[p]!,
              count: (p) => found.where((s) => _is(s, filter) && _plan(s, p)).length,
              onSelect: (p) => setState(() { planF = p; page = 1; }),
            ),
            // «علّم على الكل»: everyone in this filter and search, on every page
            Padding(
              padding: const EdgeInsets.fromLTRB(8, 2, 16, 0),
              child: CheckboxListTile(
                contentPadding: EdgeInsets.zero,
                controlAffinity: ListTileControlAffinity.leading,
                dense: true,
                value: allOn,
                onChanged: can.isEmpty ? null : (v) => setState(() { for (final s in can) { v == true ? pick.add(s.i('id')) : pick.remove(s.i('id')); } }),
                title: Text('علّم على الكل (${storesN(can.length)})', style: const TextStyle(fontSize: 14)),
                subtitle: Text(pages > 1 ? 'كل اللي في الفلتر ده، في كل الصفحات' : 'كل اللي في الفلتر ده', style: TextStyle(color: c.muted, fontSize: 12)),
              ),
            ),
            Expanded(
              child: list.isEmpty
                  ? ListView(physics: const AlwaysScrollableScrollPhysics(), children: const [EmptyState('مفيش متاجر مطابقة', icon: '🔍')])
                  : ListView(
                      controller: scroll,
                      physics: const AlwaysScrollableScrollPhysics(),
                      padding: const EdgeInsets.fromLTRB(16, 4, 16, 24),
                      children: [
                        for (final s in shown)
                          Padding(
                            padding: const EdgeInsets.only(bottom: 10),
                            child: _StoreCard(
                              s: s,
                              all: all,
                              onTap: () => context.push('/stores/${s.i('id')}'),
                              picked: pick.contains(s.i('id')),
                              onPick: _tick(s) ? (v) => setState(() => v ? pick.add(s.i('id')) : pick.remove(s.i('id'))) : null,
                            ),
                          ),
                        _pager(context, list.length, pages),
                      ],
                    ),
            ),
            _selBar(context, chosen),
          ]);
        },
      ),
    );
  }

  /// ‹ ١ ٢ … ٦ › and «١–١٠ من ٤٣ متجر» (the web's st-pg); a new page goes back to the top of the list
  Widget _pager(BuildContext context, int total, int pages) {
    final s = Sb.of(context);
    final from = (page - 1) * _per + 1, to = page * _per > total ? total : page * _per;
    void go(int p) {
      if (p < 1 || p > pages || p == page) return;
      setState(() => page = p);
      if (scroll.hasClients) scroll.animateTo(0, duration: const Duration(milliseconds: 250), curve: Curves.easeOut);
    }

    // the first, the last, and one each side of the current one; «…» in the gaps (0)
    final nums = <int>[];
    for (var p = 1; p <= pages; p++) {
      if (p == 1 || p == pages || (p - page).abs() <= 1) {
        nums.add(p);
      } else if (nums.isNotEmpty && nums.last != 0) {
        nums.add(0);
      }
    }
    Widget btn(Widget child, VoidCallback? on, {bool cur = false, String? tip}) {
      final b = SizedBox(
        width: 38,
        height: 38,
        child: TextButton(
          onPressed: on,
          style: TextButton.styleFrom(
            padding: EdgeInsets.zero,
            backgroundColor: cur ? s.brand : null,
            foregroundColor: cur ? Colors.white : s.ink,
            disabledForegroundColor: s.line,
            shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10), side: BorderSide(color: cur ? s.brand : s.line)),
          ),
          child: child,
        ),
      );
      return Padding(padding: const EdgeInsets.symmetric(horizontal: 2), child: tip == null ? b : Tooltip(message: tip, child: b));
    }

    return Padding(
      key: const ValueKey('stPager'),
      padding: const EdgeInsets.only(top: 4),
      child: Column(children: [
        if (pages > 1)
          Wrap(alignment: WrapAlignment.center, runSpacing: 4, children: [
            btn(const Icon(Icons.chevron_right_rounded), page > 1 ? () => go(page - 1) : null, tip: 'السابق'),
            for (final p in nums)
              p == 0
                  ? SizedBox(width: 22, height: 38, child: Center(child: Text('…', style: TextStyle(color: s.muted))))
                  : btn(Text(fmt(p), style: const TextStyle(fontWeight: FontWeight.w700)), () => go(p), cur: p == page),
            btn(const Icon(Icons.chevron_left_rounded), page < pages ? () => go(page + 1) : null, tip: 'التالي'),
          ]),
        const SizedBox(height: 6),
        Text(pages > 1 ? '${fmt(from)}–${fmt(to)} من ${storesN(total)}' : storesN(total), style: TextStyle(color: s.muted, fontSize: 12.5)),
        if (total > _pers.first)
          Row(mainAxisAlignment: MainAxisAlignment.center, children: [
            Text('عدد الصفوف', style: TextStyle(color: s.muted, fontSize: 12.5)),
            const SizedBox(width: 8),
            DropdownButton<int>(
              key: const ValueKey('stPer'),
              value: _per,
              underline: const SizedBox.shrink(),
              items: [for (final n in _pers) DropdownMenuItem(value: n, child: Text(fmt(n)))],
              onChanged: (n) => n == null ? null : _setPer(n),
            ),
          ]),
      ]),
    );
  }

  /// the bar under the list: how many are ticked, «شيل العلامات», and what to do with them: «✉️ ابعتلهم» (→ «رسالة للتجار», those with
  /// a number), «⏸️ وقّفهم» / «▶️ رجّعهم», «🗑️ احذفهم» (stores_bulk.dart)
  Widget _selBar(BuildContext context, List<Json> chosen) {
    final s = Sb.of(context);
    final k = chosen.length;
    final msg = chosen.where(_can).toList();
    final run = chosen.where((m) => m.s('status') == 'active').toList();
    Future<void> act(Future<bool> Function() go) async {
      if (!await go() || !mounted) return;
      setState(pick.clear);
      await key.currentState?.reload();
    }

    return Material(
      color: s.card,
      elevation: 8,
      child: SafeArea(
        top: false,
        child: Padding(
          padding: const EdgeInsets.fromLTRB(16, 8, 16, 10),
          child: k == 0
              ? SizedBox(width: double.infinity, child: Text('علّم على المتاجر اللي عايز تبعتلهم رسالة أو توقفهم أو تحذفهم', style: TextStyle(color: s.muted, fontSize: 13)))
              : Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  Row(children: [
                    Expanded(child: Text('معلّم على ${storesN(k)}', style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14))),
                    TextButton(onPressed: () => setState(pick.clear), child: const Text('شيل العلامات')),
                  ]),
                  Wrap(spacing: 8, runSpacing: 4, children: [
                    FilledButton(
                      onPressed: msg.isEmpty ? null : () => context.push('/merchants/phones?ids=${msg.map((m) => m.i('id')).join(',')}'),
                      child: Text(msg.isEmpty ? '✉️ ابعت رسالة' : '✉️ ابعتلهم (${fmt(msg.length)})'),
                    ),
                    OutlinedButton(
                      onPressed: () => act(() => pauseStores(context, run.isNotEmpty ? run : chosen, on: run.isNotEmpty)),
                      child: Text(run.isNotEmpty ? '⏸️ وقّفهم (${fmt(run.length)})' : '▶️ رجّعهم (${fmt(k)})'),
                    ),
                    OutlinedButton(
                      style: OutlinedButton.styleFrom(foregroundColor: s.err, side: BorderSide(color: s.err)),
                      onPressed: () => act(() => deleteStores(context, chosen)),
                      child: Text('🗑️ احذفهم (${fmt(k)})'),
                    ),
                  ]),
                ]),
        ),
      ),
    );
  }
}

// «متجري» on a store (SuperAdmin.AddShops, admin.html shopPill): rented or not, until when
Widget _shopPill(BuildContext context, Json s) {
  final c = Sb.of(context), h = s.mOrNull('shop');
  if (h == null) return Pill('🏪 مالوش متجر', color: c.muted);
  final n = h.i('products'), k = n > 0 ? ' · $n منتج' : '', u = h.s('until').isNotEmpty ? ' · لحد ${date(h.s('until'))}' : '';
  switch (h.s('state')) {
    case 'own':
      return Pill('🏪 متجر Sellybot$k', color: c.brand);
    case 'on':
      return Pill('🏪 مشترك$u$k', color: c.ok);
    case 'gift':
      return Pill('🎁 هدية الباقة$u$k', color: c.ok);
    case 'plan':
      return Pill('🏪 جوه الباقة$k', color: c.ok);
    case 'free':
      return Pill('🏪 أيام ببلاش$u$k', color: c.warn);
    case 'grace':
      return Pill('🏪 خلص · مهلة$k', color: c.err);
    case 'ended':
      return Pill('🏪 خلص$u$k', color: c.err);
  }
  return Pill('🏪 مش مشترك${h.s('status') == 'review' ? ' · مستني مراجعتك' : ''}$k', color: c.muted);
}

// the channels the store linked (SuperAdmin.AddChannels, admin.html chPills): WhatsApp (how many numbers), Messenger, Instagram,
// Telegram, the chat on its own site; none → «ولا قناة»
Widget _channels(BuildContext context, Json s) {
  final c = Sb.of(context), h = s.mOrNull('ch');
  if (h == null) return const SizedBox.shrink();
  final wa = h.i('wa');
  final l = <Widget>[
    if (wa > 0) Pill('واتساب${wa > 1 ? ' ×${fmt(wa)}' : ''}', color: const Color(0xFF1DA851)),
    if (h.b('fb')) Pill('ماسنجر', color: const Color(0xFF0866FF)),
    if (h.b('ig')) Pill('إنستجرام', color: const Color(0xFFD62976)),
    if (h.b('tg')) Pill('تيليجرام', color: const Color(0xFF229ED9)),
    if (h.b('web')) Pill('الموقع', color: c.brand),
  ];
  return Wrap(key: const Key('store-channels'), spacing: 6, runSpacing: 6, crossAxisAlignment: WrapCrossAlignment.center, children: [
    Text('القنوات:', style: TextStyle(color: c.muted, fontSize: 12.5)),
    if (l.isEmpty) Pill('ولا قناة', color: c.warn) else ...l,
  ]);
}

class _StoreCard extends StatelessWidget {
  final Json s;
  final List<Json> all;
  final VoidCallback onTap;
  /// the tick for the bar under the list; null = an admin's: the box is off
  final bool picked;
  final ValueChanged<bool>? onPick;
  const _StoreCard({required this.s, required this.all, required this.onTap, this.picked = false, this.onPick});

  @override
  Widget build(BuildContext context) {
    final c = Sb.of(context);
    final p = usePct(s);
    final parent = groupParent(s, all);
    final grp = groupPill(context, s, all);
    final box = SizedBox(
      width: 30,
      height: 38,
      child: Checkbox(
        value: onPick != null && picked,
        visualDensity: VisualDensity.compact,
        onChanged: onPick == null ? null : (v) => onPick!(v == true),
      ),
    );
    return CardBox(
      onTap: onTap,
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          onPick == null ? Tooltip(message: s.b('demo') ? 'متجر تجريبي' : 'حساب أدمن', child: box) : box,
          const SizedBox(width: 4),
          Avatar(s.s('name'), size: 38),
          const SizedBox(width: 10),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Wrap(spacing: 6, runSpacing: 4, crossAxisAlignment: WrapCrossAlignment.center, children: [
                Text(s.s('name'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15.5)),
                if (s.b('demo')) Pill('تجريبي', color: c.info) else if (s.b('isAdmin')) Pill('أدمن', color: c.brand),
                if (s.i('openTickets') > 0) Pill('🎧 ${fmt(s.i('openTickets'))}', color: c.info),
                ?grp,
              ]),
              const SizedBox(height: 2),
              // a merchant's second store shows its main store's email (the owner signs in from there), like the web
              Align(
                alignment: AlignmentDirectional.centerStart,
                child: Ltr('${s.s('slug')} · ${s.i('parentId') != 0 && parent != null ? parent.s('email') : s.s('email')}${s.s('phone').isEmpty ? '' : ' · ${_localNo(s.s('phone'))}'}',
                    style: TextStyle(color: c.muted, fontSize: 12.5)),
              ),
            ]),
          ),
          Icon(Icons.chevron_left_rounded, color: c.muted),
        ]),
        const SizedBox(height: 10),
        Wrap(spacing: 6, runSpacing: 6, children: [planPill(context, s), _shopPill(context, s), statusPill(context, s)]),
        const SizedBox(height: 8),
        _channels(context, s),
        const SizedBox(height: 10),
        Text('الاستهلاك الشهر ده', style: TextStyle(color: c.muted, fontSize: 12.5)),
        const SizedBox(height: 4),
        UsageBar(p.toDouble()),
        const SizedBox(height: 4),
        Text(s.b('unlimited') ? 'بلا حد' : '${pct(p)} من ${fmt(s.n('limitUsd'), 2)}\$', style: TextStyle(color: c.muted, fontSize: 12.5)),
        const SizedBox(height: 8),
        Row(children: [
          Expanded(child: Text('${fmt(s.i('messages'))} رسالة · ${fmt(s.n('costEgp'), 2)} ج.م', style: const TextStyle(fontSize: 13.5, fontWeight: FontWeight.w500))),
          Text('اتسجل ${date(s.s('created'))}', style: TextStyle(color: c.muted, fontSize: 12)),
        ]),
      ]),
    );
  }
}

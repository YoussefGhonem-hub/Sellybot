// «👥 زبايني» (dashboard.html's customers panel, api/customers.ashx → Crm.cs): the tab (MCrmScreen) and /m/crm?group= on top.
//   GET customers.ashx?g=&m=&q=&sort=&ch=&st=&page=&size=10   the list, 10 a page with PageNav like the web's crPager (page from 0; + groups,
//   marks, watch, returns, alert, shopify/eo/own/whatsapp). «⏰ متابعات النهارده» and the watch list: 10 a page too (PagedRows).
//   POST ?action=checked {id}   «✓ اتأكدت» on a new order from someone who returns
//   POST ?action=alert {enabled}   «⚠️ نبّهني لما زبون بيرجّع يطلب تاني»
//   POST ?action=sync   «🔄 اسحب أوردرات Shopify» (when Shopify is linked)
//   add / import / export: crm_tools.dart. A row opens /m/crm/<phone>; «📣 ابعتلهم عرض» opens /m/offers/new?group=<g>.
// While Shopify's first pull runs (pulling), the list loads again every 6 s, like the web (at most 60 times).
// In tabs like the web's #customers/<tab> (the user, 2026-12-28: «اعمل تقسيم للصفحه دي تابس»): «زباينك» (list) · «ضيف زباين» (add) ·
// «المرتجعات» (back, with the returns alert only) · «معلومات» (guide, open by itself the first visit); the new orders from people who
// return stay on top of every tab.
import 'dart:async';

import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../../core/me.dart';
import '../../ui/kit.dart';
import '../../ui/shell.dart' show TabBack;
import '../channels/chat_kit.dart' show PfPage, pfGo;
import 'common.dart';
import 'offers_common.dart';
import 'crm_tools.dart';
import 'paged_rows.dart';
import '../../features/wa/widgets.dart' show PageNav;

const _size = 10;   // «زبايني»: a page of customers, like the web's CR_SIZE (Crm.PageSize)

class CrmScreen extends StatefulWidget {
  final String group;
  final bool tab;
  final String pane;   // the tab to open (/m/crm?tab=): list, add, back, guide
  const CrmScreen({super.key, this.group = '', this.tab = false, this.pane = ''});
  @override
  State<CrmScreen> createState() => _CrmScreenState();
}

class _CrmScreenState extends State<CrmScreen> with WidgetsBindingObserver {
  Json? cr;
  List<Json> rows = [];
  int page = 0, seq = 0, polls = 0, searchGen = 0;
  late String g = widget.group, m = '', q = '', sort = 'recent', ch = '', st = '';   // st: a stage, or "task" (CrmPlus.cs)
  /// the ticked customers (the web's crSel): numbers, and `fb:<id>` for Messenger; kept across pages until sent or cleared
  final sel = <String>{};
  Object? error;
  bool guideFirst = false, prefsDone = false, alertBusy = false, away = false;
  Timer? pollT, qT;
  final searchFocus = FocusNode();
  final searchKey = GlobalKey(), listKey = GlobalKey();
  late final search = TextEditingController();

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    _guide();
    _load();
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    pollT?.cancel();
    qT?.cancel();
    searchFocus.dispose();
    search.dispose();
    super.dispose();
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    away = state != AppLifecycleState.resumed;
    if (!away && cr != null && cr!.b('pulling')) _load(to: page);
  }

  // the first visit opens on «معلومات», like the web (sb-cr-guide); the tabs wait for it, so the first tab is the right one
  Future<void> _guide() async {
    try {
      final p = await SharedPreferences.getInstance();
      guideFirst = !p.containsKey('sb-cr-guide');
      await p.setString('sb-cr-guide', '1');
    } catch (_) {}
    if (mounted) setState(() => prefsDone = true);
  }

  Map<String, String> _qs([Map<String, String> extra = const {}]) => {
        if (g.isNotEmpty) 'g': g,
        if (m.isNotEmpty) 'm': m,
        if (q.isNotEmpty) 'q': q,
        if (sort != 'recent') 'sort': sort,
        if (ch.isNotEmpty) 'ch': ch,
        if (st.isNotEmpty) 'st': st,
        ...extra,
      };

  /// one page of 10 (from 0, like the server); no page = the first one again, after a new search, filter or sort. A reload after an
  /// edit asks for the page on screen (to: page); a page that went away (fewer customers now) moves back to the last one.
  Future<void> _load({int? to}) async {
    final my = ++seq, want = to ?? 0, turn = to != null && to != page;
    try {
      final r = asJson(await Api.I.get('customers.ashx', q: _qs({'page': '$want', 'size': '$_size'})));
      if (my != seq || !mounted) return;   // a newer search is on its way
      if (r.ls('rows').isEmpty && want > 0 && r.i('total') > 0) return await _load(to: (r.i('total') - 1) ~/ _size);
      setState(() {
        cr = r;
        error = null;
        page = want;
        rows = r.ls('rows');
        if (g != r.s('group')) g = r.s('group');
      });
      if (turn) {
        // another page: back to the top of the list (the search bar) when it is above the screen
        WidgetsBinding.instance.addPostFrameCallback((_) {
          final c = listKey.currentContext;
          if (c != null && c.mounted) Scrollable.ensureVisible(c, duration: const Duration(milliseconds: 250), alignmentPolicy: ScrollPositionAlignmentPolicy.keepVisibleAtStart);
        });
      }
      _poll();
    } catch (e) {
      if (my != seq || !mounted) return;
      if (cr == null) {
        setState(() => error = e);
      } else {
        toast(context, errText(e), error: true);
      }
    }
  }

  // Shopify's first pull: its orders come in while the page is open
  void _poll() {
    pollT?.cancel();
    final c = cr;
    if (c == null) return;
    if (!c.b('pulling')) {
      polls = 0;
      return;
    }
    if (polls >= 60) return;
    polls++;
    pollT = Timer(const Duration(seconds: 6), () {
      if (mounted && !away) _load(to: page);
    });
  }

  void _setGroup(String to) {
    setState(() => g = g == to ? '' : to);
    _load();
  }

  void _clear() {
    qT?.cancel();
    search.clear();
    setState(() {
      g = '';
      m = '';
      q = '';
      st = '';
    });
    _load();
  }

  /// «حدد الكل»: everyone the filters show, every page
  Future<void> _selectAll() async {
    try {
      final r = asJson(await Api.I.get('customers.ashx', q: _qs({'keys': '1'})));
      if (!mounted) return;
      final k = r.ss('keys');
      setState(() => sel.addAll(k));
      toast(context, 'اتحدد ${custN(k.length)} ✓');
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  /// «📣 ابعتلهم رسالة»: «ابعت عرض» with the ticked ones, each on their own channel (WhatsApp, or Messenger in its 24 hours)
  Future<void> _sendSel() async {
    if (sel.isEmpty) return;
    bcSelSent = false;
    await context.push('/m/offers/new', extra: sel.toList());
    if (bcSelSent && mounted) setState(sel.clear);
  }

  Future<void> _open(String phone) async {
    await context.push('/m/crm/$phone');
    if (mounted) _load(to: page);
  }

  Future<void> _add() async {
    final p = await addCustomer(context);
    if (p == null || !mounted) return;
    _load();
    _open(p);
  }

  Future<void> _import() async {
    if (await importOrders(context) && mounted) _load();
  }

  Future<void> _sync() async {
    try {
      await Api.I.post('customers.ashx', {}, q: {'action': 'sync'});
      if (!mounted) return;
      toast(context, '🔄 بنسحب أوردراتك من Shopify، هيظهروا هنا لوحدهم.');
      polls = 0;
      _load();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  Future<void> _menu() async {
    final c = cr ?? const <String, dynamic>{};
    final acts = <(String, Future<void> Function())>[
      ('➕ ضيف زبون', _add),
      ('⬆️ ارفع أوردرات قديمة', _import),
      if (c.i('all') > 0) ('📥 نزّل Excel', () => exportCustomers(context, _qs())),
      if (c.b('shopify')) ('🔄 اسحب أوردرات Shopify', _sync),
      if (Me.I.can('broadcast')) ('📣 ابعت عرض', () async => context.push('/m/offers')),
    ];
    final a = await pickFrom<(String, Future<void> Function())>(context, title: '👥 زبايني', items: acts, label: (x) => x.$1);
    if (a != null && mounted) await a.$2();
  }

  Future<void> _checked(int id) async {
    try {
      await Api.I.post('customers.ashx', {'id': id}, q: {'action': 'checked'});
      if (!mounted) return;
      toast(context, 'تمام ✓');
      _load(to: page);
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  Future<void> _alert(bool want) async {
    setState(() => alertBusy = true);
    try {
      await Api.I.post('customers.ashx', {'enabled': want}, q: {'action': 'alert'});
      if (!mounted) return;
      setState(() => cr!['alert'] = {...cr!.m('alert'), 'on': want});
      toast(context, want ? 'هنبّهك قبل الشحن ✅' : 'التنبيه اتقفل');
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    } finally {
      if (mounted) setState(() => alertBusy = false);
    }
  }

  void _toSearch() {
    final c = searchKey.currentContext;
    if (c != null) Scrollable.ensureVisible(c, duration: const Duration(milliseconds: 300));
    searchFocus.requestFocus();
  }

  /// from another tab to «زباينك» on group [k] (the web's «ابدأ بيهم» / «شوف مين بيرجّع»)
  void _toGroup(BuildContext context, String k) {
    pfGo(context, 'list');
    setState(() {
      g = k;
      m = '';
      q = '';
      st = '';
    });
    search.clear();
    _load();
  }

  @override
  Widget build(BuildContext context) {
    final leading = widget.tab ? const TabBack() : null;
    if (!Me.I.can('crm')) return PlanLocked(title: '👥 زبايني', what: 'زبايني', leading: leading);
    final actions = [
      IconButton(tooltip: 'ضيف زبون', onPressed: _add, icon: const Icon(Icons.person_add_alt_1_rounded)),
      IconButton(tooltip: 'المزيد', onPressed: _menu, icon: const Icon(Icons.more_horiz_rounded)),
    ];
    final c = cr;
    if (c == null || !prefsDone) {
      return SbPage(
        leading: leading,
        title: '👥 زبايني',
        actions: actions,
        body: error == null
            ? const Center(child: CircularProgressIndicator())
            : ErrorState(
                message: errText(error!),
                onRetry: () {
                  setState(() => error = null);
                  _load();
                }),
      );
    }
    final canG = c.b('canGroups') && Me.I.can('crmgroups'), canR = c.b('canReturns') && Me.I.can('returns');
    return PfPage(
      leading: leading,
      title: '👥 زبايني',
      actions: actions,
      fab: sel.isEmpty || !Me.I.can('broadcast') ? null : FloatingActionButton.extended(onPressed: _sendSel, icon: const Text('📣', style: TextStyle(fontSize: 18)), label: Text('ابعت لـ ${custN(sel.length)}')),
      // a link's tab (?tab=), the list for a group, «معلومات» the first visit
      tab: widget.pane.isNotEmpty ? widget.pane : widget.group.isNotEmpty ? 'list' : guideFirst ? 'guide' : null,
      onRefresh: () => _load(to: page),
      tabs: [
        ('list', 'زباينك', (context) => _listTab(context, c, canG, canR)),
        ('add', 'ضيف زباين', (context) => _addTab(context, c, canG, canR)),
        if (canR) ('back', 'المرتجعات', (context) => _backTab(context, c)),
        ('guide', 'معلومات', (context) => _guideTab(context, c, canG, canR)),
      ],
    );
  }

  /// on top of every tab: the new orders from people who return (the web keeps them above its tabs)
  List<Widget> _top(BuildContext context, Json c, bool canR) => [if (canR && c.ls('watch').isNotEmpty) _watch(context, c.ls('watch'))];

  /// «زباينك»: today's follow-ups, the groups, the stages, the search and the customers (10 a page)
  List<Widget> _listTab(BuildContext context, Json c, bool canG, bool canR) {
    final s = Sb.of(context);
    final all = c.i('all');
    return [
      Text.rich(
        TextSpan(children: [
          const TextSpan(text: 'كل زبون في ملف واحد: أوردراته وكلامه'),
          if (canG) const TextSpan(text: '، ومين تبيعله تاني'),
          if (canR) const TextSpan(text: '، ومين تاخد بالك منه قبل ما تشحن'),
          const TextSpan(text: '.'),
        ]),
        style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.5),
      ),
      ..._top(context, c, canR),
      if (c.ls('today').isNotEmpty) _today(context, c.ls('today')),
      if (all > 0) _groups(context, c, canG, canR),
      if (crGroups.containsKey(crGroupKey(g))) _do(context, c),
      if (all > 0) _stages(context, c),
      // the search, the customers and the pages: one block, so a new page can bring its top into view
      Builder(builder: (context) {
        final parts = [
          if (all > 0) _bar(context, c, canR),
          ..._rows(context, c),
          if (rows.isNotEmpty && c.i('pages') > 1)
            PageNav(page: page + 1, pages: c.i('pages'), total: c.i('total'), per: _size, say: custN, onGo: (p) => _load(to: p - 1)),
        ];
        return Column(key: listKey, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          for (var i = 0; i < parts.length; i++) ...[if (i > 0) const SizedBox(height: 12), parts[i]],
        ]);
      }),
    ];
  }

  /// «ضيف زباين»: one by hand, a file of old orders, and Shopify's old customers
  List<Widget> _addTab(BuildContext context, Json c, bool canG, bool canR) {
    final s = Sb.of(context);
    return [
      ..._top(context, c, canR),
      CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          const _Head('➕ ضيف زبون', 'زبون كلّمك تليفون أو اشترى منك في المحل؟ ضيفه هنا ويبقاله ملف برقمه.'),
          Align(alignment: AlignmentDirectional.centerStart, child: FilledButton(onPressed: _add, child: const Text('➕ ضيف زبون'))),
        ]),
      ),
      CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          const _Head('⬆️ ارفع أوردراتك القديمة', 'ملف Excel أو CSV نزّلته من متجرك أو من شركة الشحن. بيه «زبايني» تعرف تاريخ كل زبون من أول يوم، ومين بيرجّع.'),
          Text('لازم يكون فيه رقم الموبايل والتاريخ، والباقي لو عندك (الاسم، رقم الطلب، الإجمالي، الحالة، المنتج، المدينة). ولو رفعت نفس الملف تاني مش هيتكرر.',
              style: TextStyle(color: s.muted, fontSize: 13, height: 1.6)),
          const SizedBox(height: 10),
          Align(alignment: AlignmentDirectional.centerStart, child: FilledButton(onPressed: _import, child: const Text('⬆️ ارفع الملف'))),
        ]),
      ),
      _OldOrders(c: c, canG: canG, canR: canR, onUp: _import),
    ];
  }

  /// «المرتجعات»: the alert before shipping, how much came back the last 60 days, and who returns
  List<Widget> _backTab(BuildContext context, Json c) {
    final rt = c.m('returns');
    final back = rt.i('returned'), all = back + rt.i('delivered'), n = c.m('groups').m('back').i('n');
    return [
      ..._top(context, c, true),
      _alertCard(context, c),
      CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          const _Head('↩️ المرتجع عندك', ''),
          Text(all > 0 ? 'آخر 60 يوم رجع ${fmt(back)} من ${fmt(all)} أوردر وصلوا لنهايتهم (${fmt((back * 100 / all).round())}%).' : 'لسه مفيش أوردرات حالتها معروفة آخر 60 يوم. أول ما أوردراتك تتسلم أو ترجع، هتلاقي الأرقام هنا.',
              style: const TextStyle(fontSize: 14.5, height: 1.6)),
          const SizedBox(height: 10),
          Row(children: [
            Expanded(child: Text(n > 0 ? 'بيرجّعوا أوردرات: ${custN(n)}' : 'مفيش زبون بيرجّع دلوقتي.', style: const TextStyle(fontWeight: FontWeight.w600))),
            OutlinedButton(onPressed: n > 0 ? () => _toGroup(context, 'back') : null, child: const Text('شوف مين بيرجّع')),
          ]),
          const SizedBox(height: 12),
          const _How('مين «بيرجّع»؟', 'اللي رجّع نص أوردراته اللي اتشحنت أو أكتر، أو رجّع مرتين وأكتر وده تلتها على الأقل، أو اللي علّمت عليه «ماتشحنلوش».'),
          const _How('دول مش بيتبعتلهم عروض', 'من المجموعات، عشان رسالتك ماتروحش لحد هيرجّع الأوردر.'),
          const _How('لما أوردر يرجع:', 'لو حالته ماتغيّرتش لوحدها، غيّرها من ملف الزبون لـ «رجع».'),
          const _How('مش عايز تشحنله تاني؟', 'افتح ملفه وعلّم عليه «ماتشحنلوش».'),
        ]),
      ),
    ];
  }

  /// «معلومات»: how to get the most out of the page, with the store's own numbers, and where the data comes from
  List<Widget> _guideTab(BuildContext context, Json c, bool canG, bool canR) => [
        ..._top(context, c, canR),
        _Guide(c: c, canG: canG, canR: canR, onGroup: (k) => _toGroup(context, k), onSearch: () {
          pfGo(context, 'list');
          Future.delayed(const Duration(milliseconds: 350), () {
            if (mounted) _toSearch();
          });
        }, onSpent: () {
          pfGo(context, 'list');
          setState(() => sort = 'spent');
          _load();
        }, onUp: _import),
        const CardBox(
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            _Head('💡 البيانات دي بتيجي منين؟', ''),
            _How('الأوردرات:', 'من Shopify (آخر 60 يوم، وبعدها كل جديد) ومن EasyOrders (من يوم الربط)، ومن أي ملف ترفعه أو أوردر تسجّله بإيدك.'),
            _How('اتسلم ولا رجع:', 'زي ما متجرك أو شركة الشحن بتبلّغ. ولو مابلّغوش، غيّر الحالة إنت من ملف الزبون، وهتفضل زي ما كتبتها.'),
            _How('باقي الملف:', 'كلامه على الواتساب (آخر 60 يوم)، والسلات اللي سابها، و«بلّغني لما يرجع»، والعروض اللي بعتهاله.'),
            _How('المسنجر:', 'أول ما تربط صفحتك، كل اللي كلّموها قبل كده بيظهروا هنا بعلامة 📘، وكل جديد بيكلّمها. وتقدر تبعتلهم عرض لو كتبولك في آخر 24 ساعة (شرط فيسبوك).'),
            _How('اللي كلّمك على الإنستجرام أو تيليجرام أو شات موقعك', 'بيظهر هنا لما يسيب رقمه.'),
            _How('زباينك ليك إنت بس:', 'محدش من التجار التانيين بيشوفهم، وتقدر تمسح بيانات أي زبون من ملفه.'),
          ]),
        ),
      ];

  // ---- «⏰ متابعات النهارده»: what's due by tonight, and the late ones ----
  Widget _today(BuildContext context, List<Json> l) {
    final s = Sb.of(context);
    return CardBox(
      color: s.warn.withValues(alpha: .08),
      border: s.warn.withValues(alpha: .5),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text('⏰ متابعات النهارده (${fmt(l.length)})', style: const TextStyle(fontWeight: FontWeight.w700)),
        // 10 a page, like the web; a follow-up done keeps the page
        PagedRows<Json>(
          key: const ValueKey('today'),
          items: l,
          say: (n) => '${fmt(n)} متابعة',
          row: (context, t) => Row(children: [
            IconButton(
              tooltip: 'خلصت',
              icon: Icon(Icons.check_circle_outline_rounded, color: s.ok),
              onPressed: () async {
                try {
                  await Api.I.post('customers.ashx', {'id': t.i('id'), 'done': true}, q: {'action': 'task-done'});
                  if (!context.mounted) return;
                  toast(context, 'برافو ✓');
                  _load(to: page);
                } catch (e) {
                  if (context.mounted) toast(context, errText(e), error: true);
                }
              },
            ),
            Expanded(
              child: InkWell(
                onTap: () async {
                  await context.push('/m/customer?phone=${Uri.encodeQueryComponent(t.s('key'))}');
                  if (mounted) _load(to: page);
                },
                child: Padding(
                  padding: const EdgeInsets.symmetric(vertical: 6),
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Text('${t.s('name')} · ${t.s('text')}', maxLines: 2, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w600)),
                    Text('${t.b('late') ? '⏰ فات ميعادها: ' : '⏰ '}${crTime(t.s('due'))}${t.s('staffName').isNotEmpty ? ' · 👤 ${t.s('staffName')}' : ''}',
                        style: TextStyle(fontSize: 12.5, color: t.b('late') ? s.err : s.muted)),
                  ]),
                ),
              ),
            ),
          ]),
        ),
      ]),
    );
  }

  // ---- «المراحل»: a chip per stage (a filter) and «⏰ عليهم متابعة» ----
  Widget _stages(BuildContext context, Json c) {
    final n = c.m('stages');
    Widget chip(String k, String label, Color col) => Padding(
          padding: const EdgeInsetsDirectional.only(end: 6),
          child: ChoiceChip(
            showCheckmark: false,
            selected: st == k,
            selectedColor: col.withValues(alpha: .18),
            side: BorderSide(color: st == k ? col : Sb.of(context).line),
            avatar: CircleAvatar(radius: 5, backgroundColor: col),
            label: Text(label),
            onSelected: (_) {
              setState(() => st = st == k ? '' : k);
              _load();
            },
          ),
        );
    return SizedBox(
      height: 42,
      child: ListView(scrollDirection: Axis.horizontal, children: [
        for (final k in crStages.keys) chip(k, '${crStages[k]} ${fmt(n.i(k))}', crStageColors[k]!),
        chip('task', '⏰ عليهم متابعة ${fmt(c.i('withTasks'))}', const Color(0xFFE8A33A)),
      ]),
    );
  }

  // ---- new orders from people who return (or «ماتشحنلوش») ----
  Widget _watch(BuildContext context, List<Json> w) {
    final s = Sb.of(context);
    final n = w.length;
    final title = '⚠️ ${plural(n, 'أوردر جديد', 'أوردرين جداد', 'أوردرات جديدة', 'أوردر جديد')}${n == 1 ? ' محتاج' : ' محتاجين'} تبص ${n == 1 ? 'عليه' : 'عليهم'} قبل الشحن';
    return CardBox(
      color: s.err.withValues(alpha: .07),
      border: s.err.withValues(alpha: .4),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text(title, style: TextStyle(fontWeight: FontWeight.w700, color: s.err, fontSize: 15)),
        Text('كلّمهم وأكّد قبل ما تشحن، أو اطلب مصاريف الشحن مقدم.', style: TextStyle(color: s.muted, fontSize: 13)),
        // 10 a page, like the web; a new order on top goes back to page 1, «✓ اتأكدت» keeps the page
        PagedRows<Json>(
          key: const ValueKey('watch'),
          items: w,
          idOf: (o) => o.i('id'),
          say: (n) => '${fmt(n)} أوردر',
          row: (context, o) => Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Divider(color: s.line, height: 20),
          Text.rich(TextSpan(children: [
            TextSpan(text: o.s('name').isNotEmpty ? o.s('name') : localPhone(o.s('phone')), style: const TextStyle(fontWeight: FontWeight.w700)),
            const TextSpan(text: ' · '),
            WidgetSpan(alignment: PlaceholderAlignment.baseline, baseline: TextBaseline.alphabetic, child: Ltr(o.s('order'))),
            if (o.s('total').isNotEmpty) TextSpan(text: ' · ${crAr(o.s('total'))}'),
          ])),
          const SizedBox(height: 2),
          Text.rich(
            TextSpan(children: [
              TextSpan(text: crAr(o.s('risk')), style: TextStyle(color: s.err, fontWeight: FontWeight.w600)),
              TextSpan(text: ' · ${crWhen(o.s('at'))}${o.s('items').isNotEmpty ? ' · ${o.s('items')}' : ''}${o.s('told').isNotEmpty ? ' · ${o.s('told')}' : ''}'),
            ]),
            style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5),
          ),
          const SizedBox(height: 8),
          Wrap(spacing: 8, runSpacing: 8, children: [
            FilledButton(onPressed: () => openWhatsApp(context, o.s('phone')), child: const Text('💬 كلّمه')),
            OutlinedButton(onPressed: () => _open(o.s('phone')), child: const Text('👤 ملفه')),
            BusyButton('✓ اتأكدت', ghost: true, onPressed: () => _checked(o.i('id'))),
          ]),
          ]),
        ),
      ]),
    );
  }

  // ---- the groups: each is a filter, and (but the last) an offer one tap away ----
  Widget _groups(BuildContext context, Json c, bool canG, bool canR) {
    final keys = [if (canG) ...['fresh', 'vip', 'lost', 'cart', 'look', 'ask', 'wait'], if (canR) 'back'];
    if (keys.isEmpty) return const SizedBox.shrink();
    final gs = c.m('groups');
    final tiles = [
      ('', const CrGroup('👥', 'كل زباينك', Color(0xFFE8774A), 'من كل القنوات', ''), c.i('all')),
      for (final k in keys) (k, crGroups[k]!, gs.m(k).i('n')),
    ];
    return SizedBox(
      height: 92,
      child: ListView.separated(
        scrollDirection: Axis.horizontal,
        itemCount: tiles.length,
        separatorBuilder: (_, _) => const SizedBox(width: 8),
        itemBuilder: (context, i) {
          final t = tiles[i];
          return _GroupTile(
            group: t.$2,
            n: t.$3,
            on: g == t.$1 || (t.$1 == 'look' && g.startsWith('look:')),
            onTap: () {
              if (t.$1.isNotEmpty) {
                _setGroup(t.$1);
              } else if (g.isNotEmpty) {
                _setGroup(g);   // «كل زباينك»: no group
              }
            },
          );
        },
      ),
    );
  }

  Widget _do(BuildContext context, Json c) {
    final s = Sb.of(context);
    // «👀 اتفرجوا ومشتروش»: the group, or one section of it ("look:<section>")
    final gk = crGroupKey(g), lkCat = g.startsWith('look:') ? g.substring(5) : null;
    final gr = crGroups[gk]!;
    final lkCats = c.m('groups').m('look').ls('cats');
    final x = lkCat != null ? lkCats.firstWhere((k) => k.s('name') == lkCat, orElse: () => <String, dynamic>{}) : c.m('groups').m(g);
    final n = x.i('n'), send = x.i('send');
    final rt = c.m('returns');
    final done = rt.i('returned') + rt.i('delivered');
    final line = g == 'back'
        ? (done > 0 ? 'آخر 60 يوم: رجع ${fmt(rt.i('returned'))} من ${fmt(done)} أوردر وصلوا لنهايتهم (${fmt((rt.i('returned') * 100 / done).round())}%).' : 'لسه مفيش أوردرات حالتها معروفة آخر 60 يوم.')
        : n == 0
            ? 'مفيش حد هنا دلوقتي.'
            : send == n
                ? 'العرض يوصل للـ ${fmt(n)} كلهم.'
                : send > 0
                    ? 'العرض يوصل لـ ${custN(send)}. الباقي بعتوا «وقف» أو بيرجّعوا أوردرات.'
                    : 'مفيش حد نقدر نبعتله: بعتوا «وقف» أو بيرجّعوا أوردرات.';
    return CardBox(
      color: gr.c.withValues(alpha: .07),
      border: gr.c.withValues(alpha: .45),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text('${gr.i} ${gr.n}${lkCat != null ? ': $lkCat' : ''}', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 15.5, color: gr.c)),
        const SizedBox(height: 2),
        Text(gr.d, style: const TextStyle(height: 1.5)),
        const SizedBox(height: 4),
        Text(line, style: TextStyle(color: s.muted, fontSize: 13, height: 1.5)),
        if (gk == 'look' && lkCats.isNotEmpty) ...[
          const SizedBox(height: 8),
          Wrap(spacing: 6, runSpacing: 6, children: [
            ChoiceChip(label: Text('كل الأقسام · ${fmt(c.m('groups').m('look').i('n'))}'), selected: lkCat == null, onSelected: (_) { setState(() => g = 'look'); _load(); }),
            for (final k in lkCats)
              ChoiceChip(label: Text('${k.s('name')} · ${fmt(k.i('n'))}'), selected: lkCat == k.s('name'), onSelected: (_) { setState(() => g = 'look:${k.s('name')}'); _load(); }),
          ]),
        ],
        if ((g != 'back' && Me.I.can('broadcast')) || n > 0) const SizedBox(height: 10),
        Wrap(spacing: 8, runSpacing: 8, children: [
          if (g != 'back' && Me.I.can('broadcast')) FilledButton(onPressed: send > 0 ? () => context.push('/m/offers/new?group=${Uri.encodeQueryComponent(g)}') : null, child: const Text('📣 ابعتلهم عرض')),
          if (n > 0) OutlinedButton(onPressed: () => exportCustomers(context, _qs()), child: const Text('📥 نزّلهم Excel')),
        ]),
      ]),
    );
  }

  // ---- search, mark, sort ----
  Widget _bar(BuildContext context, Json c, bool canR) {
    final s = Sb.of(context);
    final marks = c.m('marks');
    final anyMark = crMarks.keys.any((k) => marks.i(k) > 0);
    final sorts = crSorts.keys.where((k) => k != 'returns' || canR).toList();
    return Column(key: searchKey, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      TextField(
        controller: search,
        focusNode: searchFocus,
        textInputAction: TextInputAction.search,
        decoration: InputDecoration(
          hintText: 'اسم أو رقم موبايل أو رقم أوردر',
          prefixIcon: const Icon(Icons.search_rounded),
          suffixIcon: search.text.isEmpty
              ? null
              : IconButton(
                  tooltip: 'امسح',
                  icon: const Icon(Icons.close_rounded),
                  onPressed: () {
                    search.clear();
                    qT?.cancel();
                    setState(() => q = '');
                    _load();
                  }),
        ),
        onChanged: (v) {
          setState(() {});
          qT?.cancel();
          qT = Timer(const Duration(milliseconds: 300), () {
            if (v.trim() == q) return;
            setState(() => q = v.trim());
            _load();
          });
        },
      ),
      const SizedBox(height: 8),
      Row(children: [
        if (anyMark || m.isNotEmpty) ...[
          Expanded(
            child: _Pick(
              label: m.isEmpty ? 'كل العلامات' : crMarks[m]!,
              onTap: () async {
                final v = await pickFrom<String>(context,
                    title: 'العلامة', items: ['', ...crMarks.keys], selected: m, label: (k) => k.isEmpty ? 'كل العلامات' : '${crMarks[k]} (${fmt(marks.i(k))})');
                if (v == null || v == m) return;
                setState(() => m = v);
                _load();
              },
            ),
          ),
          const SizedBox(width: 8),
        ],
        Expanded(
          child: _Pick(
            label: '↕️ ${crSorts[sort]}',
            onTap: () async {
              final v = await pickFrom<String>(context, title: 'الترتيب', items: sorts, selected: sort, label: (k) => crSorts[k]!);
              if (v == null || v == sort) return;
              setState(() => sort = v);
              _load();
            },
          ),
        ),
      ]),
      // the channel: everyone, the ones with a number, the Messenger ones (MetaPull.cs pulls them from the Page)
      if (c.i('fbAll') > 0 || ch.isNotEmpty) ...[
        const SizedBox(height: 8),
        _Pick(
          label: ch == 'fb' ? '📘 زباين الماسنجر (${fmt(c.i('fbAll'))})' : ch == 'wa' ? 'اللي ليهم رقم' : 'كل الزباين',
          onTap: () async {
            final v = await pickFrom<String>(context, title: 'القناة', items: ['', 'wa', 'fb'], selected: ch,
                label: (k) => k == 'fb' ? '📘 زباين الماسنجر (${fmt(c.i('fbAll'))})' : k == 'wa' ? 'اللي ليهم رقم' : 'كل الزباين');
            if (v == null || v == ch) return;
            setState(() => ch = v);
            _load();
          },
        ),
      ],
      Builder(builder: (context) {
        final f = g.isNotEmpty || m.isNotEmpty || q.isNotEmpty || ch.isNotEmpty;
        final t = (f ? (c.i('total') > 0 ? custN(c.i('total')) : '') : custN(c.i('total'))) + (c.b('pulling') ? ' · 🔄 بنسحب أوردراتك من Shopify…' : '');
        return t.isEmpty ? const SizedBox.shrink() : Padding(padding: const EdgeInsets.only(top: 10), child: Text(t, style: TextStyle(color: s.muted, fontSize: 13)));
      }),
    ]);
  }

  // ---- the customers ----
  List<Widget> _rows(BuildContext context, Json c) {
    final out = <Widget>[];
    String warn = '';
    if (c.b('shopify') && !c.b('shopifyScope')) {
      warn = '⚠️ تطبيق Shopify ناقصه صلاحية read_orders، فمش هنقدر نجيب أوردراتك. ضيفها في Scopes واعمل Release ووافق عليها، وبعدين اربط تاني من «علّم مساعدك».';
    } else if (c.i('noPhone') >= 5 && c.i('noPhone') * 2 > c.i('orders')) {
      warn = 'ℹ️ ${fmt(c.i('noPhone'))} أوردر من غير رقم موبايل. لو ده في كل أوردرات Shopify، غالبًا باقتك على Shopify مخبّية أرقام الزباين عن التطبيقات. تقدر ترفع أوردراتك من ملف بدل كده.';
    }
    if (warn.isNotEmpty) out.add(Note(warn, color: Sb.of(context).warn));
    if (c.i('all') == 0) {
      if (c.b('pulling')) {
        out.add(const _Empty(icon: '🔄', title: 'بنسحب أوردراتك من Shopify', text: 'أول مرة بتاخد دقيقة أو اتنين. زباينك هيظهروا هنا لوحدهم.'));
      } else {
        final linked = c.b('shopify') || c.b('eo') || c.b('wc') || c.b('zid') || c.b('own') || !Me.I.can('shopify');
        out.add(_Empty(
          icon: '👥',
          title: 'زباينك هيظهروا هنا لوحدهم',
          text: 'أول ما زبون يكلّمك على الواتساب أو يعمل أوردر، هتلاقيله ملف هنا. ابدأ بأي واحدة من دول:',
          actions: [
            if (!linked) FilledButton(onPressed: () => context.push('/m/data'), child: const Text('🛍️ اربط متجرك')),
            if (!c.b('whatsapp')) OutlinedButton(onPressed: () => context.push('/m/wa'), child: const Text('💬 اربط الواتساب')),
            OutlinedButton(onPressed: _import, child: const Text('⬆️ ارفع أوردرات قديمة')),
            OutlinedButton(onPressed: _add, child: const Text('➕ ضيف زبون')),
          ],
        ));
      }
    } else if (rows.isEmpty) {
      out.add(_Empty(
        icon: '🔍',
        title: q.isNotEmpty ? 'مفيش زبون بالبحث ده' : 'مفيش حد هنا دلوقتي',
        text: q.isNotEmpty ? 'جرّب جزء من الاسم، أو آخر كام رقم من الموبايل.' : 'أول ما حد يبقى مناسب للمجموعة دي هيظهر لوحده.',
        actions: [OutlinedButton(onPressed: _clear, child: const Text('اعرض كل زباينك'))],
      ));
    } else {
      // «تحديد الكل»: this page, or everyone the filters show
      if (Me.I.can('broadcast')) {
        final open = rows.where((r) => !r.b('stopped')).map((r) => r.s('phone')).toList();
        final all = open.isNotEmpty && open.every(sel.contains);
        out.add(Wrap(crossAxisAlignment: WrapCrossAlignment.center, spacing: 4, children: [
          Checkbox(value: all, onChanged: open.isEmpty ? null : (v) => setState(() => v == true ? sel.addAll(open) : sel.removeAll(open))),
          Text('حدد اللي ظاهرين', style: TextStyle(color: Sb.of(context).muted)),
          if (c.i('total') > rows.length) TextButton(onPressed: _selectAll, child: Text('حدد الكل (${custN(c.i('total'))})')),
          if (sel.isNotEmpty) TextButton(onPressed: () => setState(sel.clear), child: Text('إلغاء التحديد (${fmt(sel.length)})')),
        ]));
      }
      for (final r in rows) {
        final k = r.s('phone');
        out.add(_Row(r: r, group: g, onTap: () => _open(k), picked: Me.I.can('broadcast') ? sel.contains(k) : null,
            onPick: (v) => setState(() => v ? sel.add(k) : sel.remove(k))));
      }
    }
    return out;
  }

  // ---- the returns alert ----
  Widget _alertCard(BuildContext context, Json c) {
    final a = c.m('alert');
    final team = a.ss('team');
    final on = a.b('on');
    final w = <String>[];
    // «متجري» feeds the alert too (Crm.FromShop): the web shows this line even then
    if (on && !c.b('shopify') && !c.b('eo') && !c.b('wc') && !c.b('zid') && !c.b('own')) w.add('ℹ️ التنبيه محتاج متجرك مربوط («متجري» أو Shopify ربط كامل أو EasyOrders أو WooCommerce)، عشان نعرف بالأوردر أول ما يتعمل.');
    if (on && a.s('cant').isNotEmpty) {
      w.add('ℹ️ ${a.s('cant')}، فالتنبيه هيظهر هنا بس ومش هيتبعت على الواتساب.');
    } else if (on && team.isEmpty && a.s('owner').isEmpty) {
      w.add('ℹ️ اكتب رقمك في صفحة «واتساب» ← «تقارير وتنبيهات» عشان التنبيه يوصلك.');
    }
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        SwitchRow(
          title: '⚠️ نبّهني لما زبون بيرجّع يطلب تاني',
          sub: 'أول ما زبون رجّع قبل كده (أو علّمت عليه «ماتشحنلوش») يعمل أوردر جديد، يوصل تنبيه على الواتساب ${team.isNotEmpty ? 'لفريقك بالدور (${team.join('، ')})' : 'على رقمك'} قبل ما تشحن، ويبان هنا فوق وجنب الأوردر في تأكيد الطلبات.',
          value: on,
          onChanged: alertBusy ? null : _alert,
        ),
        if (w.isNotEmpty) ...[const SizedBox(height: 6), warnLines(context, w)],
      ]),
    );
  }
}

class _GroupTile extends StatelessWidget {
  final CrGroup group;
  final int n;
  final bool on;
  final VoidCallback onTap;
  const _GroupTile({required this.group, required this.n, required this.on, required this.onTap});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final c = group.c;
    return Semantics(
      button: true,
      selected: on,
      child: Opacity(
        opacity: n == 0 && !on ? .6 : 1,
        child: Material(
          color: on ? c.withValues(alpha: .14) : s.card,
          shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14), side: BorderSide(color: on ? c : s.line, width: on ? 1.5 : 1)),
          clipBehavior: Clip.antiAlias,
          child: InkWell(
            onTap: onTap,
            child: SizedBox(
              width: 148,
              child: Padding(
                padding: const EdgeInsets.all(10),
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Row(children: [
                    Text(group.i, style: const TextStyle(fontSize: 18)),
                    const Spacer(),
                    Text(fmt(n), style: TextStyle(fontWeight: FontWeight.w800, fontSize: 17, color: c)),
                  ]),
                  const SizedBox(height: 4),
                  Text(group.n, maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 13.5)),
                  Text(crAr(group.h), maxLines: 1, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 11.5)),
                ]),
              ),
            ),
          ),
        ),
      ),
    );
  }
}

class _Pick extends StatelessWidget {
  final String label;
  final VoidCallback onTap;
  const _Pick({required this.label, required this.onTap});
  @override
  Widget build(BuildContext context) => OutlinedButton(
        onPressed: onTap,
        style: OutlinedButton.styleFrom(padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10)),
        child: Row(children: [
          Expanded(child: Text(label, maxLines: 1, overflow: TextOverflow.ellipsis)),
          const Icon(Icons.expand_more_rounded, size: 20),
        ]),
      );
}

/// one customer in the list (the web's .cr-row)
class _Row extends StatelessWidget {
  final Json r;
  final String group;
  final VoidCallback onTap;
  final bool? picked;   // null: no ticking (no «ابعت عرض» in the plan)
  final ValueChanged<bool>? onPick;
  const _Row({required this.r, required this.group, required this.onTap, this.picked, this.onPick});

  List<Widget> _badges() {
    final out = <Widget>[];
    if (r.s('risk').isNotEmpty) out.add(CrBadge('↩️ ${crAr(r.s('risk'))}', bad: true));
    final mark = r.s('mark');
    if (mark.isNotEmpty && crMarks.containsKey(mark) && !(mark == 'block' && r.s('risk').isNotEmpty)) out.add(CrBadge(crMarks[mark]!, mark: true));
    for (final x in r.ss('groups')) {
      final gr = crGroups[x];
      if (gr != null && x != group) out.add(CrBadge('${gr.i} ${gr.n}'));
    }
    if (r.b('stopped')) out.add(const CrBadge('🚫 وقف'));
    // «زبايني» phase 2: the soonest follow-up first, then the stage (not «مهتم», where everyone starts)
    if (r.s('due').isNotEmpty) out.insert(0, CrBadge('⏰ ${crTime(r.s('due'))}'));
    final stg = r.s('stage');
    if (crStages.containsKey(stg) && stg != 'lead') out.add(CrBadge(crStages[stg]!));
    return out;
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final name = r.s('name'), phone = r.s('phone');
    final ch = r.ss('ch').map((k) => crChannels[k] ?? '').join();
    final b = _badges();
    final kept = r.i('kept') > 0;
    final fb = r.b('fb');   // a Messenger customer: no number, an offer reaches him until fbUntil
    final fbLine = r.b('stopped') ? 'بعت «وقف»' : r.s('fbUntil').isNotEmpty ? 'يوصله عرض لحد ${crTime(r.s('fbUntil'))}' : 'عدّى 24 ساعة على آخر رسالة منه';
    return CardBox(
      onTap: onTap,
      border: picked == true ? s.brand : r.s('risk').isNotEmpty ? s.err.withValues(alpha: .45) : null,
      padding: EdgeInsetsDirectional.fromSTEB(picked == null ? 12 : 2, 12, 4, 12),
      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        if (picked != null)
          Checkbox(value: picked, onChanged: r.b('stopped') ? null : (v) => onPick?.call(v == true)),
        CrAvatar(name, phone, size: 40),
        const SizedBox(width: 10),
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            name.isNotEmpty || fb
                ? Text(name.isNotEmpty ? name : 'زبون من الماسنجر', maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15))
                : Ltr(localPhone(phone), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
            const SizedBox(height: 2),
            if (fb) Text('📘 ماسنجر · $fbLine', maxLines: 1, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 12.5))
            else Text.rich(
              TextSpan(children: [
                name.isNotEmpty ? WidgetSpan(alignment: PlaceholderAlignment.baseline, baseline: TextBaseline.alphabetic, child: Ltr(localPhone(phone), style: TextStyle(color: s.muted, fontSize: 12.5))) : const TextSpan(text: 'من غير اسم'),
                if (r.s('city').isNotEmpty) TextSpan(text: ' · ${r.s('city')}'),
                if (ch.isNotEmpty) TextSpan(text: ' · $ch'),
                if (r.b('note')) const TextSpan(text: ' · 📝'),
              ]),
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
              style: TextStyle(color: s.muted, fontSize: 12.5),
            ),
            const SizedBox(height: 6),
            Text.rich(
              TextSpan(children: [
                TextSpan(text: kept ? crMoney(r.n('spent'), r.s('currency')) : ordN(r.i('orders')), style: TextStyle(fontWeight: FontWeight.w700, color: s.ink)),
                TextSpan(text: '  ${kept ? '${ordN(r.i('orders'))} · ' : ''}${crWhen(r.s('lastAt'))}'),
              ]),
              style: TextStyle(color: s.muted, fontSize: 12.5),
            ),
            if (b.isNotEmpty) ...[
              const SizedBox(height: 6),
              Wrap(spacing: 5, runSpacing: 5, children: [...b.take(3), if (b.length > 3) CrBadge('+${fmt(b.length - 3)}')]),
            ],
          ]),
        ),
        if (fb)
          const Padding(padding: EdgeInsets.all(12), child: Text('📘', style: TextStyle(fontSize: 20)))
        else
          IconButton(
            tooltip: 'كلّمه على الواتساب',
            onPressed: () => openWhatsApp(context, phone),
            icon: const Text('💬', style: TextStyle(fontSize: 20)),
          ),
      ]),
    );
  }
}

class _Empty extends StatelessWidget {
  final String icon, title, text;
  final List<Widget> actions;
  const _Empty({required this.icon, required this.title, required this.text, this.actions = const []});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 26, horizontal: 8),
      child: Column(children: [
        Text(icon, style: const TextStyle(fontSize: 38)),
        const SizedBox(height: 8),
        Text(title, textAlign: TextAlign.center, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
        const SizedBox(height: 4),
        Text(text, textAlign: TextAlign.center, style: TextStyle(color: s.muted, height: 1.6)),
        if (actions.isNotEmpty) ...[const SizedBox(height: 14), Wrap(alignment: WrapAlignment.center, spacing: 8, runSpacing: 8, children: actions)],
      ]),
    );
  }
}

/// a card's title and its line (the web's .cr-gh)
class _Head extends StatelessWidget {
  final String title, sub;
  const _Head(this.title, this.sub);
  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.only(bottom: 10),
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text(title, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
          if (sub.isNotEmpty) Text(sub, style: TextStyle(color: Sb.of(context).muted, fontSize: 13, height: 1.5)),
        ]),
      );
}

class _How extends StatelessWidget {
  final String b, t;
  const _How(this.b, this.t);
  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.only(bottom: 8),
        child: Text.rich(TextSpan(children: [TextSpan(text: '$b ', style: const TextStyle(fontWeight: FontWeight.w700)), TextSpan(text: t)]), style: const TextStyle(height: 1.6, fontSize: 14)),
      );
}

/// «📥 هات زباينك القدام كلهم» (the web's crOldDraw): where Shopify's old orders stand (history from Crm.State: all = read_all_orders,
/// state 0 not yet · 1 coming · 2 all here), what the owner gets, and Shopify's orders file step by step. In the tab «ضيف زباين».
class _OldOrders extends StatelessWidget {
  final Json c;
  final bool canG, canR;
  final VoidCallback onUp;
  const _OldOrders({required this.c, required this.canG, required this.canR, required this.onUp});

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final h = c.m('history');
    final shop = c.b('shopify'), allowed = h.b('all'), done = allowed && h.i('state') == 2;
    final String now;
    if (shop && done) {
      now = '✅ جبنا كل أوردراتك من Shopify${h.s('oldest').isNotEmpty ? '، من أول أوردر يوم ${date(h.s('oldest'))}' : ''}، والجديد بيوصل لوحده. مش محتاج تعمل حاجة.';
    } else if (shop && allowed) {
      now = '🔄 بنجيب كل أوردراتك القديمة من Shopify لوحدنا، شوية كل كام دقيقة. لحد دلوقتي ${fmt(h.i('orders'))} أوردر${h.s('oldest').isNotEmpty ? '، أقدمهم يوم ${date(h.s('oldest'))}' : ''}. زباينك القدام بيظهروا هنا أول بأول.';
    } else if (shop && c.b('shopifyScope')) {
      now = 'Shopify بيدّينا آخر 60 يوم بس. عشان نجيب أوردراتك القديمة كلها لوحدنا: في تطبيق Sellybot على Dev Dashboard ضيف read_all_orders في خانة Scopes، واعمل Release ووافق عليها في متجرك، وفي خلال يوم هنبدأ نجيبها. أو ارفع ملف الأوردرات دلوقتي بالخطوات دي.';
    } else {
      now = 'ارفع ملف أوردراتك القديمة بالخطوات دي، وكل زبون اشترى منك هيبقاله ملف هنا برقمه.';
    }
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        const _Head('📥 هات زباينك القدام كلهم', 'اللي اشتروا منك قبل ما تربط، بأرقامهم وأوردراتهم'),
        Note(now, color: done ? s.ok : s.info),
        const SizedBox(height: 10),
        const Text('🎁 هتستفيد إيه؟', style: TextStyle(fontWeight: FontWeight.w700)),
        const SizedBox(height: 4),
        const _How('كل زبون اشترى منك قبل كده', 'يبقاله ملف برقمه وأوردراته، حتى لو من سنين.'),
        if (canG) const _How('«اشتروا واختفوا» تتملي:', 'تبعتلهم عرض من «ابعت عرض» ويرجعوا يشتروا من غير إعلان.'),
        if (canR) const _How('تنبيه المرتجعات', 'يعرف مين رجّع قبل كده من أول يوم.'),
        const _How('«الأعلى شراءً»', 'يبقى من تاريخ متجرك كله، مش آخر شهرين بس.'),
        const SizedBox(height: 6),
        const Text('📄 من ملف Shopify (دقيقتين)', style: TextStyle(fontWeight: FontWeight.w700)),
        const SizedBox(height: 4),
        const _How('1.', 'في Shopify افتح Orders ودوس Export.'),
        const _How('2.', 'اختار All orders والصيغة CSV for Excel، ودوس Export orders.'),
        const _How('3.', 'الملف بيوصلك على الإيميل (أو بينزل على طول).'),
        const _How('4.', 'ارجع هنا ودوس «⬆️ ارفع ملف الأوردرات» واختاره.'),
        Text('ارفع ملف الأوردرات مش ملف الزباين (Customers)، لإن فيه تاريخ كل أوردر. الأوردر اللي موجود مش هيتكرر. وبيشتغل كمان مع ملف أي شركة شحن أو سيستم تاني فيه رقم الموبايل والتاريخ.',
            style: TextStyle(color: s.muted, fontSize: 13, height: 1.6)),
        const SizedBox(height: 10),
        Align(alignment: AlignmentDirectional.centerStart, child: FilledButton(onPressed: onUp, child: const Text('⬆️ ارفع ملف الأوردرات'))),
      ]),
    );
  }
}

/// «💡 إزاي تستفيد من «زبايني»؟»: what the owner gets out of the page, with the store's own numbers (the web's crGuideDraw)
class _Guide extends StatelessWidget {
  final Json c;
  final bool canG, canR;
  final ValueChanged<String> onGroup;
  final VoidCallback onSearch, onSpent, onUp;
  const _Guide({required this.c, required this.canG, required this.canR, required this.onGroup, required this.onSearch, required this.onSpent, required this.onUp});

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final gs = c.m('groups');
    int n(String k) => gs.m(k).i('n');
    int send(String k) => gs.m(k).i('send');
    final rt = c.m('returns');
    final done = rt.i('returned') + rt.i('delivered');
    final all = c.i('all');
    final items = <Widget>[
      if (canG)
        _GItem(
          color: const Color(0xFF5B6BD6), icon: '💰', title: 'بيع تاني لحد اشترى منك',
          text: 'دوس «اشتروا واختفوا»، وبعدين «ابعتلهم عرض»، وكمّل الرسالة الجاهزة وابعت.',
          line: n('lost') > 0 ? 'عندك ${custN(n('lost'))}' : 'لسه محدش هنا',
          button: 'ابدأ بيهم', onTap: n('lost') > 0 ? () => onGroup('lost') : null, solid: true,
        ),
      if (canG)
        _GItem(
          color: const Color(0xFFE8774A), icon: '🛒', title: 'كمّل بيعة كانت هتضيع',
          text: 'ناس سابت السلة، أو سألت وماشترتش. اسألهم إيه اللي وقّفهم، يمكن سؤال صغير عن المقاس أو الشحن.',
          line: [if (n('cart') > 0) 'سابوا السلة: ${fmt(n('cart'))}', if (n('ask') > 0) 'سألوا: ${fmt(n('ask'))}'].join(' · ').ifEmpty('لسه محدش هنا'),
          button: 'شوفهم', onTap: n('cart') + n('ask') > 0 ? () => onGroup(n('ask') > n('cart') ? 'ask' : 'cart') : null, solid: true,
        ),
      if (canR)
        _GItem(
          color: const Color(0xFFE8394A), icon: '↩️', title: 'وفّر شحنة هترجع',
          text: 'قبل ما تشحن، بص على المربع الأحمر اللي فوق (بيظهر بس لما يكون فيه أوردر محتاج تبص عليه). اللي بيرجّع كلّمه الأول، أو خد مصاريف الشحن مقدم. ومش عايز تشحنله تاني؟ علّم عليه «ماتشحنلوش».',
          line: done > 0 ? 'آخر 60 يوم رجع ${fmt(rt.i('returned'))} من ${fmt(done)}' : 'لسه مفيش مرتجع متسجّل',
          button: 'شوف مين بيرجّع', onTap: n('back') > 0 ? () => onGroup('back') : null,
        ),
      _GItem(
        color: const Color(0xFF1F9D55), icon: '👤', title: 'اعرف زبونك قبل ما ترد عليه',
        text: 'دوّر برقمه، هتلاقي اشترى إيه ورجّع إيه وقال إيه. واكتب عنه ملاحظة تفتكرها: مقاسه، أو ميعاد التوصيل اللي يناسبه.',
        line: all > 0 ? 'عندك ${custN(all)}' : '',
        button: '🔍 دوّر على زبون', onTap: all > 0 ? onSearch : null,
      ),
      if (!canG)
        _GItem(
          color: const Color(0xFFD99A1C), icon: '⭐', title: 'اعرف مين بيشتري منك أكتر',
          text: 'رتّبهم «الأعلى شراءً»، ودلّعهم: مكالمة شكر، أو هدية صغيرة مع الأوردر الجاي.',
          line: '', button: 'رتّبهم', onTap: all > 0 ? onSpent : null,
        ),
    ];
    // what a message to one group could bring, by the store's own average order: one in twenty coming back, never less than one
    final first = ['lost', 'ask', 'cart', 'fresh'].where((k) => send(k) > 0).firstOrNull;
    final avg = c.n('avgOrder'), cur = c.s('avgCurrency');
    String? ex;
    if (canG && first != null && avg > 0) {
      final mm = send(first), b = (mm / 20).round() < 1 ? 1 : (mm / 20).round();
      const who = {'lost': 'اشتروا واختفوا', 'ask': 'سألوا وماشتروش', 'cart': 'سابوا السلة', 'fresh': 'اشتروا لأول مرة'};
      ex = '🧮 مثال من أرقامك: العرض يوصل لـ ${custN(mm)} ${who[first]}، ومتوسط الأوردر عندك ${crMoney(avg, cur)}. لو ${b == 1 ? 'واحد بس منهم اشترى' : b == 2 ? 'اتنين بس منهم اشتروا' : '${fmt(b)} بس منهم اشتروا'}، ده ${crMoney(avg * b, cur)} من رسالة واحدة ومن غير إعلان.';
    } else if (canG && all == 0) {
      ex = '🧮 مثال: متجر عنده ${fmt(100)} زبون اشتروا واختفوا، ومتوسط أوردره ${fmt(400)} ج.م. لو ${fmt(5)} بس رجعوا يشتروا، دول ${fmt(2000)} ج.م من رسالة واحدة ومن غير إعلان.';
    }
    final linked = c.b('shopify') || c.b('eo') || c.b('wc') || c.b('zid') || c.b('own');
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        const _Head('💡 إزاي تستفيد من «زبايني»؟', 'شرح بسيط في دقيقة، بأرقام متجرك'),
        Text.rich(TextSpan(children: [
          const TextSpan(text: 'زباينك اللي عندك جرّبوك وعارفينك، ومش محتاج إعلان عشان توصلهم. الصفحة دي بتقولك '),
          TextSpan(text: 'مين تكلّمه${canR ? '، ومين تاخد بالك منه' : ''}', style: const TextStyle(fontWeight: FontWeight.w700)),
          const TextSpan(text: '.'),
        ]), style: const TextStyle(height: 1.6)),
        const SizedBox(height: 10),
        for (final it in items) Padding(padding: const EdgeInsets.only(bottom: 10), child: it),
        if (ex != null) ...[
          Note('${crAr(ex)}\nده حساب للتوضيح، مش وعد بنتيجة.', color: s.info),
          const SizedBox(height: 10),
        ],
        const Text('⏱️ وقتك قليل؟ ده كفاية', style: TextStyle(fontWeight: FontWeight.w700)),
        const SizedBox(height: 4),
        if (canR) const _How('كل يوم قبل الشحن:', 'بص على المربع الأحمر.'),
        if (canG) const _How('كل أسبوع:', 'مجموعة واحدة، وعرض واحد ليها.') else _How('كل أسبوع:', 'كلّم ${fmt(5)} من «الأقدم» واسأل عليهم.'),
        const _How('لما أوردر يرجع:', 'لو حالته ماتغيّرتش لوحدها، غيّرها من ملف الزبون لـ «رجع».'),
        const SizedBox(height: 6),
        const Text('🚫 بلاش', style: TextStyle(fontWeight: FontWeight.w700)),
        const SizedBox(height: 4),
        const _How('عروض كتير لنفس الناس:', 'هيبعتوا «وقف»، أو يبلّغوا عن رقمك.'),
        const _How('ترفض زبون رجّع مرة:', 'يمكن المقاس كان غلط. كلّمه الأول.'),
        if (canR) const _How('تسيب الأوردرات من غير حالة:', 'التنبيه بيعرف من «اتسلم» و«رجع».'),
        const SizedBox(height: 6),
        const Text('خلّي الصفحة تتملي:', style: TextStyle(fontWeight: FontWeight.w700)),
        const SizedBox(height: 6),
        Wrap(spacing: 8, runSpacing: 8, children: [
          if (linked)
            Pill('✓ متجرك مربوط', color: s.ok)
          else if (Me.I.can('shopify') || Me.I.can('easyorders') || Me.I.can('woocommerce'))
            OutlinedButton(onPressed: () => context.push('/m/data'), child: const Text('🛍️ اربط متجرك')),
          c.b('whatsapp') ? Pill('✓ الواتساب مربوط', color: s.ok) : OutlinedButton(onPressed: () => context.push('/m/wa'), child: const Text('💬 اربط الواتساب')),
          OutlinedButton(onPressed: onUp, child: const Text('⬆️ ارفع أوردراتك القديمة')),
        ]),
      ]),
    );
  }
}

extension on String {
  String ifEmpty(String or) => isEmpty ? or : this;
}

class _GItem extends StatelessWidget {
  final Color color;
  final String icon, title, text, line, button;
  final VoidCallback? onTap;
  final bool solid;
  const _GItem({required this.color, required this.icon, required this.title, required this.text, required this.line, required this.button, this.onTap, this.solid = false});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return ClipRRect(
      borderRadius: BorderRadius.circular(14),
      child: Container(
      padding: const EdgeInsets.all(12),
      decoration: BoxDecoration(
        color: color.withValues(alpha: .06),
        border: BorderDirectional(start: BorderSide(color: color, width: 3)),
      ),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text('$icon $title', style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14.5)),
        const SizedBox(height: 4),
        Text(text, style: TextStyle(color: s.ink, height: 1.55, fontSize: 13.5)),
        const SizedBox(height: 8),
        Row(children: [
          Expanded(child: Text(line, style: TextStyle(color: s.muted, fontSize: 12.5, fontWeight: FontWeight.w600))),
          solid ? FilledButton(onPressed: onTap, child: Text(button)) : OutlinedButton(onPressed: onTap, child: Text(button)),
        ]),
      ]),
      ),
    );
  }
}

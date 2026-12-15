// Phase 10: «مسنجر وإنستجرام», api/meta-admin.ashx (MetaAdminHandler + MetaEasy in Meta.cs), the same as admin.html's
// data-page="meta", in the same four tabs (the user, 2026-12-15: the page was too long): «طلبات الربط», «الصفحات المربوطة»,
// «صفحة Sellybot», «الإعدادات» (the account owners add + the Meta app):
//   - «🤝 ضيفنا على صفحتك»: the account owners add to their Page (POST agent {name, url}) and their asks, 10 a page from the
//     server (MetaEasy.ForAdmin: ?page=&f=&q= on every call, like the web's mtQs), filtered (مستنية الربط / مستنية التاجر /
//     اتربطت / الكل) and searched, each closed with POST ask {store, do: done | problem (note) | unlink (channel)
//     | pick (channel, id)}. «اربط» is Facebook's login (meta-connect.ashx?start=fb|ig&for=<store>): it opens inside the app
//     and the page loads again when the admin comes back.
//   - «صفحة Sellybot نفسها»: POST site {do: enable | resubscribe | unlink | pick, channel}
//   - «الصفحات والحسابات المربوطة»: «فك الربط» on each (2026-12-14), 10 a page from the server with its own page and search (?lpage=&lq=, like the web's
//     mtLPage / #mtLq), sent with every call too
//   - Sellybot's Meta app (App ID, Secret, the links to copy into it): shown, read only, only while it isn't set up
// Every POST answers with the whole state, shown as it is (like renderMeta).
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/config.dart';
import '../../core/live.dart';
import '../../ui/kit.dart';
import '../../ui/web_screen.dart';
import '../shops/page_top.dart';
import '../wa/widgets.dart' show PageNav, TabCount;

const _chName = {'fb': 'المسنجر', 'ig': 'الإنستجرام'};

/// the asks' filters (the web's #mtAskFilter), their labels and their empty lines
const _filters = ['pending', 'problem', 'done', 'all'];
const _filterLabel = {'pending': 'مستنية الربط', 'problem': 'مستنية التاجر', 'done': 'اتربطت', 'all': 'الكل'};
const _filterEmpty = {'pending': 'مفيش طلبات مستنية الربط 🎉', 'problem': 'مفيش طلبات مستنية التاجر.', 'done': 'مفيش صفحات مربوطة دلوقتي.', 'all': 'لسه محدش طلب الربط.'};

/// a settled ask whose Page was unlinked since: «اتفك الربط» (not counted with the linked ones), like askSt on the web
String _askSt(Json a) => a.s('status') == 'done' && a.m('fb').mOrNull('link') == null ? 'off' : a.s('status');

/// a link's warning («⚠️ الربط تم، بس …: why», the web's askWarn): a box the width of its place, the part before the first «: »
/// bold, the reason under it. A sentence or two never goes in a Pill (the user, 2026-12-05).
class LinkWarn extends StatelessWidget {
  final String text;
  const LinkWarn(this.text, {super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final t = text.replaceFirst(RegExp(r'^⚠️\s*'), '');
    final i = t.indexOf(': ');
    final head = i > 0 && i <= 80 ? t.substring(0, i) : '';
    // Facebook's English inside it between Unicode isolates, so it reads left to right as one piece (askWarn does the same)
    final body = (head.isEmpty ? t : t.substring(i + 2))
        .replaceAllMapped(RegExp(r'[A-Za-z(#][^\u0600-\u06FF«»]*[A-Za-z0-9).]'), (m) => '\u2068${m[0]}\u2069');
    return ClipRRect(
      borderRadius: BorderRadius.circular(8),
      child: Container(
        width: double.infinity,
        padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 8),
        decoration: BoxDecoration(
          color: s.warn.withValues(alpha: .10),
          border: BorderDirectional(start: BorderSide(color: s.warn, width: 3)),
        ),
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          if (head.isNotEmpty) Text('⚠️ $head', style: TextStyle(fontWeight: FontWeight.w700, color: s.ink, fontSize: 13, height: 1.5)),
          if (head.isNotEmpty) const SizedBox(height: 2),
          Text(head.isEmpty ? '⚠️ $body' : body, style: TextStyle(color: s.ink, fontSize: 13, height: 1.6)),
        ]),
      ),
    );
  }
}

/// just what names the Page (askShort): facebook.com/my.store → my.store, …/people/My-Store/615… → My-Store, profile.php?id=… → id …36711
String _short(String u) {
  final s = u.trim();
  final id = RegExp(r'[?&]id=(\d+)').firstMatch(s)?.group(1);
  if (id != null) return 'id …${id.length > 5 ? id.substring(id.length - 5) : id}';
  var p = s
      .replaceFirst(RegExp(r'^https?://', caseSensitive: false), '')
      .replaceFirst(RegExp(r'^([a-z]+\.)?(facebook\.com|fb\.com|fb\.me)(/|$)', caseSensitive: false), '')
      .replaceFirst(RegExp(r'[?#].*$'), '')
      .split('/')
      .where((x) => x.isNotEmpty)
      .toList();
  if (p.length > 1 && RegExp(r'^(people|pages|pg)$', caseSensitive: false).hasMatch(p[0])) p = [p[1]];
  final t = p.isEmpty ? s : (p[0] == 'share' ? p.join('/') : p[0]);
  try {
    return Uri.decodeComponent(t);
  } catch (_) {
    return t;
  }
}

class MetaScreen extends StatefulWidget {
  const MetaScreen({super.key});
  @override
  State<MetaScreen> createState() => _MetaScreenState();
}

class _MetaScreenState extends State<MetaScreen> with SingleTickerProviderStateMixin {
  final key = GlobalKey<LoadViewState<Json>>();
  late final tabs = TabController(length: 4, vsync: this);

  /// the tabs' counts: asks waiting, every linked Page and account; «الإعدادات» shows «!» while the account or the Meta app is missing
  int nAsks = 0, nLinks = 0;
  bool setupMissing = false;

  /// the state an action answered with (newer than what LoadView loaded; cleared by the next load)
  Json? fresh;

  /// the asks' kind, page and search (the web's mtAskF / mtAskPage / #mtAskQ), sent with every call. The kind is null until the
  /// first look: the server picks it (the waiting ones, or everything when none is waiting) and says which (asksF).
  String? f;
  int page = 1;
  String q = '';
  final scroll = ScrollController();

  /// the linked Pages' page and search (the web's mtLPage / #mtLq)
  int lpage = 1;
  String lq = '';
  final linksKey = GlobalKey();

  Map<String, String> get _qs => {'page': '$page', 'f': ?f, 'q': q, 'lpage': '$lpage', 'lq': lq};

  /// the page and the kind as the server answered them (it moves a page that is past the end back)
  void _took(Json d) {
    page = d.i('asksPage', 1);
    if (_filters.contains(d.s('asksF'))) f = d.s('asksF');
    lpage = d.i('linksPage', 1);
    nAsks = d.i('asksWaiting');
    nLinks = d.i('linksAll');
    setupMissing = d.s('agentName').isEmpty || !d.b('easyOpen');
  }

  final agentName = TextEditingController(), agentUrl = TextEditingController();
  final _was = <TextEditingController, String>{};

  @override
  void dispose() {
    tabs.dispose();
    agentName.dispose();
    agentUrl.dispose();
    scroll.dispose();
    super.dispose();
  }

  void _set(TextEditingController c, String v, {bool force = false}) {
    if (force || c.text == (_was[c] ?? '')) c.text = v;
    _was[c] = v;
  }

  void _fill(Json d, {bool force = false}) {
    _set(agentName, d.s('agentName'), force: force);
    _set(agentUrl, d.s('agentUrl'), force: force);
  }

  Future<Json> _load() async {
    final d = asJson(await Api.I.get('meta-admin.ashx', q: _qs));
    if (mounted) {
      setState(() {
        fresh = null;
        _took(d);
      });
    }
    _fill(d);
    Badges.I.refresh();
    return d;
  }

  Future<Json> _post(String action, Json body, {bool force = false}) async {
    final d = asJson(await Api.I.post('meta-admin.ashx', body, q: {'action': action, ..._qs}));
    if (mounted) {
      setState(() {
        fresh = d;
        _took(d);
      });
      _fill(d, force: force);
    }
    Badges.I.refresh();
    return d;
  }

  /// another page / kind / search of the asks: loaded with the old ones still on screen (LoadView keeps them while it loads)
  void _list({int? toPage, String? kind, String? search}) {
    setState(() {
      if (kind != null) f = kind;
      if (search != null) q = search;
      page = toPage ?? 1;
    });
    key.currentState?.reload();
    if (toPage != null && scroll.hasClients) scroll.animateTo(0, duration: const Duration(milliseconds: 250), curve: Curves.easeOut);
  }

  /// another page / search of the linked Pages; a new page brings the list's top back into view when it is above the screen
  Future<void> _linkList({int? toPage, String? search}) async {
    setState(() {
      if (search != null) lq = search;
      lpage = toPage ?? 1;
    });
    await key.currentState?.reload();
    if (toPage != null) pageTop(linksKey);
  }

  /// Facebook's login (meta-connect.ashx) inside the app; it ends on admin.html?meta=…#meta, and the page loads again on the way back.
  /// (openWeb() doesn't hand back the push, so this is the same push, awaited.)
  Future<void> _connect(String path) async {
    await context.push(Uri(path: '/web', queryParameters: {'url': path, 'title': 'ربط فيسبوك'}).toString());
    if (mounted) await key.currentState?.reload();
  }

  // a line icon, the name, its count; keyed meta-tab-<part> (like wa_screen.dart)
  Widget _tab(String k, IconData icon, String t, {int n = 0, bool alert = false}) => Tab(
        key: ValueKey('meta-tab-$k'),
        child: Row(mainAxisSize: MainAxisSize.min, children: [
          Icon(icon, size: 18),
          const SizedBox(width: 6),
          Text(t),
          TabCount(n),
          if (alert) ...[const SizedBox(width: 6), Icon(Icons.error_rounded, size: 17, color: Sb.of(context).warn)],
        ]),
      );

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return SbPage(
      title: 'مسنجر وإنستجرام',
      actions: [IconButton(tooltip: 'تحديث', icon: const Icon(Icons.refresh_rounded), onPressed: () => key.currentState?.reload())],
      bottom: TabBar(
        controller: tabs,
        isScrollable: true,
        tabAlignment: TabAlignment.start,
        labelColor: s.brand,
        unselectedLabelColor: s.muted,
        indicatorColor: s.brand,
        dividerColor: s.line,
        labelStyle: const TextStyle(fontFamily: 'Plex', fontWeight: FontWeight.w700, fontSize: 14.5),
        unselectedLabelStyle: const TextStyle(fontFamily: 'Plex', fontWeight: FontWeight.w500, fontSize: 14.5),
        tabs: [
          _tab('asks', Icons.inbox_outlined, 'طلبات الربط', n: nAsks),
          _tab('links', Icons.link_rounded, 'الصفحات المربوطة', n: nLinks),
          _tab('site', Icons.chat_outlined, 'صفحة Sellybot'),
          _tab('setup', Icons.settings_outlined, 'الإعدادات', alert: setupMissing),
        ],
      ),
      body: LoadView<Json>(
        key: key,
        load: _load,
        // each tab pulls to refresh on its own (a RefreshIndicator around the tabs never hears their lists)
        refresh: false,
        builder: (context, data, reload) {
          final d = fresh ?? data;
          final appReady = d.s('appId').isNotEmpty && d.b('hasSecret');
          return TabBarView(controller: tabs, children: [
            RefreshIndicator(onRefresh: reload, child: _asksTab(context, d)),
            RefreshIndicator(onRefresh: reload, child: Items([_links(context, d)])),
            RefreshIndicator(onRefresh: reload, child: Items([_site(context, d)])),
            RefreshIndicator(onRefresh: reload, child: Items([_agent(context, d), if (!appReady) _app(context, d)])),
          ]);
        },
      ),
    );
  }

  // ---------- «طلبات الربط» ----------
  Widget _asksTab(BuildContext context, Json d) {
    // the server's page: already this kind, this search, in its order (waiting ones oldest on top, it's a queue; linked ones newest first)
    final rows = d.ls('asks'), n = d.m('asksCounts');
    final shown = _filters.contains(d.s('asksF')) ? d.s('asksF') : (f ?? 'all');
    Widget p(Widget w) => Padding(padding: const EdgeInsets.symmetric(horizontal: 16), child: w);
    final kids = [
      p(_easyHead(context, d)),
      p(SearchBox(hint: 'اسم المتجر أو صفحته', initial: q, onChanged: (v) => _list(search: v))),
      Chips<String>(
        values: _filters,
        selected: shown,
        label: (k) => _filterLabel[k]!,
        count: (k) => n.i(k),
        onSelect: (k) => _list(kind: k),
      ),
      if (rows.isEmpty)
        p(CardBox(child: EmptyState(q.trim().isNotEmpty ? 'مفيش طلبات مطابقة للبحث.' : _filterEmpty[shown]!, icon: '🤝')))
      else ...[for (final a in rows) p(_ask(context, a))],
      p(PageNav(page: d.i('asksPage', 1), pages: d.i('asksPages', 1), total: d.i('asksTotal'), say: (k) => '${fmt(k)} طلب', onGo: (pg) => _list(toPage: pg))),
    ];
    // Items' list, with a controller: a new page of asks goes back up
    return ListView.separated(
      controller: scroll,
      physics: const AlwaysScrollableScrollPhysics(),
      padding: const EdgeInsets.fromLTRB(0, 8, 0, 96),
      itemCount: kids.length,
      separatorBuilder: (_, _) => const SizedBox(height: 12),
      itemBuilder: (_, i) => kids[i],
    );
  }

  // ---------- «🤝 ضيفنا على صفحتك»: how, over the asks ----------
  Widget _easyHead(BuildContext context, Json d) {
    final s = Sb.of(context);
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      const Text('🤝 «ضيفنا على صفحتك»: طلبات الربط', style: TextStyle(fontSize: 16.5, fontWeight: FontWeight.w700)),
      const SizedBox(height: 4),
      Text('التاجر بيضيف حسابنا (المكتوب في «الإعدادات») على صفحته من «الوصول إلى الصفحة» ← «الأشخاص اللي ليهم وصول للمهام» بصلاحية «الرسائل ونشاط المجتمع» بس، ويبعت لينك صفحته. انت: اقبل الإضافة من إشعارات فيسبوك، وبعدين دوس «اربط المسنجر» عند طلبه، وادخل بنفس الحساب واختار صفحته.',
          style: TextStyle(color: s.muted, fontSize: 13, height: 1.5)),
    ]);
  }

  // ---------- «الإعدادات»: the account owners add to their Page ----------
  Widget _agent(BuildContext context, Json d) {
    final s = Sb.of(context);
    final hint = d.s('agentName').isEmpty
        ? 'لحد ما تكتب اسم الحساب، «ضيفنا على صفحتك» مش بيظهر للتجار.'
        : !d.b('easyOpen')
            ? 'كمّل إعدادات تطبيق Meta تحت (App ID و Secret) عشان الطريقة تظهر للتجار.'
            : '✅ التجار شايفين «ضيفنا على صفحتك» في لوحتهم.';
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        const Text('الحساب اللي التجار بيضيفوه', style: TextStyle(fontSize: 16.5, fontWeight: FontWeight.w700)),
        const SizedBox(height: 4),
        Text('حساب فيسبوك اللي بيظهر للتاجر في «ضيفنا على صفحتك» عشان يضيفه على صفحته.', style: TextStyle(color: s.muted, fontSize: 13, height: 1.5)),
        const SizedBox(height: 12),
        Field(agentName, 'اسم الحساب زي ما بيظهر على فيسبوك', maxLength: 80),
        const SizedBox(height: 8),
        Field(agentUrl, 'لينك الحساب (التاجر بيفتحه عشان يتأكد إنه الصح)', hint: 'https://www.facebook.com/...', keyboard: TextInputType.url, dir: TextDirection.ltr, maxLength: 300),
        const SizedBox(height: 8),
        Text(hint, style: TextStyle(color: s.muted, fontSize: 13, height: 1.5)),
        const SizedBox(height: 6),
        Text('⚠️ لازم يكون حساب شخصي (بروفايل) مش صفحة: فيسبوك مابيسمحش تتضاف صفحة على صفحة. واسمه يكون سهل التاجر يلاقيه في البحث.', style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
        const SizedBox(height: 4),
        Text('⚠️ الحساب ده لازم يكون أدمن على تطبيق Sellybot في developers.facebook.com. ولما فيسبوك يسألك على الصفحات، سيب كل الصفحات المتعلّمة زي ما هي وعلّم على صفحة التاجر الجديدة كمان: لو شلت العلامة من صفحة، المساعد يقف عليها.',
            style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
        const SizedBox(height: 12),
        Align(
          alignment: AlignmentDirectional.centerStart,
          child: BusyButton('حفظ', done: 'اتحفظ ✓', onPressed: () => _post('agent', {'name': agentName.text.trim(), 'url': agentUrl.text.trim()}, force: true)),
        ),
      ]),
    );
  }

  // ---------- one store's ask ----------
  Widget _ask(BuildContext context, Json a) {
    final s = Sb.of(context);
    final st = _askSt(a);
    final pill = switch (st) {
      'pending' => Pill('⏳ مستني الربط', color: s.warn),
      'problem' => const Pill('✍️ مستني التاجر'),
      'done' => Pill('✅ اتربط', color: s.ok),
      'off' => const Pill('🔌 اتفك الربط'),
      _ => Pill(a.s('status')),
    };
    final name = a.s('storeName').isEmpty ? a.s('slug') : a.s('storeName');
    return CardBox(
      key: ValueKey('ask-${a.i('store')}'),
      border: st == 'pending' ? s.warn.withValues(alpha: .5) : null,
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          Avatar(name, size: 36),
          const SizedBox(width: 10),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(name, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
              Text(a.s('slug'), textDirection: TextDirection.ltr, style: TextStyle(color: s.muted, fontSize: 12.5)),
            ]),
          ),
          Column(crossAxisAlignment: CrossAxisAlignment.end, children: [
            pill,
            const SizedBox(height: 2),
            Text(ago(a.s('updatedAt')), style: TextStyle(color: s.muted, fontSize: 12)),
          ]),
        ]),
        if (a.s('note').isNotEmpty) ...[
          const SizedBox(height: 8),
          Note('📝 ${a.s('note')}', color: s.warn),
        ],
        const SizedBox(height: 10),
        _channel(context, a, 'fb'),
        Divider(height: 20, color: s.line),
        _channel(context, a, 'ig'),
        if (a.s('status') != 'done') ...[
          const SizedBox(height: 12),
          Wrap(spacing: 8, runSpacing: 8, children: [
            BusyButton('✓ تم', ghost: true, onPressed: () => _askDo(a, 'done')),
            BusyButton('⚠️ فيه مشكلة', ghost: true, onPressed: () => _problem(a)),
          ]),
        ],
      ]),
    );
  }

  /// one channel of an ask (askCh): what the owner sent, then linked / not in the plan / the Pages to pick from / «اربط»
  Widget _channel(BuildContext context, Json a, String ch) {
    final s = Sb.of(context);
    final x = a.m(ch), l = x.mOrNull('link'), store = a.i('store');
    final head = Text(ch == 'fb' ? '💬 المسنجر' : '📸 الإنستجرام', style: TextStyle(color: s.muted, fontSize: 13, fontWeight: FontWeight.w600));
    // an Instagram the owner didn't ask for: «مش مطلوب»; one linked anyway (before 2026-12-05 the Page brought it by itself) shows, to unlink it
    final unasked = ch == 'ig' && a.s('igUser').isEmpty;
    if (unasked && l == null) {
      return Row(children: [head, const Spacer(), Text('مش مطلوب', style: TextStyle(color: s.muted, fontSize: 13))]);
    }
    final srcUrl = ch == 'fb' ? a.s('pageUrl') : 'https://www.instagram.com/${a.s('igUser')}/';
    final srcText = ch == 'fb' ? _short(a.s('pageUrl')) : '@${a.s('igUser')}';
    final kids = <Widget>[
      if (unasked)
        Row(children: [
          head,
          const SizedBox(width: 8),
          Expanded(child: Text('التاجر ماطلبش الإنستجرام، واتربط لوحده مع صفحته. لو مش عايزه، فك الربط.', key: const ValueKey('meta-ig-unasked'), style: TextStyle(color: s.warn, fontSize: 12.5))),
        ])
      else
      Row(children: [
        head,
        const SizedBox(width: 8),
        Expanded(
          child: Align(
            alignment: AlignmentDirectional.centerEnd,
            child: InkWell(
              borderRadius: BorderRadius.circular(8),
              onTap: () => openUrl(context, srcUrl),
              child: Padding(
                padding: const EdgeInsets.symmetric(horizontal: 4, vertical: 2),
                child: Text('$srcText ↗', textDirection: TextDirection.ltr, maxLines: 1, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.info, fontWeight: FontWeight.w600)),
              ),
            ),
          ),
        ),
      ]),
      const SizedBox(height: 6),
    ];
    if (l != null) {
      final ln = l.s('name').isEmpty ? l.s('id') : l.s('name');
      kids.add(Wrap(spacing: 8, runSpacing: 6, crossAxisAlignment: WrapCrossAlignment.center, children: [
        Text(ln, style: const TextStyle(fontWeight: FontWeight.w600)),
        Pill('مربوط ✅', color: s.ok),
        BusyButton('🔌 فك الربط', ghost: true, danger: true, onPressed: () => _unlink(a, ch, ln)),
      ]));
      if (l.s('status').isNotEmpty) kids.addAll([const SizedBox(height: 8), LinkWarn(l.s('status'))]);
    } else if (!x.b('allowed')) {
      kids.add(Text('باقته مافيهاش ${_chName[ch]}', style: TextStyle(color: s.muted, fontSize: 13)));
    } else if (x.ls('choices').isNotEmpty) {
      final pageId = RegExp(r'[?&]id=(\d+)').firstMatch(a.s('pageUrl'))?.group(1);   // a profile.php?id= link names the Page: marked
      kids.addAll([
        Text('اختار صفحة التاجر:', style: TextStyle(color: s.muted, fontSize: 13)),
        const SizedBox(height: 6),
        Wrap(spacing: 8, runSpacing: 8, children: [
          for (final o in x.ls('choices'))
            if (o.s('taken').isNotEmpty)
              OutlinedButton(onPressed: null, child: Text('${o.s('name')} (${o.s('taken')})'))
            else
              BusyButton(o.s('name'), ghost: !(pageId != null && o.s('id') == pageId), onPressed: () => _pick(a, ch, o.s('id'))),
        ]),
        const SizedBox(height: 6),
        Row(children: [
          Expanded(child: Text('الاختيار بيفضل نص ساعة بس. مش لاقيها؟', style: TextStyle(color: s.muted, fontSize: 12.5))),
          TextButton(onPressed: () => _connect('api/meta-connect.ashx?start=$ch&for=$store'), child: const Text('ادخل تاني')),
        ]),
      ]);
    } else {
      kids.add(Align(
        alignment: AlignmentDirectional.centerStart,
        child: FilledButton(
          onPressed: () => _connect('api/meta-connect.ashx?start=$ch&for=$store'),
          child: Text(ch == 'fb' ? 'اربط المسنجر' : 'اربط الإنستجرام'),
        ),
      ));
    }
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: kids);
  }

  Future<void> _askDo(Json a, String what) async {
    await _post('ask', {'store': a.i('store'), 'do': what});
    if (mounted) toast(context, 'تم ✓');
  }

  Future<void> _problem(Json a) async {
    final note = await prompt(context,
        title: 'قول للتاجر إن فيه مشكلة',
        body: 'هيشوفها في لوحته وتوصله على الواتساب من رقم Sellybot، فاكتبله إيه المشكلة وهو يعمل إيه.',
        initial: 'مالقيناش حسابنا على صفحتك. اتأكد إنك ضفته من «الوصول إلى الصفحة» ← «الأشخاص اللي ليهم وصول للمهام» بصلاحية «الرسائل ونشاط المجتمع».',
        multiline: true,
        required: true,
        ok: 'ابعتها للتاجر');
    if (note == null || note.isEmpty) return;
    final d = await _post('ask', {'store': a.i('store'), 'do': 'problem', 'note': note});
    if (mounted) waToast(context, 'اتبعتت للتاجر في لوحته', d.s('waWhy'));
  }

  Future<void> _unlink(Json a, String ch, String linkName) async {
    final where = _chName[ch]!;
    final who = a.s('storeName').isEmpty ? a.s('slug') : a.s('storeName');
    final go = await confirm(context,
        title: 'تفك ربط «$linkName» ($where) من متجر «$who»؟',
        body: 'المساعد هيبطّل يرد على $where بتاعه، ورسايله اللي عندنا هتتمسح. وتقدر تربطه تاني بعدين من نفس الطلب.',
        ok: 'افك الربط',
        cancel: 'سيبه',
        danger: true);
    if (!go) return;
    await _post('ask', {'store': a.i('store'), 'do': 'unlink', 'channel': ch});
    if (mounted) toast(context, 'اتفك الربط ✓');
  }

  Future<void> _pick(Json a, String ch, String id) async {
    await _post('ask', {'store': a.i('store'), 'do': 'pick', 'channel': ch, 'id': id});
    if (mounted) toast(context, 'اتربط ✓');
  }

  // ---------- Sellybot's Meta app: only while it isn't set up (MT_APP_FORM), read only here ----------
  Widget _app(BuildContext context, Json d) {
    final s = Sb.of(context);
    final state = d.s('appId').isEmpty || !d.b('hasSecret')
        ? 'ناقص App ID أو Secret'
        : d.s('igConfig').isEmpty
            ? 'المسنجر جاهز · الإنستجرام ناقصه Configuration ID'
            : 'جاهز ✅';
    final testers = d.s('testers').split(',').where((t) => t.isNotEmpty).join(', ');
    return Expand(
      title: 'تطبيق Meta بتاع Sellybot',
      sub: state,
      trailing: Padding(padding: const EdgeInsetsDirectional.only(end: 6), child: Pill('مش متظبط', color: s.warn)),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Note('الأرقام دي بتتكتب من صفحة الإدارة على الكمبيوتر (فيها خانات كتير بتتنسخ من developers.facebook.com). هنا بتشوفها وتنسخها بس.', icon: '💻',
            action: TextButton(onPressed: () => openWeb(context, 'admin.html#meta', 'مسنجر وإنستجرام'), child: const Text('افتحها'))),
        const SizedBox(height: 10),
        _CopyRow('App ID', d.s('appId')),
        InfoRow('App Secret', value: d.b('hasSecret') ? '✅ الـ Secret محفوظ (متشفّر).' : 'لسه مفيش Secret.'),
        _CopyRow('Configuration ID بتاع الإنستجرام', d.s('igConfig')),
        _CopyRow('Configuration ID بتاع المسنجر (اختياري)', d.s('fbConfig')),
        _CopyRow('متاجر التجربة', testers),
        const SizedBox(height: 8),
        const Text('انسخ دول في تطبيق Meta', style: TextStyle(fontWeight: FontWeight.w700)),
        const SizedBox(height: 4),
        _CopyRow('Privacy Policy URL', '${Config.base}/privacy.html'),
        _CopyRow('Data deletion instructions URL', '${Config.base}/privacy.html#meta-delete'),
        _CopyRow('Redirect URL', d.s('redirectUri')),
        _CopyRow('Callback URL', d.s('hookUrl')),
        _CopyRow('Verify token', d.s('verifyToken')),
        const SizedBox(height: 4),
        Text('وفي Webhook fields اعمل Subscribe على messages و messaging_postbacks و message_echoes في المسنجر، و messages في الإنستجرام.', style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
        const SizedBox(height: 8),
        InfoRow('نسخة الـ API', value: d.s('version')),
        InfoRow('الحالة', value: state),
        const SizedBox(height: 8),
        Align(
          alignment: AlignmentDirectional.centerStart,
          child: OutlinedButton(onPressed: () => openUrl(context, 'https://developers.facebook.com/apps/'), child: const Text('افتح developers.facebook.com ↗')),
        ),
      ]),
    );
  }

  // ---------- «صفحة Sellybot نفسها» (SiteBot.cs's store) ----------
  Widget _site(BuildContext context, Json d) {
    final s = Sb.of(context);
    final site = d.mOrNull('site');
    return Section(
      title: 'صفحة Sellybot نفسها',
      sub: 'سيلّي، المساعد اللي على الموقع، يرد كمان على رسايل صفحة Sellybot على فيسبوك وحسابها على الإنستجرام، بنفس داتا الموقع. اربطهم من هنا: ادخل بحساب فيسبوك اللي أدمن على الصفحة.',
      children: site == null
          ? [CardBox(child: Text('متجر Sellybot لسه مااتعملش (بيتعمل لوحده أول ما الموقع يفتح).', style: TextStyle(color: s.muted)))]
          : [for (final ch in ['fb', 'ig']) _siteCh(context, site.m(ch), ch)],
    );
  }

  Widget _siteCh(BuildContext context, Json x, String ch) {
    final s = Sb.of(context);
    final l = x.mOrNull('link');
    final kids = <Widget>[Text(ch == 'fb' ? '💬 صفحة فيسبوك (مسنجر)' : '📸 حساب الإنستجرام', style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)), const SizedBox(height: 8)];
    if (l != null) {
      final on = l.b('enabled');
      final warn = on && l.s('status').isNotEmpty;   // the warning in its own box under the name (as the web's renderSite)
      final st = !on
          ? const Pill('متوقف')
          : warn
              ? null
              : !l.b('subscribed')
                  ? Pill('مش مشترك في الرسايل', color: s.warn)
                  : Pill('شغال ✅', color: s.ok);
      kids.addAll([
        Wrap(spacing: 8, runSpacing: 6, crossAxisAlignment: WrapCrossAlignment.center, children: [Text(l.s('name').isEmpty ? l.s('id') : l.s('name'), style: const TextStyle(fontWeight: FontWeight.w600)), ?st]),
        if (warn) ...[const SizedBox(height: 8), LinkWarn(l.s('status'))],
        const SizedBox(height: 4),
        Text('محادثات آخر ٧ أيام: ${fmt(x.i('chats7d'))}', style: TextStyle(color: s.muted, fontSize: 13)),
        const SizedBox(height: 10),
        Wrap(spacing: 8, runSpacing: 8, children: [
          if (l.s('chatUrl').isNotEmpty) OutlinedButton(onPressed: () => openUrl(context, l.s('chatUrl')), child: const Text('افتح وجرّب')),
          BusyButton(on ? 'إيقاف' : 'تشغيل', ghost: true, onPressed: () => _siteDo(ch, 'enable', {'enabled': !on})),
          if (!l.b('subscribed')) BusyButton('اشترك في الرسايل تاني', ghost: true, onPressed: () => _siteDo(ch, 'resubscribe')),
          BusyButton('إلغاء الربط', ghost: true, danger: true, onPressed: () => _siteUnlink(ch)),
        ]),
      ]);
    } else if (x.ls('choices').isNotEmpty) {
      kids.addAll([
        Text('لقينا أكتر من واحد، اختار بتاع Sellybot:', style: TextStyle(color: s.muted, fontSize: 13)),
        const SizedBox(height: 6),
        Wrap(spacing: 8, runSpacing: 8, children: [
          for (final o in x.ls('choices')) BusyButton(o.s('name'), ghost: true, onPressed: () => _siteDo(ch, 'pick', {'id': o.s('id')})),
        ]),
      ]);
    } else if (!x.b('ready')) {
      kids.add(Text('كمّل إعدادات تطبيق Meta فوق الأول${ch == 'ig' ? ' (ومعاها Configuration ID بتاع الإنستجرام)' : ''}.', style: TextStyle(color: s.muted, fontSize: 13, height: 1.5)));
    } else {
      kids.addAll([
        Text('مش مربوط.', style: TextStyle(color: s.muted, fontSize: 13)),
        const SizedBox(height: 8),
        Align(
          alignment: AlignmentDirectional.centerStart,
          child: FilledButton(onPressed: () => _connect('api/meta-connect.ashx?start=$ch&site=1'), child: Text(ch == 'fb' ? 'اربط صفحة Sellybot' : 'اربط إنستجرام Sellybot')),
        ),
      ]);
    }
    return CardBox(child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: kids));
  }

  Future<void> _siteDo(String ch, String what, [Json extra = const {}]) async {
    await _post('site', {'do': what, 'channel': ch, ...extra});
    if (mounted) toast(context, 'تم ✓');
  }

  Future<void> _siteUnlink(String ch) async {
    final go = await confirm(context, title: 'تلغي الربط؟', body: 'المحادثات اللي اتحفظت من ${ch == 'fb' ? 'الصفحة' : 'الإنستجرام'} هتتمسح.', ok: 'الغي الربط', cancel: 'سيبه', danger: true);
    if (!go) return;
    await _post('site', {'do': 'unlink', 'channel': ch});
    if (mounted) toast(context, 'اتلغى الربط ✓');
  }

  // ---------- «الصفحات والحسابات المربوطة»: each with «فك الربط» (the user, 2026-12-14; the web's data-off, action link-off) ----------
  Future<void> _linkOff(Json l) async {
    final where = l.s('channel') == 'fb' ? 'المسنجر' : 'الإنستجرام';
    final name = l.s('name').isEmpty ? l.s('account') : l.s('name');
    final go = await confirm(context,
        title: 'تفك ربط «$name» ($where) من متجر «${l.s('store')}»؟',
        body: 'المساعد هيبطّل يرد على $where بتاعه، ورسايله اللي عندنا هتتمسح. والتاجر يقدر يربطه تاني من لوحته.',
        ok: 'افك الربط',
        cancel: 'سيبه',
        danger: true);
    if (!go) return;
    await _post('link-off', {'store': l.i('storeId'), 'channel': l.s('channel')});
    if (mounted) toast(context, 'اتفك الربط ✓');
  }

  Widget _links(BuildContext context, Json d) {
    final s = Sb.of(context);
    final rows = d.ls('links');
    return Section(
      key: linksKey,
      title: 'الصفحات والحسابات المربوطة',
      children: [
        SearchBox(hint: 'اسم المتجر أو الصفحة', initial: lq, delay: const Duration(milliseconds: 350), onChanged: (v) => _linkList(search: v)),
        ...rows.isEmpty
          ? [CardBox(child: EmptyState(lq.trim().isNotEmpty ? 'مفيش صفحات مطابقة للبحث.' : 'لسه محدش ربط صفحة أو حساب.', icon: '🔗'))]
          : [
              for (final l in rows)
                CardBox(
                  child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                    Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Expanded(
                        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                          Text(l.s('channel') == 'fb' ? '💬 مسنجر' : '📸 إنستجرام', style: TextStyle(color: s.muted, fontSize: 12.5)),
                          Text(l.s('name').isEmpty ? l.s('account') : l.s('name'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
                          Text(l.s('account'), textDirection: TextDirection.ltr, style: TextStyle(color: s.muted, fontSize: 12)),
                        ]),
                      ),
                      const SizedBox(width: 8),
                      if (!l.b('enabled'))
                        const Pill('متوقف')
                      else if (l.s('status').isEmpty)
                        Pill('شغال ✅', color: s.ok),
                    ]),
                    // the warning under the name, the card's whole width (it was a long pill beside it)
                    if (l.b('enabled') && l.s('status').isNotEmpty) ...[const SizedBox(height: 8), LinkWarn(l.s('status'))],
                    const SizedBox(height: 6),
                    InfoRow('المتجر',
                        child: Wrap(spacing: 6, crossAxisAlignment: WrapCrossAlignment.center, alignment: WrapAlignment.end, children: [
                          Text(l.s('store'), style: const TextStyle(fontWeight: FontWeight.w600)),
                          Text(l.s('slug'), textDirection: TextDirection.ltr, style: TextStyle(color: s.muted, fontSize: 12)),
                          if (l.b('ownApp')) const Pill('تطبيقه'),
                        ])),
                    InfoRow('آخر رد', value: l.s('lastAt').isEmpty ? '—' : dateTime(l.s('lastAt'))),
                    const SizedBox(height: 6),
                    Align(alignment: AlignmentDirectional.centerEnd, child: BusyButton('🔌 فك الربط', ghost: true, danger: true, onPressed: () => _linkOff(l))),
                  ]),
                ),
            ],
        PageNav(page: d.i('linksPage', 1), pages: d.i('linksPages', 1), total: d.i('linksTotal'), say: (k) => '${fmt(k)} صفحة وحساب', onGo: (pg) => _linkList(toPage: pg)),
      ],
    );
  }
}

/// a value to copy into developers.facebook.com: its label, the value (left to right), «نسخ»
class _CopyRow extends StatelessWidget {
  final String label, value;
  const _CopyRow(this.label, this.value);
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 4),
      child: Row(children: [
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(label, style: TextStyle(color: s.muted, fontSize: 12.5)),
            Text(value.isEmpty ? '—' : value, textDirection: TextDirection.ltr, style: const TextStyle(fontSize: 14, fontWeight: FontWeight.w500)),
          ]),
        ),
        if (value.isNotEmpty) IconButton(tooltip: 'نسخ', icon: const Icon(Icons.copy_rounded, size: 20), onPressed: () => copyText(context, value, 'اتنسخ ✓')),
      ]),
    );
  }
}

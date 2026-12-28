// Phase 6: «تشغيل المتاجر» and the three cards admin.html puts under «المتاجر», one tab each:
//   - «تشغيل المتاجر» (super.js): the 6 steps on api/shop-admin.ashx (key, worker, img, settings {price | tpl, open | testers | admin | on})
//   - «🚚 شركات الشحن» (ship-admin.js): api/carriers-admin.ashx {a: off | testers | jt | jt-clear}
//   - «🌐 دومين التاجر» (domain-admin.js): api/shop-domains-admin.ashx {a: save | test | clear}
//   - «🏪 أكتر من متجر للتاجر» (brands-admin.js): api/brands.ashx?admin=1 {on}
// The merchants' domains and the groups of stores are 10 a page from the server, with a search (the paging sweep, 2026-12-13):
// every call carries ?page=&q=, the POSTs too, and the answer is the page on screen (total = matching the search, all = every one).
// What is done on Cloudflare / R2 is shown to read and copy only.
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import '../wa/widgets.dart' show PageNav;
import 'page_top.dart';
import 'widgets.dart';

class ShopsSetupScreen extends StatelessWidget {
  const ShopsSetupScreen({super.key});
  @override
  Widget build(BuildContext context) => const DefaultTabController(
        length: 4,
        child: SbPage(
          title: 'تشغيل المتاجر',
          bottom: TabBar(isScrollable: true, tabAlignment: TabAlignment.start, tabs: [
            Tab(text: 'تشغيل المتاجر'),
            Tab(text: '🚚 شركات الشحن'),
            Tab(text: '🌐 دومين التاجر'),
            Tab(text: '🏪 أكتر من متجر'),
          ]),
          body: TabBarView(children: [KeepTab(_RunTab()), KeepTab(_ShipTab()), KeepTab(_DomainTab()), KeepTab(_BrandsTab())]),
        ),
      );
}

// ======================= «تشغيل المتاجر»: the 6 steps =======================
class _RunTab extends StatefulWidget {
  const _RunTab();
  @override
  State<_RunTab> createState() => _RunTabState();
}

class _RunTabState extends State<_RunTab> {
  final key = GlobalKey<LoadViewState<Json>>();
  final price = TextEditingController(), testers = TextEditingController();
  Json? over; // the answer of the last action (the whole state again), until the next load
  String shown = ''; // the Worker's key, once asked for
  bool keyOn = false;
  Json? worker;
  bool asked = false;
  final busy = <String>{};

  @override
  void dispose() {
    price.dispose();
    testers.dispose();
    super.dispose();
  }

  Future<Json> load() async {
    final d = asJson(await Api.I.get('shop-admin.ashx'));
    rememberTemplates(d);
    over = null;
    final set = d.m('settings');
    keyOn = set.b('key');
    final p = set.n('price');
    price.text = p > 0 ? (p == p.roundToDouble() ? '${p.round()}' : '$p') : '';
    testers.text = set.s('testers').split(',').where((t) => t.isNotEmpty).join(', ');
    // like the web: once there's a key, check the Worker by itself
    if (!asked && keyOn) {
      asked = true;
      Api.I.post('shop-admin.ashx', {'a': 'worker'}).then((w) {
        if (mounted) setState(() => worker = asJson(w));
      }).catchError((Object _) {});
    }
    return d;
  }

  Future<Json> post(Json body) async {
    final r = asJson(await Api.I.post('shop-admin.ashx', body));
    if (r.has('shops')) {
      rememberTemplates(r);
      if (mounted) setState(() => over = r);
    }
    return r;
  }

  /// a switch's change: off while it's saving, back where it was if it fails
  Future<void> flip(String id, Json body) async {
    setState(() => busy.add(id));
    try {
      await post(body);
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    } finally {
      if (mounted) setState(() => busy.remove(id));
    }
  }

  @override
  Widget build(BuildContext context) => LoadView<Json>(key: key, load: load, builder: (context, data, reload) => Items(_steps(context, over ?? data)));

  List<Widget> _steps(BuildContext context, Json d) {
    final s = Sb.of(context);
    final set = d.m('settings'), img = d.m('images');
    final tpls = set.ls('templates');
    final openTpl = tpls.where((t) => t.b('open')).length;
    final r2 = set.s('img') == 'r2';
    final w = worker;
    final domain = d.s('domain');

    return [
      const Section(title: 'تشغيل المتاجر', sub: 'الخطوات بالترتيب. التجار مش بيشوفوا حاجة لحد آخر خطوة.', children: []),

      // 1. the Worker
      StepCard(n: 1, ok: w != null && w.b('ok'), title: 'الـ Worker على Cloudflare', children: [
        ReadCopy('افتح Cloudflare ← Workers ← الـ Worker بتاع $domain ← Edit code، وحط آخر نسخة من deploy/store-worker/worker.js. '
            'وفي Settings ← Variables and Secrets ضيف Secret اسمه SHOP_KEY بالقيمة دي:'),
        if (shown.isNotEmpty) CopyBox(shown),
        Wrap(spacing: 8, runSpacing: 8, children: [
          if (shown.isEmpty)
            BusyButton(keyOn ? 'اعرض المفتاح' : 'اعمل مفتاح', ghost: true, onPressed: () async {
              final r = await post({'a': 'key'});
              if (mounted) {
                setState(() {
                  shown = r.s('key');
                  keyOn = true;
                });
              }
            }),
          if (keyOn)
            BusyButton('مفتاح جديد', ghost: true, onPressed: () async {
              final ok = await confirm(context, title: 'المفتاح القديم هيقف فورًا', body: 'ولازم تحط الجديد في الـ Worker.', ok: 'اعمل مفتاح جديد', cancel: 'سيبه', danger: true);
              if (!ok) return;
              final r = await post({'a': 'key', 'fresh': true});
              if (mounted) {
                setState(() {
                  shown = r.s('key');
                  worker = null;
                });
              }
            }),
          BusyButton('جرّب الاتصال', onPressed: () async {
            final r = await post({'a': 'worker'});
            if (mounted) setState(() => worker = r);
          }),
        ]),
        if (w != null)
          Note(
            w.b('ok') ? 'الـ Worker شغال ووصل لينا ✅' : 'مش تمام (${w.s('code')}): ${_cut(w.s('answer'), 200)}',
            color: w.b('ok') ? s.ok : s.err,
          ),
      ]),

      // 2. pictures on R2
      StepCard(n: 2, ok: r2, title: 'صور المتاجر على R2', children: [
        if (r2)
          const Hint('الصور الجديدة بتروح على R2.')
        else
          const ReadCopy('دلوقتي الصور على السيرفر بتاعنا. اعمل Bucket في R2 اسمه sellystore-images، واربطه بالـ Worker باسم IMAGES، وبعدين دوس هنا.'),
        Hint('على السيرفر ${fmt(img.i('disk'))}، على R2 ${fmt(img.i('r2'))}، الكل ${fmt(img.n('mb'), 1)} ميجا.'),
        Align(
          alignment: AlignmentDirectional.centerStart,
          child: BusyButton(r2 ? 'ارجع للسيرفر' : 'جرّب R2 وشغّله', ghost: true, onPressed: () => post({'a': 'img', 'mode': r2 ? 'disk' : 'r2'})),
        ),
      ]),

      // 3. the rent's price
      StepCard(n: 3, ok: set.n('price') > 0, title: 'سعر إيجار المتجر في الشهر', children: [
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Expanded(child: Field(price, 'السعر', hint: 'مثلًا 250', suffix: 'ج.م', keyboard: const TextInputType.numberWithOptions(decimal: true))),
          const SizedBox(width: 8),
          Padding(
            padding: const EdgeInsets.only(top: 6),
            child: BusyButton('احفظ', ghost: true, done: 'اتحفظ ✅', onPressed: () async {
              await post({'a': 'settings', 'price': readNumber(price.text) ?? 0});
            }),
          ),
        ]),
        const Hint('من غير سعر التاجر يقدر يجهّز متجره، بس مايقدرش يطلب الإيجار.'),
      ]),

      // 4. the templates
      StepCard(n: 4, ok: openTpl > 0, title: 'القوالب', children: [
        Column(children: [
          for (final t in tpls)
            MiniSwitch(
              title: '${tplNames[t.s('id')] ?? (t.s('name').isNotEmpty ? t.s('name') : t.s('id'))}${t.b('there') ? '' : ' (لسه)'}',
              value: t.b('open'),
              dim: !t.b('there'),
              onChanged: !t.b('there') || busy.contains('tpl:${t.s('id')}') ? null : (v) => flip('tpl:${t.s('id')}', {'a': 'settings', 'tpl': t.s('id'), 'open': v}),
            ),
        ]),
        const Hint('اللي عليه علامة بس هو اللي التاجر يقدر يختاره.'),
      ]),

      // 5. the trial's merchants
      StepCard(n: 5, ok: set.s('testers').isNotEmpty, title: 'تجار التجربة', children: [
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Expanded(child: Field(testers, 'تجار التجربة', hint: 'slug1, slug2', dir: TextDirection.ltr)),
          const SizedBox(width: 8),
          Padding(
            padding: const EdgeInsets.only(top: 6),
            child: BusyButton('احفظ', ghost: true, done: 'اتحفظ ✅', onPressed: () async {
              final v = testers.text.split(RegExp(r'[,،\s]+')).where((t) => t.isNotEmpty).join(',');
              await post({'a': 'settings', 'testers': v});
              testers.text = v.split(',').where((t) => t.isNotEmpty).join(', ');
            }),
          ),
        ]),
        const Hint('لينكات متاجرهم في Sellybot (slug) أو إيميلاتهم، بينهم فاصلة. دول بس اللي هيشوفوا «متجري».'),
        SwitchRow(
          title: 'يظهر لحسابات الأدمن كمان',
          value: set.b('admin'),
          onChanged: busy.contains('admin') ? null : (v) => flip('admin', {'a': 'settings', 'admin': v}),
        ),
      ]),

      // 6. open to every merchant
      StepCard(n: 6, ok: set.b('on'), title: 'افتحها لكل التجار', children: [
        SwitchRow(
          title: set.b('on') ? 'مفتوحة لكل التجار' : 'مقفولة: تجار التجربة بس',
          value: set.b('on'),
          onChanged: busy.contains('on')
              ? null
              : (v) async {
                  if (v && !await confirm(context, title: 'تفتح «متجري» للكل؟', body: 'كل التجار هيشوفوا «متجري» من دلوقتي.', ok: 'افتحها', cancel: 'لسه')) return;
                  await flip('on', {'a': 'settings', 'on': v});
                },
        ),
      ]),
    ];
  }
}

String _cut(String t, int n) => t.length > n ? t.substring(0, n) : t;

// ======================= «🚚 شركات الشحن» =======================
class _ShipTab extends StatefulWidget {
  const _ShipTab();
  @override
  State<_ShipTab> createState() => _ShipTabState();
}

class _ShipTabState extends State<_ShipTab> {
  final key = GlobalKey<LoadViewState<Json>>();
  final testers = TextEditingController(), account = TextEditingController(), jtKey = TextEditingController();
  Json? over;
  bool busyOff = false;

  @override
  void dispose() {
    testers.dispose();
    account.dispose();
    jtKey.dispose();
    super.dispose();
  }

  void fill(Json d) => testers.text = d.s('testers').split(',').where((t) => t.isNotEmpty).join(', ');

  Future<Json> load() async {
    final d = asJson(await Api.I.get('carriers-admin.ashx'));
    over = null;
    fill(d);
    return d;
  }

  /// every POST answers with the whole card again
  Future<void> post(Json body) async {
    final r = asJson(await Api.I.post('carriers-admin.ashx', body));
    if (mounted) setState(() => over = r);
  }

  @override
  Widget build(BuildContext context) => LoadView<Json>(key: key, load: load, builder: (context, data, reload) => Items(_items(context, over ?? data)));

  List<Widget> _items(BuildContext context, Json d) {
    final s = Sb.of(context);
    final jt = d.m('jt'), areas = d.m('areas');
    final state = d.b('off')
        ? 'مقفولة لكل المتاجر (غير تجار التجربة)'
        : d.s('plan').isNotEmpty
            ? 'مفتوحة من باقة «${d.s('plan')}»'
            : 'مفتوحة لكل متجر لوحدها: كل تاجر بيربط حسابه هو';

    return [
      Section(title: '🚚 شركات الشحن', sub: '$state.', children: [
        CardBox(
          padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 2),
          child: SwitchRow(
            title: 'اقفلها لكل المتاجر',
            value: d.b('off'),
            onChanged: busyOff
                ? null
                : (v) async {
                    setState(() => busyOff = true);
                    try {
                      await post({'a': 'off', 'off': v});
                      if (context.mounted) toast(context, 'اتحفظ ✅');
                    } catch (e) {
                      if (context.mounted) toast(context, errText(e), error: true);
                    } finally {
                      if (mounted) setState(() => busyOff = false);
                    }
                  },
          ),
        ),
      ]),

      // the companies and their numbers
      for (final x in d.ls('list'))
        CardBox(
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Row(children: [
              Expanded(child: Text(x.s('name'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15.5))),
              if (x.i('broke') > 0) Pill('${fmt(x.i('broke'))} واقف', color: s.err),
            ]),
            const SizedBox(height: 8),
            StatRow([
              MiniStat('تجار مربوطين', fmt(x.i('linked'))),
              MiniStat('شحنات ٣٠ يوم', fmt(x.i('sent'))),
              MiniStat('اتسلّم', fmt(x.i('delivered')), color: s.ok),
              MiniStat('رجع', fmt(x.i('returned'))),
              MiniStat('مش متأكدين', fmt(x.i('unsure')), color: x.i('unsure') > 0 ? s.warn : null),
              MiniStat('مناطقها عندنا', fmt(areas.i(x.s('id')))),
            ]),
          ]),
        ),

      // the trial's merchants
      Section(title: 'تجار التجربة', children: [
        CardBox(
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Expanded(child: Field(testers, 'تجار التجربة', hint: 'slug1, slug2', dir: TextDirection.ltr)),
              const SizedBox(width: 8),
              Padding(
                padding: const EdgeInsets.only(top: 6),
                child: BusyButton('احفظ', ghost: true, done: 'اتحفظ ✅', onPressed: () async {
                  await post({'a': 'testers', 'testers': testers.text.trim()});
                  if (over != null) fill(over!);
                }),
              ),
            ]),
            const SizedBox(height: 6),
            const Hint('لينكات متاجرهم في Sellybot (slug). بيشوفوها حتى لو مقفولة.'),
          ]),
        ),
      ]),

      // J&T's fallback keys, folded away
      Expand(
        title: 'J&T: مفاتيح احتياطية (اختياري، مش مطلوب)',
        trailing: jt.b('set') ? Padding(padding: const EdgeInsetsDirectional.only(end: 6), child: Pill('متسجّلة', color: s.ok)) : null,
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          const Hint('كل تاجر بيربط J&T بمفاتيحه هو. لو حطيت هنا apiAccount و privateKey لحساب معتمد عند J&T، التاجر اللي ماعندوش مفاتيح يقدر يربط بكود العميل والباسورد بس.'),
          const SizedBox(height: 8),
          Field(account, jt.s('last4').isNotEmpty ? 'apiAccount ••••${jt.s('last4')}' : 'apiAccount', dir: TextDirection.ltr, keyboard: TextInputType.number),
          const SizedBox(height: 8),
          Field(jtKey, 'privateKey', obscure: true, dir: TextDirection.ltr),
          const SizedBox(height: 10),
          Wrap(spacing: 8, runSpacing: 8, children: [
            BusyButton('احفظ', ghost: true, done: 'اتحفظ ✅', onPressed: () async {
              await post({'a': 'jt', 'account': account.text.trim(), 'key': jtKey.text.trim()});
              account.clear();
              jtKey.clear();
            }),
            if (jt.b('set'))
              BusyButton('امسحها', ghost: true, danger: true, onPressed: () async {
                final ok = await confirm(context, title: 'تمسح مفاتيح J&T؟', body: 'التجار اللي رابطين J&T بالمفاتيح دي من غير مفاتيحهم هيقفوا.', ok: 'امسحها', cancel: 'سيبها', danger: true);
                if (!ok) return;
                await post({'a': 'jt-clear'});
                if (context.mounted) toast(context, 'اتحفظ ✅');
              }),
          ]),
          if (jt.s('hook').isNotEmpty) ...[
            const SizedBox(height: 10),
            const Hint('عنوان إشعاراتها (للحساب ده بس):'),
            const SizedBox(height: 4),
            CopyBox(jt.s('hook')),
          ],
        ]),
      ),
    ];
  }
}

// ======================= «🌐 دومين التاجر» =======================
class _DomainTab extends StatefulWidget {
  const _DomainTab();
  @override
  State<_DomainTab> createState() => _DomainTabState();
}

class _DomainTabState extends State<_DomainTab> {
  final key = GlobalKey<LoadViewState<Json>>();
  final token = TextEditingController(), zone = TextEditingController(), target = TextEditingController();
  Json? over, test;
  // the domains' page and search: every call carries them
  int page = 1, seq = 0;
  String q = '';
  bool paging = false;
  final top = GlobalKey();

  Map<String, String> get _q => {'page': '$page', if (q.trim().isNotEmpty) 'q': q.trim()};

  @override
  void dispose() {
    token.dispose();
    zone.dispose();
    target.dispose();
    super.dispose();
  }

  Future<Json> load() async {
    final d = asJson(await Api.I.get('shop-domains-admin.ashx', q: _q));
    over = null;
    page = d.i('page', 1);
    target.text = d.s('target').isNotEmpty ? d.s('target') : d.s('suggest');
    return d;
  }

  /// another page or another search: only the list changes (what's typed in the boxes stays); the old page stays while it loads
  Future<void> list({bool turn = false}) async {
    final my = ++seq;
    setState(() => paging = true);
    try {
      final r = asJson(await Api.I.get('shop-domains-admin.ashx', q: _q));
      if (!mounted || my != seq) return;
      setState(() {
        over = r;
        page = r.i('page', 1);
        paging = false;
      });
      if (turn) pageTop(top);
    } catch (e) {
      if (!mounted || my != seq) return;
      setState(() => paging = false);
      toast(context, errText(e), error: true);
    }
  }

  Future<Json> post(Json body) async {
    final r = asJson(await Api.I.post('shop-domains-admin.ashx', body, q: _q));
    ++seq;
    if (mounted) setState(() => over = r);
    return r;
  }

  @override
  Widget build(BuildContext context) => LoadView<Json>(key: key, load: load, builder: (context, data, reload) => Items(_items(context, over ?? data)));

  List<Widget> _items(BuildContext context, Json d) {
    final s = Sb.of(context);
    final t = test;
    final cname = d.s('target').isNotEmpty ? d.s('target') : d.s('suggest');
    return [
      Section(
        title: '🌐 دومين التاجر (Cloudflare for SaaS)',
        sub: d.b('set') ? 'مفتوح للتجار: كل تاجر يقدر يربط دومينه من «بيانات المتجر» في «متجري».' : 'مقفول: التجار مش شايفينه لحد ما تكتب الثلاثة تحت.',
        children: [
          CardBox(
            child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              Field(token, d.s('token').isNotEmpty ? 'API token ••••${d.s('token')}' : 'API token', obscure: true, dir: TextDirection.ltr),
              const SizedBox(height: 8),
              Field(zone, d.s('zone').isNotEmpty ? 'Zone ID ••••${d.s('zone')}' : 'Zone ID', dir: TextDirection.ltr),
              const SizedBox(height: 8),
              Field(target, 'CNAME target', hint: d.s('suggest'), dir: TextDirection.ltr),
              const SizedBox(height: 10),
              Wrap(spacing: 8, runSpacing: 8, children: [
                BusyButton('احفظ', ghost: true, done: 'اتحفظ ✅', onPressed: () async {
                  await post({'a': 'save', 'token': token.text.trim(), 'zone': zone.text.trim(), 'target': target.text.trim()});
                  token.clear();
                  zone.clear();
                  final n = over ?? <String, dynamic>{};
                  target.text = n.s('target').isNotEmpty ? n.s('target') : n.s('suggest');
                  if (mounted) setState(() => test = null);
                }),
                BusyButton('جرّب', ghost: true, onPressed: () async {
                  final r = await post({'a': 'test'});
                  final res = r.m('result');
                  if (!mounted || !context.mounted) return;
                  setState(() => test = res);
                  toast(context, res.b('ok') ? 'Cloudflare ردّت ✅' : 'Cloudflare مارّدتش', error: !res.b('ok'));
                }),
                if (d.s('token').isNotEmpty)
                  BusyButton('امسح الـ token', ghost: true, danger: true, onPressed: () async {
                    final ok = await confirm(context, title: 'تمسح مفتاح Cloudflare؟', body: 'الدومينات المربوطة هتفضل شغالة، بس مش هنقدر نضيف أو نشيّك.', ok: 'امسحه', cancel: 'سيبه', danger: true);
                    if (!ok) return;
                    await post({'a': 'clear'});
                    if (!mounted || !context.mounted) return;
                    setState(() => test = null);
                    toast(context, 'اتحفظ ✅');
                  }),
              ]),
              if (t != null) ...[
                const SizedBox(height: 10),
                Note(
                  t.b('ok')
                      ? '✅ الـ token شغال.${t.s('fallback').isNotEmpty ? ' الـ fallback origin: ${t.s('fallback')} (${t.s('fallbackStatus')})' : ' لسه مفيش fallback origin على الـ zone.'}'
                      : '❌ ${t.s('why')}',
                  color: t.b('ok') ? s.ok : s.err,
                ),
              ],
            ]),
          ),
        ],
      ),

      // what's done once on Cloudflare: to read and copy
      Expand(
        title: 'اللي يتعمل مرة واحدة على Cloudflare',
        sub: 'مكانها الكمبيوتر: اقراها وانسخها من هنا.',
        child: ReadCopy([
          '١. في zone الـ sellystore.online: Custom Hostnames (SSL/TLS) وفعّل Cloudflare for SaaS.',
          '٢. سجل fallback origin من غير سيرفر: AAAA fallback 100:: (Proxied)، واختاره «Fallback Origin».',
          '٣. سجل الـ CNAME اللي التجار بيشاوروا عليه: CNAME $cname → fallback.sellystore.online (Proxied).',
          '٤. Workers Routes: ضيف */* على الـ Worker بتاع المتاجر (جنب *.sellystore.online/*).',
          '٥. API token بصلاحية Zone · SSL and Certificates · Edit على الـ zone دي بس، والـ Zone ID من صفحة Overview.',
        ].join('\n')),
      ),

      // the merchants' domains, 10 a page; the search goes to the server and starts at page 1
      if (d.i('all') > 0 || d.ls('list').isNotEmpty)
        Section(key: top, title: 'الدومينات', children: [
          SearchBox(
            hint: 'الدومين أو اسم المتجر أو اللينك',
            initial: q,
            delay: const Duration(milliseconds: 350),
            onChanged: (v) {
              q = v;
              page = 1;
              list();
            },
          ),
          if (paging) const LinearProgressIndicator(minHeight: 2),
          if (d.ls('list').isEmpty) const CardBox(child: EmptyState('مفيش دومين بالاسم ده', icon: '🔍')),
          for (final x in d.ls('list')) _DomainCard(x, key: ValueKey('dm-${x.s('host')}')),
          PageNav(
            page: d.i('page', 1),
            pages: d.i('pages', 1),
            total: d.has('total') ? d.i('total') : d.ls('list').length,
            say: (k) => '${fmt(k)} دومين',
            onGo: (p) {
              page = p;
              list(turn: true);
            },
          ),
        ]),
    ];
  }
}

class _DomainCard extends StatelessWidget {
  final Json x;
  const _DomainCard(this.x, {super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final st = x.s('status');
    final pill = switch (st) {
      'adding' => Pill('بيتضاف', color: s.warn),
      'live' => Pill('شغال', color: s.ok),
      _ => Pill('مستني السجلات', color: s.warn),
    };
    final host = x.s('main').isNotEmpty ? x.s('main') : x.s('host');
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          Expanded(child: Text(x.s('name'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15))),
          pill,
        ]),
        Align(alignment: AlignmentDirectional.centerStart, child: ltr(x.s('slug'), style: TextStyle(color: s.muted, fontSize: 12.5))),
        const SizedBox(height: 6),
        Align(alignment: AlignmentDirectional.centerStart, child: ltr('$host${x.b('apex') ? '' : ' (subdomain)'}', select: true, style: const TextStyle(fontWeight: FontWeight.w600))),
        if (x.s('err').isNotEmpty) Align(alignment: AlignmentDirectional.centerStart, child: ltr(x.s('err'), style: TextStyle(color: s.err, fontSize: 12.5), select: true)),
        const SizedBox(height: 4),
        Text('آخر مرة: ${x.s('checked').isNotEmpty ? dateTime(x.s('checked')) : '—'}', style: TextStyle(color: s.muted, fontSize: 12.5)),
      ]),
    );
  }
}

// ======================= «🏪 أكتر من متجر للتاجر» =======================
class _BrandsTab extends StatefulWidget {
  const _BrandsTab();
  @override
  State<_BrandsTab> createState() => _BrandsTabState();
}

class _BrandsTabState extends State<_BrandsTab> {
  final key = GlobalKey<LoadViewState<Json>>();
  Json? over;
  bool busy = false, paging = false;
  // the groups' page and search: every call carries them
  int page = 1, seq = 0;
  String q = '';
  final top = GlobalKey();

  Map<String, String> get _q => {'admin': '1', 'page': '$page', if (q.trim().isNotEmpty) 'q': q.trim()};

  Future<Json> load() async {
    final d = asJson(await Api.I.get('brands.ashx', q: _q));
    over = null;
    page = d.i('page', 1);
    return d;
  }

  /// another page or another search; the old page stays while it loads
  Future<void> list({bool turn = false}) async {
    final my = ++seq;
    setState(() => paging = true);
    try {
      final r = asJson(await Api.I.get('brands.ashx', q: _q));
      if (!mounted || my != seq) return;
      setState(() {
        over = r;
        page = r.i('page', 1);
        paging = false;
      });
      if (turn) pageTop(top);
    } catch (e) {
      if (!mounted || my != seq) return;
      setState(() => paging = false);
      toast(context, errText(e), error: true);
    }
  }

  Future<void> turn(bool on) async {
    setState(() => busy = true);
    try {
      final r = asJson(await Api.I.post('brands.ashx', {'on': on}, q: _q));
      if (!mounted) return;
      ++seq;
      setState(() => over = r);
      toast(context, on ? 'اتفتح للتجار ✅' : 'اتقفل');
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  @override
  Widget build(BuildContext context) => LoadView<Json>(key: key, load: load, builder: (context, data, reload) => Items(_items(context, over ?? data)));

  List<Widget> _items(BuildContext context, Json d) {
    final groups = d.ls('groups');
    return [
      Section(
        title: '🏪 أكتر من متجر للتاجر',
        sub: 'التاجر اللي عنده براند تاني يفتح متجر جديد من حسابه («متجر جديد» في قايمة حسابه)، ويتنقل بينهم من غير ما يسجّل دخول تاني. '
            'المتجر التاني بيشتغل على تجربة وباقة المتجر الأساسي ورصيده، وإيجار «متجري» لكل متجر لوحده. لحد ${fmt(d.i('max'))} متاجر للتاجر.',
        children: [
          CardBox(
            padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 2),
            child: SwitchRow(
              title: d.b('on') ? 'مفتوح للتجار' : 'مقفول: محدش يقدر يفتح متجر تاني (اللي اتعمل بيفضل يتنقل عادي)',
              value: d.b('on'),
              onChanged: busy ? null : turn,
            ),
          ),
        ],
      ),
      if (groups.isEmpty && d.i('all') == 0 && q.trim().isEmpty)
        const CardBox(child: EmptyState('لسه مفيش تاجر عنده أكتر من متجر.', icon: '🏪'))
      else
        // every group, 10 a page; the search goes to the server and starts at page 1
        Column(key: top, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          SearchBox(
            hint: 'اسم المتجر أو اللينك أو الإيميل',
            initial: q,
            delay: const Duration(milliseconds: 350),
            onChanged: (v) {
              q = v;
              page = 1;
              list();
            },
          ),
          SizedBox(height: 12, child: paging ? const Align(alignment: Alignment.center, child: LinearProgressIndicator(minHeight: 2)) : null),
          if (groups.isEmpty) const CardBox(child: EmptyState('مفيش تاجر بالاسم ده.', icon: '🔍')),
          for (final (i, g) in groups.indexed) ...[if (i > 0) const SizedBox(height: 12), _GroupCard(g, key: ValueKey('bg-${g.i('main')}'))],
          PageNav(
            page: d.i('page', 1),
            pages: d.i('pages', 1),
            total: d.has('total') ? d.i('total') : groups.length,
            say: (k) => '${fmt(k)} تاجر',
            onGo: (p) {
              page = p;
              list(turn: true);
            },
          ),
        ]),
    ];
  }
}

class _GroupCard extends StatelessWidget {
  final Json g;
  const _GroupCard(this.g, {super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final stores = g.ls('stores');
    final main = stores.where((x) => x.b('main')).firstOrNull;
    final others = stores.where((x) => !x.b('main')).toList();
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text('المتجر الأساسي', style: TextStyle(color: s.muted, fontSize: 12.5)),
        Text(main?.s('name') ?? '(اتمسح)', style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
        if (main != null)
          Align(
            alignment: AlignmentDirectional.centerStart,
            child: ltr([main.s('slug'), main.s('email')].where((t) => t.isNotEmpty).join(' · '), style: TextStyle(color: s.muted, fontSize: 12.5), maxLines: 1),
          ),
        const Divider(height: 18),
        Text('المتاجر التانية', style: TextStyle(color: s.muted, fontSize: 12.5)),
        for (final x in others)
          Padding(
            padding: const EdgeInsets.only(top: 6),
            child: Row(children: [
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(x.s('name'), style: const TextStyle(fontWeight: FontWeight.w600)),
                  ltr(x.s('slug'), style: TextStyle(color: s.muted, fontSize: 12.5)),
                ]),
              ),
              x.s('plan').isNotEmpty ? Pill(x.s('plan'), color: s.ok) : const Pill('من غير باقة'),
            ]),
          ),
      ]),
    );
  }
}

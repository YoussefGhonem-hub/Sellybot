// /m/shop-ads: «قياس الإعلانات» (desk.js V.ads + api.js «القياس من السيرفر», 2026-12-03: a page of its own, the owner couldn't find it):
//   - the pixels: settings.pixel {meta, tiktok, snap, ga}; «احفظ» = POST {a:"settings", settings:{pixel}} (ShopLook.CleanSettings checks each)
//   - «القياس من السيرفر» for Meta and TikTok (ShopAds.cs): GET ?a=ads, POST ads-save {net, token, test, on} / ads-test {net} / ads-del {net}
//   - the catalogue links (/feed/facebook.csv, /feed/google.xml)
//   - «الإعلانات جابت كام»: the report's sources for the last 30 days (GET ?a=report); «التقرير كله» = /m/reports?p=srcs
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import '../catalog/paged_list.dart';
import 'common.dart';

class AdsScreen extends StatelessWidget {
  const AdsScreen({super.key});
  @override
  Widget build(BuildContext context) => StateView(fresh: true, title: 'أدوات التتبع', builder: (context, st) => _Ads(st: st));
}

class _Ads extends StatefulWidget {
  final Json st;
  const _Ads({required this.st});
  @override
  State<_Ads> createState() => _AdsState();
}

// the same words as api.js (EV, ST, HOW)
const _ev = {'Purchase': 'شراء', 'CompletePayment': 'شراء', 'InitiateCheckout': 'فتح صفحة الطلب', 'AddToCart': 'حط في السلة', 'ViewContent': 'شاف منتج', 'test': 'تجربة'};
const _how = {
  'meta': ['افتح Events Manager على فيسبوك، واختار الـ Pixel بتاعك.', 'ادخل Settings، وانزل لـ Conversions API، ودوس Generate access token.', 'انسخ التوكن والصقه هنا. ولو عايز تجرّب: من تبويب Test events انسخ الكود اللي زي TEST12345.'],
  'tiktok': ['افتح TikTok Ads Manager، ثم Tools ثم Events، واختار الـ Pixel بتاعك.', 'ادخل Settings، وفي Events API دوس Generate Access Token.', 'انسخ التوكن والصقه هنا. ولو عايز تجرّب: من Test events انسخ الكود.'],
};
// the sources that are a social page or an ad (desk.js AD_SRC)
final _adSrc = RegExp('فيسبوك|إنستجرام|تيك توك|جوجل|سناب|يوتيوب');

class _AdsState extends State<_Ads> {
  bool dirty = false;
  late final px = {for (final k in ['meta', 'tiktok', 'snap', 'ga']) k: TextEditingController(text: widget.st.m('settings').m('pixel').s(k))};
  // «القياس من السيرفر»
  Json? ad;
  String adErr = '';
  final tok = {'meta': TextEditingController(), 'tiktok': TextEditingController()};
  final test = {'meta': TextEditingController(), 'tiktok': TextEditingController()};
  final on = <String, bool>{};
  // what the ads brought
  List<List>? srcs;
  String repErr = '';

  @override
  void initState() {
    super.initState();
    loadAds();
    final t = DateTime.now();
    shopGet('report', {'from': isoDay(t.subtract(const Duration(days: 29))), 'to': isoDay(t)}).then((r) {
      if (mounted) setState(() => srcs = r.l('srcs').whereType<List>().toList());
    }).catchError((Object e) {
      if (mounted) setState(() => repErr = errText(e));
    });
  }

  Future<void> loadAds() async {
    try {
      final r = await shopGet('ads');
      if (mounted) setState(() => take(r));
    } catch (e) {
      if (mounted) setState(() => adErr = errText(e));
    }
  }

  void take(Json r) {
    ad = r;
    adErr = '';
    for (final n in r.ls('nets')) {
      test[n.s('net')]?.text = n.s('test');
      on[n.s('net')] = n.b('on');
    }
  }

  void mark() {
    if (!dirty) setState(() => dirty = true);
  }

  Future<void> save() async {
    await shopPost('settings', {
      'settings': {
        'pixel': {for (final e in px.entries) e.key: e.value.text.trim()},
      },
    });
    if (!mounted) return;
    // what the server kept (a number that isn't a pixel's is left out)
    final p = ShopState.I.settings.m('pixel');
    for (final e in px.entries) {
      e.value.text = p.s(e.key);
    }
    setState(() => dirty = false);
    toast(context, 'اتحفظ ✅');
    loadAds();   // «القياس من السيرفر» shows the pixel
  }

  @override
  Widget build(BuildContext context) {
    final url = widget.st.s('url');
    Widget f(String k, String label, {String? hint, int max = 40, bool digits = false}) =>
        Field(px[k]!, label, hint: hint, maxLength: max, dir: TextDirection.ltr, keyboard: digits ? TextInputType.number : TextInputType.text, onChanged: (_) => mark());
    return LeaveGuard(
      dirty: dirty,
      child: SbPage(
        title: 'أدوات التتبع',
        fab: dirty ? SaveFab(onSave: save) : null,
        body: Items([
          FormCard(
            title: 'أدوات التتبع',
            sub: 'حط رقم الـ Pixel بتاع إعلاناتك، فالمنصة تعرف مين شاف منتج، ومين حط في السلة، ومين اشترى، وتوصّل إعلانك للي هيشتري. كل واحد اختياري، وبيظهروا في صفحة الخصوصية في متجرك.',
            children: [
              f('meta', 'Meta Pixel', max: 20, digits: true),
              f('tiktok', 'TikTok Pixel', max: 30),
              f('snap', 'Snapchat Pixel'),
              f('ga', 'Google Analytics', hint: 'G-XXXXXXX', max: 20),
            ],
          ),
          _server(context),
          FormCard(title: 'Product Feed و Google Merchant', sub: 'لينك بيتحدّث لوحده، تحطه في مدير التجارة عند فيسبوك أو في Google Merchant.', children: [
            CopyLine('$url/feed/facebook.csv', label: 'فيسبوك وإنستجرام'),
            CopyLine('$url/feed/google.xml', label: 'Google Shopping'),
          ]),
          _got(context),
        ]),
      ),
    );
  }

  // ---------------------------------------------------------------- «القياس من السيرفر»

  Widget _server(BuildContext context) {
    final s = Sb.of(context), a = ad, d = a?.m('day') ?? const <String, dynamic>{};
    return FormCard(
      title: 'Conversion API (القياس من السيرفر)',
      sub: 'لما المتصفح يمنع الـ Pixel (برامج منع الإعلانات، أو الآيفون)، الشراء بيتحسب برضه: السيرفر بيبعت نفس الحدث بنفس رقمه، فبيتحسب مرة واحدة. بيبعت رقم الزبون واسمه ومدينته متشفّرين، وصفحة الخصوصية في متجرك بتقول كده وهو شغال.',
      children: a == null
          ? [adErr.isEmpty ? const Center(child: Padding(padding: EdgeInsets.all(12), child: CircularProgressIndicator())) : Hint(adErr, color: s.err)]
          : [
              for (final n in a.ls('nets')) _net(context, n),
              const SubHead('آخر 24 ساعة'),
              Hint('اتبعت ${fmt(d.i('ok'))} · مستني ${fmt(d.i('wait') + d.i('sending'))} · ماوصلش ${fmt(d.i('failed'))}'),
              if (a.ls('sends').isEmpty)
                const Hint('لسه مااتبعتش حاجة.')
              else
                PagedList(items: a.ls('sends'), gap: 0, say: (n) => '${fmt(n)} إرسال', row: _send),   // all the server gives (25), 10 a page (api.js adSends)
            ],
    );
  }

  Widget _net(BuildContext context, Json n) {
    final s = Sb.of(context), net = n.s('net'), name = n.s('name'), isOn = n.b('on'), err = n.s('err'), linked = n.b('linked');
    final (label, color) = !isOn
        ? (linked ? 'مقفول' : 'مش مربوط', s.muted)
        : err.isNotEmpty
            ? ('فيه مشكلة', s.err)
            : n.s('ok').isNotEmpty
                ? ('شغال', s.ok)
                : ('شغال، لسه مابعتش', s.info);
    return Container(
      padding: const EdgeInsets.all(12),
      decoration: BoxDecoration(borderRadius: BorderRadius.circular(12), border: Border.all(color: isOn && err.isNotEmpty ? s.err.withValues(alpha: .45) : s.line)),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          Expanded(child: Text(name, style: const TextStyle(fontSize: 15.5, fontWeight: FontWeight.w700))),
          Pill(label, color: color),
        ]),
        const SizedBox(height: 6),
        n.s('pixel').isNotEmpty
            ? Hint('الـ Pixel: ${n.s('pixel')}')
            : Hint('اكتب رقم $name Pixel في «أدوات التتبع» فوق واحفظ الأول.', color: s.warn),
        Theme(
          data: Theme.of(context).copyWith(dividerColor: Colors.transparent),
          child: ExpansionTile(
            tilePadding: EdgeInsets.zero,
            childrenPadding: const EdgeInsetsDirectional.only(start: 4, bottom: 6),
            title: const Text('إزاي تجيب التوكن', style: TextStyle(fontSize: 14, fontWeight: FontWeight.w600)),
            children: [
              for (final (i, t) in (_how[net] ?? const <String>[]).indexed)
                Padding(padding: const EdgeInsets.only(bottom: 4), child: Hint('${fmt(i + 1)}. $t')),
            ],
          ),
        ),
        Field(tok[net]!, 'التوكن (Access token)',
            obscure: true,
            dir: TextDirection.ltr,
            maxLength: 800,
            hint: linked ? '••••${n.s('last4')} (سيبه فاضي عشان يفضل)' : 'الصقه هنا',
            helper: 'بيتحفظ متشفّر، ومابيظهرش تاني.'),
        const SizedBox(height: 8),
        Field(test[net]!, 'كود التجربة (اختياري)', dir: TextDirection.ltr, maxLength: 40, hint: 'TEST12345', helper: 'لزرار «جرّب» بس، عشان التجربة ماتتحسبش زيارة حقيقية.'),
        SwitchRow(title: 'ابعت من السيرفر لـ $name', value: on[net] ?? false, onChanged: (v) => setState(() => on[net] = v)),
        if (err.isNotEmpty && isOn)
          Hint('$err${n.s('errAt').isNotEmpty ? ' (${ago(n.s('errAt'))})' : ''}', color: s.err)
        else if (n.s('ok').isNotEmpty)
          Hint('آخر مرة اتبعت: ${ago(n.s('ok'))}'),
        const SizedBox(height: 8),
        Btns([
          BusyButton('احفظ', onPressed: () async {
            final r = await shopPost('ads-save', {'net': net, 'token': tok[net]!.text.trim(), 'test': test[net]!.text.trim(), 'on': on[net] ?? false});
            tok[net]!.clear();
            if (!mounted) return;
            setState(() => take(r));
            toast(this.context, 'اتحفظ ✅');
          }),
          if (linked)
            BusyButton('جرّب', ghost: true, onPressed: () async {
              final r = await shopPost('ads-test', {'net': net});
              if (!mounted) return;
              setState(() => take(r));
              toast(this.context, r.b('sent') ? 'وصل ✅ شوفه في Test events' : 'ماوصلش: ${r.s('why')}', error: !r.b('sent'));
            }),
          if (linked)
            BusyButton('افصله', ghost: true, danger: true, onPressed: () async {
              if (!await confirm(context, title: 'تفصل القياس من السيرفر لـ $name؟', body: 'التوكن هيتمسح.', ok: 'افصله', danger: true)) return;
              final r = await shopPost('ads-del', {'net': net});
              if (mounted) setState(() => take(r));
            }),
        ]),
      ]),
    );
  }

  Widget _send(BuildContext context, Json x) {
    final s = Sb.of(context), st = x.s('state');
    final (label, color) = switch (st) {
      'ok' => ('وصل', s.ok),
      'wait' => ('هيتبعت تاني', s.warn),
      'sending' => ('بيتبعت', s.info),
      'failed' => ('ماوصلش', s.err),
      'off' => ('اتلغى', s.muted),
      _ => (st, s.muted),
    };
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 6),
      child: Row(children: [
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text('${_ev[x.s('name')] ?? x.s('name')} · ${x.s('net') == 'meta' ? 'Meta' : 'TikTok'}', style: const TextStyle(fontWeight: FontWeight.w600)),
            Hint('${ago(x.s('at'))}${x.s('err').isNotEmpty && st != 'ok' ? ' · ${x.s('err')}' : ''}'),
          ]),
        ),
        const SizedBox(width: 8),
        Pill(label, color: color),
      ]),
    );
  }

  // ---------------------------------------------------------------- what the ads brought

  Widget _got(BuildContext context) {
    final l = srcs, s = Sb.of(context);
    num n(List g, int i) => g.length > i && g[i] is num ? g[i] as num : 0;
    final List<Widget> kids;
    if (l == null) {
      kids = [repErr.isEmpty ? const Center(child: Padding(padding: EdgeInsets.all(12), child: CircularProgressIndicator())) : Hint(repErr, color: s.err)];
    } else if (l.isEmpty) {
      kids = [const EmptyState('مفيش أوردرات في آخر 30 يوم لسه.', icon: '🧭')];
    } else {
      final ads = l.where((g) => _adSrc.hasMatch('${g[0]}'));
      kids = [
        KpiGrid([
          Kpi(label: 'أوردرات من السوشيال والإعلانات', value: fmt(ads.fold<num>(0, (a, g) => a + n(g, 1)))),
          Kpi(label: 'مبيعاتهم', value: money(ads.fold<num>(0, (a, g) => a + n(g, 2)))),
          Kpi(label: 'كل الأوردرات', value: fmt(l.fold<num>(0, (a, g) => a + n(g, 1)))),
        ]),
        Column(children: [
          for (final g in l.take(8))
            Padding(
              padding: const EdgeInsets.symmetric(vertical: 6),
              child: Row(children: [
                Expanded(child: Text('${g[0]}', style: const TextStyle(fontWeight: FontWeight.w600))),
                Hint('${fmt(n(g, 1))} أوردر · ${money(n(g, 2))} · اتسلّم ${fmt(n(g, 3))}'),
              ]),
            ),
        ]),
      ];
    }
    return FormCard(
      title: 'تتبع نتائج الحملات الإعلانية',
      sub: 'الأوردرات في آخر 30 يوم، حسب الزبون جه منين. اللي داخل من إعلان بيتحسب على المنصة بتاعته.',
      trailing: TextButton(onPressed: () => context.push('/m/reports?p=srcs'), child: const Text('التقرير كله')),
      children: kids,
    );
  }
}

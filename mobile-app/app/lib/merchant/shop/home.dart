// /m/shop-home: «المتجر», the web's «متجري» frame and home (shop-admin/app.js head(), V.home, rentCard, SB.wizard, SB.fill,
// G.acts.preview / publish / submit / unsubmit / noteOk, seasons.js tipLine). The first time (no biz yet) it is «أهلًا بيك في متجرك الجديد».
//   GET  shop.ashx?a=state · ?a=home · ?a=sea
//        home (ShopOwner.Home + ShopVisits): today / week / month {orders, sales, visitors, visits, views, carts, checkouts, webOrders,
//        cancelled, returned, seen: [{id, name, im, views, carts, sold}] (top 5), from: [[label, n]]}, days, top, low, now (visitors in
//        the last 5 minutes), yday {visitors, visits, orders, sales}, waits {fresh, ship, today, returns, back}
//   POST {a: preview {share} | diff | publish {note} | submit | unsubmit | note-ok | info | template | cat-ready | fill | settings | seen | look | sea-seen}
import 'dart:typed_data';

import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/config.dart';
import '../../core/sales.dart';
import '../../ui/files.dart';
import '../../ui/kit.dart';
import '../../ui/web_screen.dart';
import '../base/store_switch.dart';
import 'clinic.dart';
import 'common.dart';

class ShopHomeScreen extends StatefulWidget {
  const ShopHomeScreen({super.key});
  @override
  State<ShopHomeScreen> createState() => _ShopHomeScreenState();
}

class _ShopHomeScreenState extends State<ShopHomeScreen> {
  Json? home, sea;
  String span = 'week';

  @override
  void initState() {
    super.initState();
    _extras();
  }

  Future<void> _extras() async {
    // a clinic needs no «بتبيع إيه؟» (app.js SB.open): its kind is set by itself
    final st0 = ShopState.I.value;
    if (st0.b('clinic') && st0.s('biz').isEmpty) {
      try {
        await shopPost('info', {'biz': 'other'});
        await ShopState.I.load();
      } catch (_) {}
    }
    try {
      final h = await shopGet('home');
      if (mounted) setState(() => home = h);
    } catch (_) {}
    try {
      final s = await shopGet('sea');
      if (mounted) setState(() => sea = s);
    } catch (_) {}
  }

  Future<void> refresh() async {
    await ShopState.I.load();
    await _extras();
  }

  /// opens a screen, then the state and the numbers again (a step may be done now, an order shipped)
  Future<void> go(String path) async {
    await context.push(path);
    if (!mounted) return;
    ShopState.I.load().catchError((Object _) => <String, dynamic>{});
    shopGet('home').then((h) {
      if (mounted) setState(() => home = h);
    }).catchError((Object _) {});
  }

  /// the first screen is done (info, template, cat-ready were sent): the state again, then «اختار شكل متجرك» (app.js wzGo)
  Future<void> started() async {
    final again = await ShopState.I.load();
    if (!mounted) return;
    toast(context, 'متجرك اتعمل ✅');
    if (again.ss('templates').length > 1) go('/m/shop-templates?first=1');
  }

  @override
  Widget build(BuildContext context) => ValueListenableBuilder<Json>(
        valueListenable: ShopState.I,
        builder: (context, st, _) => SbPage(
          title: st.b('clinic') ? (st.s('name').isEmpty ? 'عيادتي' : st.s('name')) : st.isEmpty || st.s('biz').isEmpty ? 'متجري' : st.s('name'),
          actions: [if (st.isNotEmpty && st.s('biz').isNotEmpty) IconButton(tooltip: 'معاينة خاصة', icon: const Icon(Icons.visibility_outlined), onPressed: () => previewSheet(context))],
          body: StateView(
            fresh: true,
            builder: (context, st) => st.s('biz').isEmpty && !st.b('clinic')
                ? _Wizard(onDone: started)
                : RefreshIndicator(onRefresh: refresh, child: Items([const StoreBar(), ..._items(context, st), const StoreBar(single: true)])),   // the merchant's stores (store_switch.dart)
          ),
        ),
      );

  List<Widget> _items(BuildContext context, Json st) {
    final steps = st.ls('steps');
    final must = steps.where((x) => x.b('must') && !x.b('done')).toList();
    final status = st.s('status');
    final w = st.m('waiting'), c = st.m('counts'), wt = home?.m('waits') ?? const <String, dynamic>{};
    if (st.b('clinic')) {
      return [
        _Head(st: st, onGo: go),
        for (final n in _notes(context, st)) clinicCard(n)!,
        ?clinicCard(rentCard(context, st, go)),
        if (status != 'live' || must.isNotEmpty) _Steps(st: st, onStep: (x) => goStep(context, x, go)),
        ClinicHome(st: st, onGo: go),
      ];
    }
    return [
      _Head(st: st, onGo: go),
      ..._notes(context, st),
      if (sea?.mOrNull('tip') != null) _seaTip(context, sea!.m('tip'), sea!.s('today')),
      ?rentCard(context, st, go),
      ?_limits(st),
      if (status != 'live' || must.isNotEmpty) _Steps(st: st, onStep: (x) => goStep(context, x, go)),
      if (st.mOrNull('menu') != null && st.m('menu').i('scans') == 0)
        RcCard(emoji: '🍽️', title: 'المنيو بتاعك جاهز، بلينك وكود QR', sub: 'اتعمل لوحده من منتجاتك. اطبع الكود وحطّه على الترابيزات.', onTap: () => go('/m/shop-menu')),
      if (w.i('pays') > 0)
        RcCard(emoji: '💸', tone: 'y', title: plural(w.i('pays'), 'صورة تحويل مستنية مراجعتك', 'صورتين تحويل مستنيين مراجعتك', 'صور تحويل مستنية مراجعتك', 'صورة تحويل مستنية مراجعتك'), onTap: () => go('/m/orders?st=pay')),
      if (w.i('returns') > 0)
        RcCard(emoji: '↩️', tone: 'y', title: plural(w.i('returns'), 'طلب استرجاع مستني ردك', 'طلبين استرجاع مستنيين ردك', 'طلبات استرجاع مستنية ردك', 'طلب استرجاع مستني ردك'), onTap: () => go('/m/returns')),
      if (c.i('newOrders') > 0)
        RcCard(emoji: '🧾', tone: 'y', title: plural(c.i('newOrders'), 'أوردر واحد مستنيك', 'أوردرين مستنيينك', 'أوردرات مستنياك', 'أوردر مستنيك'), sub: 'راجعهم وأكّدهم.', onTap: () => go('/m/orders?st=todo')),
      if (wt.i('ship') > 0)
        RcCard(
          emoji: '🚚',
          tone: 'y',
          title: plural(wt.i('ship'), 'أوردر متأكد مستني يتشحن', 'أوردرين متأكدين مستنيين يتشحنوا', 'أوردرات متأكدة مستنية تتشحن', 'أوردر متأكد مستني يتشحن'),
          sub: wt.i('today') > 0 ? '${plural(wt.i('today'), 'واحد منهم', 'اتنين منهم', 'منهم', 'منهم')} الزبون اختار يستلمه النهارده.' : null,
          onTap: () => go('/m/orders?st=ship'),
        ),
      if (wt.i('back') > 0)
        RcCard(
          emoji: '📦',
          tone: 'y',
          title: plural(wt.i('back'), 'أوردر رجع من الشحن', 'أوردرين رجعوا من الشحن', 'أوردرات رجعت من الشحن', 'أوردر رجع من الشحن'),
          sub: 'أول ما يوصلك دوس «وصلتني» عشان الكمية ترجع للمخزون.',
          onTap: () => go('/m/returns?st=back'),
        ),
      if (home != null) _numbers(context),
      if (home != null) ..._seen(context),
      ..._ranks(context),
      _Menu(st: st, onGo: go),
    ];
  }

  // ---------- what the admin said, what waits for them ----------
  List<Widget> _notes(BuildContext context, Json st) {
    final status = st.s('status');
    final note = st.s('reviewNote');
    final pend = [st.s('pendName'), if (st.s('pendSlug').isNotEmpty) '${st.s('pendSlug')}.${st.s('domain')}'].where((x) => x.isNotEmpty).join('، ');
    return [
      if (note.isNotEmpty && status == 'draft') RcCard(emoji: '📝', tone: 'bad', title: 'ملاحظات الإدارة على متجرك', sub: note),
      if (note.isNotEmpty && status == 'live')
        RcCard(
          emoji: '📝',
          tone: 'bad',
          title: 'الإدارة مارضيتش بالتغيير اللي طلبته',
          sub: note,
          action: BusyButton('تمام', ghost: true, onPressed: () async {
            await shopPost('note-ok');
            await ShopState.I.load();
          }),
        ),
      if (status == 'closed') RcCard(emoji: '🔒', tone: 'bad', title: 'متجرك مقفول من الإدارة', sub: st.s('closeNote')),
      if (status == 'review') RcCard(emoji: '⏳', tone: 'y', title: 'الإدارة بتراجع متجرك', sub: 'اتبعت ${ago(st.s('submittedAt'))}. تقدر تكمّل تعديل المنتجات عادي.'),
      if (pend.isNotEmpty) RcCard(emoji: '⏳', tone: 'y', title: 'تغيير الاسم أو اللينك مستني موافقة الإدارة', sub: pend),
      // a new logo on an open store waits for the admin too (ShopOwner.Publish sets ReviewChange); the web shows only the name and the link
      if (pend.isEmpty && st.b('reviewChange') && status == 'live') const RcCard(emoji: '⏳', tone: 'y', title: 'تغيير اللوجو مستني موافقة الإدارة'),
    ];
  }

  Widget? _limits(Json st) {
    final l = st.m('limits'), c = st.m('counts'), o = <String>[];
    if (c.i('products') >= l.i('products') * .9) o.add('${fmt(c.i('products'))} منتج من ${fmt(l.i('products'))}');
    if (st.l('cats').length >= l.i('cats') * .9) o.add('${fmt(st.l('cats').length)} قسم من ${fmt(l.i('cats'))}');
    if (l.i('mb') >= l.i('maxMb') * .9) o.add('${fmt(l.i('mb'))} ميجا صور من ${fmt(l.i('maxMb'))}');
    if (o.isEmpty) return null;
    return RcCard(emoji: '📏', tone: 'y', title: 'متجرك قرب من الحد', sub: '${o.join('، ')}. امسح اللي مش محتاجه أو كلّمنا.');
  }

  // ---------- seasons.js: a line two weeks before a season ----------
  Widget _seaTip(BuildContext context, Json t, String today) {
    final begun = t.s('from').compareTo(today) <= 0;
    return RcCard(
      emoji: seasonEmoji(t.s('k')),
      tone: 'g',
      title: begun ? '${t.s('ar')} بدأ' : '${t.s('ar')} قرب: ${t.b('lunar') ? 'متوقع ' : ''}${dayWords(t.s('from'))}',
      sub: 'لبّس متجرك شكل ${t.s('ar')}: ألوان ورسومات وتهنئة جاهزين، وبيختفي لوحده بعد الموسم.',
      action: Btns([
        FilledButton(
          onPressed: () {
            shopPost('sea-seen', {'k': t.s('k')}).catchError((Object _) => <String, dynamic>{});
            setState(() => sea = {...?sea, 'tip': null});
            go('/m/shop-seasons');
          },
          child: const Text('جهّزه'),
        ),
        BusyButton('مش دلوقتي', ghost: true, onPressed: () async {
          await shopPost('sea-seen', {'k': t.s('k')});
          if (mounted) setState(() => sea = {...?sea, 'tip': null});
        }),
      ]),
    );
  }

  // ---------- «أرقام المتجر» (?a=home) ----------
  Widget _numbers(BuildContext context) {
    final s = home!.m(span);
    final visitors = s.i('visitors');
    final conv = visitors > 0 ? s.i('webOrders') / visitors * 100 : 0.0;
    final extra = [if (s.i('cancelled') > 0) '${fmt(s.i('cancelled'))} ملغي', if (s.i('returned') > 0) '${fmt(s.i('returned'))} مرتجع'].join('، ');
    // «امبارح» beside today's numbers, «زائرين دلوقتي» (the last 5 minutes) beside the title
    final yd = span == 'today' ? home!.mOrNull('yday') : null, now = home!.i('now');
    final nowPill = now <= 0
        ? null
        : Tooltip(message: 'اللي فتحوا المتجر في آخر 5 دقايق', child: Pill('● ${plural(now, 'زائر واحد', 'زائرين', 'زوار', 'زائر')} دلوقتي', color: Sb.of(context).ok));
    return FormCard(title: 'أرقام المتجر', trailing: nowPill, children: [
      Seg<String>(items: const [('today', 'النهارده'), ('week', '7 أيام'), ('month', '30 يوم')], value: span, onChanged: (v) => setState(() => span = v)),
      KpiGrid([
        Kpi(label: 'الطلبات', value: fmt(s.i('orders')), sub: extra.isNotEmpty ? extra : yd != null ? 'امبارح ${fmt(yd.i('orders'))}' : null),
        Kpi(label: 'المبيعات', value: money(s.n('sales')), sub: 'من غير الملغي والمرتجع'),
        Kpi(label: 'الزوار', value: fmt(visitors), sub: '${fmt(s.i('visits'))} زيارة${yd != null ? ' · امبارح ${fmt(yd.i('visitors'))}' : ''}'),
        Kpi(label: 'من كل 100 زائر', value: fmt(conv, 1), sub: 'طلبوا'),
      ]),
      if (visitors > 0)
        Column(children: [
          for (final x in [('زاروا المتجر', visitors), ('شافوا منتج', s.i('views')), ('حطّوا في السلة', s.i('carts')), ('بدأوا الطلب', s.i('checkouts')), ('طلبوا', s.i('webOrders'))])
            Padding(
              padding: const EdgeInsets.symmetric(vertical: 4),
              child: Row(children: [
                SizedBox(width: 110, child: Text(x.$1, style: const TextStyle(fontSize: 13.5))),
                Expanded(child: Bar(((x.$2 / visitors).clamp(0, 1) * 100).toDouble(), height: 8)),
                SizedBox(width: 44, child: Text(fmt(x.$2), textAlign: TextAlign.end, style: const TextStyle(fontWeight: FontWeight.w600))),
              ]),
            ),
        ])
      else
        const Hint('الأرقام بتبدأ من أول زيارة. ابعت لينك متجرك لحد وشوف.'),
    ]);
  }

  // ---------- «الأكتر مشاهدة» and «الزوار جم منين» of the span shown (app.js seenCard / fromCard, ShopVisits.More) ----------
  String get _spanTxt => const {'today': 'النهارده', 'week': 'آخر 7 أيام', 'month': 'آخر 30 يوم'}[span] ?? '';

  List<Widget> _seen(BuildContext context) {
    final sp = home!.m(span);
    final seen = sp.ls('seen');
    final from = sp.l('from').whereType<List>().where((x) => x.length > 1).toList();
    final s = Sb.of(context);
    // seen a lot, bought by nobody
    final cold = seen.where((x) => x.i('views') >= 20 && x.i('sold') == 0).firstOrNull;
    final mx = from.fold<num>(1, (a, x) => x[1] is num && (x[1] as num) > a ? x[1] as num : a);
    // a link's end, left to right inside the Arabic line
    final lri = String.fromCharCode(0x2066), pdi = String.fromCharCode(0x2069);
    return [
      if (seen.isNotEmpty)
        FormCard(title: 'الأكتر مشاهدة', sub: '$_spanTxt: كام مرة اتفتح، وكام مرة اتحط في السلة، وكام قطعة اتباعت.', children: [
          for (final x in seen)
            InkWell(
              onTap: () => go('/m/products/${x.i('id')}'),
              child: Row(children: [
                _Thumb(x.s('im')),
                const SizedBox(width: 10),
                Expanded(child: Text(x.s('name'), maxLines: 2, overflow: TextOverflow.ellipsis)),
                const SizedBox(width: 8),
                Column(crossAxisAlignment: CrossAxisAlignment.end, children: [
                  Tooltip(message: 'اتفتح', child: Text('👀 ${fmt(x.i('views'))}', style: const TextStyle(fontWeight: FontWeight.w600))),
                  Tooltip(message: 'في السلة · اتباع', child: Text('🛒 ${fmt(x.i('carts'))} · ✅ ${fmt(x.i('sold'))}', style: TextStyle(color: s.muted, fontSize: 13))),
                ]),
              ]),
            ),
          if (cold != null) Hint('💡 «${cold.s('name')}» اتفتح ${plural(cold.i('views'), 'مرة', 'مرتين', 'مرات', 'مرة')} ومحدش اشتراه. جرّب صور أوضح، أو سعر أحسن، أو عرض عليه.'),
        ]),
      if (from.isNotEmpty)
        FormCard(title: 'الزوار جم منين', sub: '$_spanTxt: كل زيارة جديدة، من اللينك اللي الزائر داس عليه.', children: [
          for (final x in from)
            Row(children: [
              Expanded(flex: 4, child: Text('${x[0]}', maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontSize: 13.5))),
              const SizedBox(width: 8),
              Expanded(flex: 5, child: Bar(((x[1] is num ? x[1] as num : 0) / mx * 100).clamp(3, 100).toDouble(), height: 8)),
              SizedBox(width: 44, child: Text(fmt(x[1] is num ? x[1] as num : 0), textAlign: TextAlign.end, style: const TextStyle(fontWeight: FontWeight.w600))),
            ]),
          Hint('عايز تعرف إعلان معيّن جاب كام؟ حط في آخر لينكه $lri?utm_source=flyer$pdi (أي اسم بالإنجليزي)، وهيظهر هنا بالاسم ده.'),
        ]),
    ];
  }

  List<Widget> _ranks(BuildContext context) {
    if (home == null) return const [];
    final top = home!.ls('top'), low = home!.ls('low');
    final s = Sb.of(context);
    return [
      if (top.isNotEmpty)
        FormCard(title: 'الأكتر مبيعًا في 30 يوم', children: [
          for (final x in top)
            InkWell(
              onTap: () => go('/m/products/${x.i('id')}'),
              child: Row(children: [
                Expanded(child: Text(x.s('name'), maxLines: 1, overflow: TextOverflow.ellipsis)),
                Text('${fmt(x.i('n'))} قطعة', style: const TextStyle(fontWeight: FontWeight.w600)),
                const SizedBox(width: 10),
                Text(money(x.n('sum')), style: TextStyle(color: s.muted, fontSize: 13)),
              ]),
            ),
        ]),
      if (low.isNotEmpty)
        FormCard(title: 'قرّب يخلص', children: [
          for (final x in low)
            InkWell(
              onTap: () => go('/m/products/${x.i('id')}'),
              child: Row(children: [
                Expanded(child: Text(x.s('name'), maxLines: 1, overflow: TextOverflow.ellipsis)),
                Text(x.i('stock') > 0 ? 'باقي ${fmt(x.i('stock'))}' : 'خلص', style: TextStyle(fontWeight: FontWeight.w600, color: x.i('stock') > 0 ? null : s.err)),
              ]),
            ),
        ]),
    ];
  }
}

/// a product's small picture in «الأكتر مشاهدة» (its first picture's small copy), or the empty frame
class _Thumb extends StatelessWidget {
  final String path;
  const _Thumb(this.path);
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final empty = Container(width: 40, height: 40, decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(9)), child: Icon(Icons.image_outlined, color: s.muted, size: 19));
    if (path.isEmpty) return empty;
    return ClipRRect(borderRadius: BorderRadius.circular(9), child: Image.network(ShopState.I.img(path), width: 40, height: 40, fit: BoxFit.cover, errorBuilder: (_, _, _) => empty));
  }
}

String seasonEmoji(String k) =>
    const {'ramadan': '🌙', 'eidfitr': '🎈', 'eidadha': '🐑', 'blackfriday': '🏷️', 'valentine': '❤️', 'mothersday': '💐', 'school': '✏️', 'shamnessim': '🥚', 'summer': '☀️', 'newyear': '🎆'}[k] ?? '🎉';

// ---------------------------------------------------------------- the top: name, status, link, preview, publish

/// the status pill (app.js head(): PILL, and «موقوف» / «شغال ببلاش» from the rent)
(String, String) statusPill(Json st) {
  final sv = st.m('service'), status = st.s('status');
  if (status == 'live' && !st.b('open')) return (sv.s('free').isNotEmpty && sv.s('until').isEmpty ? 'موقوف: الأيام المجانية خلصت' : 'موقوف: الإيجار خلص', 'bad');
  if (status == 'live' && sv.b('inFree') && !sv.b('on')) return ('شغال ببلاش لحد ${dateTime(sv.s('free'))}', 'y');
  return switch (status) { 'review' => ('الإدارة بتراجعه', 'y'), 'live' => ('شغال', 'ok'), 'closed' => ('مقفول من الإدارة', 'bad'), _ => ('لسه ماتنشرش', 'g') };
}

class _Head extends StatelessWidget {
  final Json st;
  final Future<void> Function(String) onGo;
  const _Head({required this.st, required this.onGo});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final p = statusPill(st);
    final url = st.s('url');
    final host = url.replaceFirst(RegExp(r'^https?://'), '').replaceFirst(RegExp(r'/$'), '');
    final logo = st.m('draft').s('logo');
    final status = st.s('status');
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          Container(
            width: 52,
            height: 52,
            clipBehavior: Clip.antiAlias,
            alignment: Alignment.center,
            decoration: BoxDecoration(color: s.soft, shape: BoxShape.circle, border: Border.all(color: s.line)),
            child: logo.isNotEmpty
                ? Image.network(ShopState.I.img(logo), fit: BoxFit.contain, errorBuilder: (_, _, _) => Text(initial(st.s('name'))))
                : Text(initial(st.s('name')), style: TextStyle(fontSize: 22, fontWeight: FontWeight.w700, color: s.brand)),
          ),
          const SizedBox(width: 12),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(st.s('name'), style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w700)),
              const SizedBox(height: 4),
              Pill(p.$1, color: toneColor(context, p.$2)),
            ]),
          ),
        ]),
        const SizedBox(height: 12),
        Container(
          padding: const EdgeInsetsDirectional.fromSTEB(12, 4, 4, 4),
          decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(12)),
          child: Row(children: [
            Icon(Icons.public_rounded, size: 18, color: s.muted),
            const SizedBox(width: 6),
            Expanded(child: InkWell(onTap: () => openUrl(context, url), child: Text(host, textDirection: TextDirection.ltr, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.brand, fontWeight: FontWeight.w600)))),
            IconButton(tooltip: 'انسخ اللينك', icon: const Icon(Icons.copy_rounded, size: 20), onPressed: () => copyText(context, url, 'اتنسخ')),
            IconButton(tooltip: 'QR', icon: const Icon(Icons.qr_code_2_rounded, size: 22), onPressed: () => qrSheet(context, url, st.s('name'))),
            IconButton(tooltip: 'شارك', icon: const Icon(Icons.ios_share_rounded, size: 20), onPressed: () => shareText(context, url)),
          ]),
        ),
        const SizedBox(height: 12),
        Btns([
          OutlinedButton.icon(onPressed: () => previewSheet(context), icon: const Icon(Icons.visibility_outlined, size: 19), label: const Text('معاينة خاصة')),
          if (status == 'live')
            st.b('dirty')
                ? FilledButton(onPressed: () => publishFlow(context), child: const Text('انشر التعديلات'))
                : Row(mainAxisSize: MainAxisSize.min, children: [Icon(Icons.check_circle_rounded, color: s.ok, size: 18), const SizedBox(width: 4), Text('كل حاجة منشورة', style: TextStyle(color: s.ok, fontWeight: FontWeight.w600))])
          else if (status == 'review')
            BusyButton('رجّعه للتعديل', ghost: true, done: 'رجع للتعديل.', onPressed: () => shopPost('unsubmit'))
          else if (status != 'closed')
            FilledButton(onPressed: () => submitFlow(context, onGo), child: const Text('ابعته للمراجعة')),
        ]),
      ]),
    );
  }
}

Future<void> qrSheet(BuildContext context, String url, String name) => showModalBottomSheet<void>(
      context: context,
      builder: (c) => SafeArea(
        child: Padding(
          padding: const EdgeInsets.fromLTRB(24, 4, 24, 20),
          child: Column(mainAxisSize: MainAxisSize.min, children: [
            QrBox(url, size: 220),
            const SizedBox(height: 12),
            Hint('اطبعه على الكيس أو الكارت. الزبون يصوّره بالموبايل يفتحله $name.'),
            const SizedBox(height: 12),
            OutlinedButton.icon(onPressed: () => shareText(c, url), icon: const Icon(Icons.ios_share_rounded), label: const Text('شارك اللينك')),
          ]),
        ),
      ),
    );

/// «معاينة خاصة» (G.acts.preview): the draft only the owner sees, the published store, or a 24-hour link for someone else
Future<void> previewSheet(BuildContext context) async {
  final st = ShopState.I.value;
  final pick = await pickFrom<String>(context, title: 'معاينة خاصة', items: [
    'draft',
    if (st.b('everLive')) 'live',
    'share',
  ], label: (v) => switch (v) { 'draft' => '👁️ المسودة: إنت بس اللي شايف النسخة دي', 'live' => '🌐 المنشور: ده اللي الزباين شايفينه دلوقتي', _ => '🔗 لينك لحد تاني (شغال 24 ساعة)' });
  if (pick == null || !context.mounted) return;
  try {
    if (pick == 'share') {
      final r = await shopPost('preview', {'share': true});
      if (context.mounted) await copyText(context, r.s('url'), 'اتنسخ. اللينك شغال 24 ساعة.');
      return;
    }
    final r = await shopPost('preview');
    // ?f=1 carries the token in the address (ShopPages.StartPreview), so the web view needs no cookie of the store's own site
    if (context.mounted) openWeb(context, '${r.s('url')}?f=1${pick == 'live' ? '&live=1' : ''}', 'معاينة خاصة');
  } catch (e) {
    if (context.mounted) toast(context, errText(e), error: true);
  }
}

/// «انشر التعديلات» (G.acts.publish): what will change (diff), a name for the version, then publish
Future<void> publishFlow(BuildContext context) async {
  List<String> list;
  try {
    list = (await shopPost('diff')).ss('list');
  } catch (e) {
    if (context.mounted) toast(context, errText(e), error: true);
    return;
  }
  if (!context.mounted) return;
  final note = TextEditingController();
  await showModalBottomSheet<void>(
    context: context,
    isScrollControlled: true,
    builder: (c) => Padding(
      padding: EdgeInsets.fromLTRB(20, 0, 20, MediaQuery.of(c).viewInsets.bottom + 20),
      child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text('انشر التعديلات', style: Theme.of(c).textTheme.titleMedium),
        const SizedBox(height: 8),
        const Text('دي الحاجات اللي هتتغيّر قدام الزباين:'),
        const SizedBox(height: 6),
        for (final x in list.isEmpty ? ['تعديلات بسيطة'] : list) Padding(padding: const EdgeInsets.symmetric(vertical: 2), child: Text('• $x')),
        const SizedBox(height: 10),
        Field(note, 'اسم للنسخة (اختياري)', hint: 'مثلًا: شكل رمضان', maxLength: 60),
        const Hint('المنتجات والأسعار والعروض بتنزل لوحدها أول ما تحفظها. ده نشر الشكل بس، وتقدر ترجع لأي نسخة قديمة.'),
        const SizedBox(height: 12),
        BusyButton('انشر دلوقتي', expand: true, onPressed: () async {
          await shopPost('publish', {'note': note.text.trim()});
          if (c.mounted) Navigator.pop(c);
          if (context.mounted) toast(context, 'اتنشر ✅');
        }),
      ]),
    ),
  );
}

/// «ابعته للمراجعة» (G.acts.submit): the required steps first, then «متأكد؟»
Future<void> submitFlow(BuildContext context, Future<void> Function(String) onGo) async {
  final st = ShopState.I.value;
  final left = st.ls('steps').where((x) => x.b('must') && !x.b('done')).toList();
  if (left.isNotEmpty) {
    await showModalBottomSheet<void>(
      context: context,
      builder: (c) => SafeArea(
        child: Padding(
          padding: const EdgeInsets.fromLTRB(16, 0, 16, 16),
          child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Text('فاضل كام خطوة', style: Theme.of(c).textTheme.titleMedium),
            const SizedBox(height: 4),
            const Text('قبل ما الإدارة تراجع متجرك، كمّل دول:'),
            const SizedBox(height: 8),
            for (final x in left)
              _StepRow(x, onTap: () {
                Navigator.pop(c);
                goStep(context, x, onGo);
              }),
          ]),
        ),
      ),
    );
    return;
  }
  if (!await confirm(context, title: 'ابعته للمراجعة', body: 'هنراجع متجرك ونفتحه للزباين في أقرب وقت. تبعته دلوقتي؟', ok: 'ابعته', cancel: 'لسه')) return;
  try {
    await shopPost('submit');
    if (context.mounted) toast(context, 'اتبعت ✅ هنراجعه ونرد عليك.');
  } catch (e) {
    if (context.mounted) toast(context, errText(e), error: true);
  }
}

/// where a step goes (app.js goStep): the rent, WhatsApp, or the screen of its tab
void goStep(BuildContext context, Json x, Future<void> Function(String) onGo) {
  final tab = x.s('tab'), k = x.s('k');
  if (tab == 'plan') {
    rentGo(context, onGo);
    return;
  }
  if (tab == 'doctors' || tab == 'bookset' || (tab == 'info' && ShopState.I.value.b('clinic'))) {
    openWeb(context, 'dashboard.html#shop/$tab', tab == 'doctors' ? 'الدكاترة' : tab == 'info' ? 'بيانات العيادة' : 'إعدادات الحجز');
    return;
  }
  final path = switch (tab) {
    'wa' => '/m/wa',
    'book' => '/m/shop/bookings',
    'look' => k == 'biz' ? '/m/shop-templates' : '/m/shop-look?g=$k',
    'cats' => '/m/categories',
    'products' => '/m/products/0',
    'nopic' => '/m/products?st=nopic',   // «ارفع صور منتجاتك»: the products with no picture (ShopOwner.Steps «pics»)
    'ship' => '/m/ship',
    'pages' => '/m/shop-pages',
    _ => '/m/shop-info',
  };
  onGo(path);
}

// ---------------------------------------------------------------- the rent

/// G.acts.rent: the checks, then the plan's own request form with kind "shop"
void rentGo(BuildContext context, Future<void> Function(String) onGo) {
  if (noSales) {   // the phone: the plan and usage only, no rent to pay (../../core/sales.dart)
    onGo('/m/plan');
    return;
  }
  final s = ShopState.I.service;
  if (s.b('inPlan') || s.b('admin')) return toast(context, 'المتجر جوه باقتك.');
  if (s.b('pending')) return toast(context, 'طلبك مستني موافقة الإدارة.');
  if (s.n('price') <= 0) return toast(context, 'سعر المتجر لسه ماتحددش. كلّمنا.', error: true);
  onGo('/m/plan?kind=shop');
}

/// rentCard(): the 8 states of the rent
Widget? rentCard(BuildContext context, Json st, Future<void> Function(String) onGo) {
  final s = st.m('service');
  if (s.b('admin')) return null;
  Widget? b(String t) => noSales ? null : FilledButton(onPressed: () => rentGo(context, onGo), child: Text(t));
  String days(int n) => plural(n, 'يوم واحد', 'يومين', 'أيام', 'يوم');
  final gl = days((s.i('graceDays') + s.i('days')).clamp(1, 9999));
  final price = s.n('price');
  if (s.b('inPlan')) return const RcCard(emoji: '✅', tone: 'ok', title: 'المتجر جوه باقتك', sub: 'شغال طول ما باقتك شغالة.');
  if (s.b('pending')) {
    final more = s.b('inFree') && !s.b('on')
        ? ' المتجر مفتوح ببلاش لحد ${dateTime(s.s('free'))}.'
        : s.b('grace')
            ? ' المتجر لسه فاتح $gl.'
            : st.s('status') == 'live' && !st.b('open')
                ? ' المتجر مقفول قدام الزباين لحد ما نفعّله.'
                : '';
    return RcCard(emoji: '⏳', tone: 'y', title: 'طلب الإيجار مستني موافقة الإدارة', sub: 'بنراجع التحويل ونفعّله.$more');
  }
  if (s.b('grace')) return RcCard(emoji: '⚠️', tone: 'bad', title: 'إيجار المتجر خلص', sub: 'المتجر لسه فاتح $gl، وبعدها بيقفل قدام الزباين لحد ما تجدّد.', action: b('جدّد دلوقتي'));
  if (s.b('on')) {
    final soon = s.i('days') <= 7;
    return RcCard(emoji: soon ? '⏰' : '✅', tone: soon ? 'y' : 'ok', title: 'إيجار المتجر شغال لحد ${date(s.s('until'))}', sub: 'باقي ${days(s.i('days').clamp(0, 9999))}.', action: soon ? b('جدّد') : null);
  }
  if (s.b('inFree')) {
    final h = s.i('hoursLeft');
    final left = h < 24 ? plural(h.clamp(1, 9999), 'ساعة واحدة', 'ساعتين', 'ساعات', 'ساعة') : days(h ~/ 24) + (h % 24 > 0 ? ' و${plural(h % 24, 'ساعة', 'ساعتين', 'ساعات', 'ساعة')}' : '');
    return RcCard(
      emoji: '🎁',
      tone: h <= 12 ? 'bad' : 'y',
      title: 'متجرك مفتوح ببلاش لحد ${dateTime(s.s('free'))}',
      sub: noSales ? 'باقي $left.' : 'باقي $left. بعدها بيتقفل على الزباين لحد ما تدفع الإيجار${price > 0 ? ' (${money(price)} في الشهر)' : ''}. الشهر بيبدأ بعد الأيام المجانية، فادفع بدري ومش هتخسر حاجة.',
      action: price > 0 ? b('ادفع الإيجار') : null,
    );
  }
  if (s.s('until').isNotEmpty) {
    return RcCard(emoji: '🔒', tone: 'bad', title: 'المتجر مقفول قدام الزباين', sub: 'الإيجار خلص ${date(s.s('until'))}. كل منتجاتك وأوردراتك محفوظة ${fmt(s.i('keepDays'))} يوم من يوم ما خلص.', action: b('رجّعه شغال'));
  }
  if (s.s('free').isNotEmpty) {
    return RcCard(emoji: '🔒', tone: 'bad', title: 'المتجر مقفول قدام الزباين', sub: 'الأيام المجانية خلصت ${dateTime(s.s('free'))}. ${noSales ? '' : 'ادفع الإيجار ويرجع يفتح أول ما نتأكد من التحويل. '}كل منتجاتك وأوردراتك محفوظة.', action: price > 0 ? b('ادفع وافتحه') : null);
  }
  return RcCard(
    emoji: '🎁',
    tone: 'g',
    title: 'أول 3 أيام بعد فتح متجرك ببلاش',
    sub: noSales
        ? 'جهّزه وابعته للمراجعة، ولما نفتحه هيفضل مفتوح 3 أيام ببلاش.'
        : price > 0
        ? 'جهّزه وابعته للمراجعة، ولما نفتحه هيفضل مفتوح 3 أيام ببلاش. بعدها ${money(price)} في الشهر عشان يفضل مفتوح للزباين.'
        : 'جهّزه وابعته للمراجعة، ولما نفتحه هيفضل مفتوح 3 أيام ببلاش. سعر الشهر لسه ماتحددش، كلّمنا.',
    action: price > 0 ? b('ادفع بدري') : null,
  );
}

// ---------------------------------------------------------------- «خطوات تجهيز المتجر»

class _Steps extends StatelessWidget {
  final Json st;
  final void Function(Json) onStep;
  const _Steps({required this.st, required this.onStep});
  @override
  Widget build(BuildContext context) {
    final steps = st.ls('steps');
    final done = steps.where((x) => x.b('done')).length;
    final must = steps.where((x) => x.b('must') && !x.b('done')).length;
    final fill = !st.b('clinic') && st.s('status') != 'live' && steps.any((x) => !x.b('done') && const ['logo', 'contact', 'social', 'ship', 'legal'].contains(x.s('k')));
    final selly = st.s('status') != 'live' && st.s('selly').isNotEmpty && steps.any((x) => !x.b('done'));
    final s = Sb.of(context);
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          Expanded(child: Text(st.b('clinic') ? 'خطوات تجهيز العيادة' : 'خطوات تجهيز المتجر', style: const TextStyle(fontSize: 16.5, fontWeight: FontWeight.w700))),
          Text('${fmt(done)} من ${fmt(steps.length)}', style: const TextStyle(fontWeight: FontWeight.w700)),
        ]),
        const SizedBox(height: 8),
        ClipRRect(borderRadius: BorderRadius.circular(99), child: LinearProgressIndicator(value: steps.isEmpty ? 0 : done / steps.length, minHeight: 7, color: s.ok, backgroundColor: s.line)),
        if (fill) ...[
          const SizedBox(height: 12),
          CardBox(
            color: s.soft,
            onTap: () => fillFlow(context),
            child: const Row(children: [
              Text('✨', style: TextStyle(fontSize: 22)),
              SizedBox(width: 10),
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text('جهّزلي متجري من حسابي', style: TextStyle(fontWeight: FontWeight.w700)),
                  Hint('نملالك الموبايل والواتساب واللوجو والشحن من حسابك في Sellybot ومن معلومات البوت، وانت تراجع كل حاجة قبل ما تتحفظ.'),
                ]),
              ),
              Icon(Icons.chevron_left_rounded),
            ]),
          ),
        ],
        // «💬 قولها لسيلّي» (ShopByChat.cs): سيلّي on Sellybot's WhatsApp fills the open steps from the owner's own words;
        // st.selly = that number while سيلّي answers on it
        if (selly) ...[
          const SizedBox(height: 10),
          CardBox(
            color: s.soft,
            onTap: () => openWhatsApp(context, st.s('selly'), 'عايز أكمّل متجري، فاضل إيه؟'),
            child: const Row(children: [
              Text('💬', style: TextStyle(fontSize: 22)),
              SizedBox(width: 10),
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text('قولها لسيلّي على الواتساب', style: TextStyle(fontWeight: FontWeight.w700)),
                  Hint('اكتبله مثلًا «الشحن 50 لكل المحافظات» أو ابعتله لينك صفحتك أو صورة اللوجو، وهو يحطها في متجرك على طول.'),
                ]),
              ),
              Icon(Icons.chevron_left_rounded),
            ]),
          ),
        ],
        const SizedBox(height: 6),
        for (final x in steps) _StepRow(x, onTap: () => onStep(x)),
        if (must == 0 && st.s('status') == 'draft') ...[
          const SizedBox(height: 8),
          FilledButton(onPressed: () => submitFlow(context, (p) async => context.push(p)), child: const Text('خلصت المطلوب: ابعته للمراجعة')),
        ],
      ]),
    );
  }
}

class _StepRow extends StatelessWidget {
  final Json x;
  final VoidCallback onTap;
  const _StepRow(this.x, {required this.onTap});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final done = x.b('done');
    return InkWell(
      onTap: onTap,
      borderRadius: BorderRadius.circular(10),
      child: Padding(
        padding: const EdgeInsets.symmetric(vertical: 9),
        child: Row(children: [
          Icon(done ? Icons.check_circle_rounded : Icons.radio_button_unchecked_rounded, color: done ? s.ok : s.muted, size: 22),
          const SizedBox(width: 10),
          Expanded(child: Text(x.s('t'), style: TextStyle(color: done ? s.muted : s.ink, decoration: done ? TextDecoration.lineThrough : null))),
          if (x.b('must') && !done) Padding(padding: const EdgeInsetsDirectional.only(end: 4), child: Pill('مطلوب', color: s.err)),
          if (!done) Icon(Icons.chevron_left_rounded, color: s.muted),
        ]),
      ),
    );
  }
}

// ---------------------------------------------------------------- «✨ جهّزلي متجري من حسابي» (SB.fill)

const _fillFrom = {'acct': 'من حسابك', 'bot': 'من معلومات البوت'};
const _fillWhy = {
  'limit': 'رصيد باقتك خلص، فماقريناش معلومات البوت.',
  'plan': 'باقتك محتاجة تتجدد عشان نقرا معلومات البوت.',
  'off': 'قراية معلومات البوت مش متاحة دلوقتي.',
  'none': 'البوت لسه مالوش معلومات نقرا منها الشحن والمواعيد.',
};

Future<void> fillFlow(BuildContext context) async {
  // the server reads the bot's knowledge with Claude: it can take a few seconds
  showDialog<void>(context: context, barrierDismissible: false, builder: (_) => const Center(child: CircularProgressIndicator()));
  Json r;
  try {
    r = await shopPost('fill');
  } catch (e) {
    if (context.mounted) {
      Navigator.of(context, rootNavigator: true).pop();
      toast(context, errText(e), error: true);
    }
    return;
  }
  if (!context.mounted) return;
  Navigator.of(context, rootNavigator: true).pop();
  final list = r.ls('list');
  final why = r.s('why');
  if (list.isEmpty) {
    toast(context, _fillWhy.containsKey(why) ? '${_fillWhy[why]} ومالقيناش حاجة تانية نملاها من حسابك.' : 'مالقيناش حاجة جديدة نملاها من حسابك. كمّل الخطوات بإيدك.', error: why == 'limit');
    return;
  }
  final done = await openPage<bool>(context, _FillScreen(r));
  if (done == true) await ShopState.I.load().catchError((Object _) => <String, dynamic>{});
}

class _FillScreen extends StatefulWidget {
  final Json r;
  const _FillScreen(this.r);
  @override
  State<_FillScreen> createState() => _FillScreenState();
}

class _FillScreenState extends State<_FillScreen> {
  late final rows = [for (final x in widget.r.ls('list')) (x: x, on: ValueNotifier(true), c: TextEditingController(text: x.s('v')))];

  @override
  void dispose() {
    for (final r in rows) {
      r.on.dispose();
      r.c.dispose();
    }
    super.dispose();
  }

  Future<void> apply() async {
    final use = rows.where((r) => r.on.value && r.c.text.trim().isNotEmpty).toList();
    if (use.isEmpty) throw ApiError(400, 'none', 'علّم على حاجة واحدة على الأقل.');
    final st = ShopState.I;
    final s0 = st.settings;
    final set = <String, dynamic>{};
    Json? look;
    List<int>? logoBytes;
    for (final r in use) {
      final k = r.x.s('k'), v = r.c.text.trim();
      if (k == 'logo') {
        // the chat's logo (api/logo.ashx) becomes the store's: fetched, then uploaded as a store picture (900 px, PNG)
        final d = await Api.I.bytes('${Config.base}/${r.x.s('v')}');
        final p = await resizeImage(Uint8List.fromList(d.bytes), maxSide: 900, png: true);
        final img = await uploadPicture(p, alt: st.value.s('name'));
        logoBytes = p.bytes;
        look = {...(look ?? st.draft), 'logo': img.s('path')};
        continue;
      }
      if (k == 'color') {
        look = {...(look ?? st.draft), 'color': v};
        continue;
      }
      final parts = k.split('.');
      final val = RegExp(r'^ship\.(fee|freeOver)$').hasMatch(k) || k == 'returnsDays' ? (readNumber(v) ?? 0) : v;
      if (parts.length > 1) {
        set[parts[0]] = {...s0.m(parts[0]), ...asJson(set[parts[0]]), parts[1]: val};
      } else {
        set[parts[0]] = val;
      }
    }
    if (set.isNotEmpty) await shopPost('settings', {'settings': set});
    if (set.containsKey('ship')) await shopPost('seen', {'k': 'shipSeen'});
    if (look != null) {
      if (look.s('logo').isNotEmpty && look.s('color').isEmpty && logoBytes != null) {
        try {
          final c = await logoColorOf(Uint8List.fromList(logoBytes));
          if (c.isNotEmpty) look = {...look, 'color': c};
        } catch (_) {}
      }
      await shopPost('look', {'look': look});
    }
    await st.load();
    if (!mounted) return;
    toast(context, 'اتملت ${plural(use.length, 'حاجة واحدة', 'حاجتين', 'حاجات', 'حاجة')} ✅ راجعها في أماكنها.');
    Navigator.pop(context, true);
  }

  @override
  Widget build(BuildContext context) {
    final why = widget.r.s('why');
    final n = rows.where((r) => r.on.value).length;
    return SbPage(
      title: 'جهّزلي متجري من حسابي',
      body: Column(children: [
        Expanded(
          child: Items([
            const Text('لقينا الحاجات دي. شيل العلامة من اللي مش عايزه، وعدّل أي حاجة قبل ما نملاها.'),
            if (widget.r.b('read'))
              const Note('قرينا معلومات البوت بالذكاء الاصطناعي، والقراية دي بتتحسب من رصيد رسايل باقتك. راجع الأرقام كويس.', icon: '🤖')
            else if (_fillWhy.containsKey(why))
              Note(_fillWhy[why]!, icon: 'ℹ️'),
            for (final r in rows) _row(context, r),
          ]),
        ),
        SafeArea(
          top: false,
          child: Padding(
            padding: const EdgeInsets.fromLTRB(16, 8, 16, 12),
            child: Row(children: [
              Expanded(child: BusyButton('املا المختار (${fmt(n)})', onPressed: apply)),
              const SizedBox(width: 8),
              TextButton(onPressed: () => Navigator.pop(context), child: const Text('مش دلوقتي')),
            ]),
          ),
        ),
      ]),
    );
  }

  Widget _row(BuildContext context, ({Json x, ValueNotifier<bool> on, TextEditingController c}) r) {
    final k = r.x.s('k');
    final ltr = RegExp(r'^(contact\.(phone|wa|email)|legal\.phone|ship\.|returnsDays|social\.)').hasMatch(k);
    return ValueListenableBuilder<bool>(
      valueListenable: r.on,
      builder: (context, on, _) => Opacity(
        opacity: on ? 1 : .55,
        child: CardBox(
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            CheckboxListTile(
              contentPadding: EdgeInsets.zero,
              controlAffinity: ListTileControlAffinity.leading,
              value: on,
              onChanged: (v) {
                r.on.value = v ?? false;
                setState(() {});
              },
              title: Text(r.x.s('t'), style: const TextStyle(fontWeight: FontWeight.w600)),
              subtitle: Text(_fillFrom[r.x.s('from')] ?? ''),
            ),
            if (k == 'logo')
              Align(alignment: AlignmentDirectional.centerStart, child: Image.network('${Config.base}/${r.x.s('v')}', height: 64, errorBuilder: (_, _, _) => const Icon(Icons.image_outlined)))
            else if (k == 'color')
              Row(children: [
                Container(width: 32, height: 32, decoration: BoxDecoration(color: hexColor(r.c.text) ?? Colors.transparent, shape: BoxShape.circle, border: Border.all(color: Sb.of(context).line))),
                const SizedBox(width: 10),
                Expanded(child: Field(r.c, r.x.s('t'), dir: TextDirection.ltr, onChanged: (_) => setState(() {}))),
              ])
            else
              Field(r.c, r.x.s('t'), dir: ltr ? TextDirection.ltr : null),
          ]),
        ),
      ),
    );
  }
}

// ---------------------------------------------------------------- the way to every «متجري» setting

class _Menu extends StatelessWidget {
  final Json st;
  final Future<void> Function(String) onGo;
  const _Menu({required this.st, required this.onGo});
  @override
  Widget build(BuildContext context) {
    final c = st.m('counts'), w = st.m('waiting');
    Widget row(String emoji, String t, String path, {String? sub, int n = 0}) => _MenuRow(emoji: emoji, title: t, sub: sub, n: n, onTap: () => onGo(path));
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      Section(title: 'الطلبات والتسويق', children: [
        row('🧾', 'كل الطلبات', '/m/orders', n: c.i('newOrders')),
        row('↩️', 'المرتجعات', '/m/returns', n: w.i('returns')),
        row('⭐', 'التقييمات', '/m/reviews', n: w.i('reviews')),
        row('🎁', 'الهدايا والنقط', '/m/rewards', sub: 'كروت هدايا، نقط الزباين، «هات صاحبك»'),
        row('🤝', 'المسوّقين', '/m/affiliates', sub: 'ناس تسوّق منتجاتك بعمولة، بلينك لكل واحد'),
        row('📊', 'لوحة الإحصائيات', '/m/reports'),
      ]),
      const SizedBox(height: 16),
      Section(title: 'تصميم المتجر والمنتجات', children: [
        row('🎨', 'القالب والصفحة الرئيسية', '/m/shop-look', sub: 'القالب، اللوجو، الألوان، أول الصفحة'),
        row('📦', 'كل المنتجات', '/m/products', sub: '${fmt(c.i('products'))} منتج'),
        if (st.mOrNull('menu') != null) row('🍽️', 'المنيو والـ QR', '/m/shop-menu', sub: 'لينك المنيو وكود للترابيزات'),
        row('🗂️', 'الأقسام', '/m/categories', sub: '${fmt(st.l('cats').length)} قسم'),
        row('📄', 'الصفحات', '/m/shop-pages'),
        row('✍️', 'المدونات', '/m/shop-blog'),
        row('🎉', 'قوالب المواسم', '/m/shop-seasons'),
      ]),
      const SizedBox(height: 16),
      Section(title: 'الإعدادات', children: [
        row('⚙️', 'بيانات المتجر', '/m/shop-info', sub: 'الاسم، التواصل، بيانات البايع، مساعد المتجر، الطلبات، التذكير والملخص اليومي، الإجازة'),
        row('🌐', 'دومين خاص بيك', '/m/shop-domain'),
        row('🚚', 'الشحن', '/m/ship', sub: 'الأسعار، بوصّل بنفسي، شركات الشحن'),
        row('💳', 'الدفع والفروع', '/m/pay-settings'),
        row('🧑‍💼', 'الموظفين', '/m/team'),
      ]),
    ]);
  }
}

class _MenuRow extends StatelessWidget {
  final String emoji, title;
  final String? sub;
  final int n;
  final VoidCallback onTap;
  const _MenuRow({required this.emoji, required this.title, this.sub, this.n = 0, required this.onTap});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return CardBox(
      onTap: onTap,
      padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 12),
      child: Row(children: [
        Text(emoji, style: const TextStyle(fontSize: 20)),
        const SizedBox(width: 12),
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(title, style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 15)),
            if (sub != null) Text(sub!, style: TextStyle(color: s.muted, fontSize: 12.5)),
          ]),
        ),
        CountDot(n),
        Icon(Icons.chevron_left_rounded, color: s.muted),
      ]),
    );
  }
}

// ---------------------------------------------------------------- the first time (SB.wizard)

class _Wizard extends StatefulWidget {
  final Future<void> Function() onDone;
  const _Wizard({required this.onDone});
  @override
  State<_Wizard> createState() => _WizardState();
}

class _WizardState extends State<_Wizard> {
  String biz = '', err = '';
  late final name = TextEditingController(text: ShopState.I.value.s('name'));
  late final slug = TextEditingController(text: ShopState.I.value.s('slug'));

  @override
  void dispose() {
    name.dispose();
    slug.dispose();
    super.dispose();
  }

  /// app.js wzGo: info, the first open template, the ready categories (only when there are none). The state is asked for again only
  /// at the end (by the hub), so this screen stays until everything was sent.
  Future<void> start() async {
    final st = ShopState.I.value;
    final sl = slug.text.toLowerCase().replaceAll(RegExp('[^a-z0-9-]'), '');
    try {
      await Api.I.post('shop.ashx', {'a': 'info', 'name': name.text.trim(), 'slug': sl, 'biz': biz});
    } catch (e) {
      if (mounted) setState(() => err = errText(e));
      rethrow;
    }
    final tpls = st.ss('templates');
    await Api.I.post('shop.ashx', {'a': 'template', 't': tpls.isNotEmpty ? tpls.first : 'selly', 'biz': biz});
    if (st.l('cats').isEmpty) {
      try {
        await Api.I.post('shop.ashx', {'a': 'cat-ready', 'biz': biz});
      } catch (_) {}
    }
    await widget.onDone();
  }

  @override
  Widget build(BuildContext context) {
    final st = ShopState.I.value;
    final s = Sb.of(context);
    final bizzes = st.ss('bizzes').isEmpty ? bizInfo.keys.toList() : st.ss('bizzes');
    return ListView(padding: const EdgeInsets.fromLTRB(16, 12, 16, 40), children: [
      const Text('أهلًا بيك في متجرك الجديد', style: TextStyle(fontSize: 21, fontWeight: FontWeight.w800)),
      const SizedBox(height: 18),
      const Text('بتبيع إيه؟', style: TextStyle(fontSize: 16, fontWeight: FontWeight.w700)),
      const SizedBox(height: 10),
      GridView.count(
        crossAxisCount: 3,
        shrinkWrap: true,
        physics: const NeverScrollableScrollPhysics(),
        mainAxisSpacing: 8,
        crossAxisSpacing: 8,
        childAspectRatio: 1.15,
        children: [
          for (final k in bizzes)
            CardBox(
              padding: const EdgeInsets.all(6),
              onTap: () => setState(() => biz = k),
              color: biz == k ? s.brand.withValues(alpha: .10) : null,
              border: biz == k ? s.brand : null,
              child: Column(mainAxisAlignment: MainAxisAlignment.center, children: [
                Text(bizInfo[k]?.$1 ?? '🏪', style: const TextStyle(fontSize: 26)),
                const SizedBox(height: 4),
                Text(bizInfo[k]?.$2 ?? k, textAlign: TextAlign.center, maxLines: 2, style: TextStyle(fontSize: 13, fontWeight: biz == k ? FontWeight.w700 : FontWeight.w500)),
              ]),
            ),
        ],
      ),
      const SizedBox(height: 20),
      const Text('اسم المتجر ولينكه', style: TextStyle(fontSize: 16, fontWeight: FontWeight.w700)),
      const SizedBox(height: 10),
      Field(name, 'اسم المتجر', maxLength: 60),
      const SizedBox(height: 8),
      TextField(
        controller: slug,
        textDirection: TextDirection.ltr,
        maxLength: 30,
        autocorrect: false,
        enableSuggestions: false,
        keyboardType: TextInputType.url,
        decoration: InputDecoration(labelText: 'لينك المتجر', suffixText: '.${st.s('domain')}', helperText: 'حروف إنجليزي وأرقام وشرطة، من 3 لـ 30.'),
      ),
      if (err.isNotEmpty) Padding(padding: const EdgeInsets.only(top: 6), child: Text(err, style: TextStyle(color: s.err))),
      const SizedBox(height: 10),
      const Hint('هنعملك أقسام جاهزة تقدر تعدّلها، وبعدها تختار شكل متجرك من القوالب. كله بيتغيّر بعدين.'),
      const SizedBox(height: 18),
      if (biz.isEmpty) const FilledButton(onPressed: null, child: Text('يلا نبدأ')) else BusyButton('يلا نبدأ', expand: true, onPressed: start),
    ]);
  }
}

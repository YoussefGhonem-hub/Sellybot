// /m/shop-domain: «دومين خاص بيك» (domain.js, ShopDomains.cs): the owner types the domain they bought, we say which records to add at the
// company they bought it from (each with «انسخ»), «اتأكد دلوقتي», and the state again every minute while it's being set up.
//   GET ?a=dom → {on, target, old, d: {host, apex, status, main, url, words, records: [{type, name, full, value, need, note}], checked}}
//   POST {a: dom-add {host} | dom-check | dom-del} → {ok, dom}
import 'dart:async';

import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import 'common.dart';

class DomainScreen extends StatefulWidget {
  const DomainScreen({super.key});
  @override
  State<DomainScreen> createState() => _DomainScreenState();
}

class _DomainScreenState extends State<DomainScreen> with WidgetsBindingObserver {
  final key = GlobalKey<LoadViewState<Json>>();
  final host = TextEditingController();
  Json? dom;
  Timer? timer;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
  }

  @override
  void dispose() {
    timer?.cancel();
    WidgetsBinding.instance.removeObserver(this);
    host.dispose();
    super.dispose();
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState s) {
    if (s == AppLifecycleState.resumed) {
      key.currentState?.reload();
    } else if (s == AppLifecycleState.paused) {
      timer?.cancel();
    }
  }

  Future<Json> load() async {
    final d = await shopGet('dom');
    dom = d;
    _tick();
    return d;
  }

  /// every minute while it isn't live (domain.js draw())
  void _tick() {
    timer?.cancel();
    final d = dom?.mOrNull('d');
    if (d != null && d.s('status') != 'live') timer = Timer(const Duration(minutes: 1), () => key.currentState?.reload());
  }

  Future<void> take(Json r) async {
    if (r.mOrNull('dom') != null) dom = r.m('dom');
    await key.currentState?.reload();
  }

  @override
  Widget build(BuildContext context) => SbPage(
        title: 'دومين خاص بيك',
        body: LoadView<Json>(key: key, load: load, builder: (context, o, reload) => Items(_items(context, o))),
      );

  List<Widget> _items(BuildContext context, Json o) {
    final s = Sb.of(context);
    if (!o.b('on')) {
      return const [EmptyState('ربط دومين خاص لسه مش متاح. هيظهر هنا أول ما الإدارة تفتحه.', icon: '🌐')];
    }
    final old = o.s('old').replaceFirst(RegExp(r'^https?://'), '');
    final d = o.mOrNull('d');
    if (d == null) {
      return [
        FormCard(title: 'دومين خاص بيك', sub: 'لو اشتريت دومين زي nour.com، اربطه ومتجرك يفتح عليه بشهادة أمان (https). لينك $old بيفضل شغال وبيحوّل عليه.', children: [
          Field(host, 'الدومين', hint: 'nour.com', dir: TextDirection.ltr, keyboard: TextInputType.url),
          BusyButton('اربطه', expand: true, onPressed: () async {
            final v = host.text.trim();
            if (v.isEmpty) throw ApiError(400, 'host', 'اكتب الدومين، زي nour.com');
            final r = await shopPost('dom-add', {'host': v});
            if (!mounted) return;
            toast(this.context, 'اتضاف ✅ ضيف السجلات اللي تحت.');
            await take(r);
          }),
        ]),
      ];
    }
    final live = d.s('status') == 'live';
    final recs = d.ls('records');
    return [
      CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Row(children: [
            Expanded(child: Text(d.s('host'), textDirection: TextDirection.ltr, textAlign: TextAlign.start, style: const TextStyle(fontSize: 17, fontWeight: FontWeight.w700))),
            Pill(live ? 'شغال' : 'لسه بيتجهز', color: live ? s.ok : s.warn),
          ]),
          if (d.s('url').isNotEmpty)
            Padding(
              padding: const EdgeInsets.only(top: 4),
              child: InkWell(onTap: () => openUrl(context, d.s('url')), child: Text(d.s('url').replaceFirst(RegExp(r'^https?://'), ''), textDirection: TextDirection.ltr, style: TextStyle(color: s.brand))),
            ),
          const SizedBox(height: 10),
          Container(
            padding: const EdgeInsets.all(12),
            decoration: BoxDecoration(color: live ? s.ok.withValues(alpha: .12) : s.soft, borderRadius: BorderRadius.circular(12)),
            child: Text(d.s('words'), style: const TextStyle(height: 1.65)),
          ),
          if (d.s('checked').isNotEmpty) Padding(padding: const EdgeInsets.only(top: 8), child: Hint('آخر مرة شيّكنا: ${ago(d.s('checked'))}')),
        ]),
      ),
      if (!live) const Hint('ادخل على الشركة اللي اشتريت منها الدومين (زي GoDaddy أو Namecheap)، وفي إعدادات الـ DNS ضيف السجلات دي زي ما هي:'),
      if (live)
        Expand(title: 'السجلات', child: Column(children: [for (final r in recs) _rec(context, r)]))
      else
        for (final r in recs) CardBox(child: _rec(context, r)),
      Btns([
        if (!live)
          BusyButton('اتأكد دلوقتي', ghost: true, onPressed: () async {
            await take(await shopPost('dom-check'));
          }),
        BusyButton('شيل الدومين', ghost: true, danger: true, onPressed: () async {
          if (!await confirm(context, title: 'تشيل الدومين؟', body: 'متجرك هيرجع يفتح على $old بس.', ok: 'شيله', danger: true)) return;
          final r = await shopPost('dom-del');
          await ShopState.I.load();
          if (!mounted) return;
          toast(this.context, 'اتشال.');
          await take(r);
        }),
      ]),
    ];
  }

  Widget _rec(BuildContext context, Json r) {
    final s = Sb.of(context);
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 4),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          Text(r.s('type'), textDirection: TextDirection.ltr, style: const TextStyle(fontWeight: FontWeight.w800)),
          const SizedBox(width: 8),
          Pill(r.b('need') ? 'مطلوب' : 'اختياري', color: r.b('need') ? s.brand : s.muted),
        ]),
        const SizedBox(height: 6),
        CopyLine(r.s('name'), label: 'الاسم (Host)'),
        const SizedBox(height: 6),
        CopyLine(r.s('value'), label: 'القيمة'),
        if (r.s('note').isNotEmpty) Padding(padding: const EdgeInsets.only(top: 6), child: Hint(r.s('note'))),
      ]),
    );
  }
}

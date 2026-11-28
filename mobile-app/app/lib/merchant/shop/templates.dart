// «اختار شكل متجرك» / «اختار القالب» (look.js tplPick) and «👁️ شوفه بمنتجات تجريبية» (look.js demoPane: each template filled with
// Sellybot's sample store, ShopDemo.cs, at state.demo + "/?t=<template>" — demo.sellystore.online live, demo.localhost:5961 on the test site).
//   /m/shop-templates?first=1   the cards; «اختار ده» = POST {a:"template", t}
//   /m/shop-demo?t=<id>          the sample store in a web view; «اختار «…» لمتجري» answers the template to the screen that opened it
// ShopFrame is this folder's own web view (the store's preview and the sample store live on the store's own site, so no cookie is needed).
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';
import 'package:webview_flutter/webview_flutter.dart';

import '../../ui/kit.dart';
import 'common.dart';

/// a page of the store's own site inside the screen; reload() / load(url) from a GlobalKey
class ShopFrame extends StatefulWidget {
  final String url;
  const ShopFrame(this.url, {super.key});
  @override
  State<ShopFrame> createState() => ShopFrameState();
}

class ShopFrameState extends State<ShopFrame> {
  late final WebViewController c;
  int progress = 0;
  String? error;

  @override
  void initState() {
    super.initState();
    c = WebViewController()
      ..setJavaScriptMode(JavaScriptMode.unrestricted)
      ..setNavigationDelegate(NavigationDelegate(
        onProgress: (p) {
          if (mounted) setState(() => progress = p);
        },
        onPageStarted: (_) {
          if (mounted && error != null) setState(() => error = null);
        },
        onWebResourceError: (e) {
          if (e.isForMainFrame == true && mounted) setState(() => error = 'الصفحة مافتحتش. اتأكد من الإنترنت وجرّب تاني.');
        },
      ));
    if (widget.url.isNotEmpty) c.loadRequest(Uri.parse(widget.url));
  }

  @override
  void didUpdateWidget(ShopFrame oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.url != widget.url && widget.url.isNotEmpty) load(widget.url);
  }

  void load(String url) {
    setState(() => error = null);
    c.loadRequest(Uri.parse(url));
  }

  Future<void> reload() async {
    setState(() => error = null);
    await c.reload();
  }

  @override
  Widget build(BuildContext context) {
    if (widget.url.isEmpty) return const Center(child: CircularProgressIndicator());
    if (error != null) return ErrorState(message: error!, onRetry: reload);
    return Stack(children: [
      WebViewWidget(controller: c),
      if (progress > 0 && progress < 100) Positioned(top: 0, left: 0, right: 0, child: LinearProgressIndicator(value: progress / 100, minHeight: 2)),
    ]);
  }
}

// ---------------------------------------------------------------- the cards

class TemplatesScreen extends StatefulWidget {
  final bool first;
  const TemplatesScreen({super.key, this.first = false});
  @override
  State<TemplatesScreen> createState() => _TemplatesScreenState();
}

class _TemplatesScreenState extends State<TemplatesScreen> {
  Future<List<Json>> load() async {
    final st = await ShopState.I.ensure();
    return Future.wait(st.ss('templates').map(tplMeta));
  }

  Future<void> use(String t) async {
    await shopPost('template', {'t': t});
    if (!mounted) return;
    toast(context, widget.first ? 'تمام ✅ كمّل الخطوات.' : 'القالب اتغيّر في المسودة ✅');
    context.pop(t);
  }

  Future<void> demo(String t) async {
    final picked = await context.push<String>('/m/shop-demo?t=${Uri.encodeComponent(t)}');
    if (picked != null && picked.isNotEmpty && mounted) {
      try {
        await use(picked);
      } catch (e) {
        if (mounted) toast(context, errText(e), error: true);
      }
    }
  }

  @override
  Widget build(BuildContext context) => SbPage(
        title: widget.first ? 'اختار شكل متجرك' : 'اختار القالب',
        body: LoadView<List<Json>>(
          load: load,
          builder: (context, ms, reload) => ValueListenableBuilder<Json>(
            valueListenable: ShopState.I,
            builder: (context, st, _) {
              final cur = st.m('draft').s('template');
              return Items([
                const Hint('غيّر براحتك: منتجاتك وأقسامك وعروضك بتفضل زي ما هي، والزباين مش هيشوفوا التغيير غير لما تنشر.'),
                for (final m in ms) _TplCard(meta: m, current: m.s('id') == cur, hasDemo: st.s('demo').isNotEmpty, onUse: () => use(m.s('id')), onDemo: () => demo(m.s('id'))),
              ]);
            },
          ),
        ),
      );
}

class _TplCard extends StatelessWidget {
  final Json meta;
  final bool current, hasDemo;
  final Future<void> Function() onUse;
  final VoidCallback onDemo;
  const _TplCard({required this.meta, required this.current, required this.hasDemo, required this.onUse, required this.onDemo});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final id = meta.s('id');
    final name = meta.ss('n').firstOrNull ?? id;
    return CardBox(
      padding: EdgeInsets.zero,
      border: current ? s.brand : null,
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Stack(children: [
          AspectRatio(
            aspectRatio: 16 / 10,
            child: Image.network(tplImage(id), fit: BoxFit.cover, errorBuilder: (_, _, _) => Container(color: s.soft, alignment: Alignment.center, child: Icon(Icons.storefront_rounded, size: 40, color: s.muted))),
          ),
          PositionedDirectional(
            bottom: 8,
            start: 8,
            child: Row(children: [
              for (final c in meta.ss('look'))
                Container(width: 18, height: 18, margin: const EdgeInsetsDirectional.only(end: 4), decoration: BoxDecoration(color: hexColor(c) ?? s.soft, shape: BoxShape.circle, border: Border.all(color: Colors.white, width: 2))),
            ]),
          ),
        ]),
        Padding(
          padding: const EdgeInsets.all(14),
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Row(children: [
              Expanded(child: Text(name, style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w700))),
              if (current) Pill('الحالي', color: s.brand),
            ]),
            if (meta.s('for').isNotEmpty) Text(meta.s('for'), style: TextStyle(color: s.brand, fontSize: 13)),
            if (meta.s('about').isNotEmpty) Padding(padding: const EdgeInsets.only(top: 4), child: Hint(meta.s('about'))),
            const SizedBox(height: 10),
            Btns([
              if (!current) BusyButton('اختار ده', onPressed: onUse),
              if (hasDemo) OutlinedButton.icon(onPressed: onDemo, icon: const Icon(Icons.visibility_outlined, size: 18), label: const Text('شوفه بمنتجات تجريبية')),
            ]),
          ]),
        ),
      ]),
    );
  }
}

// ---------------------------------------------------------------- the sample store

class DemoScreen extends StatefulWidget {
  final String t;
  const DemoScreen({super.key, required this.t});
  @override
  State<DemoScreen> createState() => _DemoScreenState();
}

class _DemoScreenState extends State<DemoScreen> {
  List<Json> ms = [];
  String cur = '';

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    final st = await ShopState.I.ensure();
    final l = await Future.wait(st.ss('templates').map(tplMeta));
    if (!mounted) return;
    setState(() {
      ms = l;
      cur = l.any((m) => m.s('id') == widget.t) ? widget.t : (l.firstOrNull?.s('id') ?? widget.t);
    });
  }

  @override
  Widget build(BuildContext context) {
    final st = ShopState.I.value;
    final s = Sb.of(context);
    final m = ms.where((x) => x.s('id') == cur).firstOrNull;
    final name = m?.ss('n').firstOrNull ?? cur;
    final url = st.s('demo').isEmpty || cur.isEmpty ? '' : '${st.s('demo')}/?t=${Uri.encodeComponent(cur)}';
    final mine = st.m('draft').s('template') == cur;
    return SbPage(
      title: 'القوالب بمنتجات تجريبية',
      actions: [if (url.isNotEmpty) IconButton(tooltip: 'افتح في المتصفح', icon: const Icon(Icons.open_in_new_rounded), onPressed: () => openUrl(context, url))],
      body: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        if (ms.length > 1)
          Padding(
            padding: const EdgeInsets.only(top: 6, bottom: 4),
            child: Chips<String>(values: ms.map((x) => x.s('id')).toList(), selected: cur, label: (id) => ms.firstWhere((x) => x.s('id') == id).ss('n').firstOrNull ?? id, onSelect: (v) => setState(() => cur = v)),
          ),
        if (m != null)
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 4),
            child: Hint('${m.s('about')} المنتجات دي للتجربة بس: متجرك هيظهر بمنتجاتك وصورك وألوانك.'.trim()),
          ),
        Expanded(child: ShopFrame(url)),
        SafeArea(
          top: false,
          child: Padding(
            padding: const EdgeInsets.fromLTRB(16, 8, 16, 10),
            child: Row(children: [
              Expanded(
                child: mine
                    ? Row(children: [Icon(Icons.check_circle_rounded, color: s.ok), const SizedBox(width: 6), const Flexible(child: Text('ده قالب متجرك دلوقتي'))])
                    : FilledButton(onPressed: () => context.pop(cur), child: Text('اختار «$name» لمتجري', overflow: TextOverflow.ellipsis)),
              ),
              const SizedBox(width: 8),
              TextButton(onPressed: () => context.pop(), child: const Text('ارجع')),
            ]),
          ),
        ),
      ]),
    );
  }
}

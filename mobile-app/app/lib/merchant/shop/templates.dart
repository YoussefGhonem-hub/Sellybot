// «اختار شكل متجرك» / «اختار القالب» (look.js tplPick) and «👁️ شوفه بمنتجات تجريبية» (look.js demoPane: each template filled with
// Sellybot's sample store, ShopDemo.cs, at state.demo + "/?t=<template>" — demo.sellystore.online live, demo.localhost:5961 on the test site).
//   /m/shop-templates?first=1   the tiles (look.js tiles); a tile = POST {a:"template", t}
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
  String busy = '';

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

  /// a tile is the button that picks: one at a time, its tile turning while the draft changes
  Future<void> pick(String t) async {
    if (busy.isNotEmpty) return;
    setState(() => busy = t);
    try {
      await use(t);
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    } finally {
      if (mounted) setState(() => busy = '');
    }
  }

  Future<void> demo(String t) async {
    final picked = await context.push<String>('/m/shop-demo?t=${Uri.encodeComponent(t)}');
    if (picked != null && picked.isNotEmpty && mounted) await pick(picked);
  }

  @override
  Widget build(BuildContext context) => SbPage(
        title: widget.first ? 'اختار شكل متجرك' : 'اختار القالب',
        body: LoadView<List<Json>>(
          load: load,
          builder: (context, ms, reload) => ValueListenableBuilder<Json>(
            valueListenable: ShopState.I,
            builder: (context, st, _) {
              final s = Sb.of(context);
              final cur = st.m('draft').s('template');
              final hasDemo = st.s('demo').isNotEmpty;
              final mine = ms.where((m) => m.s('id') == cur).firstOrNull;
              return Items([
                const Hint('دوس على القالب اللي عايزه. منتجاتك وأقسامك وعروضك بتفضل زي ما هي، والزباين مش هيشوفوا التغيير غير لما تنشر.'),
                // two tiles a row on a phone, more on a tablet (look.js tiles: .sm-tpls)
                LayoutBuilder(builder: (context, box) {
                  final cols = box.maxWidth >= 900 ? 5 : box.maxWidth >= 640 ? 4 : box.maxWidth >= 430 ? 3 : 2;
                  const gap = 12.0;
                  final w = ((box.maxWidth - gap * (cols - 1)) / cols).floorToDouble();
                  return Wrap(spacing: gap, runSpacing: 18, children: [
                    for (final m in ms)
                      SizedBox(
                        width: w,
                        child: _TplTile(meta: m, current: m.s('id') == cur, busy: busy == m.s('id'), hasDemo: hasDemo, onUse: () => pick(m.s('id')), onDemo: () => demo(m.s('id'))),
                      ),
                  ]);
                }),
                if (mine != null)
                  Container(
                    padding: const EdgeInsets.fromLTRB(14, 12, 14, 12),
                    decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(14)),
                    child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                      Text(mine.ss('n').firstOrNull ?? cur, style: const TextStyle(fontSize: 15, fontWeight: FontWeight.w700)),
                      if (mine.s('about').isNotEmpty) Padding(padding: const EdgeInsets.only(top: 3), child: Text(mine.s('about'), style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.6))),
                      if (hasDemo)
                        Padding(
                          padding: const EdgeInsets.only(top: 10),
                          child: Align(
                            alignment: AlignmentDirectional.centerStart,
                            child: OutlinedButton.icon(onPressed: () => demo(cur), icon: const Icon(Icons.visibility_outlined, size: 18), label: const Text('شوف القوالب بمنتجات تجريبية')),
                          ),
                        ),
                    ]),
                  ),
              ]);
            },
          ),
        ),
      );
}

/// a template's own line: its description up to «:», what tells «سيللي 1» from «سيللي 2» (look.js tagOf)
String tplTag(String about) {
  final i = about.indexOf(':');
  return i > 0 && i <= 70 ? about.substring(0, i) : '';
}

/// a template as a tile (look.js tiles): its picture peeking out of a mat, the name, who it is for and its own line; the draft's is
/// ringed and says «قالبك»; the 👁️ on its corner opens it with sample products
class _TplTile extends StatelessWidget {
  final Json meta;
  final bool current, busy, hasDemo;
  final VoidCallback onUse, onDemo;
  const _TplTile({required this.meta, required this.current, required this.busy, required this.hasDemo, required this.onUse, required this.onDemo});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final id = meta.s('id');
    final name = meta.ss('n').firstOrNull ?? id;
    final tag = tplTag(meta.s('about'));
    return Semantics(
      button: true,
      selected: current,
      label: current ? '$name، قالبك' : name,
      child: InkWell(
        onTap: current || busy ? null : onUse,
        borderRadius: BorderRadius.circular(14),
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          AspectRatio(
            aspectRatio: 1,
            child: Stack(children: [
              Positioned.fill(
                child: Container(
                  decoration: BoxDecoration(
                    color: current ? Color.alphaBlend(s.brand.withValues(alpha: .15), s.soft) : s.soft,
                    borderRadius: BorderRadius.circular(14),
                    border: Border.all(color: current ? s.brand : s.line, width: current ? 2 : 1),
                  ),
                  padding: const EdgeInsets.fromLTRB(10, 10, 10, 0),
                  child: ClipRRect(
                    borderRadius: const BorderRadius.vertical(top: Radius.circular(9)),
                    child: Image.network(tplImage(id), fit: BoxFit.fitWidth, alignment: Alignment.topCenter, errorBuilder: (_, _, _) => Center(child: Icon(Icons.storefront_rounded, size: 36, color: s.muted))),
                  ),
                ),
              ),
              if (current)
                PositionedDirectional(
                  bottom: 8,
                  start: 8,
                  child: Container(
                    padding: const EdgeInsetsDirectional.fromSTEB(7, 3, 9, 3),
                    decoration: BoxDecoration(color: s.brand, borderRadius: BorderRadius.circular(99), boxShadow: const [BoxShadow(color: Color(0x33000000), blurRadius: 8, offset: Offset(0, 2))]),
                    child: const Row(mainAxisSize: MainAxisSize.min, children: [
                      Icon(Icons.check_rounded, size: 14, color: Colors.white),
                      SizedBox(width: 3),
                      Text('قالبك', style: TextStyle(color: Colors.white, fontSize: 12, fontWeight: FontWeight.w700)),
                    ]),
                  ),
                ),
              if (hasDemo)
                PositionedDirectional(
                  top: 6,
                  end: 6,
                  child: Material(
                    color: Colors.white.withValues(alpha: .94),
                    shape: const CircleBorder(),
                    elevation: 2,
                    child: IconButton(
                      tooltip: 'شوفه بمنتجات تجريبية',
                      onPressed: onDemo,
                      visualDensity: VisualDensity.compact,
                      icon: const Icon(Icons.visibility_outlined, size: 19, color: Color(0xFF2A2018)),
                    ),
                  ),
                ),
              if (busy) Positioned.fill(child: Container(decoration: BoxDecoration(color: s.card.withValues(alpha: .6), borderRadius: BorderRadius.circular(14)), alignment: Alignment.center, child: const SizedBox(width: 26, height: 26, child: CircularProgressIndicator(strokeWidth: 3)))),
            ]),
          ),
          const SizedBox(height: 7),
          Text(name, style: const TextStyle(fontSize: 15, fontWeight: FontWeight.w700)),
          if (meta.s('for').isNotEmpty) Text(meta.s('for'), style: TextStyle(color: s.brand, fontSize: 12.5, fontWeight: FontWeight.w600)),
          if (tag.isNotEmpty) Text(tag, style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.45)),
        ]),
      ),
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

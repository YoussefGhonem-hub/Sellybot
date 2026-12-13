// /m/shop-look?g=<group>: «الشكل» on the phone (look.js): the template, the logo, the colours with «خد اللون من اللوجو», the font, the
// language, the bar on top and the first picture. Every change is kept in the draft by itself (look.js changed(): POST {a:"look", look}
// 900 ms after the last change); the preview is the store's private preview reloaded in a web view (the store's page takes postMessage
// only from the web, so the phone reloads it). The full editor (the home page's 18 kinds of parts, the menu, the footer, the points on
// pictures, A/B, old versions, the template's own settings) stays on the computer.
import 'dart:async';
import 'dart:convert';
import 'dart:typed_data';

import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/files.dart';
import '../../ui/kit.dart';
import 'common.dart';
import 'home.dart' show publishFlow, submitFlow;
import 'templates.dart';

class LookScreen extends StatefulWidget {
  final String group;
  const LookScreen({super.key, this.group = ''});
  @override
  State<LookScreen> createState() => _LookScreenState();
}

const _swatches = ['#1f1f1f', '#c8202a', '#e8774a', '#d8a11a', '#2f8a4a', '#1f7a7a', '#2f5fb0', '#5b3fa0', '#c2317f', '#7a4e2f'];

class _LookScreenState extends State<LookScreen> with WidgetsBindingObserver {
  Json lk = {};
  Json meta = {};
  bool ready = false;
  Object? loadError;
  Timer? sv;
  String note = '';
  int tab = 0;
  String pvUrl = '';
  final frame = GlobalKey<ShopFrameState>();
  final busy = <String>{};

  // the fields typed here (the rest are switches and choices)
  late List<TextEditingController> annText, heroTitle, heroText, heroBtn;
  final annLink = TextEditingController(), heroLink = TextEditingController(), hex = TextEditingController();

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    _open();
  }

  Future<void> _open() async {
    try {
      await ShopState.I.ensure();
      _fromState();
      meta = await tplMeta(lk.s('template'));
      if (mounted) setState(() => ready = true);
    } catch (e) {
      if (mounted) setState(() => loadError = e);
    }
  }

  /// the draft as the state has it now (after a template change or «ارمي التعديلات», the server's)
  void _fromState() {
    lk = asJson(jsonDecode(jsonEncode(ShopState.I.draft)));
    annText = twoOf(lk.m('ann')['text']);
    heroTitle = twoOf(lk.m('hero')['title']);
    heroText = twoOf(lk.m('hero')['text']);
    heroBtn = twoOf(lk.m('hero')['btn']);
    annLink.text = lk.m('ann').s('link');
    heroLink.text = lk.m('hero').s('link');
    hex.text = lk.s('color');
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState s) {
    if (s == AppLifecycleState.paused && sv != null) save();
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    if (sv != null) save(); // what was typed last still reaches the draft
    super.dispose();
  }

  bool get en => lk.s('langs', 'ar') != 'ar';

  // ---------- keeping the draft ----------
  void set(String path, dynamic v) {
    final p = path.split('.');
    var o = lk;
    for (final k in p.take(p.length - 1)) {
      final next = o[k];
      if (next is Map<String, dynamic>) {
        o = next;
      } else {
        final m = next is Map ? asJson(next) : <String, dynamic>{};
        o[k] = m;
        o = m;
      }
    }
    o[p.last] = v;
    changed();
  }

  void changed() {
    sv?.cancel();
    sv = Timer(const Duration(milliseconds: 900), save);
    if (mounted) setState(() => note = 'بنحفظ...');
  }

  Future<void> save() async {
    sv?.cancel();
    sv = null;
    final copy = asJson(jsonDecode(jsonEncode(lk)));
    try {
      await shopPost('look', {'look': copy});
      ShopState.I.setDraft(copy);
      if (mounted) setState(() => note = 'المسودة محفوظة. الزباين لسه شايفين المنشور.');
    } catch (e) {
      if (mounted) {
        setState(() => note = 'ماتحفظتش: ${errText(e)}');
        toast(context, errText(e), error: true);
      }
    }
  }

  Future<void> flush() async {
    if (sv != null) await save();
  }

  // ---------- the preview ----------
  Future<void> showPreview() async {
    setState(() => tab = 1);
    await flush();
    if (pvUrl.isEmpty) {
      try {
        final r = await shopPost('preview');
        if (mounted) setState(() => pvUrl = '${r.s('url')}?f=1');
      } catch (e) {
        if (mounted) {
          toast(context, errText(e), error: true);
          setState(() => tab = 0);
        }
      }
    } else {
      await frame.currentState?.reload();
    }
  }

  // ---------- pictures ----------
  Future<void> upload(String path) async {
    final logo = path == 'logo' || path == 'logoDark' || path == 'icon';
    final p = await pickImage(context, maxSide: logo ? 900 : 1600, png: logo, trim: logo);
    if (p == null || !mounted) return;
    setState(() => busy.add(path));
    try {
      final img = await uploadPicture(p);
      set(path, img.s('path'));
      // the first logo of a store still on its template's colour: the store takes the logo's colour
      if (path == 'logo' && lk.s('color').isEmpty) {
        final c = await logoColorOf(p.bytes).catchError((Object _) => '');
        if (c.isNotEmpty) {
          set('color', c);
          hex.text = c;
          if (mounted) toast(context, 'خدنا لون المتجر من اللوجو. تقدر تغيّره من «الألوان».');
        }
      }
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    } finally {
      if (mounted) setState(() => busy.remove(path));
    }
  }

  Future<void> colorFromLogo() async {
    final d = await Api.I.bytes(ShopState.I.img(lk.s('logo'), big: true));
    final c = await logoColorOf(Uint8List.fromList(d.bytes));
    if (c.isEmpty) throw ApiError(400, 'bw', 'اللوجو أبيض وأسود بس. اختار لون بإيدك.');
    hex.text = c;
    set('color', c);
  }

  Future<void> changeTemplate() async {
    await flush();
    if (!mounted) return;
    final t = await context.push<String>('/m/shop-templates');
    if (t == null || !mounted) return;
    _fromState();
    meta = await tplMeta(lk.s('template'));
    if (mounted) {
      setState(() {});
      if (tab == 1) frame.currentState?.reload();
    }
  }

  Future<void> openSeasons() async {
    await flush();
    if (!mounted) return;
    await context.push('/m/shop-seasons');
    if (!mounted) return;
    setState(_fromState);
  }

  @override
  Widget build(BuildContext context) {
    return SbPage(
      title: 'القالب والصفحة الرئيسية',
      bottom: PreferredSize(
        preferredSize: const Size.fromHeight(52),
        child: Padding(
          padding: const EdgeInsets.fromLTRB(16, 0, 16, 8),
          child: SegmentedButton<int>(
            showSelectedIcon: false,
            segments: const [ButtonSegment(value: 0, label: Text('التعديل'), icon: Icon(Icons.edit_outlined)), ButtonSegment(value: 1, label: Text('المعاينة'), icon: Icon(Icons.visibility_outlined))],
            selected: {tab},
            onSelectionChanged: (v) => v.first == 1 ? showPreview() : setState(() => tab = 0),
          ),
        ),
      ),
      actions: [if (tab == 1) IconButton(tooltip: 'حدّث', icon: const Icon(Icons.refresh_rounded), onPressed: showPreview)],
      body: !ready
          ? loadError != null
              ? ErrorState(message: errText(loadError!), onRetry: () {
                  setState(() => loadError = null);
                  _open();
                })
              : const Center(child: CircularProgressIndicator())
          : IndexedStack(index: tab, children: [_editor(context), pvUrl.isEmpty ? const Center(child: CircularProgressIndicator()) : ShopFrame(pvUrl, key: frame)]),
    );
  }

  Widget _editor(BuildContext context) {
    final g = widget.group;
    final st = ShopState.I.value;
    return Items([
      if (note.isNotEmpty) Hint(note),
      Expand(title: '🎭 القالب', sub: meta.ss('n').firstOrNull ?? lk.s('template'), open: g == 'tpl' || g == 'biz', child: _tpl(context)),
      Expand(title: '🪪 اللوجو والأيقونة', open: g == 'logo', child: _logo(context)),
      Expand(title: '🎨 الألوان والخط', open: g == 'color', child: _color(context)),
      Expand(title: '🌍 اللغة', open: g == 'lang', child: _lang(context)),
      Expand(title: '📢 الشريط اللي فوق', open: g == 'ann', child: _ann(context)),
      Expand(title: '🖼️ أول الصفحة', open: g == 'hero', child: _hero(context)),
      CardBox(
        onTap: openSeasons,
        child: Row(children: [
          const Text('🎉', style: TextStyle(fontSize: 20)),
          const SizedBox(width: 10),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              const Text('قوالب المواسم', style: TextStyle(fontWeight: FontWeight.w600)),
              Hint(lk.mOrNull('season') != null && lk.m('season').s('k').isNotEmpty ? 'شغال في المسودة' : 'شكل جاهز للموسم فوق شكل متجرك'),
            ]),
          ),
          const Icon(Icons.chevron_left_rounded),
        ]),
      ),
      const DeskNote('أجزاء الصفحة الرئيسية (18 نوع)، والقايمة، وآخر الصفحة، وعلامات المنتجات وشريط الثقة، والنقط على الصور، وإعدادات القالب، و«تجربة شكلين»، والنسخ القديمة.'),
      if (st.b('dirty'))
        BusyButton('ارمي كل تعديلات المسودة', ghost: true, danger: true, onPressed: () async {
          if (!await confirm(context, title: 'ترمي كل تعديلات المسودة؟', ok: 'ارميها', danger: true)) return;
          sv?.cancel();
          sv = null;
          await shopPost('look-reset');
          if (!mounted) return;
          setState(() {
            _fromState();
            note = '';
          });
          if (pvUrl.isNotEmpty) frame.currentState?.reload();
        }),
      _end(context, st),
    ]);
  }

  Widget _end(BuildContext context, Json st) {
    final s = Sb.of(context);
    final status = st.s('status');
    if (status == 'live') {
      return st.b('dirty') || sv != null
          ? BusyButton('انشر التعديلات', expand: true, onPressed: () async {
              await flush();
              if (context.mounted) await publishFlow(context);
            })
          : Row(children: [Icon(Icons.check_circle_rounded, color: s.ok), const SizedBox(width: 6), const Text('كل حاجة منشورة')]);
    }
    if (status == 'draft') {
      return BusyButton('ابعت المتجر للمراجعة', expand: true, onPressed: () async {
        await flush();
        if (context.mounted) await submitFlow(context, (p) async => context.push(p));
      });
    }
    if (status == 'review') return const Hint('الإدارة بتراجع متجرك دلوقتي.');
    return const SizedBox.shrink();
  }

  // ---------- the groups ----------
  Widget _tpl(BuildContext context) {
    final s = Sb.of(context);
    final id = lk.s('template');
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        ClipRRect(
          borderRadius: BorderRadius.circular(10),
          child: Image.network(tplImage(id), width: 96, height: 64, fit: BoxFit.cover, errorBuilder: (_, _, _) => Container(width: 96, height: 64, color: s.soft, child: Icon(Icons.storefront_rounded, color: s.muted))),
        ),
        const SizedBox(width: 12),
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(meta.ss('n').firstOrNull ?? id, style: const TextStyle(fontWeight: FontWeight.w700)),
            if (meta.s('about').isNotEmpty) Text(meta.s('about'), maxLines: 4, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
          ]),
        ),
      ]),
      const SizedBox(height: 10),
      Btns([
        if (ShopState.I.value.ss('templates').length > 1) FilledButton(onPressed: changeTemplate, child: const Text('غيّر القالب')),
        if (ShopState.I.value.s('demo').isNotEmpty)
          OutlinedButton.icon(
            onPressed: () async {
              final t = await context.push<String>('/m/shop-demo?t=${Uri.encodeComponent(id)}');
              if (t == null || t == id || !mounted) return;
              await flush();
              await shopPost('template', {'t': t});
              if (!mounted) return;
              toast(this.context, 'القالب اتغيّر في المسودة ✅');
              _fromState();
              meta = await tplMeta(lk.s('template'));
              if (mounted) setState(() {});
            },
            icon: const Icon(Icons.visibility_outlined, size: 18),
            label: const Text('شوفه بمنتجات تجريبية'),
          ),
      ]),
      const SizedBox(height: 6),
      const Hint('غيّر براحتك: منتجاتك وأقسامك وعروضك بتفضل زي ما هي، والزباين مش هيشوفوا التغيير غير لما تنشر.'),
    ]);
  }

  Widget _img(String path, String title, {String? hint, bool wide = false, bool dark = false}) => ImageBox(
        path: lk.s(path),
        title: title,
        hint: hint,
        wide: wide,
        dark: dark,
        busy: busy.contains(path),
        onUpload: () => upload(path),
        onRemove: () => setState(() => set(path, '')),
      );

  Widget _logo(BuildContext context) => Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        _img('logo', 'اللوجو', hint: 'PNG بخلفية شفافة أحسن'),
        if (lk.s('logo').isNotEmpty) ...[
          const SizedBox(height: 8),
          Text('ارتفاعه: ${fmt(lk.i('logoH', 20))}', style: const TextStyle(fontSize: 13.5)),
          Slider(
            min: 20,
            max: 90,
            divisions: 70,
            value: lk.i('logoH', 20).clamp(20, 90).toDouble(),
            onChanged: (v) => setState(() => lk['logoH'] = v.round()),
            onChangeEnd: (v) => set('logoH', v.round()),
          ),
        ],
        const SizedBox(height: 12),
        _img('logoDark', 'لوجو الوضع الغامق', hint: 'لو اللوجو غامق', dark: true),
        const SizedBox(height: 12),
        _img('icon', 'أيقونة المتصفح', hint: 'مربعة'),
        const SizedBox(height: 12),
        _img('share', 'صورة اللينك', hint: 'بتظهر لما حد يبعت لينك متجرك. 1200×630', wide: true),
      ]);

  Widget _color(BuildContext context) {
    final s = Sb.of(context);
    final cur = lk.s('color');
    final shown = cur.isNotEmpty ? cur : (meta.ss('look').length > 1 ? meta.ss('look')[1] : '#222222');
    final list = {..._swatches, ...meta.ss('look')}.take(14).toList();
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      const Text('اللون الأساسي', style: TextStyle(fontWeight: FontWeight.w600)),
      const SizedBox(height: 8),
      Wrap(spacing: 8, runSpacing: 8, children: [
        for (final c in list)
          InkWell(
            onTap: () => setState(() {
              hex.text = c;
              set('color', c);
            }),
            customBorder: const CircleBorder(),
            child: Container(
              width: 34,
              height: 34,
              decoration: BoxDecoration(color: hexColor(c), shape: BoxShape.circle, border: Border.all(color: cur == c ? s.ink : s.line, width: cur == c ? 3 : 1)),
            ),
          ),
      ]),
      const SizedBox(height: 10),
      Row(children: [
        Container(width: 34, height: 34, decoration: BoxDecoration(color: hexColor(shown), shape: BoxShape.circle, border: Border.all(color: s.line))),
        const SizedBox(width: 10),
        Expanded(
          child: Field(hex, 'اللون (#rrggbb)', dir: TextDirection.ltr, onChanged: (v) {
            final t = v.trim().startsWith('#') ? v.trim() : '#${v.trim()}';
            if (hexColor(t) != null) setState(() => set('color', t.toLowerCase()));
          }),
        ),
      ]),
      const SizedBox(height: 8),
      Btns([
        if (cur.isNotEmpty)
          OutlinedButton(
              onPressed: () => setState(() {
                    hex.text = '';
                    set('color', '');
                  }),
              child: const Text('لون القالب')),
        if (lk.s('logo').isNotEmpty) BusyButton('خد اللون من اللوجو', ghost: true, onPressed: () async {
          await colorFromLogo();
          if (mounted) setState(() {});
        }),
      ]),
      const Hint('الزراير واللينكات بتاخد اللون ده، وبنظبط درجته لوحدنا عشان الكلام يفضل مقروء.'),
      const SizedBox(height: 12),
      Pick<String>(label: 'الخط', value: lk.s('font'), items: const [('', 'خط القالب'), ('a', 'Cairo'), ('b', 'Tajawal'), ('c', 'Almarai')], onChanged: (v) => setState(() => set('font', v))),
      const SizedBox(height: 12),
      Pick<String>(label: 'الحركة', value: lk.s('motion', 'mid'), items: const [('none', 'من غير'), ('calm', 'هادية'), ('mid', 'متوسطة'), ('strong', 'واضحة')], onChanged: (v) => setState(() => set('motion', v))),
      const SizedBox(height: 12),
      Pick<String>(label: 'الوضع', value: lk.s('mode', 'auto'), items: const [('auto', 'فاتح، والزبون يقدر يخليه غامق'), ('light', 'فاتح دايمًا'), ('dark', 'غامق دايمًا')], onChanged: (v) => setState(() => set('mode', v))),
      if (lk.s('mode', 'auto') == 'auto') SwitchRow(title: 'زرار الوضع الغامق في المتجر', value: lk['modeBtn'] == null ? true : lk.b('modeBtn'), onChanged: (v) => setState(() => set('modeBtn', v))),
    ]);
  }

  Widget _lang(BuildContext context) => Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Pick<String>(label: 'لغة المتجر', value: lk.s('langs', 'ar'), items: const [('ar', 'عربي'), ('en', 'إنجليزي'), ('both', 'عربي وإنجليزي')], onChanged: (v) => setState(() => set('langs', v))),
        if (lk.s('langs') == 'both') ...[
          const SizedBox(height: 12),
          Pick<String>(label: 'بيفتح بـ', value: lk.s('first', 'ar'), items: const [('ar', 'العربي'), ('en', 'الإنجليزي')], onChanged: (v) => setState(() => set('first', v))),
        ],
        if (en) const Padding(padding: EdgeInsets.only(top: 8), child: Hint('خانات الإنجليزي هتظهرلك في المنتجات والأقسام والصفحات. اللي تسيبه فاضي بيظهر بالعربي.')),
      ]);

  Widget _ann(BuildContext context) {
    final a = lk.m('ann');
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      SwitchRow(title: 'يظهر', value: a['on'] == null ? true : a.b('on'), onChanged: (v) => setState(() => set('ann.on', v))),
      Two(annText, 'الكلام', maxLength: 160, en: en, onChanged: (_) => set('ann.text', twoText(annText))),
      const SizedBox(height: 8),
      Field(annLink, 'يفتح إيه؟', hint: '/c/all', dir: TextDirection.ltr, helper: 'لينك صفحة في متجرك زي /c/all أو /offers، أو لينك كامل.', onChanged: (v) => set('ann.link', v.trim())),
    ]);
  }

  Widget _hero(BuildContext context) => Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        _imgIn('hero', 'img', 'الصورة', hint: 'عريضة وواضحة', wide: true),
        const SizedBox(height: 12),
        _imgIn('hero', 'imgM', 'صورة الموبايل', hint: 'بالطول، اختياري'),
        const SizedBox(height: 12),
        Two(heroTitle, 'العنوان', maxLength: 100, en: en, onChanged: (_) => set('hero.title', twoText(heroTitle))),
        const SizedBox(height: 8),
        Two(heroText, 'سطر تحته', maxLength: 240, en: en, onChanged: (_) => set('hero.text', twoText(heroText))),
        const SizedBox(height: 8),
        Two(heroBtn, 'الزرار', maxLength: 40, en: en, onChanged: (_) => set('hero.btn', twoText(heroBtn))),
        const SizedBox(height: 8),
        Field(heroLink, 'يفتح إيه؟', hint: '/c/all', dir: TextDirection.ltr, onChanged: (v) => set('hero.link', v.trim())),
      ]);

  Widget _imgIn(String group, String k, String title, {String? hint, bool wide = false}) {
    final path = '$group.$k';
    return ImageBox(
      path: lk.m(group).s(k),
      title: title,
      hint: hint,
      wide: wide,
      busy: busy.contains(path),
      onUpload: () => upload(path),
      onRemove: () => setState(() => set(path, '')),
    );
  }
}

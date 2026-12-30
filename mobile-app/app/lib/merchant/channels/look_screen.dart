// /m/chat-look «شكل الشات», the web's data-panel="look":
//   - the chat's title, the bubble's shape (the web's groups; the logo and «تنفع لأي نوع متجر» only when the plan has «styles»),
//     the colour (the 12 swatches, or any hex with «styles»): saved together (POST api/store.ashx {bubbleStyle, brandColor, chatTitle,
//     logoFit}); a shape or colour outside the free ones can be tried in the preview, and the server says when the plan doesn't have it
//   - the store's logo as the bubble (POST api/logo.ashx {data}: a PNG made on the phone, at most 400 px with its empty edges cut, under
//     300 KB, the way the web's shrinkLogo does it; {remove:true} takes it off), inside a white circle or filling it
//   - the preview: the chat page itself in a web view (?store=<slug>&preview=1&view=…&style=…&color=…), told about unsaved changes
//     with the same "chat-look" message the dashboard's iframe gets
import 'dart:convert';

import 'package:flutter/foundation.dart';
import 'package:flutter/gestures.dart';
import 'package:material_ui/material_ui.dart';
import 'package:webview_flutter/webview_flutter.dart';

import '../../core/config.dart';
import '../../core/me.dart';
import '../../ui/files.dart';
import '../../ui/kit.dart';
import 'common.dart';

const _groups = [
  ('🖼️ لوجو متجرك', ['logo'], true),
  ('أشكال كلاسيك', ['classic', 'pill', 'agent', 'minimal', 'orb', 'duo', 'wave', 'mail', 'phone'], false),
  ('أشكال مضحكة 😄', ['bear', 'cat', 'blob', 'robot', 'owl', 'ghost', 'bunny', 'penguin', 'fox', 'panda', 'frog', 'monkey', 'marshmallow'], false),
  ('تنفع لأي نوع متجر', ['bag', 'gift', 'star', 'heart', 'cup', 'cart', 'shirt', 'box', 'diamond', 'cake'], true),
];
// the names are widget.js's STYLES[..].name, the lines the dashboard's NOTES
const _names = {
  'classic': 'كلاسيك', 'pill': 'زرار اسألنا', 'agent': 'خدمة عملاء', 'minimal': 'بسيط', 'bear': 'دب لطيف', 'cat': 'قطقوطة', 'blob': 'بلوبي', 'bag': 'شنطة تسوق',
  'gift': 'هدية', 'star': 'نجمة', 'orb': 'ذكاء اصطناعي', 'duo': 'محادثة', 'wave': 'إيد بتسلّم', 'robot': 'روبوت', 'owl': 'بومة', 'ghost': 'شبح لطيف',
  'bunny': 'أرنوب', 'heart': 'قلب', 'cup': 'كوباية قهوة', 'cart': 'عربية تسوق', 'mail': 'جواب', 'phone': 'موبايل', 'penguin': 'بطريق', 'fox': 'ثعلوب',
  'panda': 'باندا', 'frog': 'ضفدوع', 'shirt': 'تيشيرت', 'box': 'كرتونة شحن', 'diamond': 'ألماظة', 'cake': 'تورتة', 'logo': 'لوجو متجرك', 'monkey': 'قرد مبرمج', 'marshmallow': 'مارشميلو',
};
const _notes = {
  'classic': 'بسيط ومعروف', 'pill': 'زرار فيه كلام', 'agent': 'موظف خدمة عملاء', 'minimal': 'هادي وشيك', 'bear': 'بيتكلم وبيرش 🧽', 'cat': 'بتهز ديلها', 'blob': 'وحش لطيف',
  'bag': 'لأي متجر', 'gift': 'هدايا وورد', 'star': 'تجميل وموضة', 'orb': 'شكل عصري ✦', 'duo': 'رسايل رايحة جاية', 'wave': 'بيسلّم على زباينك', 'robot': 'إلكترونيات وتقنية',
  'owl': 'كتب وتعليم', 'ghost': 'بيطير وبيهزّر', 'bunny': 'أطفال وألعاب', 'heart': 'تجميل وهدايا', 'cup': 'كافيهات وأكل', 'cart': 'سوبر ماركت وأي متجر', 'mail': 'رسالة جديدة 📩',
  'phone': 'شات على الموبايل', 'penguin': 'بيتمايل يمين وشمال', 'fox': 'شقي وبيهز ديله', 'panda': 'هادي وكيوت', 'frog': 'بينطّ 🐸', 'monkey': 'بيسمع مزيكا وبيسلّم 🎧', 'marshmallow': 'طري وبيتنطط وبيسلّم',
  'shirt': 'ملابس وموضة', 'box': 'شحن وتوصيل', 'diamond': 'إكسسوارات ومجوهرات', 'cake': 'حلويات ومخبوزات',
};
const _swatches = ['#e8774a', '#e8a33d', '#d64545', '#e84a8a', '#9b5de5', '#5b5bd6', '#1a73e8', '#0ea5a4', '#2f8f5b', '#6b8e23', '#1f3a5f', '#222222'];
const _free = ['classic', 'pill', 'agent', 'minimal', 'orb', 'duo', 'wave', 'mail', 'phone', 'bear'];

Color _hex(String h) {
  final v = int.tryParse(h.replaceFirst('#', ''), radix: 16) ?? 0xe8774a;
  return Color(0xFF000000 | v);
}

class MChatLookScreen extends StatefulWidget {
  const MChatLookScreen({super.key});
  @override
  State<MChatLookScreen> createState() => _MChatLookScreenState();
}

class _MChatLookScreenState extends State<MChatLookScreen> {
  final title = TextEditingController(), hex = TextEditingController();
  late String style, color, fit;
  String view = 'bubble', msg = '', logoMsg = '';
  bool msgOk = false, busyLogo = false;
  WebViewController? web;
  bool styles = Me.I.can('styles');

  Json get me => Me.I.value;

  /// what customers see now (the web's lookSaved): a shape / colour the plan doesn't have shows as the default
  (String, String) get saved {
    var st = me.s('bubbleStyle', 'classic'), col = me.s('brandColor', '#e8774a').toLowerCase();
    if (!styles) {
      if (!_free.contains(st)) st = 'classic';
      if (!_swatches.contains(col)) col = '#e8774a';
    }
    return (st, col);
  }

  @override
  void initState() {
    super.initState();
    final sv = saved;
    style = sv.$1;
    color = sv.$2;
    fit = me.s('logoFit', 'contain');
    title.text = me.s('chatTitle');
    hex.text = color;
    title.addListener(() {
      setState(() {});
      _post();
    });
    _makeWeb();
  }

  @override
  void dispose() {
    title.dispose();
    hex.dispose();
    super.dispose();
  }

  bool get changed {
    final sv = saved;
    return style != sv.$1 || color != sv.$2 || title.text.trim() != me.s('chatTitle') || fit != me.s('logoFit', 'contain');
  }

  String get _previewUrl {
    final dark = WidgetsBinding.instance.platformDispatcher.platformBrightness == Brightness.dark;
    return '$siteBase?store=${Uri.encodeComponent(Me.I.slug)}&preview=1&view=$view&style=$style&color=${Uri.encodeComponent(color)}&theme=${dark ? 'dark' : 'light'}';
  }

  void _makeWeb() {
    try {
      final c = WebViewController()
        ..setJavaScriptMode(JavaScriptMode.unrestricted)
        ..setNavigationDelegate(NavigationDelegate(onPageFinished: (_) => _post()));
      c.loadRequest(Uri.parse(_previewUrl));
      web = c;
    } catch (_) {
      web = null; // no web view on this platform (tests): the screen works without the preview
    }
  }

  void _reloadPreview() => web?.loadRequest(Uri.parse(_previewUrl));

  /// the unsaved title / shape / colour / logo to the preview (the web's postLook)
  void _post() {
    final m = {'type': 'chat-look', 'style': style, 'color': color, 'title': title.text.trim(), 'logo': me['logo'], 'logoFit': fit};
    web?.runJavaScript('window.postMessage(${jsonEncode(m)}, location.origin);').catchError((_) {});
  }

  void _pick({String? st, String? col, String? f}) {
    setState(() {
      if (st != null) style = st;
      if (col != null) {
        color = col.toLowerCase();
        hex.text = color;
      }
      if (f != null) fit = f;
    });
    _post();
  }

  Future<bool> _save() async {
    setState(() => msg = '');
    try {
      final r = asJson(await Api.I.post('store.ashx', {'bubbleStyle': style, 'brandColor': color, 'chatTitle': title.text.trim(), 'logoFit': fit}));
      if (r.has('slug')) {
        Me.I.set(r);
      } else {
        await Me.I.reload();
      }
      if (!mounted) return true;
      setState(() {
        title.text = me.s('chatTitle');
        msgOk = true;
      });
      toast(context, 'اتحفظ الشكل ✅ هيظهر في الشات على موقعك ولينك الشات');
      return true;
    } catch (e) {
      if (mounted) {
        setState(() {
          msg = errText(e);
          msgOk = false;
        });
      }
      return false;
    }
  }

  Future<void> _upLogo() async {
    setState(() => logoMsg = '');
    final img = await pickImage(context, png: true, trim: true, maxSide: 400);
    if (img == null || !mounted) return;
    setState(() => busyLogo = true);
    try {
      // under 300 KB (StoreLogo.MaxBytes): smaller again if a big detailed PNG is still over it
      var pic = img;
      for (final side in const [320, 256, 200]) {
        if (pic.bytes.length <= 290 * 1024) break;
        pic = await resizeImage(img.bytes, maxSide: side, png: true);
      }
      if (pic.bytes.length > 300 * 1024) throw ApiError(400, 'too_big', 'اللوجو لسه كبير بعد التصغير، جرّب صورة أبسط.');
      final wasLive = me.s('bubbleStyle') == 'logo';
      final r = asJson(await Api.I.post('logo.ashx', {'data': pic.dataUrl}));
      if (r.has('slug')) {
        Me.I.set(r);
      } else {
        await Me.I.reload();
      }
      if (!mounted) return;
      _pick(st: 'logo');
      _reloadPreview();
      toast(context, wasLive ? 'اتغيّر اللوجو ✅ وظهر لزباينك' : 'اترفع اللوجو ✅ دوس «حفظ الشكل» عشان يظهر لزباينك');
    } catch (e) {
      if (mounted) setState(() => logoMsg = errText(e));
    } finally {
      if (mounted) setState(() => busyLogo = false);
    }
  }

  Future<void> _delLogo() async {
    if (!await confirm(context, title: 'تشيل اللوجو؟', body: 'لو الفقاعة عاملة باللوجو، هترجع لشكل «كلاسيك» لحد ما تختار شكل تاني.', ok: 'شيله', cancel: 'سيبه', danger: true)) return;
    setState(() => logoMsg = '');
    try {
      final r = asJson(await Api.I.post('logo.ashx', {'remove': true}));
      if (r.has('slug')) {
        Me.I.set(r);
      } else {
        await Me.I.reload();
      }
      if (!mounted) return;
      if (style == 'logo') _pick(st: me.s('bubbleStyle') == 'logo' ? 'classic' : me.s('bubbleStyle', 'classic'));
      _reloadPreview();
      toast(context, 'اتشال اللوجو');
    } catch (e) {
      if (mounted) setState(() => logoMsg = errText(e));
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final def = me.s('name', me.s('botName'));
    // a shape, a colour or a name picked and not saved: going back asks first (the web's leaveAsk, the CRO review)
    return PopScope(
      canPop: !changed,
      onPopInvokedWithResult: (didPop, _) async {
        if (didPop) return;
        final r = await askLeave(context, 'الشكل واللون اللي اخترتهم لسه ماتحفظوش. لو خرجت من غير حفظ هيرجعوا زي ما كانوا.');
        if (r == null || !context.mounted) return;
        if (r && !await _save()) return;
        if (context.mounted) Navigator.of(context).pop();
      },
      child: SbPage(
      title: 'شكل الشات',
      actions: [TextButton(onPressed: changed ? _save : null, child: Text(changed ? 'حفظ الشكل •' : 'محفوظ ✓'))],
      body: Items([
        Text('ده شكل الشات على موقعك ولينك الشات (الواتساب والماسنجر بيفضلوا بشكلهم). اختار الفقاعة واللون، والتغيير بيظهر في المعاينة على طول.', style: TextStyle(color: s.muted, height: 1.5)),
        _preview(context),
        Panel(title: 'اسم الشات', sub: 'الاسم اللي بيظهر فوق في الشات جنب صورة المساعد، وفي عنوان صفحة الشات.', children: [
          Field(title, 'اسم الشات', hint: def, maxLength: 80, helper: 'سيبه فاضي عشان يظهر اسم المتجر: $def. مثلًا: "خدمة العملاء" أو "اسألنا 💬".'),
        ]),
        if (styles) _logo(context),
        Panel(title: 'شكل الفقاعة', sub: 'الفقاعة اللي بتظهر في ركن موقعك، والزبون بيدوس عليها عشان يفتح الشات.', children: [
          for (final g in _groups)
            if (!g.$3 || styles) ...[
              Text(g.$1, style: const TextStyle(fontWeight: FontWeight.w700)),
              Wrap(spacing: 8, runSpacing: 8, children: [for (final id in g.$2) _styleChip(context, id)]),
            ],
          if (!styles) Note('✨ الأشكال اللي عليها 🔒 متاحة مع باقة أعلى. جرّبها في المعاينة دلوقتي، واحفظها بعد الترقية.', color: s.info),
        ]),
        Panel(title: 'اللون الأساسي', sub: 'اختار لون قريب من لون موقعك أو اللوجو. لون الكلام جوه الشات بيتظبط لوحده عشان يبقى واضح.', children: [
          Wrap(spacing: 10, runSpacing: 10, children: [
            for (final h in _swatches)
              InkWell(
                onTap: () => _pick(col: h),
                customBorder: const CircleBorder(),
                child: Container(
                  width: 38,
                  height: 38,
                  decoration: BoxDecoration(color: _hex(h), shape: BoxShape.circle, border: Border.all(color: color == h ? s.ink : Colors.transparent, width: 3)),
                  child: color == h ? const Icon(Icons.check_rounded, color: Colors.white, size: 20) : null,
                ),
              ),
          ]),
          if (styles)
            Row(children: [
              Container(width: 34, height: 34, decoration: BoxDecoration(color: _hex(color), borderRadius: BorderRadius.circular(8), border: Border.all(color: s.line))),
              const SizedBox(width: 10),
              Expanded(
                child: Field(hex, 'أو حط كود لون موقعك', hint: '#1a73e8', dir: TextDirection.ltr, maxLength: 7, onChanged: (v) {
                  var t = v.trim();
                  if (!t.startsWith('#')) t = '#$t';
                  if (RegExp(r'^#[0-9a-fA-F]{6}$').hasMatch(t)) {
                    setState(() => color = t.toLowerCase());
                    _post();
                  }
                }),
              ),
            ])
          else
            Text('الألوان التانية وكود لون موقعك متاحين مع باقة أعلى.', style: TextStyle(color: s.muted, fontSize: 12.5)),
        ]),
        if (msg.isNotEmpty) Msg(msg, ok: msgOk),
        if (changed) BusyButton('حفظ الشكل', expand: true, onPressed: _save) else const FilledButton(onPressed: null, child: Text('محفوظ ✓')),
      ]),
    ));
  }

  Widget _preview(BuildContext context) {
    final s = Sb.of(context);
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      Seg<String>(
        values: const ['bubble', 'page'],
        selected: view,
        label: (v) => v == 'bubble' ? 'على موقعك' : 'صفحة الشات',
        onPick: (v) {
          setState(() => view = v);
          _reloadPreview();
        },
      ),
      const SizedBox(height: 8),
      ClipRRect(
        borderRadius: BorderRadius.circular(16),
        child: Container(
          height: 440,
          decoration: BoxDecoration(border: Border.all(color: s.line), borderRadius: BorderRadius.circular(16)),
          child: web == null
              ? Center(child: Text('المعاينة مش متاحة هنا.', style: TextStyle(color: s.muted)))
              : WebViewWidget(controller: web!, gestureRecognizers: {Factory<EagerGestureRecognizer>(() => EagerGestureRecognizer())}),
        ),
      ),
    ]);
  }

  Widget _logo(BuildContext context) {
    final s = Sb.of(context);
    final logo = me.s('logo');
    return Panel(title: '🖼️ لوجو متجرك', sub: 'ارفع لوجو متجرك، وهيبقى هو فقاعة الشات وصورة المساعد جوه الشات. الأحسن صورة مربعة بخلفية شفافة.', children: [
      Row(children: [
        Container(
          width: 64,
          height: 64,
          clipBehavior: Clip.antiAlias,
          decoration: BoxDecoration(color: Colors.white, shape: BoxShape.circle, border: Border.all(color: s.line)),
          padding: fit == 'cover' ? EdgeInsets.zero : const EdgeInsets.all(8),
          child: logo.isEmpty ? Icon(Icons.image_outlined, color: s.muted) : Image.network('${Config.base}/$logo', fit: fit == 'cover' ? BoxFit.cover : BoxFit.contain, errorBuilder: (_, _, _) => Icon(Icons.broken_image_outlined, color: s.muted)),
        ),
        const SizedBox(width: 12),
        Expanded(
          child: Wrap(spacing: 8, runSpacing: 8, children: [
            FilledButton(onPressed: busyLogo ? null : _upLogo, child: Text(busyLogo ? '⏳ بنجهّز اللوجو…' : logo.isNotEmpty ? '🔄 غيّر اللوجو' : '⬆️ ارفع اللوجو')),
            if (logo.isNotEmpty) OutlinedButton(onPressed: _delLogo, style: OutlinedButton.styleFrom(foregroundColor: s.err), child: const Text('شيل اللوجو')),
          ]),
        ),
      ]),
      if (logo.isNotEmpty) Seg<String>(values: const ['contain', 'cover'], selected: fit, label: (v) => v == 'contain' ? 'جوه دايرة بيضا' : 'يملى الدايرة', onPick: (v) => _pick(f: v)),
      if (logoMsg.isNotEmpty) Msg(logoMsg),
    ]);
  }

  Widget _styleChip(BuildContext context, String id) {
    final s = Sb.of(context);
    final on = style == id;
    final locked = !styles && !_free.contains(id);
    final hasLogo = me.s('logo').isNotEmpty;
    return InkWell(
      borderRadius: BorderRadius.circular(12),
      onTap: () {
        if (id == 'logo' && !hasLogo) {
          _upLogo();
          return;
        }
        _pick(st: id);
      },
      child: Container(
        width: 104,
        padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 8),
        decoration: BoxDecoration(
          color: on ? s.brand.withValues(alpha: .10) : s.card,
          borderRadius: BorderRadius.circular(12),
          border: Border.all(color: on ? s.brand : s.line, width: on ? 2 : 1),
        ),
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text('${on ? '✓ ' : ''}${locked ? '🔒 ' : ''}${_names[id] ?? id}', maxLines: 1, overflow: TextOverflow.ellipsis, style: TextStyle(fontWeight: FontWeight.w700, fontSize: 13, color: on ? s.brand : s.ink)),
          Text(id == 'logo' ? (hasLogo ? 'صورة متجرك' : 'دوس وارفع اللوجو') : _notes[id] ?? '', maxLines: 2, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 11.5)),
        ]),
      ),
    );
  }
}

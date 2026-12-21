// /m/shop-menu: «المنيو والـ QR» (the web's shop-admin/menu.js): the menu page of a restaurant template (<store>/menu, ShopMenu.cs).
//   Its link (copy, share, open), the three choices POST {a:"settings", settings: {menu: {pics, order, note}}}, and the table card with its
//   QR code: a picture to share, or 4 on an A4 page to print. Only while the state has «menu» (the store's template has such a page).
import 'dart:convert';
import 'dart:typed_data';
import 'dart:ui' as ui;

import 'package:flutter/rendering.dart';
import 'package:material_ui/material_ui.dart';
import 'package:qr_flutter/qr_flutter.dart';

import '../../ui/files.dart';
import '../../ui/kit.dart';
import '../../ui/web_screen.dart';
import 'common.dart';

class ShopMenuScreen extends StatefulWidget {
  const ShopMenuScreen({super.key});
  @override
  State<ShopMenuScreen> createState() => _ShopMenuScreenState();
}

class _ShopMenuScreenState extends State<ShopMenuScreen> {
  final cardKey = GlobalKey();
  bool ready = false, dirty = false;
  Object? error;
  bool pics = true, order = true;
  List<TextEditingController> note = twoOf(null);

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    for (final c in note) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => error = null);
    try {
      await ShopState.I.load();
      if (!mounted) return;
      final o = ShopState.I.settings.m('menu');
      setState(() {
        pics = o['pics'] != false;
        order = o['order'] != false;
        for (final c in note) {
          c.dispose();
        }
        note = twoOf(o['note']);
        dirty = false;
        ready = true;
      });
    } catch (e) {
      if (mounted) setState(() => error = e);
    }
  }

  void ch(VoidCallback f) => setState(() {
        f();
        dirty = true;
      });

  Future<void> save() async {
    await shopPost('settings', {
      'settings': {
        'menu': {'pics': pics, 'order': order, 'note': twoText(note)},
      },
    });
    if (!mounted) return;
    setState(() => dirty = false);
    toast(context, 'اتحفظ. المنيو هيتغيّر خلال دقيقة.');
  }

  /// an open store: its page. Not open yet: the owner's private preview, on the menu itself
  Future<void> see(Json m) async {
    if (m.b('open')) return openWeb(context, m.s('url'), 'المنيو');
    final r = await shopPost('preview');
    if (mounted) openWeb(context, '${r.s('url')}/menu?f=1', 'المنيو (معاينة)');
  }

  /// the card on the screen as a picture, 1240 px wide (A6 at 300 dots an inch)
  Future<Uint8List> cardPng() async {
    final box = cardKey.currentContext!.findRenderObject()! as RenderRepaintBoundary;
    final im = await box.toImage(pixelRatio: 1240 / box.size.width);
    final b = await im.toByteData(format: ui.ImageByteFormat.png);
    im.dispose();
    return b!.buffer.asUint8List();
  }

  Future<void> shareCard(String slug) async {
    final png = await cardPng();
    if (mounted) await shareFile(context, png, 'menu-card-$slug.png', mime: 'image/png');
  }

  Future<void> printCards() async {
    final src = 'data:image/png;base64,${base64Encode(await cardPng())}';
    await printHtml(
      '<!doctype html><html><head><meta charset="utf-8"><style>@page{size:A4 portrait;margin:0}body{margin:0;font-size:0}'
      'img{width:105mm;height:148mm;outline:1px dashed #bbb;outline-offset:-1px}</style></head><body>${'<img src="$src">' * 4}</body></html>',
      name: 'menu-cards',
    );
  }

  @override
  Widget build(BuildContext context) => LeaveGuard(
        dirty: dirty,
        child: SbPage(
          title: 'المنيو والـ QR',
          fab: dirty ? SaveFab(onSave: save) : null,
          body: !ready
              ? error != null
                  ? ErrorState(message: errText(error!), onRetry: _load)
                  : const Center(child: CircularProgressIndicator())
              : ValueListenableBuilder<Json>(valueListenable: ShopState.I, builder: (context, st, _) => Items(_items(context, st))),
        ),
      );

  List<Widget> _items(BuildContext context, Json st) {
    final m = st.mOrNull('menu');
    if (m == null) return [const RcCard2('صفحة المنيو بتيجي مع قوالب المطاعم', 'اختار «سُفرة» أو «قعدة» أو «عزومة» أو «ع الماشي» أو «لقطة» من «القالب والصفحة الرئيسية»، وهي هتتعمل لوحدها من منتجاتك.')];
    final s = Sb.of(context), url = m.s('url'), n = m.i('items'), scans = m.i('scans');
    return [
      if (!m.b('open'))
        RcCard2(
          'اللينك لسه مش مفتوح للزباين',
          st.s('status') != 'live'
              ? 'هيفتح أول ما متجرك يتنشر. تقدر تجهّز الكود وتطبعه من دلوقتي، اللينك مش هيتغيّر.'
              : !m.b('published')
                  ? 'القالب الجديد لسه ماتنشرش. دوس «انشر التعديلات» والمنيو هيفتح.'
                  : 'متجرك واقف دلوقتي. أول ما يرجع يشتغل المنيو هيفتح.',
        ),
      FormCard(
        title: 'المنيو بتاعك',
        sub: 'بيتعمل لوحده من أقسامك ومنتجاتك${n > 0 ? ' (${plural(n, 'صنف واحد', 'صنفين', 'أصناف', 'صنف')})' : ''}. أي سعر أو صنف تغيّره بيتغيّر في المنيو خلال دقيقة، والكود المطبوع بيفضل شغال.',
        children: [
          Row(children: [
            Expanded(child: Text(url.replaceFirst(RegExp(r'^https?://'), ''), textDirection: TextDirection.ltr, textAlign: TextAlign.end, style: TextStyle(color: s.brand, fontWeight: FontWeight.w600))),
            IconButton(tooltip: 'انسخ لينك المنيو', icon: const Icon(Icons.copy_rounded, size: 20), onPressed: () => copyText(context, url)),
          ]),
          Btns([
            BusyButton('شوف المنيو', icon: Icons.visibility_outlined, onPressed: () => see(m)),
            OutlinedButton.icon(onPressed: () => shareText(context, 'منيو ${st.s('name')}:\n$url'), icon: const Icon(Icons.ios_share_rounded, size: 19), label: const Text('ابعته لزبون')),
          ]),
          if (n == 0) const Hint('لسه مفيش أصناف ظاهرة. ضيف منتجاتك والمنيو هيتملي لوحده.'),
        ],
      ),
      FormCard(title: 'شكل المنيو', children: [
        SwitchRow(title: 'صور الأصناف', sub: 'الزبون يدوس على الصورة تكبر', value: pics, onChanged: (v) => ch(() => pics = v)),
        SwitchRow(title: 'زرار «اطلب أونلاين»', sub: 'بيفتح متجرك. اقفله لو المنيو للي قاعدين في المكان بس', value: order, onChanged: (v) => ch(() => order = v)),
        Two(note, 'سطر تحت اسم المكان (اختياري)', hint: 'زي: الأسعار شاملة الضريبة', maxLength: 160, onChanged: (_) {
          if (!dirty) setState(() => dirty = true);
        }),
      ]),
      FormCard(title: 'كود الـ QR', sub: 'حطّه على الترابيزات أو الباب أو الكيس. الزبون يصوّره بالموبايل والمنيو يفتح.', children: [
        Center(child: ConstrainedBox(constraints: const BoxConstraints(maxWidth: 310), child: RepaintBoundary(key: cardKey, child: MenuCard(st: st)))),
        Btns([
          BusyButton('شارك الكارت', icon: Icons.ios_share_rounded, onPressed: () => shareCard(st.s('slug'))),
          BusyButton('اطبع 4 كروت في ورقة', icon: Icons.print_outlined, ghost: true, onPressed: printCards),
        ]),
        Hint(scans > 0
            ? 'الكود جاب ${plural(scans, 'زيارة واحدة', 'زيارتين', 'زيارات', 'زيارة')} في آخر 30 يوم.'
            : 'كل زيارة من الكود بتتعدّ هنا، وفي «الزوار جم منين» باسم «كود المنيو (QR)».'),
      ]),
    ];
  }
}

/// a quiet note card at the top (the web's .sm-rc y)
class RcCard2 extends StatelessWidget {
  final String title, sub;
  const RcCard2(this.title, this.sub, {super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return CardBox(
      color: Color.alphaBlend(s.warn.withValues(alpha: .09), s.card),
      border: s.warn.withValues(alpha: .35),
      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Icon(Icons.info_outline_rounded, color: s.warn, size: 22),
        const SizedBox(width: 10),
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(title, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14.5, height: 1.45)),
            Text(sub, style: TextStyle(color: s.muted, fontSize: 13, height: 1.6)),
          ]),
        ),
      ]),
    );
  }
}

Color _hex(String v, Color or) {
  final n = int.tryParse(v.replaceFirst('#', ''), radix: 16);
  return n == null || v.length != 7 ? or : Color(0xFF000000 | n);
}

/// the card for the table (menu.js drawCard): A6, in the menu's own colours; the code stays black on white so every camera reads it
class MenuCard extends StatelessWidget {
  final Json st;
  const MenuCard({super.key, required this.st});
  @override
  Widget build(BuildContext context) {
    final m = st.m('menu'), k = m.m('colors'), logo = st.m('draft').s('logo');
    final bg = _hex(k.s('bg'), Colors.white), fg = _hex(k.s('fg'), const Color(0xFF111111)), mut = _hex(k.s('mut'), const Color(0xFF555555)), ac = _hex(k.s('ac'), const Color(0xFF111111));
    Widget line(String t, double size, FontWeight w, Color c, [TextDirection d = TextDirection.rtl]) => SizedBox(
          width: 1040,
          child: FittedBox(fit: BoxFit.scaleDown, child: Text(t, textDirection: d, maxLines: 1, textScaler: TextScaler.noScaling, style: TextStyle(fontFamily: 'Plex', fontSize: size, fontWeight: w, color: c, height: 1.35, decoration: TextDecoration.none))),
        );
    return AspectRatio(
      aspectRatio: 1240 / 1748,
      child: FittedBox(
        child: Container(
          width: 1240,
          height: 1748,
          color: bg,
          child: Column(mainAxisAlignment: MainAxisAlignment.center, children: [
            if (logo.isNotEmpty) ...[
              SizedBox(width: 520, height: 210, child: Image.network(ShopState.I.img(logo, big: true), fit: BoxFit.contain, errorBuilder: (_, _, _) => const SizedBox())),
              const SizedBox(height: 22),
            ],
            line(st.s('name'), logo.isEmpty ? 120 : 70, FontWeight.w700, fg),
            const SizedBox(height: 34),
            Container(
              padding: const EdgeInsets.all(22),
              decoration: BoxDecoration(color: ac, borderRadius: BorderRadius.circular(52)),
              child: Container(
                padding: const EdgeInsets.all(76),
                decoration: BoxDecoration(color: Colors.white, borderRadius: BorderRadius.circular(34)),
                child: QrImageView(
                  data: m.s('qr'),
                  size: 668,
                  padding: EdgeInsets.zero,
                  backgroundColor: Colors.white,
                  eyeStyle: const QrEyeStyle(eyeShape: QrEyeShape.square, color: Color(0xFF111111)),
                  dataModuleStyle: const QrDataModuleStyle(dataModuleShape: QrDataModuleShape.square, color: Color(0xFF111111)),
                ),
              ),
            ),
            const SizedBox(height: 44),
            line('صوّر الكود وشوف المنيو', 78, FontWeight.w700, fg),
            line('Scan for the menu', 46, FontWeight.w400, mut, TextDirection.ltr),
            const SizedBox(height: 26),
            line(m.s('url').replaceFirst(RegExp(r'^https?://'), ''), 40, FontWeight.w600, fg, TextDirection.ltr),
          ]),
        ),
      ),
    );
  }
}

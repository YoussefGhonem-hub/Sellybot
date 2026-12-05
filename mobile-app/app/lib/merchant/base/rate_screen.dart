// «⭐ قيّم Sellybot» (the user, 2026-12-02; SellyReviews.cs, the web's reviews.html#rate): the owner rates Sellybot itself, 1-5 stars,
// a comment if they like, and the name shown (their store's by default) or none («تاجر على Sellybot»). It shows on the public page
// (sellybot.online/reviews.html) only after Sellybot's admin approves it, and any edit waits for that again. One per account: send,
// edit, delete. GET rate.ashx?action=mine, POST ?action=save {stars, text, name, anon}, POST ?action=delete {}.
// Open on a closed account too (ui/guide.dart _lockOpen): rating needs no plan. Not the «متجري» store reviews (/m/reviews).
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';

const _anonName = 'تاجر على Sellybot';
const _pageUrl = 'https://sellybot.online/reviews.html';
const _starWords = ['', 'مش عاجبني', 'محتاج يتحسّن', 'كويس', 'حلو جدًا', 'ممتاز 🔥'];   // the same words as reviews.html
const _gold = Color(0xFFF2B01E);

class RateScreen extends StatefulWidget {
  const RateScreen({super.key});
  @override
  State<RateScreen> createState() => _RateScreenState();
}

class _RateScreenState extends State<RateScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  final text = TextEditingController();
  final name = TextEditingController();
  Json? d;
  int stars = 0;
  bool anon = false, editing = false;

  @override
  void dispose() {
    text.dispose();
    name.dispose();
    super.dispose();
  }

  Json? get review => d?.mOrNull('review');

  void _fill(Json r) {
    d = r;
    final rv = r.mOrNull('review');
    stars = rv?.i('stars') ?? 0;
    text.text = rv?.s('text') ?? '';
    anon = rv?.b('anon') ?? false;
    final nm = rv?.s('name') ?? '';
    name.text = nm.isNotEmpty ? nm : r.m('store').s('name');
    editing = rv == null;
  }

  Future<Json> _load() async {
    final r = asJson(await Api.I.get('rate.ashx', q: {'action': 'mine'}));
    _fill(r);
    return r;
  }

  Future<void> _save() async {
    if (stars < 1) throw ApiError(400, 'bad_stars', 'اختار عدد النجوم الأول ⭐');
    final nm = name.text.trim();
    if (!anon && (nm.length < 2 || nm.length > 60)) throw ApiError(400, 'bad_name', 'اكتب الاسم اللي يظهر (من ٢ لـ ٦٠ حرف)، أو اختار «من غير اسم».');
    if (text.text.trim().length > 1000) throw ApiError(400, 'long_text', 'الكلام طويل، خليه ١٠٠٠ حرف بالكتير.');
    final had = review != null;
    final r = asJson(await Api.I.post('rate.ashx', {'stars': stars, 'text': text.text.trim(), 'name': nm, 'anon': anon}, q: {'action': 'save'}));
    if (!mounted) return;
    setState(() => _fill(r));
    toast(context, had ? 'اتحفظ ✅ وهيستنى موافقة Sellybot تاني' : 'شكرًا ليك 🙏 تقييمك وصلنا، وهيظهر بعد موافقة Sellybot');
  }

  Future<void> _delete() async {
    if (!await confirm(context, title: 'تمسح تقييمك؟', body: 'تقييمك هيتمسح ومش هيظهر في صفحة التقييمات. تقدر تقيّم تاني في أي وقت.', ok: 'امسح التقييم', danger: true)) return;
    final r = asJson(await Api.I.post('rate.ashx', {}, q: {'action': 'delete'}));
    if (!mounted) return;
    setState(() => _fill(r));
    toast(context, 'تقييمك اتمسح');
  }

  @override
  Widget build(BuildContext context) {
    return SbPage(
      title: 'قيّم Sellybot',
      body: LoadView<Json>(key: key, load: _load, builder: (context, _, reload) => editing ? _form(context) : _status(context)),
    );
  }

  // ---------- writing or editing ----------
  Widget _form(BuildContext context) {
    final s = Sb.of(context);
    final had = review != null;
    return Items([
      CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Text(had ? '✏️ عدّل تقييمك' : '⭐ رأيك في Sellybot', style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 17)),
          const SizedBox(height: 4),
          Text('رأيك بيساعدنا نحسّن Sellybot، وبيساعد تجار تانيين يعرفوا هو بيعمل إيه بجد.', style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.6)),
          const SizedBox(height: 14),
          RateStars(stars, (i) => setState(() => stars = i)),
          const SizedBox(height: 14),
          Field(text, 'رأيك في كلمتين (لو حابب)', multiline: true, maxLength: 1000, hint: 'إيه اللي عجبك؟ وإيه اللي نحسّنه؟', onChanged: (_) => setState(() {})),
          const SizedBox(height: 4),
          SwitchRow(title: '🙈 من غير اسم', sub: 'هيظهر: «$_anonName»', value: anon, onChanged: (v) => setState(() => anon = v)),
          if (!anon) ...[
            const SizedBox(height: 6),
            Field(name, 'الاسم اللي يظهر', maxLength: 60, helper: 'اسم متجرك أو اسمك، زي ما تحب.', onChanged: (_) => setState(() {})),
          ],
        ]),
      ),
      Section(title: 'شكله في صفحة التقييمات', children: [_preview(context, stars, text.text, anon ? _anonName : name.text.trim())]),
      Note('تقييمك بيظهر لكل الناس في صفحة التقييمات بعد ما فريق Sellybot يوافق عليه، وأي تعديل بعد كده بيرجع يستنى الموافقة.', icon: '⏳'),
      BusyButton(had ? 'احفظ التعديل' : 'ابعت تقييمك', expand: true, onPressed: _save),
      if (had)
        TextButton(
          onPressed: () => setState(() {
            final r = d!;
            _fill(r);
            editing = false;
          }),
          child: const Text('إلغاء'),
        ),
    ]);
  }

  // ---------- after sending ----------
  Widget _status(BuildContext context) {
    final s = Sb.of(context);
    final r = review!;
    final page = d!.s('page', _pageUrl);
    final (label, color, line) = switch (r.s('status')) {
      'approved' => ('✅ منشور في صفحة التقييمات', s.ok, 'شكرًا ليك 🙏 تقييمك ظاهر لكل الناس في صفحة التقييمات.'),
      'rejected' => ('مااتنشرش', s.err, 'تقييمك وصلنا بس مااتنشرش في صفحة التقييمات. تقدر تعدّله وتبعته تاني.'),
      _ => ('⏳ مستني موافقة Sellybot', s.warn, 'تقييمك وصلنا 🙏 وهيظهر في صفحة التقييمات أول ما فريق Sellybot يوافق عليه.'),
    };
    final edited = r.s('updated').isNotEmpty && r.s('updated') != r.s('at');
    return Items([
      CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Pill(label, color: color),
          const SizedBox(height: 10),
          Text(line, style: const TextStyle(fontSize: 14, height: 1.6)),
          const SizedBox(height: 6),
          Text('اتبعت ${date(r.s('at'))}${edited ? ' · اتعدّل ${date(r.s('updated'))}' : ''}', style: TextStyle(color: s.muted, fontSize: 12.5)),
        ]),
      ),
      Section(title: 'تقييمك', children: [_preview(context, r.i('stars'), r.s('text'), r.b('anon') ? d!.s('anonName', _anonName) : r.s('name'))]),
      BusyButton('✏️ عدّل تقييمك', expand: true, onPressed: () async => setState(() => editing = true)),
      OutlinedButton.icon(onPressed: () => openUrl(context, page), icon: const Text('🔗'), label: const Text('شوف صفحة التقييمات')),
      BusyButton('🗑️ امسح تقييمك', ghost: true, danger: true, expand: true, onPressed: _delete),
    ]);
  }

  /// the review as the public page shows it
  Widget _preview(BuildContext context, int n, String body, String who) {
    final s = Sb.of(context);
    final k = n.clamp(0, 5);
    final shown = who.isEmpty ? '…' : who;
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Text.rich(
          TextSpan(children: [
            TextSpan(text: '★' * k, style: const TextStyle(color: _gold)),
            TextSpan(text: '★' * (5 - k), style: TextStyle(color: s.line)),
          ]),
          style: const TextStyle(fontSize: 19, letterSpacing: 1),
        ),
        if (body.trim().isNotEmpty) ...[
          const SizedBox(height: 8),
          Text('«${body.trim()}»', style: const TextStyle(fontSize: 14.5, height: 1.7)),
        ],
        const SizedBox(height: 10),
        Row(children: [
          Avatar(shown, size: 30),
          const SizedBox(width: 8),
          Expanded(child: Text(shown, style: const TextStyle(fontWeight: FontWeight.w700))),
        ]),
      ]),
    );
  }
}

/// the five stars to pick from, with the words under them (this page and the window, rate_ask.dart)
class RateStars extends StatelessWidget {
  final int stars;
  final ValueChanged<int> onChanged;
  final double size;
  const RateStars(this.stars, this.onChanged, {super.key, this.size = 44});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Column(children: [
      Directionality(
        // 1 on the right, the way the page reads
        textDirection: TextDirection.rtl,
        child: Row(mainAxisAlignment: MainAxisAlignment.center, children: [
          for (var i = 1; i <= 5; i++)
            Semantics(
              button: true,
              selected: stars == i,
              label: '${fmt(i)} من ٥ نجوم',
              excludeSemantics: true,
              child: InkResponse(
                key: ValueKey('rate-star-$i'),
                onTap: () => onChanged(i),
                radius: size * .64,
                child: Padding(
                  padding: const EdgeInsets.symmetric(horizontal: 4, vertical: 2),
                  child: AnimatedScale(
                    scale: stars == i ? 1.18 : 1,
                    duration: const Duration(milliseconds: 160),
                    child: Text('★', style: TextStyle(fontSize: size, height: 1.1, color: i <= stars ? _gold : s.line)),
                  ),
                ),
              ),
            ),
        ]),
      ),
      const SizedBox(height: 2),
      Text(stars == 0 ? 'دوس على النجوم' : '${fmt(stars)} من ٥ · ${_starWords[stars]}',
          style: TextStyle(color: stars == 0 ? s.muted : s.ink, fontWeight: stars == 0 ? FontWeight.w400 : FontWeight.w600, fontSize: 14)),
    ]);
  }
}

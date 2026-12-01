// What the three SellyStore screens share: the words super.js uses for a store's state, its rent, a report's reason and
// what failed; the template names (admin.html keeps them from the list, so does the app); and a few small pieces.
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../ui/kit.dart';

/// one POST {a, id, ...} to shop-admin.ashx, then the badges and the toast. Approve, send back and close also tell the owner on
/// WhatsApp from Sellybot's number (ShopSuper.Tell); when that can't go, `wa` says why, and the toast says the action was done
/// but the message won't reach him (super.js, 2026-12-01). The answer comes back (the whole list, like the web's).
Future<Json> shopAct(BuildContext context, int id, Json body, String msg) async {
  final r = asJson(await Api.I.post('shop-admin.ashx', {...body, 'id': id}));
  Badges.I.refresh();
  if (!context.mounted) return r;
  final a = body.s('a');
  const done = {'approve': 'اتفتح ✅', 'reject': 'رجّعناه للتعديل', 'close': 'اتقفل'};
  if (r.s('wa').isNotEmpty && done.containsKey(a)) {
    toast(context, '${done[a]}، بس رسالة الواتساب مش هتوصل لصاحبه: ${r.s('wa')}', error: true);
  } else {
    toast(context, msg);
  }
  return r;
}

/// the reason the owner will read (super.js .sp-why: 3 to 400 letters); null = cancelled
Future<String?> askShopWhy(BuildContext context, String title, {String ok = 'ابعت', bool danger = false}) async {
  final w = await prompt(context, title: title, label: 'السبب', hint: 'اكتب السبب، صاحب المتجر هيشوفه', multiline: true, required: true, maxLength: 400, ok: ok, danger: danger);
  if (w == null) return null;
  if (w.trim().length < 3) {
    if (context.mounted) toast(context, 'اكتب السبب.', error: true);
    return null;
  }
  return w.trim();
}

/// «🔒 اقفل» / «🔓 افتحه تاني» for one store, from its page or from «كل المتاجر» (42d2e57 on the web). true = done.
Future<bool> shopCloseOrOpen(BuildContext context, Json x) async {
  final id = x.i('id'), name = x.s('name');
  if (x.s('status') == 'closed') {
    final ok = await confirm(context,
        title: 'تفتح «$name» تاني؟',
        body: 'بيرجع زي ما كان قبل القفل: لو كان شغال، الزباين يقدروا يفتحوه تاني طالما إيجاره أو أيامه المجانية لسه شغالة، ولو كان لسه بيجهّز، صاحبه يكمّل تجهيزه.',
        ok: 'افتحه',
        cancel: 'رجوع');
    if (!ok || !context.mounted) return false;
    await shopAct(context, id, {'a': 'reopen'}, 'اتفتح تاني.');
    return true;
  }
  final why = await askShopWhy(context, 'تقفل «$name»؟', ok: '🔒 اقفل المتجر', danger: true);
  if (why == null || !context.mounted) return false;
  await shopAct(context, id, {'a': 'close', 'why': why}, 'اتقفل، وبعتنا السبب لصاحبه.');
  return true;
}

/// super.js ST: a store's state
Pill shopStatus(BuildContext context, String status) {
  final s = Sb.of(context);
  return switch (status) {
    'review' => Pill('مستني مراجعتك', color: s.warn),
    'live' => Pill('شغال', color: s.ok),
    'closed' => Pill('مقفول', color: s.err),
    _ => const Pill('بيجهّز'),
  };
}

/// a report's reason (super.js)
String reportReason(String r) => const {'fraud': 'نصب أو طلب ماوصلش', 'fake': 'منتج مقلّد', 'banned': 'منتج ممنوع', 'other': 'حاجة تانية'}[r] ?? r;

/// what failed (super.js FL)
String failWhat(String w) => const {'order': 'طلب فشل', 'page': 'صفحة وقعت', 'image': 'صورة ماترفعتش', 'wa': 'رسالة واتساب ماوصلتش', 'chat': 'شات المتجر'}[w] ?? w;

/// the rent column of «كل المتاجر» (one row of the list)
String rentText(Json x) {
  if (x.b('inPlan')) return 'جوه الباقة';
  if (x.b('inFree') && !x.b('on')) return '🎁 مجاني لحد ${date(x.s('free'))}';
  if (x.s('until').isNotEmpty) return x.i('days') >= 0 ? 'باقي ${fmt(x.i('days'))} يوم' : 'خلص ${date(x.s('until'))}';
  if (x.s('free').isNotEmpty) return 'المجاني خلص ${date(x.s('free'))}';
  return '—';
}

/// «الإيجار» on one store (its `service`)
String rentOne(Json v) {
  if (v.b('inPlan')) return 'جوه الباقة';
  if (v.b('inFree') && !v.b('on')) return '🎁 مجاني لحد ${date(v.s('free'))}';
  if (v.s('until').isNotEmpty) return 'لحد ${date(v.s('until'))}';
  if (v.s('free').isNotEmpty) return 'اليومين المجانيين خلصوا ${date(v.s('free'))}';
  return 'مش متفعّل (أول فتح بيدّيه يومين ببلاش)';
}

/// template id -> its name (from settings.templates of GET shop-admin.ashx), like TN in super.js
final Map<String, String> tplNames = {};
void rememberTemplates(Json all) {
  for (final t in all.m('settings').ls('templates')) {
    tplNames[t.s('id')] = t.s('name');
  }
}

/// left-to-right text (links, slugs, keys) inside the right-to-left page
Widget ltr(String text, {TextStyle? style, bool select = false, int? maxLines}) => select
    ? SelectableText(text, textDirection: TextDirection.ltr, style: style, maxLines: maxLines)
    : Text(text, textDirection: TextDirection.ltr, style: style, maxLines: maxLines, overflow: maxLines == null ? null : TextOverflow.ellipsis);

/// a small number with its label under it (the web's table cells, as tiles)
class MiniStat extends StatelessWidget {
  final String label, value;
  final Color? color;
  const MiniStat(this.label, this.value, {super.key, this.color});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 7),
      decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(10), border: Border.all(color: s.line)),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, mainAxisSize: MainAxisSize.min, children: [
        Text(value, style: TextStyle(fontWeight: FontWeight.w700, fontSize: 15.5, color: color ?? s.ink)),
        Text(label, maxLines: 1, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 11.5)),
      ]),
    );
  }
}

/// MiniStats [cols] per row
class StatRow extends StatelessWidget {
  final List<Widget> children;
  final int cols;
  const StatRow(this.children, {super.key, this.cols = 3});
  @override
  Widget build(BuildContext context) => LayoutBuilder(builder: (c, box) {
        final w = (box.maxWidth - (cols - 1) * 8) / cols;
        return Wrap(spacing: 8, runSpacing: 8, children: [for (final k in children) SizedBox(width: w, child: k)]);
      });
}

/// one of «تشغيل المتاجر»'s steps: its number, or ✓ when it's done
class StepCard extends StatelessWidget {
  final int n;
  final bool ok;
  final String title;
  final List<Widget> children;
  const StepCard({super.key, required this.n, required this.ok, required this.title, required this.children});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return CardBox(
      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Container(
          width: 30,
          height: 30,
          alignment: Alignment.center,
          decoration: BoxDecoration(color: ok ? s.ok : s.soft, shape: BoxShape.circle, border: Border.all(color: ok ? s.ok : s.line)),
          child: Text(ok ? '✓' : fmt(n), style: TextStyle(fontWeight: FontWeight.w700, color: ok ? Colors.white : s.ink)),
        ),
        const SizedBox(width: 12),
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Padding(padding: const EdgeInsets.only(top: 4, bottom: 6), child: Text(title, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15))),
            ...[for (var i = 0; i < children.length; i++) ...[if (i > 0) const SizedBox(height: 8), children[i]]],
          ]),
        ),
      ]),
    );
  }
}

/// a muted line (the web's .hint)
class Hint extends StatelessWidget {
  final String text;
  const Hint(this.text, {super.key});
  @override
  Widget build(BuildContext context) => Text(text, style: TextStyle(color: Sb.of(context).muted, fontSize: 13, height: 1.55));
}

/// what's done on a computer (Cloudflare, R2): to read and copy only
class ReadCopy extends StatelessWidget {
  final String text;
  const ReadCopy(this.text, {super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Container(
      padding: const EdgeInsetsDirectional.fromSTEB(12, 8, 4, 8),
      decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(12), border: Border.all(color: s.line)),
      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Expanded(child: SelectableText(text, style: TextStyle(color: s.ink, fontSize: 13.5, height: 1.7))),
        IconButton(tooltip: 'نسخ', visualDensity: VisualDensity.compact, icon: Icon(Icons.copy_rounded, size: 19, color: s.muted), onPressed: () => copyText(context, text)),
      ]),
    );
  }
}

/// a key or an address to copy (left to right, monospace) with «نسخ»
class CopyBox extends StatelessWidget {
  final String value;
  const CopyBox(this.value, {super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Container(
      padding: const EdgeInsetsDirectional.fromSTEB(12, 6, 6, 6),
      decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(12), border: Border.all(color: s.line)),
      child: Row(children: [
        Expanded(child: ltr(value, select: true, style: TextStyle(fontFamily: 'monospace', fontSize: 13, color: s.ink))),
        TextButton(onPressed: () => copyText(context, value, 'اتنسخ'), child: const Text('نسخ')),
      ]),
    );
  }
}

/// a compact on/off row (one template); [onChanged] null = can't be changed
class MiniSwitch extends StatelessWidget {
  final String title;
  final bool value, dim;
  final ValueChanged<bool>? onChanged;
  const MiniSwitch({super.key, required this.title, required this.value, this.onChanged, this.dim = false});
  @override
  Widget build(BuildContext context) => Opacity(
        opacity: dim ? .5 : 1,
        child: Row(children: [
          Expanded(child: Text(title, style: const TextStyle(fontSize: 14.5))),
          Switch(value: value, onChanged: onChanged, materialTapTargetSize: MaterialTapTargetSize.shrinkWrap),
        ]),
      );
}

/// keeps a tab's state (its data, what was typed) when the admin goes to another tab
class KeepTab extends StatefulWidget {
  final Widget child;
  const KeepTab(this.child, {super.key});
  @override
  State<KeepTab> createState() => _KeepTabState();
}

class _KeepTabState extends State<KeepTab> with AutomaticKeepAliveClientMixin {
  @override
  bool get wantKeepAlive => true;
  @override
  Widget build(BuildContext context) {
    super.build(context);
    return widget.child;
  }
}

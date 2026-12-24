// Phase 10's shared words and helpers: the web dashboard's CR_G / CR_M / CR_S / CR_SRC / CR_CH / CR_EV (زبايني) and
// BC_ST / BC_AUD / BC_SRC (ابعت عرض), its plurals (bcPlural), localPhone, crWhen, crMoney, and the small pieces
// both parts draw (the customer's coloured letter, an LTR phone, a badge, the plan's lock).
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/sales.dart';
import '../../ui/kit.dart';

/// one of «زبايني»'s groups: its icon, name, colour, the line under it, what to do, and the offer's first lines
class CrGroup {
  final String i, n, h, d, m;
  final Color c;
  const CrGroup(this.i, this.n, this.c, this.h, this.d, [this.m = '']);
}

const crGroups = <String, CrGroup>{
  'fresh': CrGroup('🌱', 'أول أوردر ليهم', Color(0xFF2E8B57), 'اشتروا لأول مرة آخر 30 يوم', 'اشكرهم، واعرض عليهم حاجة تكمّل اللي اشتروه.',
      'أهلًا {الاسم} 👋\nشكرًا إنك جرّبت متجرنا 🧡 يارب يكون طلبك عجبك.\nوعشان أوردرك الجاي: [اكتب العرض هنا]'),
  'vip': CrGroup('⭐', 'أحسن زباينك', Color(0xFFD99A1C), '3 أوردرات أو أكتر', 'اديهم العرض قبل أي حد، وخليهم يحسّوا إنهم مميزين.',
      'أهلًا {الاسم} ⭐\nإنت من أحسن زباينّا، فحبينا العرض ده يوصلك قبل أي حد:\n[اكتب العرض هنا]'),
  'lost': CrGroup('😴', 'اشتروا واختفوا', Color(0xFF5B6BD6), 'آخر أوردر من أكتر من شهرين', 'ناس جرّبتك وعارفاك. رسالة واحدة ممكن ترجّعهم.',
      'أهلًا {الاسم}، وحشتنا 🧡\nمن آخر طلب ليك نزلت عندنا حاجات جديدة:\n[اكتب الجديد أو العرض هنا]'),
  'cart': CrGroup('🛒', 'سابوا السلة', Color(0xFFE8774A), 'ماكمّلوش آخر 30 يوم', 'كانوا على بعد خطوة. اسألهم إيه اللي وقّفهم.',
      'أهلًا {الاسم} 👋\nالحاجة اللي اخترتها لسه موجودة 🛒\nلو عندك سؤال عن المقاس أو الشحن، ابعتلنا هنا ونرد عليك على طول.'),
  // «👀 اتفرجوا ومشتروش» (Browse.cs): "look:<section>" = one section of it
  'look': CrGroup('👀', 'اتفرجوا ومشتروش', Color(0xFF0EA5E9), 'فتحوا نفس المنتج كذا مرة آخر 30 يوم', 'كانوا مهتمين بمنتج معيّن ومشتروهوش. اختار القسم وابعتلهم عرض عليه.',
      'أهلًا {الاسم} 👋\nالحاجة اللي عجبتك عندنا لسه موجودة 👀\n[اكتب العرض هنا، مثلًا خصم على القسم ده]\nلو عندك سؤال عن المقاس أو الشحن، ابعتلنا هنا.'),
  'ask': CrGroup('💬', 'سألوا وماشتروش', Color(0xFF1F9D55), 'كلّموك على الواتساب آخر 30 يوم', 'كانوا مهتمين. فكّرهم بيك.',
      'أهلًا {الاسم} 👋\nلسه بتفكّر في اللي سألت عليه؟ لو محتاج مساعدة في الاختيار ابعتلنا هنا.\n[اكتب العرض هنا، أو امسح السطر ده]'),
  'wait': CrGroup('🔔', 'مستنيين منتج', Color(0xFF8B5CF6), 'طلبوا «بلّغني لما يرجع»', 'هيتبلّغوا لوحدهم لما يرجع. ولو عندك بديل، اعرضه عليهم.',
      'أهلًا {الاسم} 👋\nالمنتج اللي مستنيه لسه مارجعش، وأول ما يرجع هنبلّغك.\nولحد ما يرجع، عندنا بديل قريب منه: [اكتب البديل هنا]'),
  'back': CrGroup('↩️', 'بيرجّعوا أوردرات', Color(0xFFE8394A), 'خد بالك قبل الشحن', 'أكّد معاهم بمكالمة قبل ما تشحن، أو اطلب مصاريف الشحن مقدم.'),
};

/// the marks the owner puts on a customer
const crMarks = {'star': '⭐ مهم', 'follow': '🔁 محتاج متابعة', 'whole': '📦 جملة', 'block': '⛔ ماتشحنلوش'};

/// «المراحل» (CrmPlus.cs): where each customer stands; an order makes him «اشترى» by itself
const crStages = {'lead': 'مهتم', 'talk': 'بنتكلم', 'wait': 'مستني رده', 'won': 'اشترى', 'lost': 'مااشتراش'};
const crStageColors = {'lead': Color(0xFF5B6BD6), 'talk': Color(0xFF1F9D55), 'wait': Color(0xFFE8A33A), 'won': Color(0xFF2E8B57), 'lost': Color(0xFF8A8F98)};

/// a moment as Cairo's clock shows it ("2026-12-09T10:00"): what the server reads for a follow-up (Egypt is UTC+2, +3 in summer;
/// the server reads it with Cairo's own rules, and the phone's own clock is Cairo's for nearly every owner)
String crCairo(DateTime t) {
  final l = t.toLocal();
  String two(int n) => n.toString().padLeft(2, '0');
  return '${l.year}-${two(l.month)}-${two(l.day)}T${two(l.hour)}:${two(l.minute)}';
}

/// an order's status in the file
const crStatuses = {'open': '⏳ لسه', 'shipped': '🚚 اتشحن', 'delivered': '✅ اتسلم', 'returned': '↩️ رجع', 'cancelled': '❌ اتلغى'};

/// where an order came from
const crSources = {'shop': '«متجري»', 'shopify': 'Shopify', 'eo': 'EasyOrders', 'wc': 'WooCommerce', 'zid': 'Zid', 'salla': 'سلة', 'excel': 'من ملف', 'hand': 'سجّلته بإيدك'};

/// the channels a customer talked on
const crChannels = {'wa': '💬', 'fb': '📘', 'ig': '📸', 'tg': '✈️', 'web': '🌐'};

/// what happened, by kind
const crEvents = {'look': '👀', 'cart': '🛒', 'wait': '🔔', 'hand': '🙋', 'offer': '📣', 'confirm': '📲', 'stop': '🚫'};

/// the list's sorts (returns only when the plan has the returns alert)
const crSorts = {'recent': 'الأحدث', 'spent': 'الأعلى شراءً', 'orders': 'الأكتر أوردرات', 'returns': 'الأكتر مرتجع', 'old': 'الأقدم'};

// ---------------- ابعت عرض ----------------
const bcStatuses = {'sending': '📤 بيتبعت', 'paused': '⏸️ متوقف', 'done': '✅ خلص', 'stopped': '⛔ اتلغى الباقي'};
const bcAudNames = {
  'wa': 'كل اللي كلّموك على الواتساب', 'wa30': 'الواتساب آخر 30 يوم', 'orders': 'اللي عملوا أوردرات', 'restock': '«بلّغني لما يرجع»', 'list': 'قايمتك', 'tg': 'التيليجرام',
  'fb': 'الماسنجر (آخر 24 ساعة)', 'sel': 'اللي حددتهم في «زبايني»',
  'c-lost': 'اشتروا واختفوا', 'c-cart': 'سابوا السلة', 'c-ask': 'سألوا وماشتروش', 'c-fresh': 'أول أوردر ليهم', 'c-vip': 'أحسن زباينك', 'c-wait': 'مستنيين منتج', 'c-look': 'اتفرجوا ومشتروش',
};
/// an audience's name; "c-look:<section>" = one section of «👀 اتفرجوا ومشتروش»
String bcAudName(String a) => bcAudNames[a] ?? (a.startsWith('c-look:') ? 'اتفرجوا على «${a.substring(7)}» ومشتروش' : a);
/// «زبايني»'s group key without its section ("look:<section>" -> "look")
String crGroupKey(String g) => g.startsWith('look:') ? 'look' : g;
const bcSources = {'manual': '✍️ كتبته', 'excel': '📄 من Excel', 'messenger': '💬 المسنجر', 'instagram': '📸 الإنستجرام'};

// ---------------- words and numbers ----------------
/// Arabic counts: 1 / 2 / 3-10 / 11+ ("رقم واحد", "رقمين", "٣ أرقام", "١٥ رقم")
String plural(num n, String one, String two, String few, [String? many]) {
  final v = n.round();
  return v == 1 ? one : v == 2 ? two : '${fmt(v)} ${v <= 10 ? few : (many ?? few)}';
}

String custN(num n) => plural(n, 'زبون واحد', 'زبونين', 'زباين', 'زبون');
String ordN(num n) => n == 0 ? 'من غير أوردرات' : plural(n, 'أوردر واحد', 'أوردرين', 'أوردرات', 'أوردر');
String numsN(num n) => plural(n, 'رقم واحد', 'رقمين', 'أرقام', 'رقم');
String peopleN(num n) => plural(n, 'شخص واحد', 'شخصين', 'أشخاص', 'شخص');

/// "١٬٨٥٠ ج.م" (the store's own currency when it has one)
String crMoney(num n, [String cur = '']) => '${fmt(n.round())} ${cur.isEmpty ? 'ج.م' : cur}';

/// what the server wrote in 0-9 ("رجّع 2 من 3", "420 ج.م") in the page's own digits
String crAr(String t) => arDigits(t);

/// a date: "من ٣ يوم", or the day itself after 60 days
String crWhen(String iso) {
  final d = parseIso(iso);
  if (d == null) return '';
  return DateTime.now().difference(d).inDays > 60 ? date(iso) : ago(iso);
}

/// a time today or another day: «النهارده 9:30 م» / «بكرة 1:05 ص» (the web's crTime)
String crTime(String iso) {
  final d = parseIso(iso)?.toLocal();
  if (d == null) return '';
  final now = DateTime.now(), h = d.hour % 12 == 0 ? 12 : d.hour % 12;
  final t = arDigits('$h:${d.minute.toString().padLeft(2, '0')} ${d.hour < 12 ? 'ص' : 'م'}');
  bool same(DateTime a, DateTime b) => a.year == b.year && a.month == b.month && a.day == b.day;
  return same(d, now) ? 'النهارده $t' : same(d, now.add(const Duration(days: 1))) ? 'بكرة $t' : '${date(iso)} $t';
}

/// 2010… -> 010…
String localPhone(String p) => RegExp(r'^20\d{10}$').hasMatch(p) ? '0${p.substring(2)}' : p;

/// the customer's colour, from their number (the web's crHue)
Color crHue(String p) {
  var h = 0;
  for (final c in p.codeUnits) {
    h = (h * 31 + c) % 360;
  }
  return HSLColor.fromAHSL(1, h.toDouble(), .45, .48).toColor();
}

String crFirst(String name) {
  final t = name.trim();
  return t.isEmpty ? '؟' : t.substring(0, 1);
}

/// a number, left to right inside Arabic text
class Ltr extends StatelessWidget {
  final String text;
  final TextStyle? style;
  const Ltr(this.text, {super.key, this.style});
  @override
  Widget build(BuildContext context) => Text(text, textDirection: TextDirection.ltr, style: style);
}

/// the customer's coloured first letter
class CrAvatar extends StatelessWidget {
  final String name, phone;
  final double size;
  const CrAvatar(this.name, this.phone, {super.key, this.size = 42});
  @override
  Widget build(BuildContext context) => Container(
        width: size,
        height: size,
        alignment: Alignment.center,
        decoration: BoxDecoration(color: crHue(phone), shape: BoxShape.circle),
        child: Text(crFirst(name), style: TextStyle(color: Colors.white, fontWeight: FontWeight.w700, fontSize: size * .42)),
      );
}

/// a small badge on a customer ("↩️ رجّع أوردرين من ٢", "⭐ مهم")
class CrBadge extends StatelessWidget {
  final String text;
  final bool bad, mark;
  const CrBadge(this.text, {super.key, this.bad = false, this.mark = false});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final c = bad ? s.err : mark ? s.brand : s.muted;
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 2),
      decoration: BoxDecoration(color: c.withValues(alpha: .12), borderRadius: BorderRadius.circular(999)),
      child: Text(text, style: TextStyle(fontSize: 12, fontWeight: FontWeight.w600, color: bad ? s.err : s.ink, height: 1.4)),
    );
  }
}

/// the page the plan doesn't include (the web hides it; opened from a link it says so, like «ابعت عرض»'s bcNeed)
class PlanLocked extends StatelessWidget {
  final String title, what;
  final Widget? leading;
  const PlanLocked({super.key, required this.title, required this.what, this.leading});
  @override
  Widget build(BuildContext context) => SbPage(
        title: title,
        leading: leading,
        body: Items([
          EmptyState('🔒 «$what» مش في باقتك.', icon: '💎', action: noSales ? null : FilledButton(onPressed: () => context.push('/m/plan'), child: const Text('💎 شوف الباقات'))),
        ]),
      );
}

/// a check box with a title and a line under it (the web's .bc-aud / .bc-consent labels)
class CheckRow extends StatelessWidget {
  final String title;
  final String? sub;
  final bool value;
  final ValueChanged<bool>? onChanged;
  const CheckRow({super.key, required this.title, this.sub, required this.value, this.onChanged});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final off = onChanged == null;
    return InkWell(
      borderRadius: BorderRadius.circular(12),
      onTap: off ? null : () => onChanged!(!value),
      child: Padding(
        padding: const EdgeInsets.symmetric(vertical: 4),
        child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Checkbox(value: value, onChanged: off ? null : (v) => onChanged!(v ?? false)),
          const SizedBox(width: 2),
          Expanded(
            child: Padding(
              padding: const EdgeInsets.only(top: 10),
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(title, style: TextStyle(fontWeight: FontWeight.w600, fontSize: 14.5, color: off ? s.muted : s.ink)),
                if (sub != null && sub!.isNotEmpty) Text(sub!, style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.4)),
              ]),
            ),
          ),
        ]),
      ),
    );
  }
}

/// a row of small numbers (the web's .gr-stats): [n, label, green]
class StatRow extends StatelessWidget {
  final List<(num, String, bool)> cells;
  const StatRow(this.cells, {super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Row(children: [
      for (var i = 0; i < cells.length; i++) ...[
        if (i > 0) const SizedBox(width: 8),
        Expanded(
          child: Container(
            padding: const EdgeInsets.symmetric(vertical: 8, horizontal: 6),
            decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(12), border: Border.all(color: s.line)),
            child: Column(children: [
              Text(fmt(cells[i].$1), style: TextStyle(fontSize: 18, fontWeight: FontWeight.w700, color: cells[i].$3 && cells[i].$1 > 0 ? s.ok : s.ink)),
              Text(cells[i].$2, textAlign: TextAlign.center, maxLines: 2, style: TextStyle(color: s.muted, fontSize: 11.5, height: 1.3)),
            ]),
          ),
        ),
      ],
    ]);
  }
}

/// the web's oc-warn lines: one note per line, nothing when empty
Widget warnLines(BuildContext context, List<String> lines) => lines.isEmpty
    ? const SizedBox.shrink()
    : Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        for (var i = 0; i < lines.length; i++) ...[if (i > 0) const SizedBox(height: 6), Note(lines[i], color: Sb.of(context).warn)],
      ]);

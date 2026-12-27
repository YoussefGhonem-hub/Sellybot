// «👥 التجار» (admin-growth.js on the web, MerchantReach.cs on the server): what both screens read from one merchant row of
// GET superadmin.ashx?action=merchants, with the web's words.
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';

const _dayMs = 86400000;
int _ms(String iso) => parseIso(iso)?.millisecondsSinceEpoch ?? 0;

/// the plan or the trial, and the days left in it (the web's left()): -1 = over
({String text, int days, Color color}) leftOf(BuildContext context, Json m) {
  final s = Sb.of(context);
  if (m.s('plan').isNotEmpty) {
    final d = daysLeft(m.s('planEndsAt')) ?? 0;
    if (m.b('planExpired')) return (text: '${m.s('plan')} · خلص', days: -1, color: s.err);
    return (text: '${m.s('plan')} · ${fmt(d)} يوم', days: d, color: d <= 7 ? s.warn : s.ok);
  }
  if (m.b('trialWaits')) return (text: 'تجربة · مستنية أول ربط', days: 99, color: s.info);   // its days start at the first channel link
  final t = daysLeft(m.s('trialEnds')) ?? 0;
  return t > 0 ? (text: 'تجربة · ${fmt(t)} يوم', days: t, color: t <= 3 ? s.warn : s.info) : (text: 'التجربة خلصت', days: -1, color: s.err);
}

Widget planPill(BuildContext context, Json m) {
  final l = leftOf(context, m);
  return Pill(l.text, color: l.color);
}

/// signed up more than a day ago and never seen after their first day
bool neverBack(Json m) {
  final c = _ms(m.s('created'));
  final last = m.s('lastAt');
  return DateTime.now().millisecondsSinceEpoch - c > _dayMs && (last.isEmpty || _ms(last) - c < _dayMs);
}

int idleDays(Json m) => m.s('lastAt').isEmpty ? 9999 : (DateTime.now().millisecondsSinceEpoch - _ms(m.s('lastAt'))) ~/ _dayMs;

bool seenToday(Json m) {
  final d = parseIso(m.s('lastAt'));
  if (d == null) return false;
  final n = DateTime.now(), l = d.toLocal();
  return l.year == n.year && l.month == n.month && l.day == n.day;
}

bool newSince(Json m, int days) => DateTime.now().millisecondsSinceEpoch - _ms(m.s('created')) <= days * _dayMs;
int createdMs(Json m) => _ms(m.s('created'));
int lastMs(Json m) => _ms(m.s('lastAt'));

/// has a number and didn't send «وقف» to Sellybot's number
bool canSend(Json m) => m.s('phone').isNotEmpty && !m.b('optOut');

/// the name, link, numbers, email, and the Page / account / bot linked (the web looks in the same)
bool matches(Json m, String q) =>
    q.isEmpty ||
    '${m.s('name')} ${m.s('slug')} ${m.s('phone')} ${m.s('email')} ${m.s('waNumber')} ${m.s('fb')} ${m.s('ig')} ${m.s('tg')}'.toLowerCase().contains(q.toLowerCase());

const via = {'web': '🌐 الموقع', 'app': '📱 التطبيق', 'desk': '🖥️ برنامج الكمبيوتر'};
const _plat = {'android': 'أندرويد', 'ios': 'آيفون', 'windows': 'ويندوز', 'mac': 'ماك', 'linux': 'لينكس'};

/// "📱 التطبيق · آيفون 1.2.0"
String whereText(Json m) {
  if (m.s('via').isEmpty) return '';
  final p = _plat[m.s('platform')] ?? '';
  return '${via[m.s('via')] ?? m.s('via')}${p.isEmpty ? '' : ' · $p'}${m.s('appVer').isEmpty ? '' : ' ${m.s('appVer')}'}';
}

/// ١ تاجر واحد، ٢ تاجرين، ٣-١٠ تجار، ١١+ تاجر
String tj(int k) => k == 1 ? 'تاجر واحد' : k == 2 ? 'تاجرين' : '${fmt(k)}${k >= 3 && k <= 10 ? ' تجار' : ' تاجر'}';

String phoneText(String p) => p.isEmpty ? '—' : '+$p';

// ---------- «الباقة والخدمات»: what each merchant uses, as icons (admin-growth.js svc(), 2026-12-01) ----------
const _shopSt = {'live': 'شغال', 'draft': 'بيجهّزه', 'review': 'مستني مراجعتك', 'closed': 'مقفول'};

/// one service: its mark, what it says when tapped, and dim when it's started but not running
typedef Svc = ({String key, String tip, bool dim});

/// only what the merchant uses: WhatsApp (dim when the service isn't running, or running with no number linked), Messenger,
/// Instagram, Telegram, «متجري» (dim until it's live), Shopify, EasyOrders (MerchantReach.List: waNumber, waLines, waSvc, fb, ig,
/// tg, shop, shopify, eo)
List<Svc> servicesOf(Json m) {
  final out = <Svc>[];
  final svc = m.s('waSvc');
  final svcTxt = svc == 'paid' ? ' · مشترك في الخدمة' : svc == 'free' ? ' · في الأيام المجانية' : ' · الخدمة مش شغالة';
  if (m.s('waNumber').isNotEmpty) {
    out.add((key: 'wa', tip: 'واتساب مربوط: ${phoneText(m.s('waNumber'))}${m.i('waLines') > 0 ? ' و${fmt(m.i('waLines'))} رقم كمان' : ''}$svcTxt', dim: svc.isEmpty));
  } else if (svc.isNotEmpty) {
    out.add((key: 'wa', tip: 'واتساب$svcTxt، بس لسه مربطش رقم', dim: true));
  }
  if (m.s('fb').isNotEmpty) out.add((key: 'fb', tip: 'ماسنجر: ${m.s('fb')}', dim: false));
  if (m.s('ig').isNotEmpty) out.add((key: 'ig', tip: 'إنستجرام: ${m.s('ig')}', dim: false));
  if (m.s('tg').isNotEmpty) out.add((key: 'tg', tip: 'تيليجرام: ${RegExp(r'^[A-Za-z0-9_]+$').hasMatch(m.s('tg')) ? '@${m.s('tg')}' : m.s('tg')}', dim: false));
  if (m.s('shop').isNotEmpty) out.add((key: 'shop', tip: '«متجري»: ${_shopSt[m.s('shop')] ?? m.s('shop')}', dim: m.s('shop') != 'live'));
  if (m.b('shopify')) out.add((key: 'shopify', tip: 'متجره على Shopify مربوط', dim: false));
  if (m.b('eo')) out.add((key: 'eo', tip: 'متجره على EasyOrders مربوط', dim: false));
  return out;
}

/// the icons in a row; a tap on one says what it is. «لسه مش رابط حاجة» when there's none.
class ServiceIcons extends StatelessWidget {
  final Json m;
  const ServiceIcons(this.m, {super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final l = servicesOf(m);
    if (l.isEmpty) return Text('لسه مش رابط حاجة', style: TextStyle(color: s.muted, fontSize: 12.5));
    return Wrap(spacing: 5, runSpacing: 5, children: [for (final x in l) _mark(context, x)]);
  }

  Widget _mark(BuildContext context, Svc x) {
    const size = 26.0;
    final s = Sb.of(context);
    final Widget inner = switch (x.key) {
      'wa' => const Icon(Icons.chat_rounded, size: 15, color: Colors.white),
      'fb' => const Icon(Icons.facebook, size: 16, color: Colors.white),
      'ig' => const Icon(Icons.photo_camera_rounded, size: 15, color: Colors.white),
      'tg' => const Icon(Icons.telegram, size: 17, color: Colors.white),
      'shop' => const Text('🏪', style: TextStyle(fontSize: 14)),
      'shopify' => const Text('S', style: TextStyle(color: Colors.white, fontWeight: FontWeight.w800, fontSize: 13.5, fontFamily: 'Plex')),
      _ => const Text('EO', style: TextStyle(color: Colors.white, fontWeight: FontWeight.w800, fontSize: 10.5, fontFamily: 'Plex')),
    };
    final deco = BoxDecoration(
      shape: BoxShape.circle,
      color: switch (x.key) {
        'wa' => const Color(0xFF25D366),
        'fb' => const Color(0xFF0A7CFF),
        'tg' => const Color(0xFF2AABEE),
        'shop' => s.soft,
        'shopify' => const Color(0xFF5E8E3E),
        'eo' => const Color(0xFFF05A28),
        _ => null,
      },
      gradient: x.key == 'ig' ? const LinearGradient(colors: [Color(0xFFF9A03F), Color(0xFFE1306C), Color(0xFF833AB4)], begin: Alignment.bottomLeft, end: Alignment.topRight) : null,
      border: x.key == 'shop' ? Border.all(color: s.line) : null,
    );
    return Tooltip(
      message: x.tip,
      triggerMode: TooltipTriggerMode.tap,
      showDuration: const Duration(seconds: 4),
      child: Semantics(
        label: x.tip,
        child: Opacity(
          opacity: x.dim ? .38 : 1,
          child: Container(width: size, height: size, alignment: Alignment.center, decoration: deco, child: inner),
        ),
      ),
    );
  }
}

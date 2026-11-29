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

bool matches(Json m, String q) => q.isEmpty || '${m.s('name')} ${m.s('slug')} ${m.s('phone')} ${m.s('email')}'.toLowerCase().contains(q.toLowerCase());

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

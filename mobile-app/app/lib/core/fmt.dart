// Numbers, money and dates the way admin.html shows them (toLocaleString "ar-EG"): Arabic digits ٠١٢٣, Egyptian month names.
const _digits = ['٠', '١', '٢', '٣', '٤', '٥', '٦', '٧', '٨', '٩'];

String arDigits(String s) => s.replaceAllMapped(RegExp(r'[0-9]'), (m) => _digits[int.parse(m[0]!)]);

/// 1234.5 -> "١٬٢٣٤٫٥" (up to [digits] decimals, like fmt(n, d) on the web)
String fmt(num? n, [int digits = 0]) {
  final v = (n ?? 0).toDouble();
  if (v.isNaN || v.isInfinite) return '—';
  final neg = v < 0;
  var s = v.abs().toStringAsFixed(digits);
  if (s.contains('.')) s = s.replaceFirst(RegExp(r'0+$'), '').replaceFirst(RegExp(r'\.$'), '');
  final parts = s.split('.');
  final whole = parts[0].replaceAllMapped(RegExp(r'\B(?=(\d{3})+(?!\d))'), (_) => ',');
  var out = parts.length > 1 ? '$whole.${parts[1]}' : whole;
  out = arDigits(out).replaceAll(',', '٬').replaceAll('.', '٫');
  return neg ? '‏-$out' : out;
}

/// "١٬٢٠٠ ج.م"
String money(num? n) => '${fmt((n ?? 0).round())} ج.م';

/// "١٫٢٥$"
String usd(num? n, [int digits = 2]) => '${fmt(n, digits)}\$';

String pct(num? n, [int digits = 0]) => '${fmt(n, digits)}٪';

const months = ['يناير', 'فبراير', 'مارس', 'أبريل', 'مايو', 'يونيو', 'يوليو', 'أغسطس', 'سبتمبر', 'أكتوبر', 'نوفمبر', 'ديسمبر'];

DateTime? parseIso(String? iso) {
  if (iso == null || iso.isEmpty) return null;
  return DateTime.tryParse(iso)?.toLocal();
}

/// "٢٨ نوفمبر ٢٠٢٦" ("—" when empty)
String date(String? iso) {
  final d = parseIso(iso);
  if (d == null) return '—';
  return arDigits('${d.day} ${months[d.month - 1]} ${d.year}');
}

/// "٢٨ نوفمبر، ٣:٠٥ م"
String dateTime(String? iso) {
  final d = parseIso(iso);
  if (d == null) return '—';
  final h = d.hour % 12 == 0 ? 12 : d.hour % 12;
  final m = d.minute.toString().padLeft(2, '0');
  return arDigits('${d.day} ${months[d.month - 1]}، $h:$m ${d.hour < 12 ? 'ص' : 'م'}');
}

/// "٣:٠٥ م"
String clock(String? iso) {
  final d = parseIso(iso);
  if (d == null) return '';
  final h = d.hour % 12 == 0 ? 12 : d.hour % 12;
  return arDigits('$h:${d.minute.toString().padLeft(2, '0')} ${d.hour < 12 ? 'ص' : 'م'}');
}

/// a moment to come in the next 24 hours: "٣:٠٥ م", or "بكرة ٣:٠٥ م"
String clockTill(String? iso) {
  final d = parseIso(iso), now = DateTime.now();
  return d == null ? '' : (d.day == now.day ? '' : 'بكرة ') + clock(iso);
}

/// "دلوقتي" / "من ٥ دقيقة" / "من ٣ ساعة" / "من ٢ يوم" (like ago() on the web)
String ago(String? iso) {
  final d = parseIso(iso);
  if (d == null) return '';
  final s = DateTime.now().difference(d).inSeconds;
  if (s < 60) return 'دلوقتي';
  if (s < 3600) return 'من ${fmt(s ~/ 60)} دقيقة';
  if (s < 86400) return 'من ${fmt(s ~/ 3600)} ساعة';
  return 'من ${fmt(s ~/ 86400)} يوم';
}

/// days until [iso] (rounded up), or null
int? daysLeft(String? iso) {
  final d = parseIso(iso);
  if (d == null) return null;
  return (d.difference(DateTime.now()).inMinutes / 1440).ceil();
}

/// 1 -> "شهر", 12 -> "سنة", 3 -> "٣ شهور"
String monthsAr(int m) => m == 1 ? 'شهر' : m == 12 ? 'سنة' : '${fmt(m)} شهور';

/// a plan's length (durationDays): 30 -> "شهر", 60 -> "شهرين", otherwise "٤٥ يوم" (0 = a month)
String planDur(int days) => days <= 0 || days == 30 ? 'شهر' : days == 60 ? 'شهرين' : '${fmt(days)} يوم';

/// a plan's price per its length: "في الشهر" / "كل شهرين" / "كل ٤٥ يوم"
String perDur(int days) => days <= 0 || days == 30 ? 'في الشهر' : 'كل ${planDur(days)}';

/// "س" for "سارة"
String initial(String? s) {
  final t = (s ?? '').trim();
  return t.isEmpty ? '?' : t.substring(0, 1).toUpperCase();
}

/// Arabic and Persian digits as English ones (a phone number, a code typed on an Arabic keyboard); everything else stays
String readDigits(String s) {
  var t = s;
  for (var i = 0; i < 10; i++) {
    t = t.replaceAll(_digits[i], '$i').replaceAll(String.fromCharCode(0x06F0 + i), '$i');
  }
  return t;
}

/// what an Arabic-digit or English-digit number field holds, as a number (null if empty or not a number)
double? readNumber(String s) {
  var t = s.trim();
  if (t.isEmpty) return null;
  for (var i = 0; i < 10; i++) {
    t = t.replaceAll(_digits[i], '$i').replaceAll(String.fromCharCode(0x06F0 + i), '$i');
  }
  t = t.replaceAll('٬', '').replaceAll(',', '').replaceAll('٫', '.');
  return double.tryParse(t);
}

/// minutes as the web's jbMin says them: "٣ ساعات و٥ دقايق", "يومين", "أقل من دقيقة"
String minutesAr(num? minutes) {
  final m = (minutes ?? 0).round();
  if (m < 1) return 'أقل من دقيقة';
  String w(int n, String one, String two, String few, String many) => n == 1 ? one : n == 2 ? two : '${fmt(n)} ${n <= 10 ? few : many}';
  final h = m ~/ 60, d = h ~/ 24;
  if (d > 0) return w(d, 'يوم', 'يومين', 'أيام', 'يوم') + (h % 24 > 0 ? ' و${w(h % 24, 'ساعة', 'ساعتين', 'ساعات', 'ساعة')}' : '');
  return (h > 0 ? w(h, 'ساعة', 'ساعتين', 'ساعات', 'ساعة') : '') + (m % 60 > 0 ? '${h > 0 ? ' و' : ''}${w(m % 60, 'دقيقة', 'دقيقتين', 'دقايق', 'دقيقة')}' : '');
}

const weekdays = ['الاتنين', 'التلات', 'الأربع', 'الخميس', 'الجمعة', 'السبت', 'الحد'];

/// "الخميس ٣:٠٥ م" (the web's jbAt)
String weekdayTime(String? iso) {
  final d = parseIso(iso);
  if (d == null) return '';
  return '${weekdays[d.weekday - 1]} ${clock(iso)}';
}

/// used / limit as a whole percent, at most 100 (the web's pct)
int pctOf(num used, num limit) => limit > 0 ? ((used * 100 / limit).round()).clamp(0, 100).toInt() : (used > 0 ? 100 : 0);

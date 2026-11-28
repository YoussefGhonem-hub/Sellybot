// «فكّر معانا»: the skill's text -> its parts, ported line for line from dashboard.html's cnParse (no Flutter here, so it can be
// checked against the web's on the same text). Works on a half-written answer too (live = still being written).
//   q     the question they argue about (after THE COUNCIL)
//   deb   the seven advisors as they speak: [{k: ADVERSARY…HUMANIST, t}]
//   v     the verdict (after THE VERDICT): pos, pct (confidence 0-100 or null), why, risks [{n, t}], steps [{t}], mk (who disagrees), min
// The server asks Claude to keep the template's English labels; Arabic labels are read too, like the web.

/// the seven advisors, in their order: name, emoji, colour, what they look at
const cnPersonas = <String, ({String n, String e, int c, String d})>{
  'ADVERSARY': (n: 'المشكّك', e: '⚔️', c: 0xFFC0392B, d: 'بيدوّر على الغلطة اللي ممكن تموّت الفكرة'),
  'STRATEGIST': (n: 'الاستراتيجي', e: '📈', c: 0xFF2E8B57, d: 'السوق والمنافسة والمكسب والتوقيت'),
  'SCIENTIST': (n: 'العالِم', e: '🔬', c: 0xFF2F6FB5, d: 'إيه اللي متأكدين منه، وإيه اللي محتاج تجربة'),
  'VISIONARY': (n: 'صاحب الرؤية', e: '🎨', c: 0xFF9B4FB0, d: 'بيشوفها من زاوية محدش فكّر فيها'),
  'ENGINEER': (n: 'المهندس', e: '⚙️', c: 0xFF5F6B78, d: 'التنفيذ: المخزون والشحن والمرتجعات'),
  'PHILOSOPHER': (n: 'الفيلسوف', e: '🧘', c: 0xFFB0762A, d: 'إنت عايز إيه بجد، على المدى البعيد'),
  'HUMANIST': (n: 'الإنساني', e: '❤️', c: 0xFFCF4B78, d: 'الزبون، وإنت ووقتك وأعصابك'),
};

class CnSpeech {
  String k, t;
  CnSpeech(this.k, this.t);
}

class CnItem {
  String n, t;
  CnItem(this.t, [this.n = '']);
}

class CnVerdict {
  String pos = '', why = '', mk = '', min = '';
  int? pct;
  List<CnItem> risks = [], steps = [];
}

class CnParsed {
  String q = '';
  final List<CnSpeech> deb = [];
  CnVerdict? v;
}

final _arabic = RegExp('[؀-ۿ]');
final _rule = RegExp(r'^[═─=—–\-\s]{4,}$');
final _fence = RegExp(r'^`{3}');
final _marks = RegExp(r'[*#_`]');
final _council = RegExp(r'^(THE COUNCIL|المجلس|مجلس المستشارين|المستشارين)$', caseSensitive: false);
final _verdict = RegExp(r'^(THE VERDICT|الحكم|حكم المجلس|الرأي النهائي|رأي المستشارين)$', caseSensitive: false);
final _theX = RegExp(r'^[^A-Za-z؀-ۿ]*THE\s+([A-Z]+)\s*[::]?\s*(.*)$', caseSensitive: false);
final _byMark = RegExp(r'^(⚔|📈|🔬|🎨|⚙|🧘|❤)️?\s*([^.!؟?،:]{2,40})\s*:?$', unicode: true);
final _pos = RegExp(r'^(?:POSITION|الموقف|الرأي|القرار)\s*[::]\s*(.*)$', caseSensitive: false);
final _conf = RegExp(r'^(?:CONFIDENCE|الثقة|نسبة الثقة)\s*[::]\s*(.*)$', caseSensitive: false);
final _pctRe = RegExp(r'(\d{1,3})\s*[%٪]|[%٪]\s*(\d{1,3})');
final _whyLead = RegExp(r'^[\s—–:،,-]+');
final _risks = RegExp(r'^(CRITICAL RISKS|المخاطر|أخطر|3 مخاطر)', caseSensitive: false);
final _steps = RegExp(r'^(NEXT STEPS|الخطوات|خطواتك|5 خطوات)', caseSensitive: false);
final _minority = RegExp(r'^(?:MINORITY REPORT|الرأي المخالف|أقوى رأي مخالف|رأي الأقلية|تقرير الأقلية)\s*[::]?\s*(.*)$', caseSensitive: false);
final _numbered = RegExp(r'^([\d٠-٩]{1,2})\s*[.)\-–]\s*(.*)$');
final _starsBeforeDigit = RegExp(r'^\*+\s*(?=[\d٠-٩])');
final _onlyLabel = RegExp(r'^[^؀-ۿ]*THE\s+[A-Z]+[^؀-ۿ]*$', caseSensitive: false);
final _who = RegExp(r'\b(ADVERSARY|STRATEGIST|SCIENTIST|VISIONARY|ENGINEER|PHILOSOPHER|HUMANIST)\b', caseSensitive: false);
final _qTrim = RegExp('^["\'«“”\\s]+|["\'»“”\\s]+\$');
final _riskSplit = RegExp(r'^\*{0,2}\[?([^:*\]]{2,70}?)\]?\*{0,2}\s*[::]\s*\*{0,2}\s*([\s\S]+)$');
final _minTrim = RegExp('^[^\\w؀-ۿ«]+|["\'“”»\\s]+\$');

String _west(String s) => s.replaceAllMapped(RegExp('[٠-٩]'), (m) => '${'٠١٢٣٤٥٦٧٨٩'.indexOf(m[0]!)}');
String _whoOf(String s) => _who.firstMatch(s)?.group(1)?.toUpperCase() ?? '';

CnParsed cnParse(String text, {bool live = false}) {
  final o = CnParsed();
  var mode = '', sec = '';
  CnSpeech? cur;
  CnItem? last;
  final lines = text.replaceAll('\r', '').split('\n');
  if (live && lines.isNotEmpty && !_arabic.hasMatch(lines.last)) lines.removeLast();   // half a label: wait for the rest
  for (final raw in lines) {
    final line = raw.trim(), plain = line.replaceAll(_marks, '').trim();
    RegExpMatch? m;
    if (_rule.hasMatch(line) || _fence.hasMatch(line)) continue;
    if (plain.isEmpty) {
      if (cur != null && mode == 'deb' && cur.t.isNotEmpty) cur.t += '\n';
      continue;
    }
    if (_council.hasMatch(plain)) {
      mode = 'q';
      continue;
    }
    if (_verdict.hasMatch(plain)) {
      mode = 'v';
      sec = '';
      cur = null;
      o.v = CnVerdict();
      continue;
    }
    if (mode != 'v') {
      m = _theX.firstMatch(plain);
      if (m != null && cnPersonas.containsKey(m.group(1)!.toUpperCase())) {
        mode = 'deb';
        cur = CnSpeech(m.group(1)!.toUpperCase(), m.group(2) ?? '');
        o.deb.add(cur);
        continue;
      }
      m = _byMark.firstMatch(plain);   // the label in Arabic: its mark says who
      if (m != null) {
        mode = 'deb';
        final mark = m.group(1)!;
        final k = cnPersonas.entries.where((e) => e.value.e.replaceAll('️', '') == mark).map((e) => e.key).firstOrNull ?? '';
        cur = CnSpeech(k, '');
        o.deb.add(cur);
        continue;
      }
      if (mode == 'q') {
        o.q += (o.q.isNotEmpty ? ' ' : '') + plain;
        continue;
      }
      if (cur != null) cur.t += (cur.t.isNotEmpty && !cur.t.endsWith('\n') ? ' ' : '') + line;
      continue;
    }
    final v = o.v!;
    if ((m = _pos.firstMatch(plain)) != null) {
      sec = 'pos';
      v.pos = m!.group(1) ?? '';
      continue;
    }
    if ((m = _conf.firstMatch(plain)) != null) {
      sec = 'why';
      var w = _west(m!.group(1) ?? '');
      final p = _pctRe.firstMatch(w);
      if (p != null) {
        final n = int.parse(p.group(1) ?? p.group(2)!);
        v.pct = n > 100 ? 100 : n;
        w = w.substring(p.end);
      }
      v.why = w.replaceFirst(_whyLead, '');
      continue;
    }
    if (_risks.hasMatch(plain)) {
      sec = 'risks';
      continue;
    }
    if (_steps.hasMatch(plain)) {
      sec = 'steps';
      continue;
    }
    if ((m = _minority.firstMatch(plain)) != null) {
      sec = 'min';
      v.mk = _whoOf(m!.group(1) ?? '');
      v.min = v.mk.isNotEmpty ? '' : (m.group(1) ?? '');
      continue;
    }
    m = _numbered.firstMatch(line.replaceFirst(_starsBeforeDigit, ''));
    if (sec == 'risks' || sec == 'steps') {
      final list = sec == 'risks' ? v.risks : v.steps;
      if (m != null) {
        last = CnItem(m.group(2) ?? '');
        list.add(last);
      } else if (list.isNotEmpty) {
        last!.t += ' $line';
      }
    } else if (sec == 'pos') {
      v.pos += ' $plain';
    } else if (sec == 'why') {
      v.why += ' $plain';
    } else if (sec == 'min') {
      if (v.mk.isEmpty && v.min.isEmpty) v.mk = _whoOf(plain);
      if (!_onlyLabel.hasMatch(plain)) v.min += (v.min.isNotEmpty ? ' ' : '') + plain;
    }
  }
  o.q = o.q.replaceAll(_qTrim, '');
  final v = o.v;
  if (v != null) {
    v.risks = v.risks.map((r) {
      final m = _riskSplit.firstMatch(r.t);
      return m != null ? CnItem(m.group(2)!.trim(), m.group(1)!.trim()) : CnItem(r.t);
    }).toList();
    v.min = v.min.replaceAll(_minTrim, '').replaceFirst(RegExp('^«'), '');
  }
  return o;
}

/// the verdict as text, for «📋 انسخ الرأي» (the web's cnCopy)
String cnCopyText(CnParsed o, String idea) {
  final v = o.v!;
  String cl(String s) => s.replaceAll('**', '').trim();
  final b = StringBuffer('🧠 رأي المستشارين («فكّر معانا»)\n');
  if (idea.trim().isNotEmpty) b.write('الفكرة: ${idea.trim()}\n');
  b.write('\n⚖️ ${cl(v.pos)}');
  if (v.pct != null) b.write('\nالثقة: ${v.pct}%');
  if (v.why.isNotEmpty) b.write(' — ${cl(v.why)}');
  b.write('\n\n⚠️ المخاطر:\n');
  b.write([for (var i = 0; i < v.risks.length; i++) '${i + 1}. ${v.risks[i].n.isNotEmpty ? '${cl(v.risks[i].n)}: ' : ''}${cl(v.risks[i].t)}'].join('\n'));
  b.write('\n\n✅ الخطوات:\n');
  b.write([for (var i = 0; i < v.steps.length; i++) '${i + 1}. ${cl(v.steps[i].t)}'].join('\n'));
  if (v.min.isNotEmpty) b.write('\n\nأقوى رأي مخالف (${cnPersonas[v.mk]?.n ?? ''}): ${cl(v.min)}');
  return b.toString();
}

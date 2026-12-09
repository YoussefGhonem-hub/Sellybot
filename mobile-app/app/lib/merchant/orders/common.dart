// «متجري»'s orders: the words and small pieces every orders screen shares, copied from the web (deploy/site/shop-admin/sell.js, desk.js,
// ship.js, ship2.js, card.js): the statuses (OS), what comes next from each (NEXT), the buttons' words (DO), where an order came from (SRC),
// the pills' colours, the plurals (SB.plural), the store's state (SB.state / SB.reload) and its governorates (SB.geo).
// Two calls keep what the server sends beside the message: ShopException's `data` (shopPost) and a file's X-Ship-Note header (shopFile).
import 'dart:convert';
import 'dart:math' as math;

import 'package:dio/dio.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../ui/kit.dart';

// ---------------------------------------------------------------- the statuses

/// OS: each status's name and pill tone (y / b / ok / g / bad, like the web's sm-pill classes)
const orderStatus = <String, (String, String)>{
  'new': ('جديد', 'y'),
  'noreply': ('مردّش', 'y'),
  'confirmed': ('متأكد', 'b'),
  'shipped': ('اتشحن', 'b'),
  'out': ('خرج للتوصيل', 'b'),
  'delivered': ('اتسلم', 'ok'),
  'cancelled': ('ملغي', 'g'),
  'returned': ('مرتجع', 'bad'),
  'unpaid': ('مستني الدفع', 'g'),
};

/// NEXT: what comes next from each status; the first is the main button
const nextOf = <String, List<String>>{
  'new': ['confirmed', 'noreply', 'cancelled'],
  'noreply': ['confirmed', 'cancelled'],
  'confirmed': ['shipped', 'cancelled'],
  'shipped': ['out', 'delivered', 'returned'],
  'out': ['delivered', 'returned'],
  'delivered': ['returned'],
  'cancelled': ['new'],
  'returned': ['shipped'],
  'unpaid': ['confirmed', 'cancelled'],
};

/// DO: the button that moves an order to that status
const doLabel = <String, String>{
  'confirmed': 'أكّده',
  'noreply': 'مردّش',
  'shipped': 'اتشحن',
  'out': 'خرج للتوصيل',
  'delivered': 'اتسلم',
  'cancelled': 'الغيه',
  'returned': 'رجع',
  'new': 'رجّعه جديد',
};

String statusName(String s) => orderStatus[s]?.$1 ?? s;

/// SRC: where the order came from (every Channel of ShopOrders)
const _src = {'web': 'من المتجر', 'chat': '🤖 البوت · شات الموقع', 'wa': '🤖 البوت · واتساب', 'msgr': '🤖 البوت · مسنجر', 'ig': '🤖 البوت · إنستجرام', 'tg': '🤖 البوت · تيليجرام', 'owner': 'أوردر يدوي', 'gift': 'كارت هدية'};
String srcOf(String c) => _src[c] ?? 'من مكان تاني';

/// an order the assistant took (ShopOrders.BotChannels): the site's chat, WhatsApp, Messenger, Instagram, Telegram
bool botChannel(String c) => const ['chat', 'wa', 'msgr', 'ig', 'tg'].contains(c);

/// who did a line of the order's history
const logWho = {'owner': 'إنت', 'customer': 'الزبون', 'bot': 'البوت', 'system': 'النظام', 'carrier': 'شركة الشحن'};

/// the cancel / return reasons the web offers as chips
const cancelReasons = ['الزبون غيّر رأيه', 'مردّش علينا', 'السعر أو الشحن', 'المنتج خلص', 'بيانات غلط', 'متكرر'];
const returnReasons = ['الزبون رفض الاستلام', 'مالقيناش الزبون', 'المقاس مش مناسب', 'عيب في المنتج', 'منتج غير المطلوب'];

/// the transfer ways of «الدفع والفروع» (desk.js WAY)
const payWays = {'insta': 'إنستاباي', 'vf': 'محفظة موبايل (فودافون كاش وغيرها)', 'bank': 'تحويل بنكي'};

/// card.js isWay: paid online at the owner's Paymob
bool isCardOrder(Json o) => RegExp(r'^(card|wallet|valu|souhoola|sympl|aman|forsa|halan|contact|premium)$').hasMatch(o.s('pay')) || o.s('ps') == 'card';

// ---------------------------------------------------------------- words and numbers

/// SB.plural: 1 one, 2 two, 3..10 "n few", else "n many"
String plural(int n, String one, String two, String few, String many) => n == 1 ? one : n == 2 ? two : n >= 3 && n <= 10 ? '${fmt(n)} $few' : '${fmt(n)} $many';
String ordersN(int n) => plural(n, 'أوردر واحد', 'أوردرين', 'أوردرات', 'أوردر');
String parcelsN(int n) => plural(n, 'شحنة واحدة', 'شحنتين', 'شحنات', 'شحنة');

/// an amount of money with its piasters when it has them ("٣٤٩٫٥ ج.م")
String egp(num? n) => '${fmt(n ?? 0, 2)} ج.م';

/// SB.day: "٢٨ نوفمبر" (and the year when it isn't this year)
String dayAr(String? iso) {
  final d = parseIso(iso);
  if (d == null) return '';
  return arDigits('${d.day} ${months[d.month - 1]}${d.year == DateTime.now().year ? '' : ' ${d.year}'}');
}

/// SB.ago: "دلوقتي", "من ٥ دقيقة", "من ٣ ساعة", "امبارح", then the day
String agoAr(String? iso) {
  final d = parseIso(iso);
  if (d == null) return '';
  final m = (DateTime.now().difference(d).inSeconds / 60).round();
  if (m < 1) return 'دلوقتي';
  if (m < 60) return 'من ${fmt(m)} دقيقة';
  if (m < 1440) return 'من ${fmt((m / 60).round())} ساعة';
  if (m < 2880) return 'امبارح';
  return dayAr(iso);
}

/// returns and reviews send their times as unix seconds
String unixIso(num t) => t <= 0 ? '' : DateTime.fromMillisecondsSinceEpoch((t * 1000).round(), isUtc: true).toIso8601String();

const _wd = ['الأحد', 'الاتنين', 'التلات', 'الأربع', 'الخميس', 'الجمعة', 'السبت'];

/// ship2.js dayT + partT: the delivery day the customer chose ("الخميس ٤/١٢ (الصبح)")
String deliveryDay(String day, [String part = '']) {
  if (day.isEmpty) return '';
  final d = DateTime.tryParse('${day}T12:00:00');
  if (d == null) return day;
  return arDigits('${_wd[d.weekday % 7]} ${d.day}/${d.month}') + (part == 'am' ? ' (الصبح)' : part == 'pm' ? ' (بالليل)' : '');
}

/// yyyy-MM-dd of a day on the phone
String isoDay(DateTime d) => '${d.year.toString().padLeft(4, '0')}-${d.month.toString().padLeft(2, '0')}-${d.day.toString().padLeft(2, '0')}';

/// a fresh key so the same order or refund is never made twice (desk.js ck)
String freshKey(String prefix) {
  final r = math.Random();
  return '$prefix${DateTime.now().millisecondsSinceEpoch.toRadixString(36)}${List.generate(6, (_) => r.nextInt(36).toRadixString(36)).join()}';
}

// ---------------------------------------------------------------- the pills

/// the web's pill tones as the app's colours
Color toneColor(BuildContext context, String tone) {
  final s = Sb.of(context);
  return switch (tone) { 'y' => s.warn, 'b' => s.info, 'ok' => s.ok, 'bad' => s.err, _ => s.muted };
}

/// an order's status pill («📦 بيتجهز» on a confirmed order that is being packed)
class StatusPill extends StatelessWidget {
  final String status;
  final bool prep;
  const StatusPill(this.status, {super.key, this.prep = false});
  @override
  Widget build(BuildContext context) {
    if (prep && status == 'confirmed') return Pill('📦 بيتجهز', color: Sb.of(context).info);
    final x = orderStatus[status] ?? (status, 'g');
    return Pill(x.$1, color: toneColor(context, x.$2));
  }
}

/// a pill from a {state: (words, tone)} map
Widget toneP(BuildContext context, Map<String, (String, String)> m, String st) {
  final x = m[st] ?? (st, 'g');
  return Pill(x.$1, color: toneColor(context, x.$2));
}

/// a phone number or a code, left to right inside Arabic text
class Ltr extends StatelessWidget {
  final String text;
  final TextStyle? style;
  const Ltr(this.text, {super.key, this.style});
  @override
  Widget build(BuildContext context) => Text(text, textDirection: TextDirection.ltr, style: style);
}

/// a small picture from the store (a product's), or the empty frame
class PicThumb extends StatelessWidget {
  final String url;
  final double size;
  const PicThumb(this.url, {super.key, this.size = 46});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final empty = Container(width: size, height: size, decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(10)), child: Icon(Icons.image_outlined, color: s.muted, size: size * .45));
    if (url.isEmpty) return empty;
    return ClipRRect(
      borderRadius: BorderRadius.circular(10),
      child: Image.network(url, width: size, height: size, fit: BoxFit.cover, errorBuilder: (_, _, _) => empty),
    );
  }
}

/// a line of muted small text
class Hint extends StatelessWidget {
  final String text;
  final Color? color;
  const Hint(this.text, {super.key, this.color});
  @override
  Widget build(BuildContext context) => Text(text, style: TextStyle(color: color ?? Sb.of(context).muted, fontSize: 13.5, height: 1.55));
}

/// a red line (the web's sm-risk)
class Risk extends StatelessWidget {
  final String text;
  const Risk(this.text, {super.key});
  @override
  Widget build(BuildContext context) => Note(text, color: Sb.of(context).err, icon: '⚠️');
}

/// a titled card (the web's <section class="card"><h3>)
class Box extends StatelessWidget {
  final String title;
  final Widget? trailing;
  final List<Widget> children;
  const Box({super.key, required this.title, this.trailing, required this.children});
  @override
  Widget build(BuildContext context) => CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Row(children: [
            Expanded(child: Text(title, style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w700))),
            if (trailing != null) ...[const SizedBox(width: 8), Flexible(child: trailing!)],
          ]),
          const SizedBox(height: 8),
          ...children,
        ]),
      );
}

/// a row of buttons that wraps on a narrow phone
class Buttons extends StatelessWidget {
  final List<Widget> children;
  const Buttons(this.children, {super.key});
  @override
  Widget build(BuildContext context) => Wrap(spacing: 8, runSpacing: 8, children: children);
}

// ---------------------------------------------------------------- the store's state

/// SB.state(): «متجري»'s state (the name, the pictures' address, the settings, the carriers, what waits). Loaded once, again after a change.
class ShopState {
  ShopState._();
  static final I = ShopState._();
  Json? _st;
  DateTime? _at;
  int _for = 0;   // whose state it is: another store after «brands» switch loads its own
  Future<Json>? _loading;
  List<Json>? _geo;

  Json get value => _st ?? <String, dynamic>{};

  /// the state; [fresh] loads it again (SB.reload)
  Future<Json> load({bool fresh = false}) {
    if (!fresh && _st != null && _for == Me.I.id && _at != null && DateTime.now().difference(_at!) < const Duration(minutes: 2)) return Future.value(_st!);
    return _loading ??= () async {
      try {
        final d = asJson(await Api.I.get('shop.ashx', q: {'a': 'state'}));
        _st = d;
        _for = Me.I.id;
        _at = DateTime.now();
        return d;
      } finally {
        _loading = null;
      }
    }();
  }

  /// after something that changes what waits: the state and the bar's counts follow
  Future<void> refresh() async {
    try {
      await load(fresh: true);
    } catch (_) {}
  }

  Json get settings => value.m('settings');
  String get name => value.s('name');
  String get url => value.s('url');

  /// SB.src: a picture of the store by its path; the small copy unless [big]
  String img(String path, {bool big = false}) {
    if (path.isEmpty) return '';
    if (path.startsWith('http')) return path;
    final base = value.s('img');
    if (big) return '$base$path';
    final i = path.lastIndexOf('.');
    return '$base${i < 0 ? path : '${path.substring(0, i)}-s${path.substring(i)}'}';
  }

  /// the shipping companies linked to the store (state.carriers: null when the plan or the admin hides them)
  List<Json> get linkedCarriers {
    final c = value.mOrNull('carriers');
    if (c == null) return const [];
    return c.ls('list').where((x) => x.b('linked') && !x.b('soon')).toList();
  }

  int waiting(String k) => value.m('waiting').i(k);

  /// ship2's switches: S2('dday'), S2('self') ...
  Json ship2(String k) => settings.m('ship2').m(k);

  /// SB.geo: the governorates, each {id, n: [ar, en], c: [cities]}
  Future<List<Json>> geo() async {
    if (_geo != null) return _geo!;
    final r = await Api.I.get('shop.ashx', q: {'a': 'geo'});
    _geo = (r is List ? r : const []).whereType<Map>().map(asJson).toList();
    return _geo!;
  }
}

String govName(List<Json> geo, int id) {
  for (final g in geo) {
    if (g.i('id') == id) return g.ss('n').firstOrNull ?? '';
  }
  return '';
}

// ---------------------------------------------------------------- two calls that keep more of the answer

/// a refusal with the server's `data` beside its message (ShopException.Extra), e.g. sback-go's areas to choose from
class ShopError extends ApiError {
  final dynamic data;
  ShopError(super.status, super.code, super.message, this.data);
}

Future<Response<T>> _send<T>(Future<Response<T>> Function() f) async {
  await Api.I.init();
  try {
    var r = await f();
    if (r.statusCode == 401 && await Api.I.renew()) r = await f();
    if (r.statusCode == 401) Api.I.onSignedOut?.call();
    return r;
  } on DioException {
    throw ApiError(0, 'offline', ApiError.offline);
  }
}

/// POST api/shop.ashx {a, ...}; a refusal throws ShopError with its data
Future<Json> shopPost(Json body) async {
  final r = await _send<dynamic>(() => Api.I.dio.post(Api.I.endpoint('shop.ashx'), data: body, options: Options(contentType: Headers.jsonContentType)));
  final st = r.statusCode ?? 0;
  if (st >= 400 || st == 0) {
    final e = ApiError.from(st, r.data);
    throw ShopError(e.status, e.code, e.message, asJson(r.data)['data']);
  }
  return asJson(r.data);
}

/// a file from a POST (ship-labels, sback-label): its bytes, type, name and the company's note (X-Ship-Note: some labels didn't print)
Future<({List<int> bytes, String type, String name, String note})> shopFile(Json body) async {
  final r = await _send<List<int>>(() => Api.I.dio.post<List<int>>(Api.I.endpoint('shop.ashx'), data: body, options: Options(responseType: ResponseType.bytes, contentType: Headers.jsonContentType)));
  final st = r.statusCode ?? 0;
  final data = r.data ?? const <int>[];
  if (st >= 400 || st == 0) {
    dynamic j;
    try {
      j = jsonDecode(utf8.decode(data));
    } catch (_) {}
    throw ApiError.from(st, j);
  }
  final type = r.headers.value('content-type') ?? '';
  final cd = r.headers.value('content-disposition') ?? '';
  final m = RegExp(r'filename="?([^";]+)').firstMatch(cd);
  var note = r.headers.value('x-ship-note') ?? '';
  try {
    note = Uri.decodeComponent(note);
  } catch (_) {}
  final pdf = type.contains('pdf');
  return (bytes: data, type: type, name: m?.group(1)?.trim() ?? (pdf ? 'labels.pdf' : 'labels.zip'), note: note);
}

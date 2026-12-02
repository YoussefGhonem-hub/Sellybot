// The server: the same api/*.ashx as the web pages, JSON both ways.
//   - every request sends X-Requested-With: fetch (the server refuses a POST without it)
//   - the cookies (sb_admin 12 hours for the admin, rc_auth for a store owner) live in encrypted storage; the device token
//     (30 days from last use) too, with whose it is (role: admin / merchant)
//   - a 401 trades the device token for a new cookie once and repeats the request (superadmin.ashx or app.ashx device-login);
//     if that fails the app goes to the login
//   - errors come back as {error, message}: ApiError.message is the server's Arabic text, shown as it is
import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:cookie_jar/cookie_jar.dart';
import 'package:dio/dio.dart';
import 'package:dio_cookie_manager/dio_cookie_manager.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:package_info_plus/package_info_plus.dart';

import 'config.dart';
import 'json.dart';

class ApiError implements Exception {
  final int status;
  final String code;
  final String message;
  ApiError(this.status, this.code, this.message);

  static const fallback = 'حصلت مشكلة، جرّب تاني.';
  static const offline = 'مفيش اتصال بالسيرفر. اتأكد من الإنترنت وجرّب تاني.';

  bool get isOffline => status == 0;
  bool get signedOut => status == 401;

  factory ApiError.from(int? status, dynamic data) {
    final j = asJson(data);
    final msg = j.s('message');
    return ApiError(status ?? 500, j.s('error', 'error'), msg.isNotEmpty ? msg : status == 401 ? 'سجّل دخول تاني.' : status == 429 ? 'محاولات كتير، استنى شوية وجرّب تاني.' : fallback);
  }

  @override
  String toString() => message;
}

/// Cookies in the phone's encrypted store (Keychain / Android Keystore), for cookie_jar
class SecureCookieStorage implements Storage {
  final FlutterSecureStorage box;
  SecureCookieStorage(this.box);
  static const _p = 'sb.ck.';
  @override
  Future<void> init(bool persistSession, bool ignoreExpires) async {}
  @override
  Future<String?> read(String key) => box.read(key: _p + key);
  @override
  Future<void> write(String key, String value) => box.write(key: _p + key, value: value);
  @override
  Future<void> delete(String key) => box.delete(key: _p + key);
  @override
  Future<void> deleteAll(List<String> keys) async {
    for (final k in keys) {
      await box.delete(key: _p + k);
    }
  }
}

class Api {
  Api._();
  static final I = Api._();

  static const secure = FlutterSecureStorage();
  late final Dio dio;
  late final PersistCookieJar jar;
  String? _device;
  String version = '1.0.0';
  /// the build number (TestFlight's on iPhone, pubspec's on Android): «فيه نسخة جديدة» compares it too (ui/update.dart)
  String build = '';

  /// who is signed in on this phone: 'admin' (superadmin.ashx) or 'merchant' (a store owner: auth.ashx / app.ashx)
  String role = 'admin';
  /// the merchant part of the app: the owner, or one of their staff (phase 14)
  bool get merchant => role != 'admin';

  /// a store's employee: «محادثاتي» ('inbox-staff', rc_staff cookie) or «متجري» ('shop-staff', sb_staff cookie under /staff/)
  bool get staff => role == 'inbox-staff' || role == 'shop-staff';

  /// «متجري» staff use the same screens as the owner: their calls go to /staff/api/shop.ashx (ShopStaffHandler checks each one)
  String _p(String path) => role == 'shop-staff' && path == 'shop.ashx' ? '../staff/api/shop.ashx' : path;

  /// the same, for a screen that calls dio itself
  String endpoint(String path) => _p(path);

  /// the calls a staff member is signed in for: a 401 anywhere else is the owner's part, not an ended sign-in
  bool _staffOwn(String path) => role == 'inbox-staff' ? path.startsWith('inbox') : path == 'shop.ashx' || path.startsWith('../staff/');
  bool _ready = false;

  /// set by Session: the sign-in ended and the device token couldn't renew it
  void Function()? onSignedOut;

  /// the last answer of device-login (username, defaultPassword, appMin)
  Json? lastMe;

  Future<void> init() async {
    if (_ready) return;
    _ready = true;
    try {
      final pi = await PackageInfo.fromPlatform();
      version = pi.version;
      build = pi.buildNumber;
    } catch (_) {}
    jar = PersistCookieJar(storage: SecureCookieStorage(secure));
    dio = Dio(BaseOptions(
      baseUrl: Config.api,
      connectTimeout: const Duration(seconds: 15),
      sendTimeout: const Duration(seconds: 60),
      receiveTimeout: const Duration(seconds: 60),
      // X-Sb-App: which phone and app version, for the admin's «📈 نشاط التجار» (MerchantReach.cs)
      headers: {'X-Requested-With': 'fetch', 'Accept': 'application/json', 'X-Sb-App': '${Platform.operatingSystem} $version'},
      validateStatus: (_) => true,
    ));
    dio.interceptors.add(CookieManager(jar));
    try {
      _device = await secure.read(key: 'sb.device');
      role = await secure.read(key: 'sb.role') ?? 'admin';
    } catch (_) {}
  }

  Future<void> setRole(String r) async {
    role = r;
    try {
      await secure.write(key: 'sb.role', value: r);
    } catch (_) {}
  }

  String? get deviceToken => _device;
  bool get hasDevice => (_device ?? '').isNotEmpty;

  Future<void> setDevice(String? token) async {
    _device = (token ?? '').isEmpty ? null : token;
    try {
      if (_device == null) {
        await secure.delete(key: 'sb.device');
      } else {
        await secure.write(key: 'sb.device', value: _device!);
      }
    } catch (_) {}
  }

  Future<void> clearCookies() async {
    try {
      await jar.deleteAll();
    } catch (_) {}
  }

  /// "sb_admin=..." for the SignalR connection (it isn't made through dio)
  Future<String> cookieHeader() async {
    final list = await jar.loadForRequest(Uri.parse('${Config.base}/'));
    return list.map((c) => '${c.name}=${c.value}').join('; ');
  }

  // ---------- calls ----------
  /// `api/superadmin.ashx?action=...` (GET, or POST when [body] is given)
  Future<Json> sa(String action, {Json? body, Map<String, String>? q}) async => asJson(await call('superadmin.ashx', action: action, body: body, q: q));

  /// `api/app.ashx?action=...` (the merchant app's own calls; GET, or POST when [body] is given)
  Future<Json> app(String action, {Json? body, Map<String, String>? q}) async => asJson(await call('app.ashx', action: action, body: body, q: q));

  /// GET `api/<path>`
  Future<dynamic> get(String path, {Map<String, String>? q}) => call(path, q: q);

  /// POST `api/<path>` with a JSON body
  Future<dynamic> post(String path, Object? body, {Map<String, String>? q}) => call(path, body: body ?? <String, dynamic>{}, q: q);

  Future<dynamic> call(String path, {String? action, Object? body, Map<String, String>? q, bool again = true}) async {
    await init();
    final qp = <String, String>{if (action != null) 'action': action, ...?q};
    Response r;
    try {
      r = body == null
          ? await dio.get(_p(path), queryParameters: qp)
          : await dio.post(_p(path), data: body, queryParameters: qp, options: Options(contentType: Headers.jsonContentType));
    } on DioException catch (e) {
      if (e.type == DioExceptionType.badCertificate) throw ApiError(0, 'tls', 'الاتصال بالسيرفر مش آمن، جرّب من شبكة تانية.');
      throw ApiError(0, 'offline', ApiError.offline);
    } on SocketException {
      throw ApiError(0, 'offline', ApiError.offline);
    }
    final st = r.statusCode ?? 0;
    final act = qp['action'] ?? (body is Map ? (body['a'] ?? '').toString() : '');
    if (st == 401 && staff && !_staffOwn(path)) throw ApiError(403, 'owner_only', 'الجزء ده لصاحب المتجر بس.');
    if (st == 401 && again && !_noRenew.contains(act)) {
      if (await renew()) return call(path, action: action, body: body, q: q, again: false);
      onSignedOut?.call();
    }
    if (st >= 400 || st == 0) throw ApiError.from(st, r.data);
    return r.data is String && (r.data as String).isEmpty ? <String, dynamic>{} : r.data;
  }

  // a 401 on these is the answer itself (a wrong password, an ended device), not an ended sign-in
  static const _noRenew = {'login', 'device-login', 'signup', 'forgot', 'reset', 'password', 'delete-account'};

  /// a form with files (multipart/form-data): [files] maps each field name to the file's bytes, name and type
  Future<dynamic> multipart(String path,
      {Map<String, String>? fields, Map<String, ({List<int> bytes, String name, String? mime})>? files, Map<String, String>? q, void Function(int sent, int total)? onProgress, bool again = true}) async {
    await init();
    final form = FormData();
    fields?.forEach((k, v) => form.fields.add(MapEntry(k, v)));
    files?.forEach((k, v) => form.files.add(MapEntry(k, MultipartFile.fromBytes(v.bytes, filename: v.name, contentType: v.mime == null ? null : DioMediaType.parse(v.mime!)))));
    Response r;
    try {
      // an upload (a big PDF the server reads with Claude) can take minutes: longer than the JSON calls' minute
      r = await dio.post(_p(path), data: form, queryParameters: q, onSendProgress: onProgress, options: Options(sendTimeout: const Duration(minutes: 5), receiveTimeout: const Duration(minutes: 5)));
    } on DioException {
      throw ApiError(0, 'offline', ApiError.offline);
    }
    final st = r.statusCode ?? 0;
    if (st == 401 && staff && !_staffOwn(path)) throw ApiError(403, 'owner_only', 'الجزء ده لصاحب المتجر بس.');
    if (st == 401 && again) {
      if (await renew()) return multipart(path, fields: fields, files: files, q: q, onProgress: onProgress, again: false);
      onSignedOut?.call();
    }
    if (st >= 400 || st == 0) throw ApiError.from(st, r.data);
    return r.data;
  }

  /// a file from the server (an Excel export, a PDF of labels, a picture that needs the cookie): its bytes, name and type
  Future<({List<int> bytes, String name, String type})> bytes(String path, {Map<String, String>? q, Object? body, bool again = true}) async {
    await init();
    Response<List<int>> r;
    try {
      final o = Options(responseType: ResponseType.bytes, contentType: body == null ? null : Headers.jsonContentType);
      r = body == null ? await dio.get<List<int>>(_p(path), queryParameters: q, options: o) : await dio.post<List<int>>(_p(path), data: body, queryParameters: q, options: o);
    } on DioException {
      throw ApiError(0, 'offline', ApiError.offline);
    }
    final st = r.statusCode ?? 0;
    if (st == 401 && staff && !_staffOwn(path)) throw ApiError(403, 'owner_only', 'الجزء ده لصاحب المتجر بس.');
    if (st == 401 && again) {
      if (await renew()) return bytes(path, q: q, body: body, again: false);
      onSignedOut?.call();
    }
    final data = r.data ?? const <int>[];
    final type = r.headers.value('content-type') ?? '';
    if (st >= 400 || st == 0) {
      dynamic j;
      try {
        j = jsonDecode(utf8.decode(data));
      } catch (_) {}
      throw ApiError.from(st, j);
    }
    // the name the server gives (Content-Disposition: attachment; filename="orders.xlsx"), or the path's
    final cd = r.headers.value('content-disposition') ?? '';
    final m = RegExp(r'''filename\*=UTF-8''([^;]+)|filename="?([^";]+)''').firstMatch(cd);
    var name = m == null ? path.split('/').last.split('?').first : Uri.decodeComponent((m.group(1) ?? m.group(2) ?? '').trim());
    if (name.isEmpty) name = 'file';
    return (bytes: data, name: name, type: type);
  }

  /// a streamed answer (text/event-stream, «فكّر معانا»): each "data:" line as it comes, and "event:<name>" for an event line
  Stream<String> lines(String path, {Object? body, Map<String, String>? q}) async* {
    await init();
    Response<ResponseBody> r;
    try {
      r = await dio.post<ResponseBody>(path,
          data: body ?? <String, dynamic>{},
          queryParameters: q,
          options: Options(responseType: ResponseType.stream, contentType: Headers.jsonContentType, headers: {'Accept': 'text/event-stream'}, receiveTimeout: const Duration(minutes: 5)));
    } on DioException {
      throw ApiError(0, 'offline', ApiError.offline);
    }
    final st = r.statusCode ?? 0;
    final stream = r.data?.stream;
    if (st >= 400 || stream == null) {
      final chunks = <int>[];
      if (stream != null) {
        await for (final c in stream) {
          chunks.addAll(c);
        }
      }
      dynamic j;
      try {
        j = jsonDecode(utf8.decode(chunks));
      } catch (_) {}
      throw ApiError.from(st, j);
    }
    var buf = '';
    await for (final chunk in stream.cast<List<int>>().transform(utf8.decoder)) {
      buf += chunk;
      var nl = buf.indexOf('\n');
      while (nl >= 0) {
        final line = buf.substring(0, nl).replaceAll('\r', '');
        buf = buf.substring(nl + 1);
        if (line.startsWith('data:')) yield line.substring(5).trimLeft();
        if (line.startsWith('event:')) yield 'event:${line.substring(6).trim()}';
        nl = buf.indexOf('\n');
      }
    }
    if (buf.startsWith('data:')) yield buf.substring(5).trimLeft();
  }

  // the device token -> a fresh cookie (one at a time, however many requests got a 401 together)
  Future<bool>? _renewing;
  Future<bool> renew() => _renewing ??= _renew().whenComplete(() => _renewing = null);
  Future<bool> _renew() async {
    if (!hasDevice) return false;
    try {
      final r = await dio.post(merchant ? 'app.ashx' : 'superadmin.ashx', queryParameters: {'action': 'device-login'}, data: {'token': _device, 'version': version}, options: Options(contentType: Headers.jsonContentType));
      if (r.statusCode == 200) {
        lastMe = asJson(r.data);
        return true;
      }
      if (r.statusCode == 401) await setDevice(null);
    } catch (_) {}
    return false;
  }

  // ---------- the errors the app hits (no other crash reports): a few per run to the site's error log ----------
  int _reported = 0;
  Future<void> report(String where, Object error) async {
    if (_reported++ >= 8) return;
    try {
      await init();
      await dio.post(merchant ? 'app.ashx' : 'superadmin.ashx', queryParameters: {'action': 'app-error'}, data: {'version': version, 'where': where, 'message': error.toString()}, options: Options(contentType: Headers.jsonContentType));
    } catch (_) {}
  }
}

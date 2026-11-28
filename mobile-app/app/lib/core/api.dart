// The server: the same api/*.ashx as the web pages, JSON both ways.
//   - every request sends X-Requested-With: fetch (the server refuses a POST without it)
//   - the cookies (sb_admin, 12 hours) live in encrypted storage; the device token (30 days from last use) too
//   - a 401 trades the device token for a new cookie once and repeats the request; if that fails the app goes to the login
//   - errors come back as {error, message}: ApiError.message is the server's Arabic text, shown as it is
import 'dart:async';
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
  bool _ready = false;

  /// set by Session: the sign-in ended and the device token couldn't renew it
  void Function()? onSignedOut;

  /// the last answer of device-login (username, defaultPassword, appMin)
  Json? lastMe;

  Future<void> init() async {
    if (_ready) return;
    _ready = true;
    try {
      version = (await PackageInfo.fromPlatform()).version;
    } catch (_) {}
    jar = PersistCookieJar(storage: SecureCookieStorage(secure));
    dio = Dio(BaseOptions(
      baseUrl: Config.api,
      connectTimeout: const Duration(seconds: 15),
      sendTimeout: const Duration(seconds: 60),
      receiveTimeout: const Duration(seconds: 60),
      headers: {'X-Requested-With': 'fetch', 'Accept': 'application/json'},
      validateStatus: (_) => true,
    ));
    dio.interceptors.add(CookieManager(jar));
    try {
      _device = await secure.read(key: 'sb.device');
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
          ? await dio.get(path, queryParameters: qp)
          : await dio.post(path, data: body, queryParameters: qp, options: Options(contentType: Headers.jsonContentType));
    } on DioException catch (e) {
      if (e.type == DioExceptionType.badCertificate) throw ApiError(0, 'tls', 'الاتصال بالسيرفر مش آمن، جرّب من شبكة تانية.');
      throw ApiError(0, 'offline', ApiError.offline);
    } on SocketException {
      throw ApiError(0, 'offline', ApiError.offline);
    }
    final st = r.statusCode ?? 0;
    if (st == 401 && again && action != 'login' && action != 'device-login') {
      if (await renew()) return call(path, action: action, body: body, q: q, again: false);
      onSignedOut?.call();
    }
    if (st >= 400 || st == 0) throw ApiError.from(st, r.data);
    return r.data is String && (r.data as String).isEmpty ? <String, dynamic>{} : r.data;
  }

  // the device token -> a fresh 12-hour cookie (one at a time, however many requests got a 401 together)
  Future<bool>? _renewing;
  Future<bool> renew() => _renewing ??= _renew().whenComplete(() => _renewing = null);
  Future<bool> _renew() async {
    if (!hasDevice) return false;
    try {
      final r = await dio.post('superadmin.ashx', queryParameters: {'action': 'device-login'}, data: {'token': _device, 'version': version}, options: Options(contentType: Headers.jsonContentType));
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
      await dio.post('superadmin.ashx', queryParameters: {'action': 'app-error'}, data: {'version': version, 'where': where, 'message': error.toString()}, options: Options(contentType: Headers.jsonContentType));
    } catch (_) {}
  }
}

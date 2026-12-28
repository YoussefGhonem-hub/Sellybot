// Who is signed in. One login screen for everyone, like the web's (auth.ashx login takes both):
//   - the super admin -> auth.ashx answers role "superadmin"; then superadmin.ashx login with this device's name gives the admin
//     app's device token (30 days) and the admin part opens
//   - a store owner (email or the store's id) -> auth.ashx login with this device's name: the merchant part (lib/merchant), with
//     its own device token from the server (app.ashx device-login renews the rc_auth cookie)
//   - a store's employee (phase 14): «محادثاتي» staff with their email and password (inbox.ashx login, rc_staff), «متجري» staff with a
//     code on WhatsApp (/staff/api/shop.ashx code + login, sb_staff, 12 hours): the merchant part with only their own screens
//     (StaffHomeScreen), no live connection and no notifications (those are the owner's)
// On start the app asks "me" (superadmin.ashx, auth.ashx, or the staff's own); a 401 there already tried the device token (Api.renew).
import 'dart:convert';
import 'dart:io';

import 'package:device_info_plus/device_info_plus.dart';
import 'package:flutter/foundation.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'api.dart';
import 'background.dart';
import 'json.dart';
import 'live.dart';
import 'me.dart';
import 'notify.dart';
import 'push.dart';
import 'stores.dart';

enum SessionState { starting, signedOut, admin, merchant }

class Session extends ChangeNotifier {
  Session._();
  static final I = Session._();

  SessionState state = SessionState.starting;
  String username = '';
  bool defaultPassword = false;
  String appMin = '';
  /// shown on the login screen (e.g. the sign-in ended)
  String? notice;
  /// just signed in with the password: an account with more than one store picks one first (../merchant/base/store_switch.dart)
  bool pickStore = false;

  bool get signedIn => state == SessionState.admin || state == SessionState.merchant;
  bool get isMerchant => state == SessionState.merchant;
  bool get isStaff => isMerchant && Api.I.staff;

  /// a signed-in employee: {kind: inbox | shop, name, perms: [orders, products, returns, money, ship]}
  Json get staff => Me.I.value.m('staff');

  bool get needsUpdate => appMin.isNotEmpty && _older(Api.I.version, appMin);

  static bool _older(String a, String b) {
    List<int> p(String v) => v.split(RegExp(r'[.+]')).map((x) => int.tryParse(x) ?? 0).toList();
    final x = p(a), y = p(b);
    for (var i = 0; i < 3; i++) {
      final u = i < x.length ? x[i] : 0, v = i < y.length ? y[i] : 0;
      if (u != v) return u < v;
    }
    return false;
  }

  Future<void> start() async {
    await Api.I.init();
    // "the sign-in ended" only for someone who was in (not on the very first start, and not when they signed out themselves)
    Api.I.onSignedOut = () => _out(!signedIn ? null : isMerchant ? 'الدخول خلص، ادخل تاني بالإيميل والباسورد.' : 'الدخول خلص، ادخل تاني باسم المستخدم والباسورد.');
    final p = await SharedPreferences.getInstance();
    if (Api.I.staff) {
      try {
        await _inStaff(Api.I.role == 'inbox-staff' ? 'inbox' : 'shop', await _staffMe());
      } on ApiError catch (e) {
        final last = p.getString('sb.me');
        if (e.isOffline && last != null) {
          Me.I.set(asJson(jsonDecode(last)));
          state = SessionState.merchant;
          notifyListeners();
        } else {
          _out(null);
        }
      }
      return;
    }
    if (Api.I.merchant) {
      try {
        await _inMerchant(await Me.I.reload());
      } on ApiError catch (e) {
        final last = p.getString('sb.me');
        if (e.isOffline && last != null) {
          // no network now: open with the last "me"; every screen says it can't reach the server and retries
          Me.I.set(asJson(jsonDecode(last)));
          state = SessionState.merchant;
          notifyListeners();
          Live.I.start();
        } else {
          _out(null);
        }
      }
      return;
    }
    try {
      final me = await Api.I.sa('me');
      await _in(me);
    } on ApiError catch (e) {
      if (e.isOffline && Api.I.hasDevice) {
        // no network now: open the app with the last name; every screen says it can't reach the server and retries
        username = p.getString('sb.user') ?? '';
        state = SessionState.admin;
        notifyListeners();
        Live.I.start();
      } else {
        _out(null);
      }
    }
  }

  Future<void> _in(Json me) async {
    username = me.s('username', username);
    defaultPassword = me.b('defaultPassword');
    appMin = me.s('appMin');
    notice = null;
    state = SessionState.admin;
    (await SharedPreferences.getInstance()).setString('sb.user', username);
    notifyListeners();
    Live.I.start();
    Badges.I.refresh();
    Background.start();
    Notify.I.ask().then((_) => Push.register());
  }

  static Future<String> deviceName() async {
    try {
      final d = DeviceInfoPlugin();
      if (Platform.isAndroid) {
        final a = await d.androidInfo;
        return '${a.manufacturer} ${a.model}'.trim();
      }
      if (Platform.isIOS) {
        final i = await d.iosInfo;
        return i.name.isNotEmpty ? i.name : i.utsname.machine;
      }
    } catch (_) {}
    return Platform.operatingSystem;
  }

  Future<void> _inMerchant(Json me) async {
    Me.I.set(me);
    appMin = me.s('appMin');
    username = me.s('email');
    defaultPassword = false;
    notice = null;
    state = SessionState.merchant;
    try {
      final p = await SharedPreferences.getInstance();
      // the last "me" without its long lists, for opening with no network
      await p.setString('sb.me', jsonEncode({...me, 'orderConfirm': null, 'delivery': null}));
    } catch (_) {}
    notifyListeners();
    Live.I.start();
    Badges.I.refresh();
    Stores.I.load();   // the merchant's stores, for «ادخل بالمتجر التاني» (stores.dart)
    Background.start();
    Notify.I.ask().then((_) => Push.register());
  }

  // ---------------- a store's employees (phase 14) ----------------
  static const _staffApi = '../staff/api/shop.ashx';

  Future<Json> _staffMe() async => Api.I.role == 'inbox-staff'
      ? asJson(await Api.I.get('inbox.ashx', q: {'action': 'me'}))
      : asJson(await Api.I.get(_staffApi, q: {'a': 'me'}));

  /// what the merchant screens read about the store, for an employee: only their part is open
  Future<void> _inStaff(String kind, Json j) async {
    const features = ['shopify', 'files', 'styles', 'chatorders', 'easyorders', 'woocommerce', 'tracking', 'bothstores', 'delivery', 'carts', 'waimages', 'restock', 'report', 'handoff',
      'messenger', 'instagram', 'broadcast', 'telegram', 'crm', 'crmgroups', 'returns', 'carriers', 'inbox', 'council', 'stats', 'statsplus'];
    final perms = j.ss('perms');
    final me = <String, dynamic>{
      'id': 0,
      'slug': j.s('slug'),
      'name': j.s('store'),
      'email': '',
      'status': 'active',
      'shop': kind == 'shop' ? {'n': 0} : null,
      // inbox staff: «محادثاتي» only; «متجري» staff: the store's own parts, with returns and the carriers when their ticks have them
      'hide': features.where((f) => !(kind == 'inbox' && f == 'inbox') && !(kind == 'shop' && ((f == 'returns' && perms.contains('returns')) || (f == 'carriers' && perms.contains('ship'))))).toList(),
      'staff': {'kind': kind, 'name': j.s('name'), 'perms': perms},
    };
    Me.I.set(me);
    username = j.s('name');
    defaultPassword = false;
    notice = null;
    state = SessionState.merchant;
    try {
      (await SharedPreferences.getInstance()).setString('sb.me', jsonEncode(me));
    } catch (_) {}
    notifyListeners();
  }

  /// «محادثاتي» staff: the email and password the owner gave them
  Future<void> inboxStaffLogin(String email, String password) async {
    await Api.I.init();
    final r = asJson(await Api.I.post('inbox.ashx', {'email': email.trim(), 'password': password}, q: {'action': 'login'}));
    await Api.I.setRole('inbox-staff');
    await Api.I.setDevice(null);
    await _inStaff('inbox', r);
  }

  /// «متجري» staff, step 1: a code to their WhatsApp (the same answer whether the number is on the team or not)
  Future<String> shopStaffCode(String store, String phone) async {
    await Api.I.init();
    final r = asJson(await Api.I.post(_staffApi, {'a': 'code', 's': store.trim().toLowerCase(), 'phone': phone.trim()}));
    return r.s('message', 'لو الرقم ده في فريق المتجر، الكود هيوصله على واتساب خلال دقيقة.');
  }

  /// step 2: the code
  Future<void> shopStaffLogin(String store, String phone, String code) async {
    await Api.I.init();
    await Api.I.post(_staffApi, {'a': 'login', 's': store.trim().toLowerCase(), 'phone': phone.trim(), 'code': code.trim()});
    await Api.I.setRole('shop-staff');
    await Api.I.setDevice(null);
    await _inStaff('shop', await _staffMe());
  }

  static Future<Json> _device() async => {
        'device': await deviceName(),
        'platform': Platform.isIOS ? 'ios' : Platform.isAndroid ? 'android' : 'windows',
        'version': Api.I.version,
      };

  /// signs in the admin or a store owner (throws the server's message when it fails)
  Future<void> login(String user, String password) async {
    await Api.I.init();
    final u = user.trim();
    final dev = await _device();
    final r = asJson(await Api.I.post('auth.ashx', {'email': u, 'password': password, ...dev}, q: {'action': 'login'}));
    if (r.s('role') == 'superadmin') {
      // the admin: the app's long sign-in on this device comes from superadmin.ashx
      final a = await Api.I.sa('login', body: {'username': u, 'password': password, ...dev});
      await Api.I.setRole('admin');
      await Api.I.setDevice(a.s('deviceToken'));
      await _in(a);
      return;
    }
    await Api.I.setRole('merchant');
    await Api.I.setDevice(r.s('deviceToken'));
    pickStore = true;
    await _inMerchant(r);
  }

  /// a new store owner's account (auth.ashx signup), signed in right after; [ref] = «دعوة تاجر»
  Future<void> signup({required String name, String slug = '', required String email, required String phone, required String password, String ref = ''}) async {
    await Api.I.init();
    final r = asJson(await Api.I.post('auth.ashx', {
      'name': name.trim(),
      'slug': slug.trim().toLowerCase(),
      'email': email.trim(),
      'phone': phone.trim(),
      'password': password,
      if (ref.isNotEmpty) 'ref': ref,
      ...await _device(),
    }, q: {'action': 'signup'}));
    await Api.I.setRole('merchant');
    await Api.I.setDevice(r.s('deviceToken'));
    await _inMerchant(r);
  }

  /// another store of the same owner (brands.ashx): a new cookie for it, and everything loads again
  Future<void> switchStore(int id) async {
    await Api.I.post('brands.ashx', {'a': 'switch', 'id': id, if (Api.I.hasDevice) 'device': Api.I.deviceToken});
    await Live.I.stop();
    final p = await SharedPreferences.getInstance();
    for (final k in ['sb.cursor', 'sb.bgcursor']) {
      await p.remove(k);
    }
    Badges.I.value = {};
    await _inMerchant(await Me.I.reload());
  }

  Future<void> logout() async {
    try {
      if (isStaff) {
        if (Api.I.role == 'inbox-staff') {
          await Api.I.post('inbox.ashx', {}, q: {'action': 'logout'});
        } else {
          await Api.I.post(_staffApi, {'a': 'logout'});
        }
      } else if (isMerchant) {
        await Api.I.app('logout', body: {'device': Api.I.deviceToken ?? ''});
      } else {
        await Api.I.sa('logout', body: {'device': Api.I.deviceToken ?? ''});
      }
    } catch (_) {
      if (isMerchant) {
        try {
          await Api.I.post('auth.ashx', {}, q: {'action': 'logout'});
        } catch (_) {}
      }
    }
    await _clear();
    _out(null);
  }

  Future<void> _clear() async {
    await Live.I.stop();
    await Background.stop();
    await Api.I.setDevice(null);
    await Api.I.clearCookies();
    final p = await SharedPreferences.getInstance();
    for (final k in ['sb.cursor', 'sb.bgcursor', 'sb.user', 'sb.me']) {
      await p.remove(k);
    }
    Badges.I.value = {};
    Me.I.clear();
    Stores.I.clear();
  }

  void _out(String? why) {
    if (state == SessionState.signedOut && why == null) return;
    final wasIn = signedIn;
    state = SessionState.signedOut;
    notice = why;
    if (wasIn) _clear();
    notifyListeners();
  }

  void passwordChanged() {
    defaultPassword = false;
    notifyListeners();
  }
}

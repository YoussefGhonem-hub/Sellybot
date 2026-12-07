// The phone's notifications: what the server's events become (SignalR while open, the Android check every 15 minutes).
// Tapping one opens its route (/requests/12, /tickets/5, /shops/7, /stores/40 for a new account, /council, /meta, /wa, /merchants/reviews, /merchants/calls). Which kinds show is the admin's
// choice (الإعدادات > الإشعارات); the same choice goes to the server for the iPhone pushes Apple delivers (Apns.cs).
import 'dart:async';
import 'dart:io';

import 'package:flutter/foundation.dart';
import 'package:flutter_local_notifications/flutter_local_notifications.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'api.dart';
import 'json.dart';

class NotifyKind {
  final String type, title, hint;
  const NotifyKind(this.type, this.title, this.hint);
}

const notifyKinds = [
  NotifyKind('request', '💎 طلبات الاشتراك', 'طلب جديد: تجديد، اشتراك، واتساب، رسايل إضافية، إيجار متجر'),
  NotifyKind('ticket', '🎧 الدعم الفني', 'تذكرة جديدة أو رد من تاجر'),
  NotifyKind('shop', '🛍️ المتاجر المؤجرة', 'متجر مستني مراجعتك، أو تغيير مستني موافقتك'),
  NotifyKind('report', '🚩 بلاغات الزباين', 'بلاغ من زبون على متجر'),
  NotifyKind('council', '🧠 «فكّر معانا»', 'طلب شحن توكنز'),
  NotifyKind('meta', '🤝 مسنجر وإنستجرام', 'طلب «ضيفنا على صفحتك» جديد'),
  NotifyKind('wa', '📵 سيرفر الواتساب', 'السيرفر وقع أو رجع، أو رقم اتفصل'),
  NotifyKind('signup', '🎉 حساب جديد', 'تاجر عمل حساب جديد على Sellybot'),
  NotifyKind('review', '⭐ آراء التجار', 'تاجر قيّم Sellybot ومستني موافقتك'),
  NotifyKind('setup', '📞 «ظبطهولي»', 'تاجر طلب حد من الفريق يكلّمه ويظبطله الحساب'),
];

/// a store owner's kinds (StoreEvents.Kinds on the server)
const merchantKinds = [
  NotifyKind('order', '🛒 أوردرات جديدة', 'أوردر جديد على «متجري» أو Shopify أو EasyOrders، أو زبون أكّد أو لغى'),
  NotifyKind('handoff', '🙋 زبون محتاجك', 'زبون طلب يكلّم حد من المتجر'),
  NotifyKind('chat', '💬 رسايل الزباين', 'رسالة زبون مستنية رد في «محادثاتي»'),
  NotifyKind('pay', '💳 مدفوعات وتحويلات', 'زبون دفع، أو صورة تحويل مستنية مراجعتك'),
  NotifyKind('ship', '🚚 شحن ومرتجعات', 'الشحن اتحرك، أو مرتجع، أو مشكلة مع شركة الشحن'),
  NotifyKind('support', '🎧 رد الإدارة والدعم', 'رد على تذكرة، أو الإدارة ردّت على طلبك'),
  NotifyKind('wa', '📵 الواتساب اتفصل', 'رقم الواتساب اتفصل ومحتاج يتربط تاني'),
  NotifyKind('plan', '💎 الباقة والرسايل والإيجار', 'رسايل الشهر قربت تخلص أو خلصت، أو الباقة أو التجربة أو الواتساب أو الإيجار قرّب يخلص'),
  NotifyKind('store', '📦 المخزون و«متجري» وحاجات تانية', 'منتج خلص أو قرّب يخلص، تقييم جديد، ملخص اليوم، الدومين اشتغل، العرض خلص'),
];

/// the list for who is signed in on this phone
List<NotifyKind> get currentKinds => Api.I.merchant ? merchantKinds : notifyKinds;

/// the kinds the first version had: a choice saved then says nothing about the newer ones, so those stay on
const _firstKinds = ['request', 'ticket', 'shop', 'report', 'council', 'meta', 'wa'];

class Notify {
  Notify._();
  static final I = Notify._();
  final plugin = FlutterLocalNotificationsPlugin();
  bool _ready = false;

  /// a tapped notification's route, for the router (set before the app is up, read once it is)
  final taps = StreamController<String>.broadcast();
  String? launchRoute;

  static const _channel = AndroidNotificationDetails('sb-admin', 'شغل الأدمن',
      channelDescription: 'طلبات الاشتراك والتذاكر والمتاجر والواتساب', importance: Importance.high, priority: Priority.high, category: AndroidNotificationCategory.message);
  static const _mChannel = AndroidNotificationDetails('sb-store', 'شغل المتجر',
      channelDescription: 'الأوردرات والمحادثات والمدفوعات والشحن', importance: Importance.high, priority: Priority.high, category: AndroidNotificationCategory.message);

  Future<void> init({bool background = false}) async {
    if (_ready) return;
    _ready = true;
    try {
      await plugin.initialize(
        settings: const InitializationSettings(
          android: AndroidInitializationSettings('@drawable/ic_notify'),
          iOS: DarwinInitializationSettings(requestAlertPermission: false, requestBadgePermission: false, requestSoundPermission: false),
        ),
        onDidReceiveNotificationResponse: (r) {
          final p = r.payload ?? '';
          if (p.isNotEmpty) taps.add(p);
        },
      );
      if (!background) {
        final launch = await plugin.getNotificationAppLaunchDetails();
        if (launch?.didNotificationLaunchApp == true) launchRoute = launch!.notificationResponse?.payload;
      }
    } catch (e) {
      debugPrint('notify init: $e');
    }
  }

  /// asks the phone (Android 13+, iOS) once; true = allowed
  Future<bool> ask() async {
    await init();
    try {
      if (Platform.isAndroid) {
        final a = plugin.resolvePlatformSpecificImplementation<AndroidFlutterLocalNotificationsPlugin>();
        return await a?.requestNotificationsPermission() ?? true;
      }
      if (Platform.isIOS) {
        final i = plugin.resolvePlatformSpecificImplementation<IOSFlutterLocalNotificationsPlugin>();
        return await i?.requestPermissions(alert: true, badge: true, sound: true) ?? false;
      }
    } catch (_) {}
    return true;
  }

  // ---------- the admin's choice of kinds ----------
  static const _prefKey = 'sb.notify.types';
  static String get _key => Api.I.merchant ? 'sb.m.notify.types' : _prefKey;
  Future<Set<String>> kinds() async {
    final p = await SharedPreferences.getInstance();
    await p.reload();
    final l = p.getStringList(_key);
    final all = currentKinds.map((k) => k.type).toSet();
    if (l == null) return all;
    if (Api.I.merchant) return l.toSet().intersection(all);
    // a kind newer than the saved choice is on until the admin turns it off
    final known = (p.getStringList(_knownKey) ?? _firstKinds).toSet();
    return {...l, ...all.difference(known)};
  }

  static const _knownKey = 'sb.notify.known';
  Future<void> setKinds(Set<String> types) async {
    final p = await SharedPreferences.getInstance();
    await p.setStringList(_key, types.toList());
    if (!Api.I.merchant) await p.setStringList(_knownKey, notifyKinds.map((k) => k.type).toList());
  }

  // ---------- what was shown already (live, the background check and hello may bring the same event) ----------
  static const _seenKey = 'sb.notify.seen';
  Future<bool> markSeen(String key) async {
    final p = await SharedPreferences.getInstance();
    await p.reload();
    final l = p.getStringList(_seenKey) ?? <String>[];
    if (l.contains(key)) return false;
    l.add(key);
    await p.setStringList(_seenKey, l.length > 300 ? l.sublist(l.length - 300) : l);
    return true;
  }

  /// one event from the server: {key, type, title, body, at, route}; nothing if its kind is off or it was shown already
  Future<void> show(Json e) async {
    await init();
    final key = e.s('key');
    if (key.isEmpty || !(await kinds()).contains(e.s('type'))) return;
    if (!await markSeen(key)) return;
    try {
      await plugin.show(
        id: key.hashCode & 0x7fffffff,
        title: e.s('title'),
        body: e.s('body'),
        payload: e.s('route', '/'),
        notificationDetails: NotificationDetails(
          android: Api.I.merchant ? _mChannel : _channel,
          iOS: DarwinNotificationDetails(presentAlert: true, presentSound: true, presentBadge: true, threadIdentifier: e.s('type')),
        ),
      );
    } catch (err) {
      debugPrint('notify show: $err');
    }
  }
}

// The signed-in store owner (the merchant part of the app): the same "me" the dashboard reads (api/auth.ashx?action=me, Me.Describe).
//   - Me.I.value: the whole JSON (id, slug, name, email, shop, hide, plan, usage, waService, lastReply, ...)
//   - Me.I.can('crm'): false when the store's plan hides that feature (me.hide, the web's data-feat): hide what it says, like the web
//   - Me.I.hasShop: «متجري» is open to this store (me.shop isn't null: the admin's switch or the testers, not the plan)
// Every screen that changes something "me" shows (the name, the plan, the WhatsApp link, ...) calls Me.I.reload() after it.
import 'package:flutter/foundation.dart';

import 'api.dart';
import 'json.dart';

class Me extends ValueNotifier<Json> {
  Me._() : super(<String, dynamic>{});
  static final I = Me._();

  int get id => value.i('id');
  String get slug => value.s('slug');
  String get name => value.s('name');
  String get email => value.s('email');

  /// the features the plan doesn't include (PlanGate keys: shopify, files, styles, chatorders, easyorders, tracking, bothstores,
  /// delivery, carts, waimages, restock, report, handoff, messenger, instagram, broadcast, telegram, crm, crmgroups, returns, stats, statsplus,
  /// carriers, inbox, and council when «فكّر معانا» isn't open)
  Set<String> get hidden => value.ss('hide').toSet();
  bool can(String feature) => !hidden.contains(feature);

  bool get hasShop => value['shop'] != null;

  /// the trial or the plan ended (me.lock, PlanLock.cs): {why: trial|plan, at, plan, shop}; every screen but the plan, support and the
  /// account shows ui/guide.dart LockBody (shop = «متجري» stays open, its own rent runs). null = open
  Json? get lock => value['lock'] is Map ? value.m('lock') : null;
  Json get shop => value.m('shop');

  void set(Json me) {
    if (me.isEmpty) return;
    value = me;
  }

  Future<Json> reload() async {
    // a store's employee has no owner's "me" (Session made theirs at sign-in)
    if (Api.I.staff) return value;
    final me = asJson(await Api.I.get('auth.ashx', q: {'action': 'me'}));
    set(me);
    return me;
  }

  void clear() => value = <String, dynamic>{};
}

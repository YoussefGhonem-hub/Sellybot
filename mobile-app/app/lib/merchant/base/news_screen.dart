// «الجديد في Sellybot»: the same list the dashboard shows (deploy/site/whats-new.js, as JSON from app.ashx whats-new), only what
// this store's plan has (feature / shop, like the web's newsVisible). The newest one seen is kept on the phone and on the account,
// so the home page can say there's something new (NewsSeen).
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../../core/me.dart';
import '../../core/sales.dart';
import '../../ui/kit.dart';
import '../../ui/web_screen.dart';
import '../crm/paged_rows.dart';

/// the dashboard's tab names in whats-new.js links, as the app's screens
const _tabs = {
  'home': '/m/home', 'data': '/m/data', 'look': '/m/chat-look', 'install': '/m/install', 'claude': '/m/claude', 'settings': '/m/assistant', 'wa': '/m/wa',
  'plan': '/m/plan', 'customers': '/m/crm', 'offers': '/m/offers', 'council': '/m/council', 'shop': '/m/shop-home', 'shop/menu': '/m/shop-menu', 'inbox': '/m/chats',
  'meta': '/m/meta', 'telegram': '/m/tg', 'tg': '/m/tg', 'growth': '/m/growth', 'support': '/m/support', 'shopify': '/m/shopify', 'easyorders': '/m/easyorders',
  'woocommerce': '/m/woocommerce', 'zid': '/m/zid', 'serials': '/m/serials', 'needs': '/m/needs',
  'data/guide': '/m/data?tab=guide', 'sellychat': '/m/chats', 'team': '/m/inbox-team', 'salesinfo': '/m/sales-info',
  'data/ask': '/m/data?tab=ask', 'shop/look': '/m/shop-look', 'shop/seasons': '/m/shop-seasons', 'shop/ads': '/m/shop-ads', 'ads': '/m/shop-ads', 'social': '/m/meta',
  'wa/link': '/m/wa', 'wa/lines': '/m/wa?tab=lines', 'wa/sell': '/m/wa?tab=sell', 'wa/alerts': '/m/wa?tab=alerts', 'wa/info': '/m/wa?tab=info',
  'social/link': '/m/meta?tab=link', 'social/pages': '/m/meta?tab=pages', 'social/info': '/m/meta?tab=info',
};

/// a price in EGP, in Latin or Arabic digits: «850 ج.م», «٣٠٠ جنيه»
final _price = RegExp(r'[0-9٠-٩][0-9٠-٩,٬.]*\s*(ج\.م|جنيه)');

bool newsVisible(Json n) {
  if (n.b('shop') && !Me.I.hasShop) return false;
  // the phone sells nothing (../../core/sales.dart): no news that leads to «باقتي» or tells a price to pay
  if (noSales && (n.m('link').s('tab') == 'plan' || _price.hasMatch('${n.s('title')} ${n.s('text')} ${n['items'] ?? ''}'))) return false;
  final f = n['feature'];
  final list = f is List ? f.map((e) => '$e').toList() : f is String && f.isNotEmpty ? [f] : <String>[];
  return list.isEmpty || list.any(Me.I.can);
}

/// The newest entry seen: on this phone and on the account (app.ashx whats-new «seen»: any browser or phone, StoreApp.cs), the
/// newer of the two, so what was seen on the website doesn't come back here (the CRO review, 2026-12-04).
class NewsSeen {
  static const _k = 'sb.m.news.seen';
  static String _account = '';
  static List<String> _ids = const [], _shown = const [];   // the store's entries / the ones this phone shows, newest first

  static Future<String> get() async {
    final mine = (await SharedPreferences.getInstance()).getString(_k) ?? '';
    final a = _ids.indexOf(mine), b = _ids.indexOf(_account);
    final s = a < 0 ? (b < 0 && mine.isNotEmpty ? mine : _account) : (b < 0 || a <= b ? mine : _account);
    // as one of the entries this phone shows (it hides some, newsVisible): the first of them at or after it
    final i = _ids.indexOf(s);
    if (i >= 0) {
      for (final id in _ids.skip(i)) {
        if (_shown.contains(id)) return id;
      }
    }
    return s;
  }

  static Future<void> set(String id) async {
    await (await SharedPreferences.getInstance()).setString(_k, id);
    if (id.isEmpty || id == _account) return;
    _account = id;
    try {
      await Api.I.app('news-seen', body: {'id': id});
    } catch (_) {}
  }

  /// the entries this store sees, newest first
  static Future<List<Json>> load() async {
    final r = await Api.I.app('whats-new');
    _account = r.s('seen');
    _ids = r.ls('items').map((e) => e.s('id')).toList();
    final l = r.ls('items').where(newsVisible).toList();
    _shown = l.map((e) => e.s('id')).toList();
    return l;
  }
}

class NewsScreen extends StatefulWidget {
  const NewsScreen({super.key});
  @override
  State<NewsScreen> createState() => _NewsScreenState();
}

class _NewsScreenState extends State<NewsScreen> {
  String seen = '';

  Future<List<Json>> _load() async {
    final l = await NewsSeen.load();
    seen = await NewsSeen.get();
    if (l.isNotEmpty) await NewsSeen.set(l.first.s('id'));
    return l;
  }

  void _link(Json l) {
    final tab = l.s('tab'), href = l.s('href');
    if (tab.isNotEmpty) {
      // the clinic's doctors and booking settings are the dashboard's own pages here too (clinic.dart)
      if (tab == 'shop/doctors' || tab == 'shop/bookset') {
        openWeb(context, 'dashboard.html#$tab', tab == 'shop/doctors' ? 'الدكاترة' : 'إعدادات الحجز');
        return;
      }
      context.push(_tabs[tab] ?? '/m/home');
    } else if (href.isNotEmpty) {
      openWeb(context, href, l.s('label', 'Sellybot'));
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return SbPage(
      title: 'الجديد في Sellybot',
      body: LoadView<List<Json>>(
        load: _load,
        builder: (context, list, reload) {
          if (list.isEmpty) return const EmptyState('لسه مفيش جديد.', icon: '✨');
          // new = above the last one seen (all of them when it isn't in the list); 10 a page
          final seenAt = list.indexWhere((n) => n.s('id') == seen);
          return Items([
            PagedRows<Json>(
              items: list,
              sep: const SizedBox(height: 12),
              say: (k) => '${fmt(k)} حاجة',
              row: (context, n) {
                final i = list.indexOf(n);
                final fresh = seen.isNotEmpty && (seenAt < 0 || i < seenAt);
                final link = n.m('link');
                return CardBox(
                  border: fresh ? s.brand.withValues(alpha: .5) : null,
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Text(n.s('icon', '✨'), style: const TextStyle(fontSize: 26)),
                      const SizedBox(width: 10),
                      Expanded(
                        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                          Text(n.s('title'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15.5)),
                          Text(date(n.s('date')), style: TextStyle(color: s.muted, fontSize: 12)),
                        ]),
                      ),
                      if (fresh) Pill('جديد', color: s.brand),
                    ]),
                    const SizedBox(height: 8),
                    Text(n.s('text')),
                    for (final it in n.ss('items')) Padding(padding: const EdgeInsetsDirectional.only(top: 4, start: 6), child: Text('• $it', style: TextStyle(color: s.muted, fontSize: 13.5))),
                    if (link.s('label').isNotEmpty) ...[
                      const SizedBox(height: 8),
                      Align(alignment: AlignmentDirectional.centerStart, child: OutlinedButton(onPressed: () => _link(link), child: Text(link.s('label')))),
                    ],
                  ]),
                );
              },
            ),
          ]);
        },
      ),
    );
  }
}

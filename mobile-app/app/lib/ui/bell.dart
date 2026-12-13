// The 🔔 in the header of the main screens (the admin's and a store owner's tabs) and the list it opens: every notification lately
// (lib/core/feed.dart), newest first, by day, 10 a page (the web's 🔔); a tap opens its page, the same as tapping the phone's
// notification (router.dart openRoute).
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../core/feed.dart';
import '../core/session.dart';
import '../merchant/crm/paged_rows.dart';
import '../router.dart' show openRoute;
import 'kit.dart';

class NotifBell extends StatefulWidget {
  const NotifBell({super.key});
  @override
  State<NotifBell> createState() => _NotifBellState();
}

class _NotifBellState extends State<NotifBell> {
  @override
  void initState() {
    super.initState();
    if (!Feed.I.loaded || Feed.I.stale) Feed.I.load();
  }

  @override
  Widget build(BuildContext context) {
    if (Session.I.isStaff) return const SizedBox.shrink();
    final s = Sb.of(context);
    return ListenableBuilder(
      listenable: Feed.I,
      builder: (context, _) {
        final n = Feed.I.unread;
        return IconButton(
          tooltip: n > 0 ? 'الإشعارات: ${fmt(n)} جديد' : 'الإشعارات',
          onPressed: () => context.push(Session.I.isMerchant ? '/m/notifications' : '/notifications'),
          icon: Badge(
            isLabelVisible: n > 0,
            backgroundColor: s.err,
            label: Text(n > 99 ? '+٩٩' : fmt(n), style: const TextStyle(fontWeight: FontWeight.w700)),
            child: Icon(n > 0 ? Icons.notifications_active_rounded : Icons.notifications_none_rounded),
          ),
        );
      },
    );
  }
}

class NotificationsScreen extends StatefulWidget {
  const NotificationsScreen({super.key});
  @override
  State<NotificationsScreen> createState() => _NotificationsScreenState();
}

class _NotificationsScreenState extends State<NotificationsScreen> {
  /// what was new when the list opened stays marked while it's open
  Set<String> fresh = {};

  @override
  void initState() {
    super.initState();
    if (!Feed.I.stale) _mark();
    Feed.I.load().then((_) => _mark());
  }

  void _mark() {
    final f = Feed.I.items.where(Feed.I.isNew).map((e) => e.s('key')).toSet();
    if (mounted && f.isNotEmpty) setState(() => fresh = {...fresh, ...f});
    Feed.I.seeAll();
  }

  @override
  void dispose() {
    Feed.I.seeAll();
    super.dispose();
  }

  String _day(String iso) {
    final d = parseIso(iso);
    if (d == null) return '';
    final now = DateTime.now();
    final days = DateTime(now.year, now.month, now.day).difference(DateTime(d.year, d.month, d.day)).inDays;
    return days == 0 ? 'النهارده' : days == 1 ? 'امبارح' : date(iso);
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final merchant = Session.I.isMerchant;
    return SbPage(
      title: '🔔 الإشعارات',
      actions: [
        IconButton(tooltip: 'إعدادات الإشعارات', icon: const Icon(Icons.tune_rounded), onPressed: () => context.push(merchant ? '/m/notify' : '/settings/notify')),
      ],
      body: ListenableBuilder(
        listenable: Feed.I,
        builder: (context, _) {
          final f = Feed.I;
          // new ones that came live while the list is open
          if (f.items.any(f.isNew)) WidgetsBinding.instance.addPostFrameCallback((_) => _mark());
          if (!f.loaded && f.error == null) return const Center(child: CircularProgressIndicator());
          if (!f.loaded) return ErrorState(message: errText(f.error!), onRetry: f.load);
          // 10 a page; every page starts with its day
          Widget one(BuildContext context, Json e, int i) {
            final d = _day(e.s('at'));
            return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              if (i % 10 == 0 || _day(f.items[i - 1].s('at')) != d)
                Padding(
                  padding: const EdgeInsetsDirectional.only(top: 6, start: 4, bottom: 12),
                  child: Text(d, style: TextStyle(color: s.muted, fontWeight: FontWeight.w700, fontSize: 13)),
                ),
              _Row(e: e, fresh: fresh.contains(e.s('key'))),
            ]);
          }

          return RefreshIndicator(
            onRefresh: f.load,
            child: f.items.isEmpty
                ? ListView(children: [
                    const SizedBox(height: 40),
                    EmptyState(merchant ? 'لسه مفيش إشعارات. أول أوردر أو رسالة مستنية رد هتلاقيها هنا.' : 'مفيش إشعارات في آخر ٣٠ يوم.', icon: '🔔'),
                  ])
                : Items([PagedRows<Json>(items: f.items, sep: const SizedBox(height: 12), say: (n) => '${fmt(n)} إشعار', row: (c, e) => one(c, e, f.items.indexOf(e)))]),
          );
        },
      ),
    );
  }
}

class _Row extends StatelessWidget {
  final Json e;
  final bool fresh;
  const _Row({required this.e, required this.fresh});

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final done = e.b('done');
    final route = e.s('route');
    return Opacity(
      opacity: done ? .62 : 1,
      child: CardBox(
        border: fresh ? s.brand.withValues(alpha: .55) : null,
        color: fresh ? s.brand.withValues(alpha: .06) : null,
        onTap: route.isEmpty ? null : () => openRoute(route),
        child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(e.s('title'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
              if (e.s('body').isNotEmpty) ...[
                const SizedBox(height: 3),
                Text(e.s('body'), maxLines: 3, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.45)),
              ],
              const SizedBox(height: 6),
              Row(children: [
                Text('${clock(e.s('at'))} · ${ago(e.s('at'))}', style: TextStyle(color: s.muted, fontSize: 12)),
                if (done) ...[const SizedBox(width: 8), Pill('✓ اتعمل', color: s.ok)],
                if (fresh) ...[const SizedBox(width: 8), Pill('جديد', color: s.brand)],
              ]),
            ]),
          ),
          if (route.isNotEmpty) Padding(padding: const EdgeInsetsDirectional.only(start: 6, top: 2), child: Icon(Icons.chevron_left_rounded, color: s.muted)),
        ]),
      ),
    );
  }
}

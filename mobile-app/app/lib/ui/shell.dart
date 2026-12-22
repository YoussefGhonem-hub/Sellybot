// The admin app's frame: the bar at the bottom with its four places and their counts (like the web's nav badges), and
// Sellybot's «S» in the middle, in a notch of the bar:
//   - its ring turns while the live connection is on (grey when it isn't), with the connection's dot
//   - a tap opens the quick actions, fanned out above it: the requests, the tickets, the money, a new store (and the WhatsApp
//     server, above them, when it needs a look)
// «رجوع» on a tab (الطلبات / المتاجر / المزيد) and the phone's back go to the tab before it, then to الرئيسية.
// A store owner gets the same frame with their own places (MERCHANT-PHASES.md §1): الرئيسية · المحادثات (or زبايني when the
// plan has no «محادثاتي») · the «S» · متجري (or داتا المتجر when «متجري» isn't open) · المزيد; the «S» fans out what their plan
// has: a new product, a phone order, an offer, sharing the store's link.
import 'dart:math' as math;

import 'package:flutter/services.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../core/config.dart';
import '../core/feed.dart';
import '../core/live.dart';
import '../core/me.dart';
import '../core/session.dart';
import '../core/signalr.dart' show LiveState;
import 'files.dart' show shareText;
import 'kit.dart';
import 'logo.dart';
import 'new_year.dart';

/// which tabs were open, for «رجوع»
class ShellNav {
  ShellNav._();
  static final I = ShellNav._();
  StatefulNavigationShell? shell;
  final _past = <int>[];
  int _at = 0;
  bool _going = false;

  /// the shell says where it is on every build
  void at(int i) {
    if (i == _at) return;
    if (_going) {
      _going = false;
    } else {
      _past.remove(i);
      _past.add(_at);
    }
    _at = i;
  }

  bool get canBack => _at != 0;

  void back() {
    final s = shell;
    if (s == null || _at == 0) return;
    var to = 0;
    while (_past.isNotEmpty) {
      final p = _past.removeLast();
      if (p != _at) {
        to = p;
        break;
      }
    }
    _going = true;
    HapticFeedback.selectionClick();
    s.goBranch(to);
  }
}

/// the back button on a tab, the same look as every other screen's
class TabBack extends StatelessWidget implements TabRoot {
  const TabBack({super.key});
  @override
  Widget build(BuildContext context) {
    // the same screen opened on top (a store's employee opens the chats or the orders from their own home): a plain back
    if (ModalRoute.of(context)?.canPop ?? false) return IconButton(tooltip: 'رجوع', onPressed: () => Navigator.maybePop(context), icon: const BackBadge());
    return IconButton(tooltip: 'رجوع', onPressed: ShellNav.I.back, icon: const BackBadge());
  }
}

class AppShell extends StatefulWidget {
  final StatefulNavigationShell shell;
  const AppShell({super.key, required this.shell});
  @override
  State<AppShell> createState() => _AppShellState();
}

class _AppShellState extends State<AppShell> with WidgetsBindingObserver {
  final logoKey = GlobalKey();

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    super.dispose();
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.resumed) {
      Live.I.resume();
      Feed.I.load();
    }
  }

  void _tab(int i) {
    if (i != widget.shell.currentIndex) HapticFeedback.selectionClick();
    widget.shell.goBranch(i, initialLocation: i == widget.shell.currentIndex);
  }

  Future<void> _quick() async {
    final box = logoKey.currentContext?.findRenderObject() as RenderBox?;
    if (box == null || !box.attached) return;
    final center = box.localToGlobal(box.size.center(Offset.zero));
    HapticFeedback.mediumImpact();
    Badges.I.refresh();
    final route = await Navigator.of(context, rootNavigator: true).push<String>(PageRouteBuilder(
      opaque: false,
      barrierDismissible: true,
      barrierColor: Colors.transparent,
      barrierLabel: 'اقفل',
      transitionDuration: const Duration(milliseconds: 460),
      reverseTransitionDuration: const Duration(milliseconds: 260),
      pageBuilder: (_, a, _) => _Quick(center: center, anim: a),
    ));
    if (route == null || !mounted) return;
    if (route == '!share' || route == '!chat') {
      await _shareLink(route == '!chat');
      return;
    }
    if (route.startsWith('/inbox') || route == '/stores' || route == '/more' || route == '/home' || route == '/m/home' || route == '/m/chats' || route == '/m/shop' || route == '/m/more') {
      context.go(route);
    } else {
      context.push(route);
    }
  }

  /// the store's link («متجري» when it's open, else the chat's), to share; [open] = open the chat to try it
  Future<void> _shareLink(bool open) async {
    var link = '${Config.base}/?store=${Me.I.slug}';
    if (!open && Me.I.hasShop) {
      try {
        final st = asJson(await Api.I.get('shop.ashx', q: {'a': 'state'}));
        if (st.s('url').isNotEmpty) link = st.s('url');
      } catch (_) {}
    }
    if (!mounted) return;
    if (open) {
      await openUrl(context, link);
    } else {
      await shareText(context, link);
    }
  }

  @override
  Widget build(BuildContext context) {
    final i = widget.shell.currentIndex;
    ShellNav.I
      ..shell = widget.shell
      ..at(i);
    return PopScope(
      canPop: i == 0,
      onPopInvokedWithResult: (did, _) {
        if (!did) ShellNav.I.back();
      },
      child: Scaffold(
        body: widget.shell,
        bottomNavigationBar: _Bar(index: i, onTab: _tab, onLogo: _quick, logoKey: logoKey),
      ),
    );
  }
}

// ---------------------------------------------------------------- the bar

const _barH = 66.0, _lift = 22.0, _btn = 62.0;

class _Bar extends StatelessWidget {
  final int index;
  final ValueChanged<int> onTab;
  final VoidCallback onLogo;
  final GlobalKey logoKey;
  const _Bar({required this.index, required this.onTab, required this.onLogo, required this.logoKey});

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final safe = MediaQuery.paddingOf(context).bottom;
    final dark = Theme.of(context).brightness == Brightness.dark;
    return ListenableBuilder(
      listenable: Listenable.merge([Badges.I, Me.I]),
      builder: (context, _) {
        final b = Badges.I;
        Widget tab(int i, IconData off, IconData on, String label, int n) =>
            Expanded(child: _Tab(off: off, on: on, label: label, count: n, selected: index == i, onTap: () => onTab(i)));
        final me = Me.I;
        final tabs = Session.I.isMerchant
            ? [
                tab(0, Icons.space_dashboard_outlined, Icons.space_dashboard_rounded, 'الرئيسية', 0),
                me.can('inbox') ? tab(1, Icons.forum_outlined, Icons.forum_rounded, 'المحادثات', b.chats) : tab(1, Icons.people_alt_outlined, Icons.people_alt_rounded, 'زبايني', 0),
                const SizedBox(width: _btn + 22),
                me.hasShop ? tab(2, Icons.storefront_outlined, Icons.storefront_rounded, 'متجري', b.shop) : tab(2, Icons.menu_book_outlined, Icons.menu_book_rounded, 'علّم مساعدك', 0),
                tab(3, Icons.grid_view_outlined, Icons.grid_view_rounded, 'المزيد', b.mMore),
              ]
            : [
                tab(0, Icons.space_dashboard_outlined, Icons.space_dashboard_rounded, 'الرئيسية', 0),
                tab(1, Icons.inbox_outlined, Icons.inbox_rounded, 'الطلبات', b.inbox),
                const SizedBox(width: _btn + 22),
                tab(2, Icons.storefront_outlined, Icons.storefront_rounded, 'المتاجر', 0),
                tab(3, Icons.grid_view_outlined, Icons.grid_view_rounded, 'المزيد', b.more),
              ];
        return SizedBox(
          height: _lift + _barH + safe,
          child: Stack(clipBehavior: Clip.none, children: [
            Positioned.fill(top: _lift, child: CustomPaint(painter: _BarPainter(card: s.card, line: s.line, shade: dark ? Colors.black : s.side))),
            Positioned(
              left: 0,
              right: 0,
              top: _lift,
              height: _barH,
              child: Row(children: tabs),
            ),
            Positioned(top: 0, left: 0, right: 0, child: Center(child: _LogoButton(key: logoKey, onTap: onLogo))),
            // «2027» by the «S» (ui/new_year.dart)
            if (NewYear.I.on) const Positioned(top: -8, left: 0, right: 0, child: Center(child: Padding(padding: EdgeInsets.only(left: 58), child: NewYearBadge()))),
          ]),
        );
      },
    );
  }
}

/// the bar's shape: rounded top corners and a soft notch the «S» sits in
class _BarPainter extends CustomPainter {
  final Color card, line, shade;
  _BarPainter({required this.card, required this.line, required this.shade});

  static const r = _btn / 2 + 6, cy = _btn / 2 - _lift, corner = 24.0, soft = 13.0;

  Path _shape(Size z) {
    final cx = z.width / 2;
    final dx = math.sqrt(r * r - cy * cy);   // where the notch's circle meets the top edge
    const a = 12 * math.pi / 180;            // the shoulders end a little way down the circle
    final px = r * math.cos(a), py = cy + r * math.sin(a);
    return Path()
      ..moveTo(0, corner)
      ..quadraticBezierTo(0, 0, corner, 0)
      ..lineTo(cx - dx - soft, 0)
      ..quadraticBezierTo(cx - dx, 0, cx - px, py)
      ..arcToPoint(Offset(cx + px, py), radius: const Radius.circular(r), clockwise: false)
      ..quadraticBezierTo(cx + dx, 0, cx + dx + soft, 0)
      ..lineTo(z.width - corner, 0)
      ..quadraticBezierTo(z.width, 0, z.width, corner)
      ..lineTo(z.width, z.height)
      ..lineTo(0, z.height)
      ..close();
  }

  @override
  void paint(Canvas canvas, Size size) {
    final p = _shape(size);
    canvas.drawPath(p.shift(const Offset(0, -2)), Paint()
      ..color = shade.withValues(alpha: .10)
      ..maskFilter = const MaskFilter.blur(BlurStyle.normal, 12));
    canvas.drawPath(p, Paint()..color = card);
    canvas.drawPath(p, Paint()
      ..color = line
      ..style = PaintingStyle.stroke
      ..strokeWidth = 1);
  }

  @override
  bool shouldRepaint(_BarPainter o) => o.card != card || o.line != line || o.shade != shade;
}

class _Tab extends StatelessWidget {
  final IconData off, on;
  final String label;
  final int count;
  final bool selected;
  final VoidCallback onTap;
  const _Tab({required this.off, required this.on, required this.label, required this.count, required this.selected, required this.onTap});

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final c = selected ? s.brand : s.muted;
    const d = Duration(milliseconds: 280);
    return Semantics(
      button: true,
      selected: selected,
      label: count > 0 ? '$label، ${fmt(count)} مستني' : label,
      excludeSemantics: true,
      child: InkResponse(
        onTap: onTap,
        radius: 34,
        child: Column(mainAxisAlignment: MainAxisAlignment.center, children: [
          AnimatedContainer(
            duration: d,
            curve: Curves.easeOutCubic,
            padding: EdgeInsets.symmetric(horizontal: selected ? 16 : 8, vertical: 4),
            decoration: BoxDecoration(color: selected ? s.brand.withValues(alpha: .14) : s.brand.withValues(alpha: 0), borderRadius: BorderRadius.circular(999)),
            child: AnimatedScale(
              scale: selected ? 1.1 : 1,
              duration: d,
              curve: Curves.easeOutBack,
              child: Badge(
                isLabelVisible: count > 0,
                label: Text(fmt(count)),
                backgroundColor: s.err,
                child: AnimatedSwitcher(
                  duration: const Duration(milliseconds: 220),
                  transitionBuilder: (w, a) => ScaleTransition(scale: a, child: FadeTransition(opacity: a, child: w)),
                  child: Icon(selected ? on : off, key: ValueKey(selected), color: c, size: 23),
                ),
              ),
            ),
          ),
          const SizedBox(height: 3),
          AnimatedDefaultTextStyle(
            duration: d,
            style: TextStyle(fontFamily: 'Plex', fontSize: 12, height: 1.3, fontWeight: selected ? FontWeight.w700 : FontWeight.w500, color: c),
            child: Text(label, maxLines: 1),
          ),
        ]),
      ),
    );
  }
}

/// the «S» in the middle: a ring that turns while the live connection is on, and its dot
class _LogoButton extends StatefulWidget {
  final VoidCallback onTap;
  const _LogoButton({super.key, required this.onTap});
  @override
  State<_LogoButton> createState() => _LogoButtonState();
}

class _LogoButtonState extends State<_LogoButton> with TickerProviderStateMixin {
  late final spin = AnimationController(vsync: this, duration: const Duration(seconds: 5));
  late final press = AnimationController(vsync: this, duration: const Duration(milliseconds: 120), lowerBound: .9, upperBound: 1, value: 1);

  bool still = false;   // the phone asks for less motion

  @override
  void initState() {
    super.initState();
    Live.I.state.addListener(_sync);
  }

  void _sync() {
    if (!mounted) return;
    final on = Live.I.state.value == LiveState.live && !still;
    if (on && !spin.isAnimating) spin.repeat();
    if (!on && spin.isAnimating) spin.stop();
    setState(() {});
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    still = MediaQuery.disableAnimationsOf(context);
    WidgetsBinding.instance.addPostFrameCallback((_) => _sync());
  }

  @override
  void dispose() {
    Live.I.state.removeListener(_sync);
    spin.dispose();
    press.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final st = Live.I.state.value;
    final live = st == LiveState.live;
    final dot = live ? s.ok : st == LiveState.off ? s.muted : s.warn;
    final say = live ? 'متصل مباشر' : st == LiveState.off ? 'الاتصال المباشر مقفول' : 'بيحاول يتصل';
    return Semantics(
      button: true,
      label: 'إجراءات سريعة، $say',
      excludeSemantics: true,
      child: GestureDetector(
        onTapDown: (_) => press.reverse(),
        onTapCancel: () => press.forward(),
        onTapUp: (_) => press.forward(),
        onTap: widget.onTap,
        child: ScaleTransition(
          scale: press,
          child: SizedBox.square(
            dimension: _btn,
            child: Stack(alignment: Alignment.center, children: [
              RotationTransition(
                turns: spin,
                child: Container(
                  decoration: BoxDecoration(
                    shape: BoxShape.circle,
                    gradient: SweepGradient(
                      colors: live ? [s.brand, s.brand2, s.brand2.withValues(alpha: .15), s.brand] : [s.line, s.muted.withValues(alpha: .5), s.line],
                      stops: live ? const [0, .4, .72, 1] : const [0, .5, 1],
                    ),
                  ),
                ),
              ),
              Container(
                width: _btn - 7,
                height: _btn - 7,
                decoration: BoxDecoration(
                  shape: BoxShape.circle,
                  color: s.card,
                  boxShadow: [BoxShadow(color: s.brand.withValues(alpha: live ? .30 : .12), blurRadius: 18, offset: const Offset(0, 6))],
                ),
              ),
              const SbLogo(size: 34),
              PositionedDirectional(
                bottom: 3,
                start: 5,
                child: AnimatedContainer(
                  duration: const Duration(milliseconds: 300),
                  width: 12,
                  height: 12,
                  decoration: BoxDecoration(color: dot, shape: BoxShape.circle, border: Border.all(color: s.card, width: 2)),
                ),
              ),
            ]),
          ),
        ),
      ),
    );
  }
}

// ---------------------------------------------------------------- the quick actions

class _Act {
  final String icon, label, route;
  final int count;
  const _Act(this.icon, this.label, this.route, [this.count = 0]);
}

class _Quick extends StatelessWidget {
  final Offset center;
  final Animation<double> anim;
  const _Quick({required this.center, required this.anim});

  /// a store owner's four: only what the plan has (MERCHANT-PHASES.md §1)
  static List<_Act> _merchantActs() {
    final me = Me.I, b = Badges.I;
    final out = <_Act>[
      if (me.hasShop) ...const [_Act('🛍️', 'منتج جديد', '/m/products/0'), _Act('📞', 'أوردر بالتليفون', '/m/orders/new')]
      else ...const [_Act('📚', 'ضيف داتا', '/m/data'), _Act('💬', 'جرّب الشات', '!chat')],
      if (me.can('broadcast')) const _Act('📣', 'ابعت عرض', '/m/offers/new')
      else if (me.can('inbox')) _Act('💬', 'المحادثات', '/m/chats', b.chats)
      else const _Act('🎧', 'الدعم', '/m/support'),
      _Act('🔗', me.hasShop ? 'شارك لينك متجرك' : 'شارك لينك الشات', '!share'),
    ];
    return out.take(4).toList();
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final b = Badges.I;
    final m = Session.I.isMerchant;
    // four, so each has room for its name on any phone; the WhatsApp server shows above them when it needs a look
    final acts = m
        ? _merchantActs()
        : [
            _Act('💎', 'طلبات الاشتراك', '/inbox?tab=requests', b.n('requests')),
            _Act('🎧', 'الدعم الفني', '/inbox?tab=tickets', b.n('tickets')),
            const _Act('💰', 'المكسب والتكلفة', '/money'),
            const _Act('🏪', 'متجر جديد', '/stores/new'),
          ];
    // a store owner's WhatsApp that the phone unlinked: first, until it's linked again
    final relink = m && Me.I.value.m('waService').b('on') && Me.I.value.m('waService').b('relink');
    final z = MediaQuery.sizeOf(context);
    // the outer ones (25° up) keep their 80 px names 8 px from the screen's edges
    final radius = math.min(140.0, (z.width / 2 - 48) / math.cos(25 * math.pi / 180));
    final total = b.n('total'), wa = m ? 0 : b.n('wa');
    final live = Live.I.state.value == LiveState.live;
    return Material(
      type: MaterialType.transparency,
      child: Stack(children: [
        Positioned.fill(
          child: GestureDetector(
            onTap: () => Navigator.pop(context),
            // a dark veil, no blur: a full-screen blur every frame is heavy for older phones' graphics
            child: AnimatedBuilder(
              animation: anim,
              builder: (_, _) => ColoredBox(color: s.side.withValues(alpha: .9 * anim.value)),
            ),
          ),
        ),
        // what's waiting, above the fan
        Positioned(
          left: 24,
          right: 24,
          bottom: z.height - (center.dy - radius - 44),
          child: FadeTransition(
            opacity: CurvedAnimation(parent: anim, curve: const Interval(.3, 1)),
            child: SlideTransition(
              position: Tween(begin: const Offset(0, .3), end: Offset.zero).animate(CurvedAnimation(parent: anim, curve: const Interval(.3, 1, curve: Curves.easeOutCubic))),
              child: Column(children: [
                const Text('عايز تعمل إيه؟', textAlign: TextAlign.center, style: TextStyle(color: Colors.white, fontSize: 21, fontWeight: FontWeight.w700)),
                const SizedBox(height: 6),
                Text(
                  '${live ? '🟢 متصل مباشر' : '⚪ مش متصل دلوقتي'} · ${total > 0 ? 'عندك ${fmt(total)} حاجة مستنياك' : 'مفيش حاجة مستنياك 👌'}',
                  textAlign: TextAlign.center,
                  style: TextStyle(color: Colors.white.withValues(alpha: .8), fontSize: 13.5),
                ),
                if (wa > 0) ...[
                  const SizedBox(height: 12),
                  GestureDetector(
                    onTap: () => Navigator.pop(context, '/wa'),
                    child: Container(
                      padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 8),
                      decoration: BoxDecoration(color: s.err, borderRadius: BorderRadius.circular(999), boxShadow: [BoxShadow(color: s.err.withValues(alpha: .4), blurRadius: 12)]),
                      child: Text(b.value['waDown'] != null ? '📵 سيرفر الواتساب مش بيرد · افتحه' : '📵 ${fmt(b.n('waLost'))} رقم واتساب اتفصل · افتحه',
                          style: const TextStyle(color: Colors.white, fontSize: 13.5, fontWeight: FontWeight.w600)),
                    ),
                  ),
                ],
                if (relink) ...[
                  const SizedBox(height: 12),
                  GestureDetector(
                    onTap: () => Navigator.pop(context, '/m/wa'),
                    child: Container(
                      padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 8),
                      decoration: BoxDecoration(color: s.err, borderRadius: BorderRadius.circular(999), boxShadow: [BoxShadow(color: s.err.withValues(alpha: .4), blurRadius: 12)]),
                      child: const Text('📵 واتساب المتجر اتفصل · اربطه تاني', style: TextStyle(color: Colors.white, fontSize: 13.5, fontWeight: FontWeight.w600)),
                    ),
                  ),
                ],
              ]),
            ),
          ),
        ),
        for (var i = 0; i < acts.length; i++) _bubble(context, acts[i], i, acts.length, radius),
        // the «S» turns into ✕ where it was
        Positioned(
          left: center.dx - _btn / 2,
          top: center.dy - _btn / 2,
          child: GestureDetector(
            onTap: () => Navigator.pop(context),
            child: AnimatedBuilder(
              animation: anim,
              builder: (_, _) {
                final t = Curves.easeOutBack.transform(anim.value.clamp(0, 1));
                return Transform.rotate(
                  angle: t * math.pi * .5,
                  child: Container(
                    width: _btn,
                    height: _btn,
                    decoration: BoxDecoration(shape: BoxShape.circle, gradient: s.grad, boxShadow: [BoxShadow(color: s.brand.withValues(alpha: .45), blurRadius: 22, offset: const Offset(0, 6))]),
                    child: Stack(alignment: Alignment.center, children: [
                      Opacity(opacity: (1 - anim.value * 2).clamp(0, 1), child: const SbLogo(size: 34, top: Colors.white, bottom: Color(0xFF3A2A20))),
                      Opacity(opacity: (anim.value * 2 - 1).clamp(0, 1), child: Transform.rotate(angle: -math.pi * .5, child: const Icon(Icons.close_rounded, color: Colors.white, size: 30))),
                    ]),
                  ),
                );
              },
            ),
          ),
        ),
      ]),
    );
  }

  Widget _bubble(BuildContext context, _Act a, int i, int n, double radius) {
    final s = Sb.of(context);
    // a half circle above the «S», the first on the right (the screen reads right to left)
    final ang = (25 + 130 * i / (n - 1)) * math.pi / 180;
    final to = Offset(radius * math.cos(ang), -radius * math.sin(ang) - 8);
    final t = CurvedAnimation(parent: anim, curve: Interval(.05 * i, .55 + .07 * i, curve: Curves.easeOutBack), reverseCurve: Interval(0, .8, curve: Curves.easeInCubic));
    const bw = 84.0, bh = 100.0;
    return AnimatedBuilder(
      animation: t,
      builder: (_, child) {
        final p = center + to * t.value;
        return Positioned(
          left: p.dx - bw / 2,
          top: p.dy - 28,
          width: bw,
          height: bh,
          child: Opacity(opacity: t.value.clamp(0, 1), child: Transform.scale(scale: .4 + .6 * t.value, alignment: Alignment.topCenter, child: child)),
        );
      },
      child: GestureDetector(
        onTap: () {
          HapticFeedback.selectionClick();
          Navigator.pop(context, a.route);
        },
        child: Semantics(
          button: true,
          label: a.count > 0 ? '${a.label}، ${fmt(a.count)}' : a.label,
          excludeSemantics: true,
          child: Column(children: [
            Stack(clipBehavior: Clip.none, children: [
              Container(
                width: 56,
                height: 56,
                alignment: Alignment.center,
                decoration: BoxDecoration(
                  shape: BoxShape.circle,
                  color: s.card,
                  border: Border.all(color: Colors.white.withValues(alpha: .7), width: 1.5),
                  boxShadow: [BoxShadow(color: Colors.black.withValues(alpha: .25), blurRadius: 14, offset: const Offset(0, 6))],
                ),
                child: Text(a.icon, style: const TextStyle(fontSize: 25)),
              ),
              if (a.count > 0) PositionedDirectional(top: -4, end: -6, child: CountDot(a.count)),
            ]),
            const SizedBox(height: 6),
            Text(a.label,
                maxLines: 2,
                textAlign: TextAlign.center,
                style: const TextStyle(color: Colors.white, fontSize: 12.5, height: 1.25, fontWeight: FontWeight.w600, shadows: [Shadow(color: Colors.black54, blurRadius: 6)])),
          ]),
        ),
      ),
    );
  }
}

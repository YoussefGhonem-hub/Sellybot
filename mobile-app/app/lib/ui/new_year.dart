// «2027»: the New Year celebration, until NewYear.until (then it all goes by itself, nothing to remove).
// - NewYearLayer (main.dart's builder) sits over every screen and plays a show when asked: balloons going up, rockets that
//   burst into fireworks, confetti. It never takes a tap (IgnorePointer).
// - A big show the first time a day the login or a home opens, a small one the first time a day each main tab opens.
// - NewYearBanner: the night-sky card with «2027» in gold on the login and both homes; a tap plays the show again,
//   ✕ hides the card for the season.
// - NewYearSky(kind: ambient): balloons and a rocket now and then behind the login form, for as long as it's open.
// - NewYearBadge: the small gold «2027» by the «S» of the bottom bar.
// A phone that asks for less motion gets the card and the badge, still, and no show.
import 'dart:async';
import 'dart:math' as math;

import 'package:flutter/scheduler.dart' show Ticker;
import 'package:material_ui/material_ui.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../core/fmt.dart';

enum SkyKind { full, small, ambient }

class NewYear {
  NewYear._();
  static final I = NewYear._();

  /// the last day is 10 January 2027
  static final until = DateTime(2027, 1, 11);
  static final day = DateTime(2027, 1, 1);
  static DateTime Function() now = DateTime.now;   // tests set the day

  bool get on => now().isBefore(until);
  bool get arrived => !now().isBefore(day);

  /// days left to 1 January (0 once it's here)
  int get daysLeft {
    final n = now();
    final d = DateTime(n.year, n.month, n.day);
    return arrived ? 0 : day.difference(d).inDays;
  }

  /// the show being played (null = none); a new value starts a new show
  final show = ValueNotifier<(SkyKind, int)?>(null);
  final hidden = ValueNotifier<bool>(false);
  int _n = 0;
  bool _loaded = false;

  Future<void> load() async {
    if (_loaded) return;
    _loaded = true;
    try {
      hidden.value = (await SharedPreferences.getInstance()).getBool('ny2027.hide') ?? false;
    } catch (_) {}
  }

  void play([SkyKind k = SkyKind.full]) {
    if (!on) return;
    show.value = (k, ++_n);
  }

  void done(int id) {
    if (show.value?.$2 == id) show.value = null;
  }

  Future<void> hide() async {
    hidden.value = true;
    try {
      await (await SharedPreferences.getInstance()).setBool('ny2027.hide', true);
    } catch (_) {}
  }

  final Set<String> _now = {};

  /// a main page opened: its show once a day (big for the login and the homes, small for the other tabs)
  Future<void> opened(String path) async {
    if (!on || _now.contains(path)) return;
    _now.add(path);
    final big = path == '/login' || path.endsWith('/home') || path == '/home';
    final n = now();
    final today = '${n.year}-${n.month}-${n.day}';
    try {
      final p = await SharedPreferences.getInstance();
      final key = 'ny2027.$path';
      if (p.getString(key) == today) return;
      await p.setString(key, today);
    } catch (_) {}
    play(big ? SkyKind.full : SkyKind.small);
  }

  static const mainPaths = {'/login', '/home', '/inbox', '/stores', '/more', '/m/home', '/m/chats', '/m/shop', '/m/more', '/s/home'};

  String get title => arrived ? 'سنة سعيدة 2027' : '2027 على الأبواب';
  String get sub => arrived
      ? 'كل سنة وانت طيب، وسنة مبيعات أحلى مع Sellybot'
      : '${daysLeft == 1 ? 'باقي يوم واحد' : daysLeft == 2 ? 'باقي يومين' : 'باقي ${arDigits('$daysLeft')} ${daysLeft <= 10 ? 'أيام' : 'يوم'}'} · كل سنة وانت طيب، وسنة مبيعات أحلى مع Sellybot';
}

const _colors = [
  Color(0xFFE8774A), Color(0xFFF5C04A), Color(0xFFE84A5F), Color(0xFF8E6CEF),
  Color(0xFF2EC4B6), Color(0xFF3B7DD8), Color(0xFFF27BBD), Color(0xFF4CC27E),
];
const _gold = [Color(0xFFFFF1B8), Color(0xFFF5C04A), Color(0xFFE8A13A)];

// ---------------------------------------------------------------- the layer over every screen

class NewYearLayer extends StatelessWidget {
  final Widget child;
  const NewYearLayer({super.key, required this.child});

  @override
  Widget build(BuildContext context) {
    if (!NewYear.I.on) return child;
    return Stack(children: [
      child,
      Positioned.fill(
        child: IgnorePointer(
          child: ValueListenableBuilder(
            valueListenable: NewYear.I.show,
            builder: (context, s, _) {
              if (s == null || MediaQuery.disableAnimationsOf(context)) return const SizedBox.shrink();
              return NewYearSky(key: ValueKey(s.$2), kind: s.$1, onDone: () => NewYear.I.done(s.$2));
            },
          ),
        ),
      ),
    ]);
  }
}

// ---------------------------------------------------------------- the sky: balloons, rockets, confetti

class _Balloon {
  final double x, at, speed, sway, phase, r;
  final Color c;
  const _Balloon(this.x, this.at, this.speed, this.sway, this.phase, this.r, this.c);
}

class _Rocket {
  final double x, at, apex, up, power;
  final Color c, c2;
  final int sparks;
  final bool ring;
  const _Rocket(this.x, this.at, this.apex, this.up, this.power, this.c, this.c2, this.sparks, this.ring);
}

class _Bit {
  final double x, at, fall, spin, wob, phase, w, h;
  final Color c;
  const _Bit(this.x, this.at, this.fall, this.spin, this.wob, this.phase, this.w, this.h, this.c);
}

class NewYearSky extends StatefulWidget {
  final SkyKind kind;
  final VoidCallback? onDone;
  const NewYearSky({super.key, this.kind = SkyKind.full, this.onDone});
  @override
  State<NewYearSky> createState() => _NewYearSkyState();
}

class _NewYearSkyState extends State<NewYearSky> with SingleTickerProviderStateMixin {
  late final Ticker _ticker = createTicker(_tick);
  final t = ValueNotifier<double>(0);
  late final double length = switch (widget.kind) { SkyKind.full => 8.5, SkyKind.small => 4.2, SkyKind.ambient => double.infinity };
  final balloons = <_Balloon>[], rockets = <_Rocket>[], bits = <_Bit>[];

  @override
  void initState() {
    super.initState();
    final r = math.Random();
    double between(double a, double b) => a + r.nextDouble() * (b - a);
    Color pick() => _colors[r.nextInt(_colors.length)];
    switch (widget.kind) {
      case SkyKind.full:
        for (var i = 0; i < 16; i++) {
          balloons.add(_Balloon(between(.04, .96), between(0, 2.6), between(.15, .24), between(10, 26), between(0, 6.3), between(17, 26), pick()));
        }
        final times = [.3, .9, 1.5, 2.2, 2.8, 3.5, 4.1, 4.8, 5.4];
        for (final a in times) {
          rockets.add(_Rocket(between(.12, .88), a + between(-.1, .1), between(.14, .38), between(.85, 1.15), between(110, 165), pick(), pick(), 30 + r.nextInt(14), r.nextBool()));
        }
        for (var i = 0; i < 70; i++) {
          bits.add(_Bit(between(0, 1), between(0, 1.6), between(.11, .2), between(-6, 6), between(8, 22), between(0, 6.3), between(5, 9), between(9, 14), pick()));
        }
      case SkyKind.small:
        for (var i = 0; i < 6; i++) {
          balloons.add(_Balloon(between(.06, .94), between(0, 1), between(.24, .32), between(8, 20), between(0, 6.3), between(15, 21), pick()));
        }
        for (final a in [.15, .75, 1.4]) {
          rockets.add(_Rocket(between(.15, .85), a, between(.16, .34), between(.8, 1), between(95, 140), pick(), pick(), 26 + r.nextInt(10), r.nextBool()));
        }
        for (var i = 0; i < 34; i++) {
          bits.add(_Bit(between(0, 1), between(0, .7), between(.16, .26), between(-6, 6), between(8, 20), between(0, 6.3), between(5, 8), between(8, 12), pick()));
        }
      case SkyKind.ambient:
        // balloons that come back from the bottom (their own period), a rocket every ~2.8 s
        for (var i = 0; i < 9; i++) {
          balloons.add(_Balloon(between(.04, .96), between(0, 9), between(.07, .11), between(10, 22), between(0, 6.3), between(13, 20), pick()));
        }
    }
    _ticker.start();
  }

  void _tick(Duration d) {
    final s = d.inMicroseconds / 1e6;
    t.value = s;
    if (s >= length) {
      _ticker.stop();
      widget.onDone?.call();
    }
  }

  @override
  void dispose() {
    _ticker.dispose();
    t.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return RepaintBoundary(
      child: CustomPaint(
        size: Size.infinite,
        painter: _SkyPainter(t: t, kind: widget.kind, length: length, balloons: balloons, rockets: rockets, bits: bits),
      ),
    );
  }
}

class _SkyPainter extends CustomPainter {
  final ValueNotifier<double> t;
  final SkyKind kind;
  final double length;
  final List<_Balloon> balloons;
  final List<_Rocket> rockets;
  final List<_Bit> bits;
  _SkyPainter({required this.t, required this.kind, required this.length, required this.balloons, required this.rockets, required this.bits}) : super(repaint: t);

  static const _g = 70.0;   // the sparks' gravity, px/s²

  @override
  void paint(Canvas canvas, Size size) {
    final now = t.value;
    // the whole show fades in its last 0.9 s
    final fade = length.isInfinite ? 1.0 : ((length - now) / .9).clamp(0.0, 1.0);
    if (fade <= 0) return;
    final ambient = kind == SkyKind.ambient;

    for (final b in balloons) {
      double life;
      if (ambient) {
        final period = (1.35 + b.r * 2.2 / size.height) / b.speed;
        life = (now + b.at) % period;
      } else {
        life = now - b.at;
      }
      if (life < 0) continue;
      final y = size.height + b.r * 3.2 - life * b.speed * size.height;
      if (y < -b.r * 4) continue;
      final x = b.x * size.width + math.sin(life * 1.7 + b.phase) * b.sway;
      _balloon(canvas, Offset(x, y), b.r, b.c, (ambient ? .55 : .95) * fade, math.sin(life * 1.7 + b.phase) * .12);
    }

    final rs = ambient ? _ambientRockets(now, size) : rockets;
    for (final r in rs) {
      final life = now - r.at;
      if (life < 0) continue;
      final from = Offset(r.x * size.width, size.height + 10);
      final top = Offset(r.x * size.width + (r.x - .5) * 40, r.apex * size.height);
      if (life < r.up) {
        final k = Curves.easeOutCubic.transform(life / r.up);
        final p = Offset.lerp(from, top, k)!;
        final back = Offset.lerp(from, top, (k - .14).clamp(0, 1))!;
        canvas.drawLine(back, p, Paint()
          ..shader = LinearGradient(colors: [r.c.withValues(alpha: 0), _gold[0].withValues(alpha: fade)]).createShader(Rect.fromPoints(back, p))
          ..strokeWidth = 3
          ..strokeCap = StrokeCap.round);
        canvas.drawCircle(p, 3.2, Paint()..color = _gold[0].withValues(alpha: fade));
        canvas.drawCircle(p, 7, Paint()..color = _gold[1].withValues(alpha: .35 * fade)..maskFilter = const MaskFilter.blur(BlurStyle.normal, 4));
        continue;
      }
      final e = life - r.up;
      const burst = 1.7;
      if (e > burst) continue;
      final a = (1 - e / burst).clamp(0.0, 1.0) * fade;
      if (e < .18) {
        canvas.drawCircle(top, 26 * (1 - e / .18) + 6, Paint()..color = Colors.white.withValues(alpha: .55 * (1 - e / .18) * fade)..maskFilter = const MaskFilter.blur(BlurStyle.normal, 10));
      }
      for (var i = 0; i < r.sparks; i++) {
        final ang = i / r.sparks * math.pi * 2 + r.x * 7;
        final speed = r.power * (r.ring ? 1 : .55 + .45 * ((i * 37) % 11) / 10);
        Offset at(double s) {
          final k = (1 - math.exp(-2.4 * s)) / 2.4;
          return top + Offset(math.cos(ang) * speed * k, math.sin(ang) * speed * k + _g * s * s / 2);
        }
        final p = at(e), q = at(math.max(0, e - .12));
        final c = i.isEven ? r.c : r.c2;
        canvas.drawLine(q, p, Paint()
          ..color = c.withValues(alpha: a * .75)
          ..strokeWidth = 2
          ..strokeCap = StrokeCap.round);
        // a twinkle at the end of each spark
        final tw = .6 + .4 * math.sin(e * 30 + i);
        canvas.drawCircle(p, 1.9, Paint()..color = Color.lerp(c, Colors.white, .5)!.withValues(alpha: a * tw));
      }
    }

    for (final b in bits) {
      final life = now - b.at;
      if (life < 0) continue;
      final y = -20 + life * b.fall * size.height;
      if (y > size.height + 20) continue;
      final x = b.x * size.width + math.sin(life * 2.4 + b.phase) * b.wob;
      canvas.save();
      canvas.translate(x, y);
      canvas.rotate(life * b.spin);
      // the flip: the bit looks thinner as it turns
      final flip = math.cos(life * 5 + b.phase).abs() * .8 + .2;
      final rect = Rect.fromCenter(center: Offset.zero, width: b.w, height: b.h * flip);
      canvas.drawRRect(RRect.fromRectAndRadius(rect, const Radius.circular(1.5)), Paint()..color = b.c.withValues(alpha: .92 * fade));
      canvas.restore();
    }
  }

  /// the login's rockets: one every 2.8 s, each from its own seed so it looks the same on every frame
  List<_Rocket> _ambientRockets(double now, Size size) {
    const every = 2.8;
    final k = (now / every).floor();
    final out = <_Rocket>[];
    for (var j = math.max(0, k - 1); j <= k; j++) {
      final r = math.Random(j * 7919 + 13);
      out.add(_Rocket(.12 + r.nextDouble() * .76, j * every + .6, .1 + r.nextDouble() * .2, 1.0, 85 + r.nextDouble() * 50,
          _colors[r.nextInt(_colors.length)], _colors[r.nextInt(_colors.length)], 26 + r.nextInt(10), r.nextBool()));
    }
    return out;
  }

  void _balloon(Canvas canvas, Offset c, double r, Color col, double alpha, double tilt) {
    canvas.save();
    canvas.translate(c.dx, c.dy);
    canvas.rotate(tilt);
    final w = r * .86, h = r;
    // the string, a soft wave under the knot
    final str = Path()..moveTo(0, h + 3);
    for (var i = 1; i <= 4; i++) {
      str.quadraticBezierTo((i.isOdd ? 5 : -5).toDouble(), h + 3 + (i - .5) * r * .55, 0, h + 3 + i * r * .55);
    }
    canvas.drawPath(str, Paint()
      ..style = PaintingStyle.stroke
      ..strokeWidth = 1.1
      ..color = const Color(0xFF8A7B70).withValues(alpha: alpha * .8));
    // the knot
    final knot = Path()
      ..moveTo(-3.5, h + 4)
      ..lineTo(3.5, h + 4)
      ..lineTo(0, h - 1.5)
      ..close();
    canvas.drawPath(knot, Paint()..color = Color.lerp(col, Colors.black, .2)!.withValues(alpha: alpha));
    // the balloon, lit from the top corner
    final body = Rect.fromCenter(center: Offset.zero, width: w * 2, height: h * 2);
    canvas.drawOval(body, Paint()
      ..shader = RadialGradient(
        center: const Alignment(-.4, -.5),
        radius: .95,
        colors: [Color.lerp(col, Colors.white, .45)!.withValues(alpha: alpha), col.withValues(alpha: alpha), Color.lerp(col, Colors.black, .22)!.withValues(alpha: alpha)],
        stops: const [0, .55, 1],
      ).createShader(body));
    // the shine
    canvas.drawOval(Rect.fromCenter(center: Offset(-w * .38, -h * .42), width: w * .34, height: h * .5), Paint()..color = Colors.white.withValues(alpha: .38 * alpha));
    canvas.restore();
  }

  @override
  bool shouldRepaint(covariant _SkyPainter old) => old.kind != kind || old.balloons != balloons;
}

// ---------------------------------------------------------------- the card

class NewYearBanner extends StatefulWidget {
  /// the login's card has no ✕ (it's only a few weeks and a sign-in screen)
  final bool closable;
  final EdgeInsetsGeometry margin;
  const NewYearBanner({super.key, this.closable = true, this.margin = EdgeInsets.zero});
  @override
  State<NewYearBanner> createState() => _NewYearBannerState();
}

class _NewYearBannerState extends State<NewYearBanner> with SingleTickerProviderStateMixin {
  late final loop = AnimationController(vsync: this, duration: const Duration(seconds: 4));
  bool started = false;

  @override
  void initState() {
    super.initState();
    NewYear.I.load();
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (started) return;
    started = true;
    if (MediaQuery.disableAnimationsOf(context)) {
      loop.value = .3;
    } else {
      loop.repeat();
    }
  }

  @override
  void dispose() {
    loop.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    if (!NewYear.I.on) return const SizedBox.shrink();
    return ValueListenableBuilder(
      valueListenable: NewYear.I.hidden,
      builder: (context, hidden, _) {
        if (hidden && widget.closable) return const SizedBox.shrink();
        return Padding(
          padding: widget.margin,
          child: Semantics(
            button: true,
            label: '${NewYear.I.title}. ${NewYear.I.sub}. اضغط تشوف الاحتفال',
            child: Material(
              color: Colors.transparent,
              borderRadius: BorderRadius.circular(22),
              clipBehavior: Clip.antiAlias,
              child: InkWell(
                onTap: () => NewYear.I.play(),
                child: Ink(
                  decoration: const BoxDecoration(
                    gradient: LinearGradient(
                      begin: AlignmentDirectional.topStart,
                      end: AlignmentDirectional.bottomEnd,
                      colors: [Color(0xFF140C2E), Color(0xFF34195A), Color(0xFF6B2350)],
                    ),
                  ),
                  child: Stack(children: [
                    Positioned.fill(child: RepaintBoundary(child: CustomPaint(painter: _CardSky(loop)))),
                    Padding(
                      padding: const EdgeInsetsDirectional.fromSTEB(16, 14, 10, 14),
                      child: Row(children: [
                        Expanded(
                          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                            Row(children: [
                              const Icon(Icons.celebration_rounded, color: Color(0xFFF5C04A), size: 20),
                              const SizedBox(width: 6),
                              Flexible(child: Text(NewYear.I.title, style: const TextStyle(color: Colors.white, fontWeight: FontWeight.w700, fontSize: 16.5))),
                            ]),
                            const SizedBox(height: 3),
                            Text(NewYear.I.sub, style: TextStyle(color: Colors.white.withValues(alpha: .82), fontSize: 13, height: 1.5)),
                            const SizedBox(height: 6),
                            Row(children: [
                              Icon(Icons.rocket_launch_rounded, size: 14, color: Colors.white.withValues(alpha: .7)),
                              const SizedBox(width: 4),
                              Flexible(child: Text('اضغط تشوف الصواريخ', style: TextStyle(color: Colors.white.withValues(alpha: .7), fontSize: 12))),
                            ]),
                          ]),
                        ),
                        const SizedBox(width: 8),
                        _Year(loop: loop),
                        if (widget.closable)
                          IconButton(
                            tooltip: 'اخفي الكارت',
                            visualDensity: VisualDensity.compact,
                            icon: Icon(Icons.close_rounded, color: Colors.white.withValues(alpha: .6), size: 20),
                            onPressed: () => NewYear.I.hide(),
                          ),
                      ]),
                    ),
                  ]),
                ),
              ),
            ),
          ),
        );
      },
    );
  }
}

/// «2027» in gold, with a light that runs over it
class _Year extends StatelessWidget {
  final Animation<double> loop;
  const _Year({required this.loop});
  @override
  Widget build(BuildContext context) {
    return AnimatedBuilder(
      animation: loop,
      builder: (_, _) {
        final k = loop.value;
        return Transform.translate(
          offset: Offset(0, math.sin(k * math.pi * 2) * 2.5),
          child: ShaderMask(
            shaderCallback: (r) => LinearGradient(
              begin: Alignment.topLeft,
              end: Alignment.bottomRight,
              colors: [_gold[2], _gold[1], Colors.white, _gold[1], _gold[2]],
              stops: [0, (k - .15).clamp(0, 1), k, (k + .15).clamp(0, 1), 1],
            ).createShader(r),
            child: const Text('2027', textDirection: TextDirection.ltr, style: TextStyle(color: Colors.white, fontSize: 38, fontWeight: FontWeight.w700, height: 1.1, letterSpacing: 1)),
          ),
        );
      },
    );
  }
}

/// the card's sky: twinkling stars and a small firework that opens and closes
class _CardSky extends CustomPainter {
  final Animation<double> loop;
  _CardSky(this.loop) : super(repaint: loop);

  @override
  void paint(Canvas canvas, Size size) {
    final k = loop.value;
    final r = math.Random(2027);
    for (var i = 0; i < 26; i++) {
      final p = Offset(r.nextDouble() * size.width, r.nextDouble() * size.height);
      final tw = .25 + .75 * (.5 + .5 * math.sin((k + r.nextDouble()) * math.pi * 2));
      canvas.drawCircle(p, .7 + r.nextDouble() * 1.1, Paint()..color = Colors.white.withValues(alpha: tw * .85));
    }
    // the firework, in the card's far corner
    final c = Offset(size.width * .07 + 18, size.height * .25);
    final open = Curves.easeOut.transform((k * 1.6).clamp(0, 1));
    final a = (1 - ((k * 1.6) - .6).clamp(0, 1) / .4).clamp(0.0, 1.0);
    for (var i = 0; i < 14; i++) {
      final ang = i / 14 * math.pi * 2;
      final d = Offset(math.cos(ang), math.sin(ang));
      canvas.drawLine(c + d * (6 + 10 * open), c + d * (8 + 18 * open), Paint()
        ..color = (i.isEven ? _gold[1] : const Color(0xFFF27BBD)).withValues(alpha: a * .8)
        ..strokeWidth = 1.6
        ..strokeCap = StrokeCap.round);
    }
  }

  @override
  bool shouldRepaint(covariant _CardSky old) => false;
}

// ---------------------------------------------------------------- the bar's badge

class NewYearBadge extends StatelessWidget {
  const NewYearBadge({super.key});
  @override
  Widget build(BuildContext context) {
    if (!NewYear.I.on) return const SizedBox.shrink();
    return IgnorePointer(
      child: Container(
        padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 1.5),
        decoration: BoxDecoration(
          gradient: LinearGradient(colors: [_gold[1], _gold[2]]),
          borderRadius: BorderRadius.circular(20),
          border: Border.all(color: Colors.white, width: 1.4),
          boxShadow: [BoxShadow(color: _gold[2].withValues(alpha: .4), blurRadius: 8)],
        ),
        child: const Text('2027', textDirection: TextDirection.ltr, style: TextStyle(color: Color(0xFF3A2208), fontSize: 10.5, fontWeight: FontWeight.w700, height: 1.25)),
      ),
    );
  }
}

/// a main page tells the layer it opened (the show waits for its first frame)
void newYearOpened(String path) {
  if (!NewYear.I.on || !NewYear.mainPaths.contains(path)) return;
  WidgetsBinding.instance.addPostFrameCallback((_) => unawaited(NewYear.I.opened(path)));
}

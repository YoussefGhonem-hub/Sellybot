// Phase 1: one login for everyone, like the web: the super admin (their user name) opens the admin part, a store owner (their
// email or the store's id) the merchant part (Session.login; 10 tries every quarter hour on the server). Under it:
// «نسيت الباسورد؟» (/forgot) and a new store owner's account (/signup).
// The look: Sellybot's «S» writes itself and floats with a halo, warm light drifts behind, the day's work goes by as chat
// bubbles (what Sellybot is), under the name what Sellybot does types itself one line after another (_Features), the form
// rises in step, a wrong password shakes it, and «ادخل» waits with typing dots.
// A phone that asks for less motion gets it all still (the lines change only on a tap).
import 'dart:math' as math;

import 'package:flutter/services.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/session.dart';
import '../../ui/kit.dart';
import '../../ui/logo.dart';
import '../../ui/new_year.dart';

class LoginScreen extends StatefulWidget {
  const LoginScreen({super.key});
  @override
  State<LoginScreen> createState() => _LoginScreenState();
}

class _LoginScreenState extends State<LoginScreen> with TickerProviderStateMixin {
  final user = TextEditingController(), pass = TextEditingController();
  final passFocus = FocusNode();
  bool show = false, busy = false;
  String? msg;

  late final intro = AnimationController(vsync: this, duration: const Duration(milliseconds: 2000));
  late final loop = AnimationController(vsync: this, duration: const Duration(seconds: 12));
  late final shake = AnimationController(vsync: this, duration: const Duration(milliseconds: 480));
  bool still = false, started = false;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    still = MediaQuery.disableAnimationsOf(context);
    if (started) return;
    started = true;
    if (still) {
      intro.value = 1;
    } else {
      intro.forward();
      loop.repeat();
    }
  }

  @override
  void dispose() {
    intro.dispose();
    loop.dispose();
    shake.dispose();
    passFocus.dispose();
    user.dispose();
    pass.dispose();
    super.dispose();
  }

  void _wrong(String text) {
    setState(() => msg = text);
    HapticFeedback.heavyImpact();
    if (!still) shake.forward(from: 0);
  }

  Future<void> go() async {
    if (user.text.trim().isEmpty || pass.text.isEmpty) {
      _wrong('اكتب الإيميل أو رقم الواتساب، والباسورد.');
      return;
    }
    FocusScope.of(context).unfocus();
    setState(() {
      busy = true;
      msg = null;
    });
    try {
      await Session.I.login(user.text, pass.text);
      if (mounted) pass.clear();
    } catch (e) {
      if (mounted) _wrong(errText(e));
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  // a part of the entrance, from a to b of the intro
  Animation<double> _part(double a, double b, [Curve c = Curves.easeOutCubic]) => CurvedAnimation(parent: intro, curve: Interval(a, b, curve: c));

  Widget _rise(double a, double b, Widget child, {double from = .25}) {
    final t = _part(a, b);
    return FadeTransition(
      opacity: t,
      child: SlideTransition(position: Tween(begin: Offset(0, from), end: Offset.zero).animate(t), child: child),
    );
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final notice = Session.I.notice;
    return Scaffold(
      body: Stack(children: [
        // warm light drifting behind everything
        Positioned.fill(child: RepaintBoundary(child: AnimatedBuilder(animation: loop, builder: (_, _) => CustomPaint(painter: _Glow(t: loop.value, s: s))))),
        // «2027»: balloons and a rocket now and then behind the form (ui/new_year.dart)
        if (NewYear.I.on && !still) const Positioned.fill(child: IgnorePointer(child: NewYearSky(kind: SkyKind.ambient))),
        SafeArea(
          child: Center(
            child: SingleChildScrollView(
              padding: const EdgeInsets.fromLTRB(22, 24, 22, 24),
              child: ConstrainedBox(
                constraints: const BoxConstraints(maxWidth: 420),
                child: AutofillGroup(
                  child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                    if (NewYear.I.on) _rise(0, .4, const NewYearBanner(closable: false, margin: EdgeInsets.only(bottom: 18)), from: -.3),
                    _Mark(intro: intro, loop: loop),
                    const SizedBox(height: 20),
                    _rise(.30, .58, _Title(intro: intro)),
                    const SizedBox(height: 6),
                    _rise(.38, .62, _Features(still: still)),
                    const SizedBox(height: 26),
                    AnimatedBuilder(
                      animation: shake,
                      builder: (_, child) => Transform.translate(offset: Offset(math.sin(shake.value * math.pi * 6) * 12 * (1 - shake.value), 0), child: child),
                      child: _rise(.45, .78, _card(context, s, notice), from: .12),
                    ),
                    const SizedBox(height: 22),
                    _rise(.75, 1, Text('🔒 الدخول بيفضل شغال على الموبايل ده ٣٠ يوم من آخر استخدام.', textAlign: TextAlign.center, style: TextStyle(color: s.muted, fontSize: 13))),
                  ]),
                ),
              ),
            ),
          ),
        ),
      ]),
    );
  }

  Widget _card(BuildContext context, Sb s, String? notice) {
    return Container(
      padding: const EdgeInsets.fromLTRB(16, 18, 16, 16),
      decoration: BoxDecoration(
        color: s.card.withValues(alpha: .92),
        borderRadius: BorderRadius.circular(22),
        border: Border.all(color: msg != null ? s.err.withValues(alpha: .45) : s.line),
        boxShadow: [BoxShadow(color: s.side.withValues(alpha: .08), blurRadius: 30, offset: const Offset(0, 14))],
      ),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        if (notice != null) ...[Note(notice, color: s.warn, icon: '⏳'), const SizedBox(height: 14)],
        _rise(.55, .82, TextField(
          controller: user,
          autofillHints: const [AutofillHints.username, AutofillHints.email],
          keyboardType: TextInputType.emailAddress,
          textDirection: TextDirection.ltr,
          textInputAction: TextInputAction.next,
          onSubmitted: (_) => passFocus.requestFocus(),
          decoration: const InputDecoration(labelText: 'الإيميل أو رقم الواتساب أو معرّف المتجر', prefixIcon: Icon(Icons.person_outline_rounded)),
        )),
        const SizedBox(height: 12),
        _rise(.6, .86, TextField(
          controller: pass,
          focusNode: passFocus,
          obscureText: !show,
          autofillHints: const [AutofillHints.password],
          textDirection: TextDirection.ltr,
          textInputAction: TextInputAction.go,
          onSubmitted: (_) => go(),
          decoration: InputDecoration(
            labelText: 'الباسورد',
            prefixIcon: const Icon(Icons.lock_outline_rounded),
            suffixIcon: IconButton(
              tooltip: show ? 'اخفي الباسورد' : 'اعرض الباسورد',
              icon: AnimatedSwitcher(
                duration: const Duration(milliseconds: 200),
                transitionBuilder: (w, a) => RotationTransition(turns: Tween(begin: .75, end: 1.0).animate(a), child: FadeTransition(opacity: a, child: w)),
                child: Icon(show ? Icons.visibility_off_outlined : Icons.visibility_outlined, key: ValueKey(show)),
              ),
              onPressed: () => setState(() => show = !show),
            ),
          ),
        )),
        AnimatedSize(
          duration: const Duration(milliseconds: 220),
          curve: Curves.easeOutCubic,
          child: msg == null
              ? const SizedBox(width: double.infinity)
              : Padding(
                  padding: const EdgeInsets.only(top: 12),
                  child: Container(
                    padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
                    decoration: BoxDecoration(color: s.err.withValues(alpha: .08), borderRadius: BorderRadius.circular(12)),
                    child: Text('⚠️ ${msg!}', style: TextStyle(color: s.err, fontWeight: FontWeight.w500)),
                  ),
                ),
        ),
        Align(
          alignment: AlignmentDirectional.centerEnd,
          child: TextButton(
            onPressed: () => context.go(Uri(path: '/forgot', queryParameters: user.text.contains('@') ? {'email': user.text.trim()} : null).toString()),
            child: const Text('نسيت الباسورد؟'),
          ),
        ),
        const SizedBox(height: 6),
        _rise(.66, .92, _GoButton(busy: busy, onTap: go, loop: loop)),
        const SizedBox(height: 10),
        _rise(.72, .96, TextButton(onPressed: () => context.go('/signup'), child: const Text('مالكش حساب؟ اعمل حساب لمتجرك ←'))),
        _rise(.76, 1, TextButton(onPressed: () => context.go('/staff-login'), child: const Text('👥 أنا موظف في متجر'))),
      ]),
    );
  }
}

/// the «S» in its tile: writes itself, then floats, with a halo going out every few seconds; at its sides the day's work goes
/// by as chat bubbles (what the app tells the admin about)
class _Mark extends StatelessWidget {
  final AnimationController intro, loop;
  const _Mark({required this.intro, required this.loop});

  static const _bubbles = [
    // icon, text, from the top (or bottom), on the start side (right), mine (a card) or theirs (orange)
    ('🛒', 'أوردر جديد', true, true, true),
    ('💬', 'زبون بيسأل', true, false, false),
    ('✅', 'اتأكد', false, true, false),
    ('💳', 'اتدفع', false, false, true),
  ];

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final pop = CurvedAnimation(parent: intro, curve: const Interval(0, .3, curve: Curves.easeOutBack));
    return SizedBox(
      height: 150,
      child: AnimatedBuilder(
        animation: Listenable.merge([intro, loop]),
        builder: (_, _) {
          final t = loop.value;
          final bob = math.sin(t * math.pi * 2 * 3) * 5 * intro.value;   // 4 s up and down
          final halo = (t * 5) % 1;                                        // a ring every 2.4 s
          final draw = Curves.easeInOutCubic.transform(((intro.value - .08) / .5).clamp(0.0, 1.0));
          return Stack(alignment: Alignment.center, children: [
            for (var i = 0; i < _bubbles.length; i++) _bubble(s, i, t),
            Transform.translate(
              offset: Offset(0, bob),
              child: Transform.scale(
                scale: .6 + .4 * pop.value,
                child: SizedBox.square(
                  dimension: 150,
                  child: Stack(alignment: Alignment.center, children: [
                    if (intro.value >= 1)
                      Container(
                        width: 104 + 44 * halo,
                        height: 104 + 44 * halo,
                        decoration: BoxDecoration(
                          borderRadius: BorderRadius.circular(30 + 14 * halo),
                          border: Border.all(color: s.brand.withValues(alpha: .35 * (1 - halo)), width: 2),
                        ),
                      ),
                    Container(
                      width: 104,
                      height: 104,
                      decoration: BoxDecoration(
                        color: s.card,
                        borderRadius: BorderRadius.circular(30),
                        border: Border.all(color: s.line),
                        boxShadow: [BoxShadow(color: s.brand.withValues(alpha: .22 + .08 * math.sin(t * math.pi * 2 * 3)), blurRadius: 34, offset: const Offset(0, 14))],
                      ),
                      alignment: Alignment.center,
                      child: SbLogo(size: 70, progress: draw),
                    ),
                  ]),
                ),
              ),
            ),
          ]);
        },
      ),
    );
  }

  Widget _bubble(Sb s, int i, double t) {
    final (icon, text, top, start, mine) = _bubbles[i];
    final pop = Curves.easeOutBack.transform(((intro.value - .5 - i * .09) / .22).clamp(0.0, 1.0));
    final drift = math.sin(t * math.pi * 2 * 2 + i * 1.7) * 5;
    final tail = start ? AlignmentDirectional.bottomEnd : AlignmentDirectional.bottomStart;
    return PositionedDirectional(
      top: top ? 10 + drift + (start ? 0 : 14) : null,
      bottom: top ? null : 12 - drift + (start ? 10 : 0),
      start: start ? 0 : null,
      end: start ? null : 0,
      child: Opacity(
        opacity: pop.clamp(0.0, 1.0),
        child: Transform.scale(
          scale: pop,
          alignment: tail,
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 104),
            child: Container(
              padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 6),
              decoration: BoxDecoration(
                color: mine ? s.card : s.brand.withValues(alpha: .13),
                border: Border.all(color: mine ? s.line : s.brand.withValues(alpha: .28)),
                borderRadius: BorderRadiusDirectional.only(
                  topStart: const Radius.circular(15),
                  topEnd: const Radius.circular(15),
                  bottomStart: Radius.circular(start ? 15 : 4),
                  bottomEnd: Radius.circular(start ? 4 : 15),
                ),
                boxShadow: [BoxShadow(color: s.side.withValues(alpha: .06), blurRadius: 10, offset: const Offset(0, 4))],
              ),
              child: FittedBox(fit: BoxFit.scaleDown, child: Text('$icon $text', maxLines: 1, style: TextStyle(fontSize: 12.5, color: s.ink, fontWeight: FontWeight.w500))),
            ),
          ),
        ),
      ),
    );
  }
}

/// «Sellybot»: the letters come together, «bot» in the brand's colours
class _Title extends StatelessWidget {
  final AnimationController intro;
  const _Title({required this.intro});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final t = CurvedAnimation(parent: intro, curve: const Interval(.3, .7, curve: Curves.easeOutCubic));
    return AnimatedBuilder(
      animation: t,
      builder: (_, _) => Directionality(
        textDirection: TextDirection.ltr,
        child: Row(mainAxisAlignment: MainAxisAlignment.center, children: [
          Text('Selly', style: TextStyle(fontSize: 30, fontWeight: FontWeight.w700, letterSpacing: 8 * (1 - t.value), color: s.ink)),
          ShaderMask(
            // the brand gradient is start-to-end: it needs the direction to become a shader
            shaderCallback: (r) => s.grad.createShader(r, textDirection: TextDirection.ltr),
            child: Text('bot', style: TextStyle(fontSize: 30, fontWeight: FontWeight.w700, letterSpacing: 8 * (1 - t.value), color: Colors.white)),
          ),
        ]),
      ),
    );
  }
}

/// what Sellybot does, one line at a time: the icon pops, the line types itself with a caret, stays, then rubs itself out
/// and the next one comes; the dots under it show where it is, and a tap goes to the next line
class _Features extends StatefulWidget {
  final bool still;
  const _Features({required this.still});
  @override
  State<_Features> createState() => _FeaturesState();
}

class _FeaturesState extends State<_Features> with SingleTickerProviderStateMixin {
  static const _lines = [
    ('🏪', 'اعمل متجرك أونلاين في ٣ دقايق'),
    ('💬', 'واتساب وماسنجر وإنستجرام في شاشة واحدة'),
    ('🤖', 'سيلّي بيرد على زباينك ٢٤ ساعة'),
    ('📣', 'ابعت عرض لكل زباينك بضغطة واحدة'),
    ('🛒', 'الأوردرات بتتأكد وتتشحن من غير مكالمات'),
    ('👥', 'اعرف زباينك ورجّعهم يشتروا تاني'),
    ('💡', '«فكّر معانا»: المستشارين معاك في أي فكرة جديدة'),
  ];

  // one line: types in the first 30%, stays, rubs out in the last 12%
  late final c = AnimationController(vsync: this, duration: const Duration(milliseconds: 4400));
  int i = 0;

  @override
  void initState() {
    super.initState();
    if (widget.still) {
      c.value = .5;
      return;
    }
    c.addStatusListener((st) {
      if (st == AnimationStatus.completed && mounted) {
        setState(() => i = (i + 1) % _lines.length);
        c.forward(from: 0);
      }
    });
    // waits for the name to come together first
    Future.delayed(const Duration(milliseconds: 850), () {
      if (mounted) c.forward(from: 0);
    });
  }

  @override
  void dispose() {
    c.dispose();
    super.dispose();
  }

  void _next() {
    HapticFeedback.selectionClick();
    setState(() => i = (i + 1) % _lines.length);
    if (!widget.still) c.forward(from: .3);   // the next line shows whole, then goes on as usual
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Semantics(
      liveRegion: true,
      label: _lines[i].$2,
      excludeSemantics: true,
      child: GestureDetector(
        behavior: HitTestBehavior.opaque,
        onTap: _next,
        child: AnimatedBuilder(
          animation: c,
          builder: (_, _) {
            final (icon, text) = _lines[i];
            final v = c.value;
            final shown = v < .3 ? v / .3 : (v > .88 ? 1 - (v - .88) / .12 : 1.0);
            final n = (text.length * shown).round().clamp(0, text.length);
            final typing = n > 0 && n < text.length;
            final pop = Curves.easeOutBack.transform((v / .1).clamp(0.0, 1.0)) * (v > .9 ? 1 - (v - .9) / .1 : 1);
            return Column(children: [
              SizedBox(
                // two lines' room, so the form under it never jumps
                height: 46,
                child: Center(
                  child: Row(mainAxisSize: MainAxisSize.min, children: [
                    Transform.scale(scale: pop.clamp(0.0, 1.2), child: Text(icon, style: const TextStyle(fontSize: 18))),
                    const SizedBox(width: 6),
                    Flexible(
                      child: Text.rich(
                        TextSpan(children: [
                          TextSpan(text: text.substring(0, n)),
                          TextSpan(text: typing ? '|' : '', style: TextStyle(color: s.brand, fontWeight: FontWeight.w300)),
                          // keeps the line's width while it types
                          TextSpan(text: text.substring(n), style: const TextStyle(color: Colors.transparent)),
                        ]),
                        textAlign: TextAlign.center,
                        maxLines: 2,
                        style: TextStyle(color: s.ink, fontSize: 15.5, fontWeight: FontWeight.w600, height: 1.35),
                      ),
                    ),
                  ]),
                ),
              ),
              const SizedBox(height: 6),
              Row(mainAxisAlignment: MainAxisAlignment.center, children: [
                for (var k = 0; k < _lines.length; k++)
                  AnimatedContainer(
                    duration: const Duration(milliseconds: 250),
                    curve: Curves.easeOutCubic,
                    margin: const EdgeInsets.symmetric(horizontal: 2.5),
                    width: k == i ? 16 : 5,
                    height: 5,
                    decoration: BoxDecoration(
                      color: k == i ? s.brand : s.muted.withValues(alpha: .3),
                      borderRadius: BorderRadius.circular(3),
                    ),
                  ),
              ]),
            ]);
          },
        ),
      ),
    );
  }
}

/// «ادخل»: the brand gradient with a light passing over it now and then; three typing dots while it waits
class _GoButton extends StatelessWidget {
  final bool busy;
  final VoidCallback onTap;
  final AnimationController loop;
  const _GoButton({required this.busy, required this.onTap, required this.loop});

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Semantics(
      button: true,
      enabled: !busy,
      label: busy ? 'بيدخل' : 'ادخل',
      excludeSemantics: true,
      child: GestureDetector(
        onTap: busy ? null : () {
          HapticFeedback.lightImpact();
          onTap();
        },
        child: Container(
          height: 54,
          decoration: BoxDecoration(
            gradient: s.grad,
            borderRadius: BorderRadius.circular(16),
            boxShadow: [BoxShadow(color: s.brand.withValues(alpha: .35), blurRadius: 18, offset: const Offset(0, 8))],
          ),
          clipBehavior: Clip.antiAlias,
          child: AnimatedBuilder(
            animation: loop,
            builder: (_, _) {
              final t = (loop.value * 3) % 1;   // every 4 s, the light crosses in the first half
              return Stack(alignment: Alignment.center, children: [
                if (!busy && t < .45)
                  Positioned.fill(
                    child: FractionalTranslation(
                      translation: Offset(-1.2 + 2.6 * (t / .45), 0),
                      child: Transform(
                        transform: Matrix4.skewX(-.35),
                        child: Container(
                          width: 60,
                          decoration: BoxDecoration(gradient: LinearGradient(colors: [Colors.white.withValues(alpha: 0), Colors.white.withValues(alpha: .35), Colors.white.withValues(alpha: 0)])),
                        ),
                      ),
                    ),
                  ),
                busy
                    ? Row(mainAxisSize: MainAxisSize.min, children: [
                        for (var i = 0; i < 3; i++)
                          Container(
                            margin: const EdgeInsets.symmetric(horizontal: 3.5),
                            width: 9,
                            height: 9,
                            transform: Matrix4.translationValues(0, -5 * math.max(0, math.sin((loop.value * 12 - i * .18) * math.pi * 2)), 0),
                            decoration: const BoxDecoration(color: Colors.white, shape: BoxShape.circle),
                          ),
                      ])
                    : const Row(mainAxisSize: MainAxisSize.min, children: [
                        Text('ادخل', style: TextStyle(color: Colors.white, fontSize: 17, fontWeight: FontWeight.w700)),
                        SizedBox(width: 8),
                        // forward: it points left in Arabic
                        Icon(Icons.arrow_forward_rounded, color: Colors.white, size: 20),
                      ]),
              ]);
            },
          ),
        ),
      ),
    );
  }
}

/// warm light moving slowly behind the page (three soft circles, no blur filter: cheap to draw)
class _Glow extends CustomPainter {
  final double t;
  final Sb s;
  _Glow({required this.t, required this.s});

  @override
  void paint(Canvas canvas, Size z) {
    canvas.drawRect(Offset.zero & z, Paint()..color = s.bg);
    final a = t * math.pi * 2;
    void blob(Offset c, double r, Color col) {
      final rect = Rect.fromCircle(center: c, radius: r);
      canvas.drawCircle(c, r, Paint()..shader = RadialGradient(colors: [col, col.withValues(alpha: 0)]).createShader(rect));
    }

    final w = z.width, h = z.height;
    blob(Offset(w * (.2 + .12 * math.sin(a)), h * (.16 + .06 * math.cos(a * 2))), w * .75, s.brand.withValues(alpha: .20));
    blob(Offset(w * (.85 + .1 * math.cos(a)), h * (.38 + .08 * math.sin(a))), w * .65, s.brand2.withValues(alpha: .16));
    blob(Offset(w * (.45 + .15 * math.sin(a + 2)), h * (.95 + .04 * math.cos(a))), w * .8, s.brand.withValues(alpha: .10));
  }

  @override
  bool shouldRepaint(_Glow o) => o.t != t || o.s != s;
}

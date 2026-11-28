// Sellybot's «S» drawn by the app, not a picture: the same two strokes as the web's sellybot-icon.svg (orange on top, dark below),
// so it can draw itself (progress 0..1) and its dark half turns light in the dark theme.
import 'dart:ui' show PathMetric;

import 'package:material_ui/material_ui.dart';

import '../core/theme.dart';

class SbLogoPainter extends CustomPainter {
  final double progress;
  final Color top, bottom;
  SbLogoPainter({required this.progress, required this.top, required this.bottom});

  // sellybot-icon.svg's paths, in its own units (stroke 9, round ends); the «S» spans x 19.5..64.5, y 5.5..70.5 with its stroke
  static final Path _top = Path()
    ..moveTo(58, 22)
    ..cubicTo(58, 15, 51, 10, 42, 10)
    ..cubicTo(33, 10, 24, 15, 24, 24)
    ..cubicTo(24, 33, 32, 36, 42, 39);
  static final Path _bottom = Path()
    ..moveTo(26, 54)
    ..cubicTo(26, 61, 33, 66, 42, 66)
    ..cubicTo(51, 66, 60, 61, 60, 52)
    ..cubicTo(60, 43, 52, 40, 42, 37);

  static Path _part(Path p, double t) {
    if (t >= 1) return p;
    final out = Path();
    if (t <= 0) return out;
    for (final PathMetric m in p.computeMetrics()) {
      out.addPath(m.extractPath(0, m.length * t), Offset.zero);
    }
    return out;
  }

  @override
  void paint(Canvas canvas, Size size) {
    final k = size.shortestSide / 72;   // 72 units = the «S» with a little room
    canvas.save();
    canvas.translate(size.width / 2 - 42 * k, size.height / 2 - 38 * k);
    canvas.scale(k);
    Paint pen(Color c) => Paint()
      ..color = c
      ..style = PaintingStyle.stroke
      ..strokeWidth = 9
      ..strokeCap = StrokeCap.round;
    // the top half first, the lower one overlapping it a little, the way a hand would write it
    final a = (progress / .62).clamp(0.0, 1.0), b = ((progress - .38) / .62).clamp(0.0, 1.0);
    canvas.drawPath(_part(_bottom, b), pen(bottom));
    canvas.drawPath(_part(_top, a), pen(top));
    canvas.restore();
  }

  @override
  bool shouldRepaint(SbLogoPainter o) => o.progress != progress || o.top != top || o.bottom != bottom;
}

/// the «S»; [progress] < 1 draws part of it
class SbLogo extends StatelessWidget {
  final double size, progress;
  final Color? top, bottom;
  const SbLogo({super.key, this.size = 40, this.progress = 1, this.top, this.bottom});

  /// the dark half: the logo's brown on light, the page's ink on dark
  static Color lower(BuildContext context) => Theme.of(context).brightness == Brightness.dark ? Sb.of(context).ink : const Color(0xFF3A2A20);

  @override
  Widget build(BuildContext context) => Semantics(
        label: 'Sellybot',
        image: true,
        child: SizedBox.square(
          dimension: size,
          child: CustomPaint(painter: SbLogoPainter(progress: progress, top: top ?? Sb.of(context).brand, bottom: bottom ?? lower(context))),
        ),
      );
}

/// the «S» writing itself once (the splash, the login)
class SbLogoDraw extends StatefulWidget {
  final double size;
  final Duration duration, delay;
  const SbLogoDraw({super.key, this.size = 72, this.duration = const Duration(milliseconds: 1100), this.delay = Duration.zero});
  @override
  State<SbLogoDraw> createState() => _SbLogoDrawState();
}

class _SbLogoDrawState extends State<SbLogoDraw> with SingleTickerProviderStateMixin {
  late final c = AnimationController(vsync: this, duration: widget.duration);

  @override
  void initState() {
    super.initState();
    Future.delayed(widget.delay, () {
      if (mounted) c.forward();
    });
  }

  @override
  void dispose() {
    c.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    if (MediaQuery.disableAnimationsOf(context)) return SbLogo(size: widget.size);
    return AnimatedBuilder(
      animation: c,
      builder: (context, _) => SbLogo(size: widget.size, progress: Curves.easeInOutCubic.transform(c.value)),
    );
  }
}

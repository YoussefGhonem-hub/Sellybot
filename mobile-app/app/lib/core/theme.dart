// Sellybot's look, from admin.html's :root tokens (light and dark), IBM Plex Sans Arabic, right to left.
import 'package:material_ui/material_ui.dart';
import 'package:shared_preferences/shared_preferences.dart';

@immutable
class Sb extends ThemeExtension<Sb> {
  final Color bg, card, ink, muted, line, soft, brand, brand2, ok, err, warn, info, side;
  const Sb({required this.bg, required this.card, required this.ink, required this.muted, required this.line, required this.soft, required this.brand, required this.brand2, required this.ok, required this.err, required this.warn, required this.info, required this.side});

  static const light = Sb(
      bg: Color(0xFFF6F3EF), card: Color(0xFFFFFFFF), ink: Color(0xFF221A14), muted: Color(0xFF7F7266), line: Color(0xFFECE4DB), soft: Color(0xFFFBF7F3),
      brand: Color(0xFFE8774A), brand2: Color(0xFFF5A25D), ok: Color(0xFF2E9D5B), err: Color(0xFFC0392B), warn: Color(0xFFD48A1C), info: Color(0xFF3B7DD8), side: Color(0xFF1F1712));
  static const dark = Sb(
      bg: Color(0xFF130E0B), card: Color(0xFF1E1712), ink: Color(0xFFF4EBE2), muted: Color(0xFFB0A193), line: Color(0xFF33281F), soft: Color(0xFF271E18),
      brand: Color(0xFFE8774A), brand2: Color(0xFFF5A25D), ok: Color(0xFF4CC27E), err: Color(0xFFFF8A7A), warn: Color(0xFFF0B04A), info: Color(0xFF6EA8FF), side: Color(0xFF0D0907));

  static Sb of(BuildContext c) => Theme.of(c).extension<Sb>() ?? light;

  @override
  Sb copyWith() => this;
  @override
  Sb lerp(ThemeExtension<Sb>? other, double t) => t < .5 ? this : (other as Sb? ?? this);

  /// the brand gradient of the web's .btn
  LinearGradient get grad => LinearGradient(colors: [brand, brand2], begin: AlignmentDirectional.topStart, end: AlignmentDirectional.bottomEnd);
}

ThemeData sbTheme(Brightness b) {
  final s = b == Brightness.dark ? Sb.dark : Sb.light;
  final scheme = ColorScheme.fromSeed(seedColor: s.brand, brightness: b).copyWith(
      primary: s.brand, onPrimary: Colors.white, secondary: s.brand2, surface: s.card, onSurface: s.ink, error: s.err, outline: s.line, outlineVariant: s.line);
  final base = ThemeData(useMaterial3: true, brightness: b, colorScheme: scheme, fontFamily: 'Plex', scaffoldBackgroundColor: s.bg);
  final text = base.textTheme.apply(bodyColor: s.ink, displayColor: s.ink, fontFamily: 'Plex');
  final radius = BorderRadius.circular(12);
  return base.copyWith(
    extensions: [s],
    textTheme: text.copyWith(
      bodyMedium: text.bodyMedium?.copyWith(fontSize: 15, height: 1.55),
      bodySmall: text.bodySmall?.copyWith(fontSize: 13, color: s.muted, height: 1.45),
      titleMedium: text.titleMedium?.copyWith(fontWeight: FontWeight.w600),
      titleLarge: text.titleLarge?.copyWith(fontWeight: FontWeight.w700, fontSize: 20),
    ),
    appBarTheme: AppBarTheme(backgroundColor: s.bg, foregroundColor: s.ink, elevation: 0, scrolledUnderElevation: 0, centerTitle: false,
        titleTextStyle: TextStyle(fontFamily: 'Plex', fontSize: 19, fontWeight: FontWeight.w700, color: s.ink)),
    cardTheme: CardThemeData(color: s.card, elevation: 0, margin: EdgeInsets.zero, shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(16), side: BorderSide(color: s.line))),
    dividerTheme: DividerThemeData(color: s.line, space: 1, thickness: 1),
    inputDecorationTheme: InputDecorationTheme(
      filled: true,
      fillColor: s.card,
      isDense: true,
      contentPadding: const EdgeInsets.symmetric(horizontal: 14, vertical: 13),
      border: OutlineInputBorder(borderRadius: radius, borderSide: BorderSide(color: s.line)),
      enabledBorder: OutlineInputBorder(borderRadius: radius, borderSide: BorderSide(color: s.line)),
      focusedBorder: OutlineInputBorder(borderRadius: radius, borderSide: BorderSide(color: s.brand, width: 1.6)),
      labelStyle: TextStyle(color: s.muted),
      hintStyle: TextStyle(color: s.muted.withValues(alpha: .8)),
    ),
    filledButtonTheme: FilledButtonThemeData(style: FilledButton.styleFrom(backgroundColor: s.brand, foregroundColor: Colors.white, minimumSize: const Size(0, 46),
        shape: RoundedRectangleBorder(borderRadius: radius), textStyle: const TextStyle(fontFamily: 'Plex', fontWeight: FontWeight.w600, fontSize: 15))),
    outlinedButtonTheme: OutlinedButtonThemeData(style: OutlinedButton.styleFrom(foregroundColor: s.ink, minimumSize: const Size(0, 46), side: BorderSide(color: s.line),
        shape: RoundedRectangleBorder(borderRadius: radius), textStyle: const TextStyle(fontFamily: 'Plex', fontWeight: FontWeight.w500, fontSize: 15))),
    textButtonTheme: TextButtonThemeData(style: TextButton.styleFrom(foregroundColor: s.brand, textStyle: const TextStyle(fontFamily: 'Plex', fontWeight: FontWeight.w600))),
    chipTheme: base.chipTheme.copyWith(backgroundColor: s.card, selectedColor: s.brand.withValues(alpha: .14), side: BorderSide(color: s.line),
        labelStyle: TextStyle(fontFamily: 'Plex', color: s.ink, fontSize: 13.5), shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(999))),
    navigationBarTheme: NavigationBarThemeData(backgroundColor: s.card, indicatorColor: s.brand.withValues(alpha: .16), height: 64,
        labelTextStyle: WidgetStateProperty.resolveWith((st) => TextStyle(fontFamily: 'Plex', fontSize: 12.5, fontWeight: st.contains(WidgetState.selected) ? FontWeight.w700 : FontWeight.w500, color: st.contains(WidgetState.selected) ? s.brand : s.muted)),
        iconTheme: WidgetStateProperty.resolveWith((st) => IconThemeData(color: st.contains(WidgetState.selected) ? s.brand : s.muted))),
    snackBarTheme: SnackBarThemeData(behavior: SnackBarBehavior.floating, backgroundColor: s.side, contentTextStyle: const TextStyle(fontFamily: 'Plex', color: Colors.white, fontSize: 14.5),
        shape: RoundedRectangleBorder(borderRadius: radius)),
    dialogTheme: DialogThemeData(backgroundColor: s.card, shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(18))),
    bottomSheetTheme: BottomSheetThemeData(backgroundColor: s.card, showDragHandle: true, shape: const RoundedRectangleBorder(borderRadius: BorderRadius.vertical(top: Radius.circular(20)))),
    // an off switch has to read as "off", not as faded: a grey thumb on the line colour with an outline
    switchTheme: SwitchThemeData(
        thumbColor: WidgetStateProperty.resolveWith((st) => st.contains(WidgetState.selected) ? Colors.white : s.muted),
        trackColor: WidgetStateProperty.resolveWith((st) => st.contains(WidgetState.selected) ? s.brand : s.line),
        trackOutlineColor: WidgetStateProperty.resolveWith((st) => st.contains(WidgetState.selected) ? s.brand : s.muted.withValues(alpha: .45))),
    progressIndicatorTheme: ProgressIndicatorThemeData(color: s.brand),
    listTileTheme: ListTileThemeData(iconColor: s.muted, titleTextStyle: TextStyle(fontFamily: 'Plex', fontSize: 15.5, color: s.ink, fontWeight: FontWeight.w500)),
    // every screen's back: a button you can see, not a bare arrow (the tabs use the same one, ui/shell.dart TabBack)
    actionIconTheme: ActionIconThemeData(backButtonIconBuilder: (_) => const BackBadge()),
  );
}

/// «رجوع»: a small card with the arrow (it points right: the app reads right to left)
class BackBadge extends StatelessWidget {
  const BackBadge({super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Container(
      width: 38,
      height: 38,
      decoration: BoxDecoration(
        color: s.card,
        borderRadius: BorderRadius.circular(12),
        border: Border.all(color: s.line),
        boxShadow: [BoxShadow(color: s.side.withValues(alpha: .06), blurRadius: 8, offset: const Offset(0, 3))],
      ),
      child: Icon(Icons.arrow_back_rounded, size: 21, color: s.ink, semanticLabel: 'رجوع'),
    );
  }
}

/// system / light / dark, remembered
class ThemeChoice extends ValueNotifier<ThemeMode> {
  ThemeChoice._() : super(ThemeMode.system);
  static final I = ThemeChoice._();
  Future<void> load() async {
    final v = (await SharedPreferences.getInstance()).getString('sb.theme');
    value = v == 'light' ? ThemeMode.light : v == 'dark' ? ThemeMode.dark : ThemeMode.system;
  }

  Future<void> set(ThemeMode m) async {
    value = m;
    (await SharedPreferences.getInstance()).setString('sb.theme', m == ThemeMode.light ? 'light' : m == ThemeMode.dark ? 'dark' : 'system');
  }
}

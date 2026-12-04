import 'package:material_ui/material_ui.dart';

/// Spacing follows an 8/16/24 scale.
class Gap {
  static const double s = 8;
  static const double m = 16;
  static const double l = 24;
}

// ---- Brand palette -------------------------------------------------------
const Color kAccent = Color(0xFF4F46E5); // indigo
const Color kViolet = Color(0xFF7C3AED);
const Color kCyan = Color(0xFF0891B2);
const Color kGreen = Color(0xFF059669);
const Color kAmber = Color(0xFFD97706);
const Color kRose = Color(0xFFE11D48);

const Color kInk = Color(0xFF0F172A);
const Color kMuted = Color(0xFF64748B);
const Color kLine = Color(0xFFE8EAF3);
const Color kBg = Color(0xFFF5F6FB);

/// Used for hero banners, the login header and the drawer header.
const LinearGradient kHeroGradient = LinearGradient(
  begin: Alignment.topLeft,
  end: Alignment.bottomRight,
  colors: [Color(0xFF4F46E5), Color(0xFF7C3AED), Color(0xFF06B6D4)],
);

/// Soft shadow used on raised surfaces.
const List<BoxShadow> kSoftShadow = [
  BoxShadow(color: Color(0x0F0F172A), blurRadius: 16, offset: Offset(0, 4)),
  BoxShadow(color: Color(0x0A0F172A), blurRadius: 2, offset: Offset(0, 1)),
];

ThemeData buildTheme() {
  final scheme = ColorScheme.fromSeed(seedColor: kAccent, brightness: Brightness.light).copyWith(
    primary: kAccent,
    onPrimary: Colors.white,
    primaryContainer: const Color(0xFFE0E7FF),
    onPrimaryContainer: const Color(0xFF3730A3),
    secondary: kViolet,
    tertiary: kCyan,
    surface: Colors.white,
    onSurface: kInk,
    onSurfaceVariant: kMuted,
    outlineVariant: kLine,
  );
  final base = ThemeData(colorScheme: scheme, useMaterial3: true);
  final text = base.textTheme;
  final radius = BorderRadius.circular(14);
  return base.copyWith(
    scaffoldBackgroundColor: kBg,
    textTheme: text.copyWith(
      headlineMedium: text.headlineMedium?.copyWith(fontWeight: FontWeight.w800, letterSpacing: -0.8, color: kInk),
      headlineSmall: text.headlineSmall?.copyWith(fontWeight: FontWeight.w800, letterSpacing: -0.5, color: kInk),
      titleLarge: text.titleLarge?.copyWith(fontWeight: FontWeight.w700, letterSpacing: -0.3, color: kInk),
      titleMedium: text.titleMedium?.copyWith(fontWeight: FontWeight.w600, color: kInk),
      labelLarge: text.labelLarge?.copyWith(fontWeight: FontWeight.w600),
      bodyMedium: text.bodyMedium?.copyWith(height: 1.4),
    ),
    appBarTheme: AppBarTheme(
      centerTitle: false,
      elevation: 0,
      scrolledUnderElevation: 0.5,
      backgroundColor: Colors.white,
      foregroundColor: kInk,
      surfaceTintColor: Colors.transparent,
      shape: const Border(bottom: BorderSide(color: kLine)),
      titleTextStyle: text.titleLarge?.copyWith(fontWeight: FontWeight.w700, color: kInk),
    ),
    cardTheme: CardThemeData(
      elevation: 0,
      color: Colors.white,
      surfaceTintColor: Colors.transparent,
      shadowColor: const Color(0x140F172A),
      margin: const EdgeInsets.symmetric(horizontal: Gap.m, vertical: Gap.s / 2),
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(18), side: const BorderSide(color: kLine)),
    ),
    listTileTheme: ListTileThemeData(
      contentPadding: const EdgeInsets.symmetric(horizontal: Gap.m, vertical: 6),
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(18)),
      titleTextStyle: text.titleMedium?.copyWith(fontWeight: FontWeight.w600, color: kInk),
      subtitleTextStyle: text.bodyMedium?.copyWith(color: kMuted),
      iconColor: kMuted,
    ),
    dividerTheme: const DividerThemeData(color: kLine, space: 1, thickness: 1),
    inputDecorationTheme: InputDecorationTheme(
      filled: true,
      fillColor: Colors.white,
      contentPadding: const EdgeInsets.symmetric(horizontal: Gap.m, vertical: 15),
      labelStyle: const TextStyle(color: kMuted),
      prefixIconColor: kMuted,
      border: OutlineInputBorder(borderRadius: radius, borderSide: const BorderSide(color: Color(0xFFDFE3EE))),
      enabledBorder: OutlineInputBorder(borderRadius: radius, borderSide: const BorderSide(color: Color(0xFFDFE3EE))),
      focusedBorder: OutlineInputBorder(borderRadius: radius, borderSide: const BorderSide(color: kAccent, width: 2)),
      errorBorder: OutlineInputBorder(borderRadius: radius, borderSide: BorderSide(color: scheme.error)),
    ),
    filledButtonTheme: FilledButtonThemeData(
      style: FilledButton.styleFrom(
        minimumSize: const Size(64, 52),
        padding: const EdgeInsets.symmetric(horizontal: Gap.l),
        shape: RoundedRectangleBorder(borderRadius: radius),
        textStyle: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15),
      ),
    ),
    outlinedButtonTheme: OutlinedButtonThemeData(
      style: OutlinedButton.styleFrom(
        minimumSize: const Size(64, 52),
        padding: const EdgeInsets.symmetric(horizontal: Gap.l),
        foregroundColor: kAccent,
        side: const BorderSide(color: Color(0xFFC7D2FE)),
        shape: RoundedRectangleBorder(borderRadius: radius),
        textStyle: const TextStyle(fontWeight: FontWeight.w600, fontSize: 15),
      ),
    ),
    textButtonTheme: TextButtonThemeData(
      style: TextButton.styleFrom(
        foregroundColor: kAccent,
        shape: RoundedRectangleBorder(borderRadius: radius),
        textStyle: const TextStyle(fontWeight: FontWeight.w600),
      ),
    ),
    floatingActionButtonTheme: FloatingActionButtonThemeData(
      backgroundColor: kAccent,
      foregroundColor: Colors.white,
      elevation: 3,
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(18)),
    ),
    chipTheme: ChipThemeData(
      shape: const StadiumBorder(),
      side: BorderSide.none,
      backgroundColor: const Color(0xFFEEF2FF),
      selectedColor: const Color(0xFFE0E7FF),
      labelStyle: const TextStyle(fontWeight: FontWeight.w600, fontSize: 12.5, color: Color(0xFF3730A3)),
    ),
    snackBarTheme: SnackBarThemeData(
      behavior: SnackBarBehavior.floating,
      shape: RoundedRectangleBorder(borderRadius: radius),
    ),
    dialogTheme: DialogThemeData(
      backgroundColor: Colors.white,
      surfaceTintColor: Colors.transparent,
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(24)),
    ),
    tabBarTheme: TabBarThemeData(
      labelStyle: text.labelLarge,
      labelColor: kAccent,
      unselectedLabelColor: kMuted,
      indicatorColor: kAccent,
      dividerColor: kLine,
      indicatorSize: TabBarIndicatorSize.label,
    ),
    progressIndicatorTheme: const ProgressIndicatorThemeData(
      color: kAccent,
      linearTrackColor: Color(0xFFEEF0F7),
    ),
    navigationDrawerTheme: NavigationDrawerThemeData(
      backgroundColor: Colors.white,
      surfaceTintColor: Colors.transparent,
      indicatorColor: const Color(0xFFE0E7FF),
      indicatorShape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14)),
      labelTextStyle: WidgetStateProperty.resolveWith(
        (s) => TextStyle(
          fontWeight: s.contains(WidgetState.selected) ? FontWeight.w700 : FontWeight.w500,
          color: s.contains(WidgetState.selected) ? const Color(0xFF3730A3) : kInk,
        ),
      ),
      iconTheme: WidgetStateProperty.resolveWith(
        (s) => IconThemeData(color: s.contains(WidgetState.selected) ? kAccent : kMuted),
      ),
    ),
  );
}

import 'package:material_ui/material_ui.dart';

/// Spacing follows an 8/16/24 scale.
class Gap {
  static const double s = 8;
  static const double m = 16;
  static const double l = 24;
}

// ---- Brand palette (deep petrol teal + gold accent) ----------------------
const Color kAccent = Color(0xFF0A8CA6); // teal
const Color kPetrol = Color(0xFF07353E); // dark teal
const Color kSky = Color(0xFF1FA3BF);
const Color kSlate = Color(0xFF535F5F);
const Color kDeep = Color(0xFF07353E);
const Color kGreen = Color(0xFF0F9B7A);
const Color kGold = Color(0xFFD4A12E);
const Color kRose = Color(0xFFB4413B);

const Color kInk = Color(0xFF08202A);
const Color kMuted = Color(0xFF4F6A72);
const Color kLine = Color(0xFFD6E6EA);
const Color kBg = Color(0xFFEFF7F9);

// Aliases kept so the existing screens (which were written against the old
// palette names) pick up the new teal values instead of indigo/violet.
const Color kCyan = kSky;                    // was #0891B2
const Color kViolet = Color(0xFF3DB8CF);     // light teal, was #7C3AED
const Color kAmber = kGold;                  // was #D97706

/// Used for hero banners, the login header and the drawer header.
const LinearGradient kHeroGradient = LinearGradient(
  // CSS-style 140deg: from top-left, mostly downward to bottom-right.
  begin: Alignment(-0.84, -1),
  end: Alignment(0.84, 1),
  colors: [Color(0xFF07353E), Color(0xFF0A8CA6), Color(0xFF3DB8CF)],
  stops: [0.0, 0.55, 1.0],
);

/// Soft shadow used on raised surfaces.
const List<BoxShadow> kSoftShadow = [
  BoxShadow(color: Color(0x2B0A8CA6), blurRadius: 20, offset: Offset(0, 6)),
  BoxShadow(color: Color(0x0A0F172A), blurRadius: 2, offset: Offset(0, 1)),
];

ThemeData buildTheme() {
  final scheme = ColorScheme.fromSeed(seedColor: kAccent, brightness: Brightness.light).copyWith(
    primary: kAccent,
    onPrimary: Colors.white,
    primaryContainer: const Color(0xFFCDEFF5),
    onPrimaryContainer: const Color(0xFF07535F),
    secondary: kPetrol,
    tertiary: kSky,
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
      shadowColor: const Color(0x330A8CA6),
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
        side: const BorderSide(color: Color(0xFF9FDCE8)),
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
      backgroundColor: const Color(0xFFE3F5F8),
      selectedColor: const Color(0xFFCDEFF5),
      labelStyle: const TextStyle(fontWeight: FontWeight.w600, fontSize: 12.5, color: Color(0xFF07535F)),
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
      indicatorColor: const Color(0xFFCDEFF5),
      indicatorShape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14)),
      labelTextStyle: WidgetStateProperty.resolveWith(
        (s) => TextStyle(
          fontWeight: s.contains(WidgetState.selected) ? FontWeight.w700 : FontWeight.w500,
          color: s.contains(WidgetState.selected) ? const Color(0xFF07535F) : kInk,
        ),
      ),
      iconTheme: WidgetStateProperty.resolveWith(
        (s) => IconThemeData(color: s.contains(WidgetState.selected) ? kAccent : kMuted),
      ),
    ),
  );
}

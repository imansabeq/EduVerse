import 'package:material_ui/material_ui.dart';

/// Decorative dark "petrol" backdrop.
///
/// Same treatment the web app uses on its dark sidebar and login hero: a deep
/// teal gradient, two soft teal glows and a fine grid that fades away from the
/// top-left corner. Purely visual - nothing inside it takes taps and it never
/// changes layout or sizes.
///
/// Set [radius] to round the backdrop itself, so it follows the corners of the
/// card it sits in instead of showing square corners inside a rounded card.
class PetrolBackdrop extends StatelessWidget {
  const PetrolBackdrop({
    super.key,
    required this.child,
    this.colors = const [Color(0xFF021C22), Color(0xFF07353E)],
    this.gridSpacing = 44,
    this.gridOpacity = 0.06,
    this.glowStrength = 1.0,
    this.radius = 0,
  });

  final Widget child;
  final List<Color> colors;
  final double gridSpacing;
  final double gridOpacity;
  final double glowStrength;
  final double radius;

  @override
  Widget build(BuildContext context) {
    final Widget body = Stack(
      fit: StackFit.passthrough,
      children: [
        Positioned.fill(
          child: IgnorePointer(
            child: DecoratedBox(
              decoration: BoxDecoration(
                gradient: LinearGradient(
                  begin: const Alignment(0.08, -1),
                  end: const Alignment(-0.08, 1),
                  colors: colors,
                ),
              ),
            ),
          ),
        ),
        Positioned.fill(
          child: IgnorePointer(
            child: DecoratedBox(
              decoration: BoxDecoration(
                gradient: RadialGradient(
                  center: const Alignment(-0.82, -0.92),
                  radius: 1.15,
                  colors: [
                    const Color(0xFF12A0BD).withValues(alpha: 0.34 * glowStrength),
                    const Color(0x00073A44),
                  ],
                ),
              ),
            ),
          ),
        ),
        Positioned.fill(
          child: IgnorePointer(
            child: DecoratedBox(
              decoration: BoxDecoration(
                gradient: RadialGradient(
                  center: const Alignment(1.05, 1.05),
                  radius: 1.05,
                  colors: [
                    const Color(0xFF1FA3BF).withValues(alpha: 0.26 * glowStrength),
                    const Color(0x00073A44),
                  ],
                ),
              ),
            ),
          ),
        ),
        Positioned.fill(
          child: IgnorePointer(
            child: ShaderMask(
              blendMode: BlendMode.dstIn,
              shaderCallback: (rect) => const RadialGradient(
                center: Alignment(-0.4, -0.45),
                radius: 1.35,
                colors: [Colors.white, Color(0x66FFFFFF), Color(0x00FFFFFF)],
                stops: [0.0, 0.55, 1.0],
              ).createShader(rect),
              child: CustomPaint(
                painter: _GridPainter(
                  spacing: gridSpacing,
                  color: const Color(0xFFFFFFFF).withValues(alpha: gridOpacity),
                ),
              ),
            ),
          ),
        ),
        child,
      ],
    );
    if (radius <= 0) return body;
    return ClipRRect(
      borderRadius: BorderRadius.circular(radius),
      clipBehavior: Clip.antiAlias,
      child: body,
    );
  }
}

class _GridPainter extends CustomPainter {
  const _GridPainter({required this.spacing, required this.color});

  final double spacing;
  final Color color;

  @override
  void paint(Canvas canvas, Size size) {
    final paint = Paint()
      ..color = color
      ..strokeWidth = 1
      ..isAntiAlias = false;
    for (double x = 0; x <= size.width; x += spacing) {
      canvas.drawLine(Offset(x, 0), Offset(x, size.height), paint);
    }
    for (double y = 0; y <= size.height; y += spacing) {
      canvas.drawLine(Offset(0, y), Offset(size.width, y), paint);
    }
  }

  @override
  bool shouldRepaint(_GridPainter oldDelegate) =>
      oldDelegate.spacing != spacing || oldDelegate.color != color;
}

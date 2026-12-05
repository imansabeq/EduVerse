import 'package:material_ui/material_ui.dart';

/// Very light version of the petrol grid, for the white pages of the app.
///
/// A fine teal grid that fades out away from the top-left corner, so the page
/// background is not flat but nothing fights with the content. Purely visual:
/// it sits behind the content and never takes taps or changes sizes.
class LightGridBackdrop extends StatelessWidget {
  const LightGridBackdrop({
    super.key,
    required this.child,
    this.spacing = 44,
    this.lineColor = const Color(0x1F0A8CA6),
  });

  final Widget child;
  final double spacing;
  final Color lineColor;

  @override
  Widget build(BuildContext context) {
    return Stack(
      fit: StackFit.passthrough,
      children: [
        Positioned.fill(
          child: IgnorePointer(
            child: ShaderMask(
              blendMode: BlendMode.dstIn,
              shaderCallback: (rect) => const RadialGradient(
                center: Alignment(-0.55, -0.85),
                radius: 1.6,
                colors: [Colors.white, Color(0xB3FFFFFF), Color(0x40FFFFFF)],
                stops: [0.0, 0.7, 1.0],
              ).createShader(rect),
              child: CustomPaint(
                painter: _LightGridPainter(spacing: spacing, color: lineColor),
              ),
            ),
          ),
        ),
        child,
      ],
    );
  }
}

class _LightGridPainter extends CustomPainter {
  const _LightGridPainter({required this.spacing, required this.color});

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
  bool shouldRepaint(_LightGridPainter oldDelegate) =>
      oldDelegate.spacing != spacing || oldDelegate.color != color;
}

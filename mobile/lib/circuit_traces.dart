import 'dart:math' as math;

import 'package:material_ui/material_ui.dart';

/// Decorative circuit traces that come in from the right edge and stop at
/// different lengths, with small vias and three little fuse capsules - the same
/// shapes the web pages use at the bottom of their content (site.css).
/// Purely visual: it paints behind everything, takes no taps and never changes
/// layout.
class CircuitTraces extends StatelessWidget {
  const CircuitTraces({
    super.key,
    this.opacity = 0.55,
    this.teal = const Color(0xFF8FDCEA),
    this.gold = const Color(0xFFE8C26A),
  });

  final double opacity;
  final Color teal;
  final Color gold;

  @override
  Widget build(BuildContext context) {
    return Opacity(
      opacity: opacity,
      child: CustomPaint(painter: _CircuitPainter(teal: teal, gold: gold)),
    );
  }
}

class _CircuitPainter extends CustomPainter {
  const _CircuitPainter({required this.teal, required this.gold});

  final Color teal;
  final Color gold;

  // Design space: 900 x 320, anchored to the bottom-right corner.
  static const double _w = 900;
  static const double _h = 320;

  static const List<List<Offset>> _tealTraces = [
    [Offset(900, 36), Offset(672, 36), Offset(672, 4)],
    [Offset(900, 104), Offset(800, 104), Offset(800, 158), Offset(620, 158)],
    [Offset(900, 176), Offset(740, 176)],
    [Offset(900, 248), Offset(830, 248), Offset(830, 196)],
    [Offset(900, 302), Offset(640, 302)],
  ];

  static const List<List<Offset>> _goldTraces = [
    [Offset(900, 68), Offset(862, 68), Offset(862, 58), Offset(700, 58)],
    [Offset(900, 140), Offset(820, 140)],
    [Offset(900, 212), Offset(770, 212), Offset(770, 180)],
    [Offset(900, 276), Offset(700, 276), Offset(700, 244)],
  ];

  static const List<Offset> _vias = [
    Offset(672, 4), Offset(620, 158), Offset(740, 176), Offset(830, 196),
    Offset(640, 302), Offset(700, 58), Offset(820, 140), Offset(770, 180),
    Offset(700, 244),
  ];

  static const List<Offset> _fuses = [Offset(672, 141), Offset(798, 205), Offset(660, 236)];

  @override
  void paint(Canvas canvas, Size size) {
    if (size.isEmpty) return;
    final scale = size.width / _w;
    canvas.save();
    canvas.translate(size.width - _w * scale, size.height - _h * scale);
    canvas.scale(scale);

    void drawTraces(List<List<Offset>> traces, Color color) {
      final paint = Paint()
        ..color = color.withValues(alpha: 0.55)
        ..style = PaintingStyle.stroke
        ..strokeWidth = 2
        ..strokeCap = StrokeCap.round
        ..strokeJoin = StrokeJoin.round;
      for (final points in traces) {
        final path = Path()..moveTo(points.first.dx, points.first.dy);
        for (final p in points.skip(1)) {
          path.lineTo(p.dx, p.dy);
        }
        canvas.drawPath(path, paint);
      }
    }

    drawTraces(_tealTraces, teal);
    drawTraces(_goldTraces, gold);

    final ring = Paint()
      ..color = teal.withValues(alpha: 0.5)
      ..style = PaintingStyle.stroke
      ..strokeWidth = 2;
    for (final v in _vias) {
      canvas.drawCircle(v, 4, ring);
    }

    final capsule = Paint()
      ..color = teal.withValues(alpha: 0.4)
      ..style = PaintingStyle.stroke
      ..strokeWidth = 2;
    for (final f in _fuses) {
      final rrect = RRect.fromRectAndRadius(
        Rect.fromLTWH(f.dx, f.dy, 48, 14),
        const Radius.circular(7),
      );
      canvas.drawRRect(rrect, capsule);
      canvas.drawLine(Offset(f.dx + 8, f.dy + 7), Offset(f.dx + 40, f.dy + 7), capsule);
    }

    canvas.restore();
  }

  @override
  bool shouldRepaint(_CircuitPainter oldDelegate) =>
      oldDelegate.teal != teal || oldDelegate.gold != gold;
}

/// The same traces and fuses, turned 180 degrees so they come in from the
/// top-left corner. Fills the space it is given; paints behind everything.
class CircuitTracesTopLeft extends StatelessWidget {
  const CircuitTracesTopLeft({super.key, this.opacity = 0.4});
  final double opacity;

  @override
  Widget build(BuildContext context) {
    return LayoutBuilder(builder: (context, c) {
      final w = c.maxWidth.isFinite ? c.maxWidth : 400.0;
      return Align(
        alignment: Alignment.topLeft,
        child: SizedBox(
          width: w * 0.85,
          height: w * 0.85 * 320 / 900,
          child: Transform.rotate(angle: math.pi, child: CircuitTraces(opacity: opacity)),
        ),
      );
    });
  }
}

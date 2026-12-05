import 'dart:convert';

import 'package:http/http.dart' as http;
import 'package:material_ui/material_ui.dart';

import '../models.dart';
import '../theme.dart';
import '../widgets.dart';

// Gradebook and progress tracker (phone). Uses /api/courses/{id}/grades and /api/progress
// with the logged-in token.

class _GbError implements Exception {
  const _GbError(this.message);
  final String message;
  @override
  String toString() => message;
}

String _errMsg(Object e) => e is _GbError ? e.message : 'Something went wrong. Please try again.';

Future<dynamic> _gbCall(String method, String path, {Map<String, dynamic>? body}) async {
  final uri = Uri.parse('${api.baseUrl}$path');
  final headers = {'Authorization': 'Bearer ${api.token ?? ''}', 'Content-Type': 'application/json'};
  http.Response res;
  try {
    switch (method) {
      case 'POST':
        res = await http.post(uri, headers: headers, body: jsonEncode(body ?? {}));
        break;
      case 'PUT':
        res = await http.put(uri, headers: headers, body: jsonEncode(body ?? {}));
        break;
      case 'DELETE':
        res = await http.delete(uri, headers: headers);
        break;
      default:
        res = await http.get(uri, headers: headers);
    }
  } catch (_) {
    throw _GbError('Cannot reach the server. Check that the backend is running.');
  }
  if (res.statusCode < 200 || res.statusCode >= 300) {
    var msg = 'Something went wrong (HTTP ${res.statusCode}).';
    try {
      final j = jsonDecode(utf8.decode(res.bodyBytes));
      if (j is Map && (j['detail'] ?? j['title']) != null) msg = (j['detail'] ?? j['title']).toString();
    } catch (_) {}
    throw _GbError(msg);
  }
  return jsonDecode(utf8.decode(res.bodyBytes));
}

double _d(dynamic v) => (v as num?)?.toDouble() ?? 0;
String _n(double v) => v == v.roundToDouble() ? v.toStringAsFixed(0) : v.toStringAsFixed(1);

class _Item {
  _Item(this.id, this.title, this.max);
  final int id;
  final String title;
  final double max;
}

class _Row {
  _Row(this.studentId, this.name, this.scores, this.percent, this.letter);
  final int studentId;
  final String name;
  final Map<int, double> scores;
  final double? percent;
  final String letter;
}

class _Book {
  _Book(this.isManager, this.items, this.rows, this.average);
  final bool isManager;
  final List<_Item> items;
  final List<_Row> rows;
  final double? average;
  factory _Book.fromJson(Map<String, dynamic> j) => _Book(
        j['isManager'] == true,
        ((j['items'] as List?) ?? const [])
            .map((e) => _Item((e['id'] as num).toInt(), (e['title'] ?? '').toString(), _d(e['maxScore'])))
            .toList(),
        ((j['rows'] as List?) ?? const []).map((e) {
          final scores = <int, double>{};
          ((e['scores'] as Map?) ?? const {}).forEach((k, v) => scores[int.parse(k.toString())] = _d(v));
          return _Row((e['studentId'] as num).toInt(), (e['studentName'] ?? '').toString(), scores,
              e['percent'] == null ? null : _d(e['percent']), (e['letter'] ?? '-').toString());
        }).toList(),
        j['classAverage'] == null ? null : _d(j['classAverage']),
      );
}

Color _letterColor(String l) {
  switch (l) {
    case 'A':
      return const Color(0xFF2E9E6B);
    case 'B':
      return const Color(0xFF0A8CA6);
    case 'C':
      return const Color(0xFFD9A21B);
    case 'D':
      return const Color(0xFF7C8A92);
    case '-':
      return const Color(0xFFB0BCC2);
    default:
      return const Color(0xFFD64545);
  }
}

class _LetterBadge extends StatelessWidget {
  const _LetterBadge(this.letter);
  final String letter;
  @override
  Widget build(BuildContext context) => Container(
        width: 32,
        height: 32,
        alignment: Alignment.center,
        decoration: BoxDecoration(color: _letterColor(letter).withValues(alpha: 0.15), shape: BoxShape.circle),
        child: Text(letter, style: TextStyle(fontWeight: FontWeight.w800, color: _letterColor(letter))),
      );
}

class GradesTab extends StatefulWidget {
  const GradesTab({super.key, required this.course, required this.isStudent});
  final Course course;
  final bool isStudent;
  @override
  State<GradesTab> createState() => _GradesTabState();
}

class _GradesTabState extends State<GradesTab> {
  late Future<_Book> _f = _load();
  Future<_Book> _load() async =>
      _Book.fromJson(await _gbCall('GET', '/api/courses/${widget.course.id}/grades') as Map<String, dynamic>);
  void _reload() => setState(() => _f = _load());

  Future<void> _addItem() async {
    final title = TextEditingController();
    final max = TextEditingController(text: '100');
    final ok = await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('New graded item'),
        content: Column(mainAxisSize: MainAxisSize.min, children: [
          TextField(controller: title, decoration: const InputDecoration(labelText: 'Title (e.g. Midterm exam)')),
          const SizedBox(height: 12),
          TextField(
              controller: max,
              keyboardType: const TextInputType.numberWithOptions(decimal: true),
              decoration: const InputDecoration(labelText: 'Out of')),
        ]),
        actions: [
          TextButton(onPressed: () => Navigator.pop(ctx, false), child: const Text('Cancel')),
          FilledButton(onPressed: () => Navigator.pop(ctx, true), child: const Text('Add')),
        ],
      ),
    );
    if (ok != true || !mounted) return;
    try {
      await _gbCall('POST', '/api/courses/${widget.course.id}/grades/items',
          body: {'title': title.text.trim(), 'maxScore': double.tryParse(max.text.replaceAll(',', '.')) ?? 0});
      _reload();
    } catch (e) {
      if (mounted) snack(context, _errMsg(e), error: true);
    }
  }

  Future<void> _deleteItem(_Item it) async {
    final ok = await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: Text('Remove ${it.title}?'),
        content: const Text('Its scores for every student are removed too.'),
        actions: [
          TextButton(onPressed: () => Navigator.pop(ctx, false), child: const Text('Cancel')),
          FilledButton(onPressed: () => Navigator.pop(ctx, true), child: const Text('Remove')),
        ],
      ),
    );
    if (ok != true || !mounted) return;
    try {
      await _gbCall('DELETE', '/api/courses/${widget.course.id}/grades/items/${it.id}');
      _reload();
    } catch (e) {
      if (mounted) snack(context, _errMsg(e), error: true);
    }
  }

  Future<void> _editStudent(_Book book, _Row row) async {
    final ctrls = {
      for (final it in book.items)
        it.id: TextEditingController(text: row.scores.containsKey(it.id) ? _n(row.scores[it.id]!) : '')
    };
    final ok = await showModalBottomSheet<bool>(
      context: context,
      isScrollControlled: true,
      builder: (ctx) => Padding(
        padding: EdgeInsets.fromLTRB(16, 16, 16, MediaQuery.of(ctx).viewInsets.bottom + 16),
        child: SingleChildScrollView(
          child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(row.name, style: Theme.of(ctx).textTheme.titleLarge),
            const SizedBox(height: 4),
            const Text('Leave a box empty for "not graded yet".'),
            const SizedBox(height: 12),
            for (final it in book.items)
              Padding(
                padding: const EdgeInsets.only(bottom: 12),
                child: TextField(
                  key: Key('score${it.id}'),
                  controller: ctrls[it.id],
                  keyboardType: const TextInputType.numberWithOptions(decimal: true),
                  decoration: InputDecoration(labelText: '${it.title} (out of ${_n(it.max)})'),
                ),
              ),
            SizedBox(
              width: double.infinity,
              child: FilledButton(onPressed: () => Navigator.pop(ctx, true), child: const Text('Save grades')),
            ),
          ]),
        ),
      ),
    );
    if (ok != true || !mounted) return;
    try {
      for (final it in book.items) {
        final raw = ctrls[it.id]!.text.trim().replaceAll(',', '.');
        final had = row.scores.containsKey(it.id);
        if (raw.isEmpty && !had) continue;
        final score = raw.isEmpty ? null : double.tryParse(raw);
        if (raw.isNotEmpty && score == null) throw _GbError('Scores must be numbers.');
        if (score != null && had && (row.scores[it.id]! - score).abs() < 0.0001) continue;
        await _gbCall('PUT', '/api/courses/${widget.course.id}/grades/items/${it.id}/score',
            body: {'studentId': row.studentId, 'score': score});
      }
      if (mounted) snack(context, 'Grades saved.');
      _reload();
    } catch (e) {
      if (mounted) snack(context, _errMsg(e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    return FutureView<_Book>(
      future: _f,
      onRetry: _reload,
      builder: (context, book) {
        final theme = Theme.of(context);
        if (book.items.isEmpty && !book.isManager) {
          return const EmptyView('No grades have been published for this course yet.', icon: Icons.grading_outlined);
        }
        return ListView(padding: const EdgeInsets.all(Gap.m), children: [
          if (book.isManager) ...[
            Card(
              child: Padding(
                padding: const EdgeInsets.all(Gap.m),
                child: Row(children: [
                  Expanded(
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Text('Class average', style: theme.textTheme.bodySmall),
                      Text(book.average == null ? '-' : '${_n(book.average!)}%',
                          style: theme.textTheme.headlineMedium?.copyWith(fontWeight: FontWeight.w800)),
                    ]),
                  ),
                  FilledButton.icon(
                      key: const Key('addGradeItem'),
                      onPressed: _addItem,
                      icon: const Icon(Icons.add),
                      label: const Text('Add item')),
                ]),
              ),
            ),
            if (book.items.isNotEmpty)
              Padding(
                padding: const EdgeInsets.only(bottom: Gap.s),
                child: Wrap(spacing: 8, runSpacing: 4, children: [
                  for (final it in book.items)
                    InputChip(
                      label: Text('${it.title} / ${_n(it.max)}'),
                      onDeleted: () => _deleteItem(it),
                    ),
                ]),
              ),
            if (book.rows.isEmpty) const Padding(padding: EdgeInsets.all(Gap.l), child: Center(child: Text('No students enrolled yet.'))),
            for (final r in book.rows)
              Card(
                child: ListTile(
                  onTap: book.items.isEmpty ? null : () => _editStudent(book, r),
                  title: Text(r.name, style: const TextStyle(fontWeight: FontWeight.w700)),
                  subtitle: Text(r.percent == null ? 'Not graded yet' : '${_n(r.percent!)}%  |  tap to edit scores'),
                  trailing: _LetterBadge(r.letter),
                ),
              ),
          ] else
            for (final r in book.rows) ...[
              Card(
                child: Padding(
                  padding: const EdgeInsets.all(Gap.m),
                  child: Row(children: [
                    Expanded(
                      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        Text('Your total', style: theme.textTheme.bodySmall),
                        Text(r.percent == null ? 'Not graded yet' : '${_n(r.percent!)}%',
                            style: theme.textTheme.headlineMedium?.copyWith(fontWeight: FontWeight.w800)),
                      ]),
                    ),
                    _LetterBadge(r.letter),
                  ]),
                ),
              ),
              Card(
                child: Column(children: [
                  for (final it in book.items)
                    ListTile(
                      title: Text(it.title),
                      trailing: Text(
                          r.scores.containsKey(it.id) ? '${_n(r.scores[it.id]!)} / ${_n(it.max)}' : 'not graded',
                          style: const TextStyle(fontWeight: FontWeight.w700)),
                    ),
                ]),
              ),
            ],
        ]);
      },
    );
  }
}

// ------------------------------------------------------------------ progress

class ProgressScreen extends StatefulWidget {
  const ProgressScreen({super.key});
  @override
  State<ProgressScreen> createState() => _ProgressScreenState();
}

class _ProgressScreenState extends State<ProgressScreen> {
  late Future<Map<String, dynamic>> _f = _load();
  Future<Map<String, dynamic>> _load() async => await _gbCall('GET', '/api/progress') as Map<String, dynamic>;
  void _reload() => setState(() => _f = _load());

  Widget _bar(BuildContext context, String label, String right, double value) {
    final color = value >= 75 ? const Color(0xFF2E9E6B) : (value >= 50 ? kAccent : const Color(0xFFD64545));
    return Padding(
      padding: const EdgeInsets.only(bottom: 8),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Row(children: [
          Expanded(child: Text(label, style: Theme.of(context).textTheme.bodySmall)),
          Text(right, style: Theme.of(context).textTheme.bodySmall),
        ]),
        const SizedBox(height: 3),
        ClipRRect(
          borderRadius: BorderRadius.circular(4),
          child: LinearProgressIndicator(
              value: (value / 100).clamp(0.0, 1.0), minHeight: 8, color: color, backgroundColor: color.withValues(alpha: 0.14)),
        ),
      ]),
    );
  }

  Widget _stat(BuildContext context, String label, String value) => Expanded(
        child: Card(
          child: Padding(
            padding: const EdgeInsets.symmetric(vertical: 12),
            child: Column(children: [
              Text(label, style: Theme.of(context).textTheme.bodySmall),
              const SizedBox(height: 2),
              Text(value, style: Theme.of(context).textTheme.titleLarge?.copyWith(fontWeight: FontWeight.w800)),
            ]),
          ),
        ),
      );

  @override
  Widget build(BuildContext context) {
    return FutureView<Map<String, dynamic>>(
      future: _f,
      onRetry: _reload,
      builder: (context, p) {
        final courses = ((p['courses'] as List?) ?? const []).cast<Map<String, dynamic>>();
        if (courses.isEmpty) return const EmptyView('You are not enrolled in any course yet.', icon: Icons.insights_outlined);
        return RefreshIndicator(
          onRefresh: () async => _reload(),
          child: ListView(padding: const EdgeInsets.all(Gap.m), children: [
            Row(children: [
              _stat(context, 'Overall', '${_n(_d(p['overall']))}%'),
              _stat(context, 'Attendance', '${_n(_d(p['attendancePercent']))}%'),
            ]),
            Row(children: [
              _stat(context, 'Quizzes', '${_n(_d(p['quizAveragePercent']))}%'),
              _stat(context, 'Grades', p['gradePercent'] == null ? '-' : '${_n(_d(p['gradePercent']))}%'),
            ]),
            for (final c in courses)
              Card(
                child: Padding(
                  padding: const EdgeInsets.all(Gap.m),
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Row(children: [
                      Expanded(
                        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                          Text(c['code'].toString(), style: Theme.of(context).textTheme.bodySmall?.copyWith(color: kAccent, fontWeight: FontWeight.w700)),
                          Text(c['title'].toString(), style: Theme.of(context).textTheme.titleMedium?.copyWith(fontWeight: FontWeight.w700)),
                        ]),
                      ),
                      Text('${_n(_d(c['overall']))}%', style: Theme.of(context).textTheme.headlineSmall?.copyWith(fontWeight: FontWeight.w800)),
                    ]),
                    const SizedBox(height: Gap.s),
                    _bar(context, 'Attendance', '${c['attended']} / ${c['sessions']} sessions', _d(c['attendancePercent'])),
                    _bar(context, 'Quizzes', '${c['quizzesTaken']} / ${c['quizzes']} taken, avg ${_n(_d(c['quizAveragePercent']))}%',
                        _d(c['quizAveragePercent'])),
                    _bar(
                        context,
                        'Grades',
                        c['gradePercent'] == null ? 'not graded yet' : '${_n(_d(c['gradePercent']))}% (${c['gradeLetter']})',
                        _d(c['gradePercent'])),
                    Row(children: [
                      const Icon(Icons.folder_open_outlined, size: 16, color: kMuted),
                      const SizedBox(width: 6),
                      Text('${c['materials']} materials in this course', style: Theme.of(context).textTheme.bodySmall),
                    ]),
                  ]),
                ),
              ),
          ]),
        );
      },
    );
  }
}

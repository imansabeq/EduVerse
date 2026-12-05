import 'dart:convert';

import 'package:http/http.dart' as http;
import 'package:material_ui/material_ui.dart';

import '../models.dart';
import '../theme.dart';
import '../widgets.dart';

/// Course feedback (phone). Students tick yes/no checkboxes about the materials, the course and the
/// instructor (no free text); instructors see the percent of "yes" per question and group.
/// Talks to GET/PUT/DELETE /api/courses/{id}/feedback with the logged-in token.
class _Q {
  _Q(this.index, this.text, this.yes, this.total, this.percent, this.mine);
  final int index;
  final String text;
  final int yes;
  final int total;
  final double percent;
  final bool? mine;
  factory _Q.fromJson(Map<String, dynamic> j) => _Q(
      (j['index'] as num?)?.toInt() ?? 0,
      (j['text'] ?? '').toString(),
      (j['yes'] as num?)?.toInt() ?? 0,
      (j['total'] as num?)?.toInt() ?? 0,
      (j['percent'] as num?)?.toDouble() ?? 0,
      j['mine'] as bool?);
}

class _Group {
  _Group(this.title, this.percent, this.questions);
  final String title;
  final double? percent;
  final List<_Q> questions;
  factory _Group.fromJson(Map<String, dynamic> j) => _Group(
      (j['title'] ?? '').toString(),
      (j['percent'] as num?)?.toDouble(),
      ((j['questions'] as List?) ?? const []).map((e) => _Q.fromJson(e as Map<String, dynamic>)).toList());
}

class _Responder {
  _Responder(this.name, this.yes, this.total, this.when);
  final String name;
  final int yes;
  final int total;
  final DateTime? when;
  factory _Responder.fromJson(Map<String, dynamic> j) => _Responder(
      (j['name'] ?? '').toString(),
      (j['yesCount'] as num?)?.toInt() ?? 0,
      (j['total'] as num?)?.toInt() ?? 0,
      DateTime.tryParse((j['updatedAt'] ?? '').toString()));
}

class _Survey {
  _Survey(this.count, this.isManager, this.canSubmit, this.hasMine, this.mineAnonymous, this.groups, this.responders);
  final int count;
  final bool isManager;
  final bool canSubmit;
  final bool hasMine;
  final bool mineAnonymous;
  final List<_Group> groups;
  final List<_Responder> responders;
  factory _Survey.fromJson(Map<String, dynamic> j) => _Survey(
      (j['count'] as num?)?.toInt() ?? 0,
      j['isManager'] == true,
      j['canSubmit'] == true,
      j['hasMine'] == true,
      j['mineAnonymous'] == true,
      ((j['groups'] as List?) ?? const []).map((e) => _Group.fromJson(e as Map<String, dynamic>)).toList(),
      ((j['responders'] as List?) ?? const []).map((e) => _Responder.fromJson(e as Map<String, dynamic>)).toList());
}

class _FbError implements Exception {
  const _FbError(this.message);
  final String message;
  @override
  String toString() => message;
}

String _errMsg(Object e) => e is _FbError ? e.message : 'Something went wrong. Please try again.';

Future<_Survey> _call(String method, int courseId, {Map<String, dynamic>? body}) async {
  final uri = Uri.parse('${api.baseUrl}/api/courses/$courseId/feedback');
  final headers = {
    'Authorization': 'Bearer ${api.token ?? ''}',
    'Content-Type': 'application/json',
  };
  http.Response res;
  try {
    switch (method) {
      case 'PUT':
        res = await http.put(uri, headers: headers, body: jsonEncode(body));
        break;
      case 'DELETE':
        res = await http.delete(uri, headers: headers);
        break;
      default:
        res = await http.get(uri, headers: headers);
    }
  } catch (_) {
    throw _FbError('Cannot reach the server. Check that the backend is running.');
  }
  if (res.statusCode < 200 || res.statusCode >= 300) {
    var msg = 'Something went wrong (HTTP ${res.statusCode}).';
    try {
      final j = jsonDecode(utf8.decode(res.bodyBytes));
      if (j is Map && (j['detail'] ?? j['title']) != null) msg = (j['detail'] ?? j['title']).toString();
    } catch (_) {}
    throw _FbError(msg);
  }
  return _Survey.fromJson(jsonDecode(utf8.decode(res.bodyBytes)) as Map<String, dynamic>);
}

class FeedbackTab extends StatefulWidget {
  const FeedbackTab({super.key, required this.course, required this.isStudent});
  final Course course;
  final bool isStudent;
  @override
  State<FeedbackTab> createState() => _FeedbackTabState();
}

class _FeedbackTabState extends State<FeedbackTab> {
  late Future<_Survey> _f = _call('GET', widget.course.id);
  void _reload() => setState(() => _f = _call('GET', widget.course.id));

  @override
  Widget build(BuildContext context) {
    return FutureView<_Survey>(
      future: _f,
      onRetry: _reload,
      builder: (context, s) => s.canSubmit
          ? _SurveyForm(
              key: ValueKey('form-${s.hasMine}'),
              course: widget.course,
              survey: s,
              onChanged: (next) => setState(() => _f = Future.value(next)),
            )
          : _Results(survey: s),
    );
  }
}

class _SurveyForm extends StatefulWidget {
  const _SurveyForm({super.key, required this.course, required this.survey, required this.onChanged});
  final Course course;
  final _Survey survey;
  final void Function(_Survey) onChanged;
  @override
  State<_SurveyForm> createState() => _SurveyFormState();
}

class _SurveyFormState extends State<_SurveyForm> {
  late final Map<int, bool> _a = {
    for (final g in widget.survey.groups) for (final q in g.questions) q.index: q.mine ?? false
  };
  late bool _anon = widget.survey.mineAnonymous;
  bool _busy = false;

  Future<void> _send() async {
    setState(() => _busy = true);
    try {
      final keys = _a.keys.toList()..sort();
      final next = await _call('PUT', widget.course.id,
          body: {'answers': [for (final k in keys) _a[k] ?? false], 'anonymous': _anon});
      if (!mounted) return;
      snack(context, 'Thank you, your answers were saved.');
      widget.onChanged(next);
    } catch (e) {
      if (mounted) snack(context, _errMsg(e), error: true);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _remove() async {
    setState(() => _busy = true);
    try {
      final next = await _call('DELETE', widget.course.id);
      if (!mounted) return;
      snack(context, 'Your answers were removed.');
      widget.onChanged(next);
    } catch (e) {
      if (mounted) snack(context, _errMsg(e), error: true);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final s = widget.survey;
    return ListView(
      padding: const EdgeInsets.all(Gap.m),
      children: [
        Text('Tick a box when your answer is yes.', style: theme.textTheme.bodySmall),
        const SizedBox(height: Gap.s),
        for (final g in s.groups)
          Card(
            child: Padding(
              padding: const EdgeInsets.symmetric(vertical: Gap.s, horizontal: Gap.s),
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Padding(
                  padding: const EdgeInsets.fromLTRB(Gap.s, Gap.s, Gap.s, 0),
                  child: Text(g.title, style: theme.textTheme.titleMedium?.copyWith(fontWeight: FontWeight.w700)),
                ),
                for (final q in g.questions)
                  CheckboxListTile(
                    key: Key('fq${q.index}'),
                    dense: true,
                    controlAffinity: ListTileControlAffinity.leading,
                    contentPadding: EdgeInsets.zero,
                    value: _a[q.index] ?? false,
                    onChanged: _busy ? null : (v) => setState(() => _a[q.index] = v ?? false),
                    title: Text(q.text),
                  ),
              ]),
            ),
          ),
        SwitchListTile(
          contentPadding: EdgeInsets.zero,
          value: _anon,
          onChanged: _busy ? null : (v) => setState(() => _anon = v),
          title: const Text('Send as anonymous'),
          subtitle: const Text('The instructor will not see my name'),
        ),
        Row(children: [
          Expanded(
            child: FilledButton(
              key: const Key('feedbackSend'),
              onPressed: _busy ? null : _send,
              child: Text(s.hasMine ? 'Update my answers' : 'Send feedback'),
            ),
          ),
          if (s.hasMine) ...[
            const SizedBox(width: Gap.s),
            OutlinedButton(onPressed: _busy ? null : _remove, child: const Text('Remove')),
          ],
        ]),
      ],
    );
  }
}

class _Results extends StatelessWidget {
  const _Results({required this.survey});
  final _Survey survey;

  Color _color(double p) => p >= 75 ? const Color(0xFF2E9E5B) : (p >= 50 ? const Color(0xFFE0A526) : const Color(0xFFD64545));

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    if (survey.count == 0) {
      return const Padding(padding: EdgeInsets.all(Gap.l), child: Center(child: Text('No feedback yet for this course.')));
    }
    return ListView(
      padding: const EdgeInsets.all(Gap.m),
      children: [
        Text('${survey.count} ${survey.count == 1 ? 'response' : 'responses'}', style: theme.textTheme.bodySmall),
        const SizedBox(height: Gap.s),
        for (final g in survey.groups)
          Card(
            child: Padding(
              padding: const EdgeInsets.all(Gap.m),
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Row(children: [
                  Expanded(child: Text(g.title, style: theme.textTheme.titleMedium?.copyWith(fontWeight: FontWeight.w700))),
                  Text('${(g.percent ?? 0).round()}% yes',
                      style: theme.textTheme.titleMedium?.copyWith(fontWeight: FontWeight.w800, color: _color(g.percent ?? 0))),
                ]),
                const SizedBox(height: Gap.s),
                for (final q in g.questions)
                  Padding(
                    padding: const EdgeInsets.only(bottom: Gap.s),
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Row(children: [
                        Expanded(child: Text(q.text, style: theme.textTheme.bodyMedium)),
                        const SizedBox(width: 8),
                        Text('${q.percent.round()}%', style: const TextStyle(fontWeight: FontWeight.w700)),
                      ]),
                      const SizedBox(height: 4),
                      ClipRRect(
                        borderRadius: BorderRadius.circular(4),
                        child: LinearProgressIndicator(
                          value: q.percent / 100,
                          minHeight: 8,
                          color: _color(q.percent),
                          backgroundColor: _color(q.percent).withValues(alpha: 0.15),
                        ),
                      ),
                      Text('${q.yes} of ${q.total} said yes', style: theme.textTheme.bodySmall),
                    ]),
                  ),
              ]),
            ),
          ),
        Card(
          child: Padding(
            padding: const EdgeInsets.all(Gap.m),
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text('Who answered', style: theme.textTheme.titleSmall?.copyWith(fontWeight: FontWeight.w700)),
              const SizedBox(height: 4),
              for (final r in survey.responders)
                Padding(
                  padding: const EdgeInsets.symmetric(vertical: 2),
                  child: Row(children: [
                    Expanded(child: Text(r.name)),
                    Text('${r.yes} of ${r.total} yes', style: theme.textTheme.bodySmall),
                  ]),
                ),
            ]),
          ),
        ),
      ],
    );
  }
}

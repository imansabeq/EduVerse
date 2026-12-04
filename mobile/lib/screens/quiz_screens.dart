import 'package:material_ui/material_ui.dart';

import '../api.dart';
import '../models.dart';
import '../web_bridge.dart';
import '../widgets.dart';

/// Instructor view of a quiz: every question with the correct answer marked.
class QuizViewScreen extends StatefulWidget {
  const QuizViewScreen({super.key, required this.quizId});
  final int quizId;
  @override
  State<QuizViewScreen> createState() => _QuizViewScreenState();
}

class _QuizViewScreenState extends State<QuizViewScreen> {
  late Future<Quiz> _f = api.quiz(widget.quizId);

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('Quiz')),
      body: FutureView<Quiz>(
        future: _f,
        onRetry: () => setState(() => _f = api.quiz(widget.quizId)),
        builder: (context, q) => ListView(padding: const EdgeInsets.all(12), children: [
          Text(q.title, style: Theme.of(context).textTheme.titleLarge),
          const SizedBox(height: 8),
          FilledButton.icon(
            key: const Key('viewResults'),
            onPressed: () => Navigator.push(
                context, MaterialPageRoute(builder: (_) => QuizResultsScreen(quizId: q.id, title: q.title))),
            icon: const Icon(Icons.leaderboard),
            label: const Text('View results'),
          ),
          const SizedBox(height: 8),
          for (var i = 0; i < q.questions.length; i++)
            Card(
              child: Padding(
                padding: const EdgeInsets.all(12),
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text('${i + 1}. ${q.questions[i].text}', style: Theme.of(context).textTheme.titleMedium),
                  const SizedBox(height: 4),
                  for (final o in q.questions[i].options)
                    ListTile(
                      dense: true,
                      contentPadding: EdgeInsets.zero,
                      leading: Icon(o.isCorrect == true ? Icons.check_circle : Icons.radio_button_unchecked,
                          color: o.isCorrect == true ? Colors.green : null),
                      title: Text(o.text),
                    ),
                ]),
              ),
            ),
        ]),
      ),
    );
  }
}

/// Instructor: who submitted, with scores (the web "results" page).
class QuizResultsScreen extends StatefulWidget {
  const QuizResultsScreen({super.key, required this.quizId, required this.title});
  final int quizId;
  final String title;
  @override
  State<QuizResultsScreen> createState() => _QuizResultsScreenState();
}

class _QuizResultsScreenState extends State<QuizResultsScreen> {
  late Future<QuizResultsPage> _f = _load();

  Future<QuizResultsPage> _load() async {
    if (!WebBridge.supported) {
      throw const ApiException(0, 'Quiz results are available in the Android and Linux apps, not in the browser version.');
    }
    try {
      return await api.web.quizResults(widget.quizId);
    } on NeedPasswordException {
      if (!mounted) rethrow;
      final pw = await askPassword(context);
      if (pw == null) throw const ApiException(0, 'Password needed to load the results. Tap Try again.');
      api.sessionPassword = pw;
      api.web.reset();
      return api.web.quizResults(widget.quizId);
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: Text('Results: ${widget.title}')),
      body: FutureView<QuizResultsPage>(
        future: _f,
        onRetry: () => setState(() => _f = _load()),
        builder: (context, r) => ListView(padding: const EdgeInsets.all(12), children: [
          Text(r.subtitle),
          const SizedBox(height: 12),
          if (r.rows.isEmpty)
            const EmptyView('Nobody has submitted this quiz yet.')
          else
            DataGrid(headers: const ['#', 'Student', 'Email', 'Score', '%', 'Submitted'], rows: r.rows),
        ]),
      ),
    );
  }
}

/// Student: answer all questions, submit once, see the score.
class TakeQuizScreen extends StatefulWidget {
  const TakeQuizScreen({super.key, required this.quizId, this.alreadyDone});
  final int quizId;
  final QuizAttemptInfo? alreadyDone;
  @override
  State<TakeQuizScreen> createState() => _TakeQuizScreenState();
}

class _TakeQuizScreenState extends State<TakeQuizScreen> {
  late Future<Quiz> _f = api.quiz(widget.quizId);
  final Map<int, int> _answers = {};
  QuizResult? _result;
  bool _busy = false;

  Future<void> _submit(Quiz q) async {
    if (_answers.length < q.questions.length) {
      snack(context, 'Answer every question first (${_answers.length} of ${q.questions.length} done).', error: true);
      return;
    }
    if (!await confirm(context, 'Submit quiz?', 'You can only submit once.', action: 'Submit')) return;
    setState(() => _busy = true);
    try {
      final r = await api.submitQuiz(q.id, _answers);
      if (mounted) setState(() => _result = r);
    } catch (e) {
      if (mounted) snack(context, errText(e), error: true);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final done = widget.alreadyDone;
    return Scaffold(
      appBar: AppBar(title: const Text('Quiz')),
      body: _result != null
          ? _score(context, _result!.score, _result!.total, _result!.percent)
          : done != null
              ? _score(context, done.score, done.total,
                  done.total == 0 ? 0 : (done.score * 1000 / done.total).round() / 10,
                  note: 'You already submitted this quiz.')
              : FutureView<Quiz>(
                  future: _f,
                  onRetry: () => setState(() => _f = api.quiz(widget.quizId)),
                  builder: (context, q) => ListView(padding: const EdgeInsets.all(12), children: [
                    Text(q.title, style: Theme.of(context).textTheme.titleLarge),
                    Text('${q.questions.length} questions. One attempt.'),
                    const SizedBox(height: 8),
                    for (var i = 0; i < q.questions.length; i++)
                      Card(
                        child: Padding(
                          padding: const EdgeInsets.all(12),
                          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                            Text('${i + 1}. ${q.questions[i].text}', style: Theme.of(context).textTheme.titleMedium),
                            RadioGroup<int>(
                              groupValue: _answers[q.questions[i].id],
                              onChanged: (v) {
                                if (v != null) setState(() => _answers[q.questions[i].id] = v);
                              },
                              child: Column(children: [
                                for (final o in q.questions[i].options)
                                  RadioListTile<int>(
                                    key: Key('opt_${o.id}'),
                                    dense: true,
                                    contentPadding: EdgeInsets.zero,
                                    value: o.id,
                                    title: Text(o.text),
                                  ),
                              ]),
                            ),
                          ]),
                        ),
                      ),
                    const SizedBox(height: 8),
                    FilledButton(
                      key: const Key('submitQuiz'),
                      onPressed: _busy ? null : () => _submit(q),
                      child: _busy
                          ? const SizedBox(height: 20, width: 20, child: CircularProgressIndicator(strokeWidth: 2))
                          : const Text('Submit'),
                    ),
                    const SizedBox(height: 24),
                  ]),
                ),
    );
  }

  Widget _score(BuildContext context, int score, int total, double percent, {String? note}) {
    return Center(
      child: Padding(
        padding: const EdgeInsets.all(24),
        child: Column(mainAxisSize: MainAxisSize.min, children: [
          Icon(percent >= 50 ? Icons.emoji_events : Icons.school, size: 72, color: Theme.of(context).colorScheme.primary),
          const SizedBox(height: 12),
          if (note != null) Text(note),
          Text('Your score', style: Theme.of(context).textTheme.titleMedium),
          Text('$score / $total', key: const Key('scoreText'), style: Theme.of(context).textTheme.displayMedium),
          Text('$percent%'),
          const SizedBox(height: 16),
          FilledButton(onPressed: () => Navigator.pop(context), child: const Text('Back')),
        ]),
      ),
    );
  }
}

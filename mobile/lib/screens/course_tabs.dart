import 'package:file_picker/file_picker.dart';
import 'package:material_ui/material_ui.dart';

import '../models.dart';
import '../theme.dart';
import '../widgets.dart';
import 'quiz_screens.dart';

// ============================================================= Materials

class MaterialsTab extends StatefulWidget {
  const MaterialsTab({super.key, required this.course, required this.canManage});
  final Course course;
  final bool canManage;
  @override
  State<MaterialsTab> createState() => _MaterialsTabState();
}

class _MaterialsTabState extends State<MaterialsTab> {
  late Future<List<CourseMaterial>> _f = api.materials(widget.course.id);
  bool _busy = false;

  void _reload() => setState(() => _f = api.materials(widget.course.id));

  Future<void> _upload() async {
    PlatformFile? file;
    try {
      file = await FilePicker.pickFile(
        type: FileType.custom,
        allowedExtensions: const ['pdf', 'txt', 'md', 'docx', 'pptx', 'png', 'jpg', 'jpeg'],
      );
    } catch (e) {
      if (mounted) snack(context, 'Could not open the file picker: $e', error: true);
      return;
    }
    if (file == null || !mounted) return;
    final c = TextEditingController(text: file.name.replaceAll(RegExp(r'\.[^.]*$'), ''));
    final title = await showDialog<String>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Upload material'),
        content: Column(mainAxisSize: MainAxisSize.min, children: [
          Text(file!.name),
          const SizedBox(height: 12),
          TextField(
              key: const Key('materialTitle'),
              controller: c,
              decoration: const InputDecoration(labelText: 'Title')),
        ]),
        actions: [
          TextButton(onPressed: () => Navigator.pop(ctx), child: const Text('Cancel')),
          FilledButton(
              onPressed: () {
                if (c.text.trim().isEmpty) return;
                Navigator.pop(ctx, c.text.trim());
              },
              child: const Text('Upload')),
        ],
      ),
    );
    if (title == null || !mounted) return;
    setState(() => _busy = true);
    try {
      final bytes = await file.readAsBytes();
      await api.uploadMaterial(courseId: widget.course.id, title: title, fileName: file.name, bytes: bytes);
      if (mounted) snack(context, 'Uploaded.');
      _reload();
    } catch (e) {
      if (mounted) snack(context, errText(e), error: true);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _download(CourseMaterial m) async {
    try {
      final bytes = await api.downloadMaterial(m.id);
      final where = await saveDownloaded(m.fileName, bytes);
      if (mounted && where != null) snack(context, 'Saved: $where');
    } catch (e) {
      if (mounted) snack(context, errText(e), error: true);
    }
  }

  Future<void> _summarize(CourseMaterial m) async {
    showDialog<void>(
      context: context,
      barrierDismissible: false,
      builder: (_) => const AlertDialog(
        content: Row(children: [
          CircularProgressIndicator(),
          SizedBox(width: 16),
          Expanded(child: Text('Summarizing with AI...')),
        ]),
      ),
    );
    String? text;
    String? error;
    try {
      text = await api.summarize(m.id);
    } catch (e) {
      error = errText(e);
    }
    if (!mounted) return;
    Navigator.of(context, rootNavigator: true).pop();
    if (error != null) {
      snack(context, error, error: true);
      return;
    }
    await showDialog<void>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: Text('Summary: ${m.title}'),
        content: SingleChildScrollView(child: SelectableText(text ?? '')),
        actions: [TextButton(onPressed: () => Navigator.pop(ctx), child: const Text('Close'))],
      ),
    );
  }

  Future<void> _delete(CourseMaterial m) async {
    if (!await confirm(context, 'Delete material?', 'Delete "${m.title}"?')) return;
    try {
      await api.deleteMaterial(m.id);
      if (mounted) snack(context, 'Deleted.');
      _reload();
    } catch (e) {
      if (mounted) snack(context, errText(e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    return FutureView<List<CourseMaterial>>(
      future: _f,
      onRetry: _reload,
      builder: (context, list) => Scaffold(
        floatingActionButton: widget.canManage
            ? FloatingActionButton.extended(
                key: const Key('uploadMaterial'),
                onPressed: _busy ? null : _upload,
                icon: _busy
                    ? const SizedBox(height: 20, width: 20, child: CircularProgressIndicator(strokeWidth: 2))
                    : const Icon(Icons.upload_file),
                label: const Text('Upload'),
              )
            : null,
        body: list.isEmpty
            ? const EmptyView('No materials yet.', icon: Icons.folder_open)
            : RefreshIndicator(
                onRefresh: () async {
                  _reload();
                  await _f;
                },
                child: ListView.builder(
                  padding: const EdgeInsets.only(bottom: 88),
                  itemCount: list.length,
                  itemBuilder: (context, i) {
                    final m = list[i];
                    return ListTile(
                      leading: const IconBadge(Icons.description_outlined, tone: kCyan),
                      title: Text(m.title),
                      subtitle: Text('${m.fileName}  |  ${fmtSize(m.sizeBytes)}\n${m.uploadedBy}, ${fmtDateTime(m.uploadedAt)}'),
                      isThreeLine: true,
                      trailing: Row(mainAxisSize: MainAxisSize.min, children: [
                        IconButton(
                            tooltip: 'Summarize with AI',
                            icon: const Icon(Icons.auto_awesome),
                            onPressed: () => _summarize(m)),
                        IconButton(
                            tooltip: 'Download',
                            icon: const Icon(Icons.download),
                            onPressed: () => _download(m)),
                        if (widget.canManage)
                          IconButton(
                              tooltip: 'Delete',
                              icon: const Icon(Icons.delete_outline),
                              onPressed: () => _delete(m)),
                      ]),
                    );
                  },
                ),
              ),
      ),
    );
  }
}

// =============================================================== Quizzes

class QuizzesTab extends StatefulWidget {
  const QuizzesTab({super.key, required this.course, required this.canManage});
  final Course course;
  final bool canManage;
  @override
  State<QuizzesTab> createState() => _QuizzesTabState();
}

class _QuizzesTabState extends State<QuizzesTab> {
  late Future<_QuizData> _f = _load();

  void _reload() => setState(() => _f = _load());

  Future<_QuizData> _load() async {
    final quizzes = await api.quizzes(widget.course.id);
    final done = <int, QuizAttemptInfo>{};
    if (!widget.canManage) {
      final d = await api.dashboard('Student');
      final q = d['quizzes'];
      if (q is Map && q['attempts'] is List) {
        for (final a in (q['attempts'] as List).cast<Map<String, dynamic>>()) {
          final at = QuizAttemptInfo.fromJson(a);
          done[at.quizId] = at;
        }
      }
    }
    return _QuizData(quizzes, done);
  }

  Future<void> _generate() async {
    List<CourseMaterial> mats = [];
    try {
      mats = await api.materials(widget.course.id);
    } catch (e) {
      if (mounted) snack(context, errText(e), error: true);
      return;
    }
    if (!mounted) return;
    int? materialId;
    final n = TextEditingController(text: '5');
    final ok = await showDialog<bool>(
      context: context,
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setS) => AlertDialog(
          title: const Text('Generate quiz with AI'),
          content: Column(mainAxisSize: MainAxisSize.min, children: [
            DropdownButtonFormField<int?>(
              initialValue: materialId,
              isExpanded: true,
              decoration: const InputDecoration(labelText: 'Material'),
              items: [
                const DropdownMenuItem<int?>(value: null, child: Text('Whole course (latest materials)')),
                for (final m in mats) DropdownMenuItem<int?>(value: m.id, child: Text(m.title, overflow: TextOverflow.ellipsis)),
              ],
              onChanged: (v) => setS(() => materialId = v),
            ),
            const SizedBox(height: 12),
            TextField(
              key: const Key('numQuestions'),
              controller: n,
              keyboardType: TextInputType.number,
              decoration: const InputDecoration(labelText: 'Number of questions (1-20)'),
            ),
          ]),
          actions: [
            TextButton(onPressed: () => Navigator.pop(ctx, false), child: const Text('Cancel')),
            FilledButton(
              onPressed: () {
                final v = int.tryParse(n.text.trim());
                if (v == null || v < 1 || v > 20) return;
                Navigator.pop(ctx, true);
              },
              child: const Text('Generate'),
            ),
          ],
        ),
      ),
    );
    if (ok != true || !mounted) return;
    showDialog<void>(
      context: context,
      barrierDismissible: false,
      builder: (_) => const AlertDialog(
        content: Row(children: [
          CircularProgressIndicator(),
          SizedBox(width: 16),
          Expanded(child: Text('The AI is writing your quiz. This can take up to a minute...')),
        ]),
      ),
    );
    String? error;
    Quiz? quiz;
    try {
      quiz = await api.generateQuiz(
          courseId: widget.course.id, materialId: materialId, numQuestions: int.parse(n.text.trim()));
    } catch (e) {
      error = errText(e);
    }
    if (!mounted) return;
    Navigator.of(context, rootNavigator: true).pop();
    if (error != null) {
      snack(context, error, error: true);
      return;
    }
    snack(context, 'Quiz created: ${quiz!.title}');
    _reload();
  }

  @override
  Widget build(BuildContext context) {
    return FutureView<_QuizData>(
      future: _f,
      onRetry: _reload,
      builder: (context, data) => Scaffold(
        floatingActionButton: widget.canManage
            ? FloatingActionButton.extended(
                key: const Key('generateQuiz'),
                onPressed: _generate,
                icon: const Icon(Icons.auto_awesome),
                label: const Text('Generate with AI'),
              )
            : null,
        body: data.quizzes.isEmpty
            ? const EmptyView('No quizzes yet.', icon: Icons.quiz_outlined)
            : RefreshIndicator(
                onRefresh: () async {
                  _reload();
                  await _f;
                },
                child: ListView.builder(
                  padding: const EdgeInsets.only(bottom: 88),
                  itemCount: data.quizzes.length,
                  itemBuilder: (context, i) {
                    final q = data.quizzes[i];
                    final done = data.done[q.id];
                    return ListTile(
                      leading: IconBadge(done != null ? Icons.task_alt : Icons.quiz_outlined, tone: done != null ? kGreen : kAccent),
                      title: Text(q.title),
                      subtitle: Text('${q.questionCount} questions  |  ${fmtDateTime(q.createdAt)}'),
                      trailing: done != null
                          ? Chip(label: Text('${done.score} / ${done.total}'))
                          : const Icon(Icons.chevron_right),
                      onTap: () async {
                        if (widget.canManage) {
                          await Navigator.push(
                              context, MaterialPageRoute(builder: (_) => QuizViewScreen(quizId: q.id)));
                        } else {
                          await Navigator.push(
                              context,
                              MaterialPageRoute(
                                  builder: (_) => TakeQuizScreen(quizId: q.id, alreadyDone: done)));
                        }
                        _reload();
                      },
                    );
                  },
                ),
              ),
      ),
    );
  }
}

class _QuizData {
  _QuizData(this.quizzes, this.done);
  final List<QuizSummary> quizzes;
  final Map<int, QuizAttemptInfo> done;
}

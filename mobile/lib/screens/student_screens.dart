import 'package:material_ui/material_ui.dart';

import '../course_about.dart';

import '../models.dart';
import '../scan_screen.dart';
import '../theme.dart';
import '../widgets.dart';
import 'feedback_screens.dart';
import 'gradebook_screens.dart';
import 'course_tabs.dart';
import 'room_widgets.dart';

// ============================================================== Catalog

class CatalogScreen extends StatefulWidget {
  const CatalogScreen({super.key});
  @override
  State<CatalogScreen> createState() => _CatalogScreenState();
}

class _CatalogScreenState extends State<CatalogScreen> {
  late Future<_CatalogData> _f = _load();
  String _q = '';
  final Set<int> _busy = {};

  Future<_CatalogData> _load() async {
    final all = await api.catalog();
    final mine = await api.courses();
    return _CatalogData(all, mine.map((c) => c.id).toSet());
  }

  void _reload() => setState(() => _f = _load());

  Future<void> _enroll(Course c, _CatalogData d) async {
    setState(() => _busy.add(c.id));
    try {
      await api.enrollSelf(c.id);
      d.enrolled.add(c.id);
      if (mounted) snack(context, 'Enrolled in ${c.title}.');
    } catch (e) {
      if (mounted) snack(context, errText(e), error: true);
    } finally {
      if (mounted) setState(() => _busy.remove(c.id));
    }
  }

  @override
  Widget build(BuildContext context) {
    return Column(children: [
      Padding(
        padding: const EdgeInsets.fromLTRB(12, 12, 12, 8),
        child: TextField(
          key: const Key('catalogSearch'),
          decoration: const InputDecoration(
              hintText: 'Search by title, code or instructor', prefixIcon: Icon(Icons.search), isDense: true),
          onChanged: (v) => setState(() => _q = v.trim().toLowerCase()),
        ),
      ),
      Expanded(
        child: FutureView<_CatalogData>(
          future: _f,
          onRetry: _reload,
          builder: (context, d) {
            final list = d.all
                .where((c) =>
                    _q.isEmpty ||
                    c.title.toLowerCase().contains(_q) ||
                    c.code.toLowerCase().contains(_q) ||
                    c.instructorName.toLowerCase().contains(_q))
                .toList();
            if (list.isEmpty) return const EmptyView('No courses match.');
            return RefreshIndicator(
              onRefresh: () async {
                _reload();
                await _f;
              },
              child: ListView.builder(
                itemCount: list.length,
                itemBuilder: (context, i) {
                  final c = list[i];
                  final joined = d.enrolled.contains(c.id);
                  return Card(
                    margin: const EdgeInsets.symmetric(horizontal: 12, vertical: 4),
                    child: ListTile(
                      title: Text('${c.title} (${c.code})'),
                      subtitle: Text(
                          '${c.instructorName}  |  ${c.studentCount} students${c.description.isEmpty ? '' : '\n${c.description.split('\n').map((l) => l.trim()).firstWhere((l) => l.isNotEmpty && l.toLowerCase() != 'about this course', orElse: () => '')}'}'),
                      isThreeLine: c.description.isNotEmpty,
                      trailing: joined
                          ? const Chip(label: Text('Enrolled'))
                          : FilledButton(
                              key: Key('enroll_${c.id}'),
                              onPressed: _busy.contains(c.id) ? null : () => _enroll(c, d),
                              child: const Text('Enroll'),
                            ),
                    ),
                  );
                },
              ),
            );
          },
        ),
      ),
    ]);
  }
}

class _CatalogData {
  _CatalogData(this.all, this.enrolled);
  final List<Course> all;
  final Set<int> enrolled;
}

// ============================================================ My courses

class MyCoursesScreen extends StatefulWidget {
  const MyCoursesScreen({super.key});
  @override
  State<MyCoursesScreen> createState() => _MyCoursesScreenState();
}

class _MyCoursesScreenState extends State<MyCoursesScreen> {
  late Future<List<Course>> _f = api.courses();

  void _reload() => setState(() => _f = api.courses());

  @override
  Widget build(BuildContext context) {
    return FutureView<List<Course>>(
      future: _f,
      onRetry: _reload,
      builder: (context, list) => list.isEmpty
          ? const EmptyView('You are not enrolled in any course. Open the course catalog to join one.')
          : RefreshIndicator(
              onRefresh: () async {
                _reload();
                await _f;
              },
              child: ListView.builder(
                padding: const EdgeInsets.symmetric(vertical: 8),
                itemCount: list.length,
                itemBuilder: (context, i) {
                  final c = list[i];
                  return Card(
                    margin: const EdgeInsets.symmetric(horizontal: 12, vertical: 4),
                    child: ListTile(
                      leading: const IconBadge(Icons.menu_book),
                      title: Text('${c.title} (${c.code})'),
                      subtitle: Text(c.instructorName),
                      trailing: const Icon(Icons.chevron_right),
                      onTap: () => Navigator.push(
                          context, MaterialPageRoute(builder: (_) => StudentCourseScreen(course: c))),
                    ),
                  );
                },
              ),
            ),
    );
  }
}

class StudentCourseScreen extends StatelessWidget {
  const StudentCourseScreen({super.key, required this.course});
  final Course course;
  @override
  Widget build(BuildContext context) {
    return DefaultTabController(
      length: 6,
      child: Scaffold(
        appBar: AppBar(
          title: Text(course.title),
          bottom: const TabBar(isScrollable: true, tabs: [
            Tab(text: 'About'),
            Tab(text: 'Materials'),
            Tab(text: 'Quizzes'),
            Tab(text: 'Grades'),
            Tab(text: 'Ask AI'),
            Tab(text: 'Feedback'),
          ]),
        ),
        body: TabBarView(children: [
          CourseAboutTab(course: course),
          MaterialsTab(course: course, canManage: false),
          QuizzesTab(course: course, canManage: false),
          GradesTab(course: course, isStudent: true),
          ChatPanel(courseId: course.id),
          FeedbackTab(course: course, isStudent: true),
        ]),
      ),
    );
  }
}

// =============================================================== Check-in

class CheckInScreen extends StatefulWidget {
  const CheckInScreen({super.key});
  @override
  State<CheckInScreen> createState() => _CheckInScreenState();
}

class _CheckInScreenState extends State<CheckInScreen> {
  final _session = TextEditingController();
  final _code = TextEditingController();
  bool _busy = false;
  String? _ok;
  String? _err;

  Future<void> _submit() async {
    var sid = int.tryParse(_session.text.trim());
    var code = _code.text.trim();
    // Accept the text inside the QR code too: "<sessionId>:<code>".
    final m = RegExp(r'^(\d+):([0-9A-Za-z]+)$').firstMatch(code);
    if (m != null) {
      sid = int.parse(m.group(1)!);
      code = m.group(2)!;
    }
    if (sid == null || code.isEmpty) {
      setState(() {
        _ok = null;
        _err = 'Enter the session ID and the code shown on the instructor screen.';
      });
      return;
    }
    setState(() {
      _busy = true;
      _ok = null;
      _err = null;
    });
    try {
      final msg = await api.checkIn(sid, code);
      if (mounted) {
        setState(() => _ok = msg);
        _code.clear();
      }
    } catch (e) {
      if (mounted) setState(() => _err = errText(e));
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _scan() async {
    final value = await Navigator.push<String>(context, MaterialPageRoute(builder: (_) => const ScanScreen()));
    if (value == null || !mounted) return;
    final m = RegExp(r'^(\d+):([0-9A-Za-z]+)$').firstMatch(value);
    if (m == null) {
      setState(() {
        _ok = null;
        _err = 'That QR code is not an EduVerse attendance code. Scan the code on the instructor\'s screen.';
      });
      return;
    }
    _session.text = m.group(1)!;
    _code.text = m.group(2)!;
    await _submit();
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final scheme = theme.colorScheme;
    return Center(
      child: SingleChildScrollView(
        padding: const EdgeInsets.all(Gap.m),
        child: ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: 480),
          child: Card(
            margin: EdgeInsets.zero,
            child: Padding(
              padding: const EdgeInsets.all(Gap.l),
              child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                OpenSessionsCard(onPick: (id) => setState(() => _session.text = '$id')),

                Center(
                  child: CircleAvatar(
                    radius: 36,
                    backgroundColor: scheme.primaryContainer,
                    child: Icon(Icons.qr_code_scanner, size: 36, color: scheme.onPrimaryContainer),
                  ),
                ),
                const SizedBox(height: Gap.m),
                Text('Attendance check-in', style: theme.textTheme.titleLarge, textAlign: TextAlign.center),
                const SizedBox(height: Gap.s),
                Text(
                  cameraScanSupported
                      ? 'Scan the QR code on the instructor\'s screen, or type the session ID and the 12-character code. The code changes every 5 seconds.'
                      : 'Type the session ID and the 12-character code from the instructor\'s screen. The code changes every 5 seconds, so type it quickly.',
                  textAlign: TextAlign.center,
                  style: theme.textTheme.bodyMedium?.copyWith(color: scheme.onSurfaceVariant),
                ),
                const SizedBox(height: Gap.l),
                if (cameraScanSupported) ...[
                  FilledButton.icon(
                    key: const Key('scanButton'),
                    onPressed: _busy ? null : _scan,
                    icon: const Icon(Icons.camera_alt_outlined),
                    label: const Text('Scan QR code'),
                  ),
                  const SizedBox(height: Gap.m),
                  Row(children: [
                    const Expanded(child: Divider()),
                    Padding(
                      padding: const EdgeInsets.symmetric(horizontal: Gap.m),
                      child: Text('or type it', style: theme.textTheme.bodySmall),
                    ),
                    const Expanded(child: Divider()),
                  ]),
                  const SizedBox(height: Gap.m),
                ],
                TextField(
                  key: const Key('sessionIdField'),
                  controller: _session,
                  keyboardType: TextInputType.number,
                  decoration: const InputDecoration(labelText: 'Session ID', prefixIcon: Icon(Icons.tag)),
                ),
                const SizedBox(height: Gap.m),
                TextField(
                  key: const Key('codeField'),
                  controller: _code,
                  textCapitalization: TextCapitalization.characters,
                  onSubmitted: (_) => _submit(),
                  decoration: const InputDecoration(labelText: 'Code', prefixIcon: Icon(Icons.key_outlined)),
                ),
                const SizedBox(height: Gap.l),
                if (cameraScanSupported)
                  OutlinedButton(
                    key: const Key('checkInButton'),
                    onPressed: _busy ? null : _submit,
                    child: _busy
                        ? const SizedBox(height: 20, width: 20, child: CircularProgressIndicator(strokeWidth: 2))
                        : const Text('Check in'),
                  )
                else
                  FilledButton(
                    key: const Key('checkInButton'),
                    onPressed: _busy ? null : _submit,
                    child: _busy
                        ? SizedBox(
                            height: 20,
                            width: 20,
                            child: CircularProgressIndicator(strokeWidth: 2, color: scheme.onPrimary))
                        : const Text('Check in'),
                  ),
                if (_ok != null) ...[
                  const SizedBox(height: Gap.m),
                  Container(
                    padding: const EdgeInsets.all(Gap.m),
                    decoration: BoxDecoration(color: const Color(0xFFE6F4EA), borderRadius: BorderRadius.circular(12)),
                    child: Row(children: [
                      const Icon(Icons.check_circle, color: Color(0xFF1E7B34)),
                      const SizedBox(width: Gap.s + 4),
                      Expanded(
                          child: Text(_ok!, key: const Key('checkInOk'), style: const TextStyle(color: Color(0xFF14532D)))),
                    ]),
                  ),
                ],
                if (_err != null) ...[
                  const SizedBox(height: Gap.m),
                  Container(
                    padding: const EdgeInsets.all(Gap.m),
                    decoration: BoxDecoration(color: scheme.errorContainer, borderRadius: BorderRadius.circular(12)),
                    child: Row(children: [
                      Icon(Icons.error_outline, color: scheme.onErrorContainer),
                      const SizedBox(width: Gap.s + 4),
                      Expanded(
                          child: Text(_err!, key: const Key('checkInError'), style: TextStyle(color: scheme.onErrorContainer))),
                    ]),
                  ),
                ],
              ]),
            ),
          ),
        ),
      ),
    );
  }
}

// ======================================================== My attendance

class MyAttendanceScreen extends StatefulWidget {
  const MyAttendanceScreen({super.key});
  @override
  State<MyAttendanceScreen> createState() => _MyAttendanceScreenState();
}

class _MyAttendanceScreenState extends State<MyAttendanceScreen> {
  late Future<List<MyAttendance>> _f = api.myAttendance();

  void _reload() => setState(() => _f = api.myAttendance());

  @override
  Widget build(BuildContext context) {
    return FutureView<List<MyAttendance>>(
      future: _f,
      onRetry: _reload,
      builder: (context, list) => list.isEmpty
          ? const EmptyView('No attendance recorded yet.')
          : RefreshIndicator(
              onRefresh: () async {
                _reload();
                await _f;
              },
              child: ListView.builder(
                itemCount: list.length,
                itemBuilder: (context, i) => ListTile(
                  leading: const Icon(Icons.check_circle_outline, color: Colors.green),
                  title: Text(list[i].courseTitle),
                  subtitle: Text('Session #${list[i].sessionId}'),
                  trailing: Text(fmtDateTime(list[i].markedAt)),
                ),
              ),
            ),
    );
  }
}

// ============================================================ AI assistant

class AssistantScreen extends StatefulWidget {
  const AssistantScreen({super.key});
  @override
  State<AssistantScreen> createState() => _AssistantScreenState();
}

class _AssistantScreenState extends State<AssistantScreen> {
  late Future<List<Course>> _f = api.courses();
  int? _courseId;

  @override
  Widget build(BuildContext context) {
    return FutureView<List<Course>>(
      future: _f,
      onRetry: () => setState(() => _f = api.courses()),
      builder: (context, courses) {
        if (courses.isEmpty) {
          return const EmptyView('Enroll in a course first. The assistant answers using your course materials.');
        }
        _courseId ??= courses.first.id;
        return Column(children: [
          Padding(
            padding: const EdgeInsets.all(12),
            child: DropdownButtonFormField<int>(
              initialValue: _courseId,
              isExpanded: true,
              decoration: const InputDecoration(labelText: 'Course', isDense: true),
              items: [for (final c in courses) DropdownMenuItem(value: c.id, child: Text('${c.title} (${c.code})'))],
              onChanged: (v) => setState(() => _courseId = v),
            ),
          ),
          Expanded(child: ChatPanel(key: ValueKey(_courseId), courseId: _courseId!)),
        ]);
      },
    );
  }
}

class _ChatMsg {
  _ChatMsg(this.text, this.mine, {this.sources = const [], this.error = false});
  final String text;
  final bool mine;
  final List<String> sources;
  final bool error;
}

class ChatPanel extends StatefulWidget {
  const ChatPanel({super.key, required this.courseId});
  final int courseId;
  @override
  State<ChatPanel> createState() => _ChatPanelState();
}

class _ChatPanelState extends State<ChatPanel> {
  final _c = TextEditingController();
  final _scroll = ScrollController();
  final List<_ChatMsg> _msgs = [];
  bool _busy = false;

  Future<void> _send() async {
    final q = _c.text.trim();
    if (q.isEmpty || _busy) return;
    _c.clear();
    setState(() {
      _msgs.add(_ChatMsg(q, true));
      _busy = true;
    });
    try {
      final a = await api.ask(widget.courseId, q);
      if (mounted) setState(() => _msgs.add(_ChatMsg(a.answer, false, sources: a.materialsUsed)));
    } catch (e) {
      if (mounted) setState(() => _msgs.add(_ChatMsg(errText(e), false, error: true)));
    } finally {
      if (mounted) setState(() => _busy = false);
      await Future<void>.delayed(const Duration(milliseconds: 50));
      if (_scroll.hasClients) _scroll.jumpTo(_scroll.position.maxScrollExtent);
    }
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Column(children: [
      Expanded(
        child: _msgs.isEmpty
            ? const EmptyView('Ask anything about this course. Answers use the course materials.',
                icon: Icons.smart_toy_outlined)
            : ListView.builder(
                controller: _scroll,
                padding: const EdgeInsets.all(12),
                itemCount: _msgs.length + (_busy ? 1 : 0),
                itemBuilder: (context, i) {
                  if (i == _msgs.length) {
                    return const Align(
                        alignment: Alignment.centerLeft,
                        child: Padding(padding: EdgeInsets.all(8), child: Text('Thinking...')));
                  }
                  final m = _msgs[i];
                  return Align(
                    alignment: m.mine ? Alignment.centerRight : Alignment.centerLeft,
                    child: Container(
                      margin: const EdgeInsets.symmetric(vertical: 4),
                      padding: const EdgeInsets.all(12),
                      constraints: const BoxConstraints(maxWidth: 560),
                      decoration: BoxDecoration(
                        color: m.error
                            ? theme.colorScheme.errorContainer
                            : m.mine
                                ? theme.colorScheme.primaryContainer
                                : theme.colorScheme.surfaceContainerHighest,
                        borderRadius: BorderRadius.circular(16),
                      ),
                      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        SelectableText(m.text),
                        if (m.sources.isNotEmpty) ...[
                          const SizedBox(height: 6),
                          Text('Sources: ${m.sources.join(', ')}', style: theme.textTheme.bodySmall),
                        ],
                      ]),
                    ),
                  );
                },
              ),
      ),
      SafeArea(
        child: Padding(
          padding: const EdgeInsets.fromLTRB(12, 4, 12, 8),
          child: Row(children: [
            Expanded(
              child: TextField(
                key: const Key('askField'),
                controller: _c,
                minLines: 1,
                maxLines: 4,
                maxLength: 2000,
                onSubmitted: (_) => _send(),
                decoration: const InputDecoration(hintText: 'Ask a question', counterText: '', isDense: true),
              ),
            ),
            const SizedBox(width: 8),
            IconButton.filled(
              key: const Key('askSend'),
              onPressed: _busy ? null : _send,
              icon: const Icon(Icons.send),
            ),
          ]),
        ),
      ),
    ]);
  }
}

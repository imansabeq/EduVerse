import 'dart:async';

import 'package:material_ui/material_ui.dart';

import '../course_about.dart';
import 'package:qr_flutter/qr_flutter.dart';

import '../api.dart';
import '../models.dart';
import '../web_bridge.dart';
import '../theme.dart';
import '../widgets.dart';
import 'feedback_screens.dart';
import 'gradebook_screens.dart';
import 'course_tabs.dart';

class InstructorCoursesScreen extends StatefulWidget {
  const InstructorCoursesScreen({super.key});
  @override
  State<InstructorCoursesScreen> createState() => _InstructorCoursesScreenState();
}

class _InstructorCoursesScreenState extends State<InstructorCoursesScreen> {
  late Future<List<Course>> _f = api.courses();
  String _q = '';

  void _reload() => setState(() => _f = api.courses());

  @override
  Widget build(BuildContext context) {
    return Column(children: [
      Padding(
        padding: const EdgeInsets.fromLTRB(12, 12, 12, 8),
        child: TextField(
          decoration: const InputDecoration(
              hintText: 'Search courses', prefixIcon: Icon(Icons.search), isDense: true),
          onChanged: (v) => setState(() => _q = v.trim().toLowerCase()),
        ),
      ),
      Expanded(
        child: FutureView<List<Course>>(
          future: _f,
          onRetry: _reload,
          builder: (context, all) {
            final list = all
                .where((c) => _q.isEmpty || c.title.toLowerCase().contains(_q) || c.code.toLowerCase().contains(_q))
                .toList();
            if (list.isEmpty) return const EmptyView('No courses to show.');
            return RefreshIndicator(
              onRefresh: () async {
                _reload();
                await _f;
              },
              child: ListView.builder(
                itemCount: list.length,
                itemBuilder: (context, i) {
                  final c = list[i];
                  return Card(
                    margin: const EdgeInsets.symmetric(horizontal: 12, vertical: 4),
                    child: ListTile(
                      leading: const IconBadge(Icons.menu_book),
                      title: Text('${c.title} (${c.code})'),
                      subtitle: Text('${c.studentCount} students'),
                      trailing: const Icon(Icons.chevron_right),
                      onTap: () => Navigator.push(
                          context, MaterialPageRoute(builder: (_) => InstructorCourseScreen(course: c))),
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

class InstructorCourseScreen extends StatelessWidget {
  const InstructorCourseScreen({super.key, required this.course});
  final Course course;

  @override
  Widget build(BuildContext context) {
    return DefaultTabController(
      length: 8,
      child: Scaffold(
        appBar: AppBar(
          title: Text(course.title),
          bottom: const TabBar(isScrollable: true, tabs: [
            Tab(text: 'About'),
            Tab(text: 'Students'),
            Tab(text: 'Attendance'),
            Tab(text: 'Materials'),
            Tab(text: 'Quizzes'),
            Tab(text: 'Grades'),
            Tab(text: 'Report'),
            Tab(text: 'Feedback'),
          ]),
        ),
        body: TabBarView(children: [
          CourseAboutTab(course: course),
          StudentsTab(course: course),
          AttendanceTab(course: course),
          MaterialsTab(course: course, canManage: true),
          QuizzesTab(course: course, canManage: true),
          GradesTab(course: course, isStudent: false),
          ReportTab(course: course),
          FeedbackTab(course: course, isStudent: false),
        ]),
      ),
    );
  }
}

// ============================================================== Students

class StudentsTab extends StatefulWidget {
  const StudentsTab({super.key, required this.course});
  final Course course;
  @override
  State<StudentsTab> createState() => _StudentsTabState();
}

class _StudentsTabState extends State<StudentsTab> {
  late Future<List<AppUser>> _f = api.courseStudents(widget.course.id);

  void _reload() => setState(() => _f = api.courseStudents(widget.course.id));

  Future<void> _add(List<AppUser> enrolled) async {
    List<AppUser> everyone;
    try {
      everyone = await api.users(role: 'Student');
    } catch (e) {
      if (mounted) snack(context, errText(e), error: true);
      return;
    }
    final ids = enrolled.map((e) => e.id).toSet();
    final candidates = everyone.where((u) => !ids.contains(u.id)).toList();
    if (!mounted) return;
    if (candidates.isEmpty) return snack(context, 'Every student is already enrolled.');
    final picked = await showDialog<AppUser>(
      context: context,
      builder: (ctx) {
        var q = '';
        return StatefulBuilder(builder: (ctx, setS) {
          final shown = candidates
              .where((u) => q.isEmpty || u.fullName.toLowerCase().contains(q) || u.email.toLowerCase().contains(q))
              .toList();
          return AlertDialog(
            title: const Text('Add a student'),
            content: SizedBox(
              width: 400,
              height: 360,
              child: Column(children: [
                TextField(
                  decoration: const InputDecoration(hintText: 'Search', prefixIcon: Icon(Icons.search), isDense: true),
                  onChanged: (v) => setS(() => q = v.trim().toLowerCase()),
                ),
                Expanded(
                  child: ListView(children: [
                    for (final u in shown)
                      ListTile(title: Text(u.fullName), subtitle: Text(u.email), onTap: () => Navigator.pop(ctx, u)),
                  ]),
                ),
              ]),
            ),
            actions: [TextButton(onPressed: () => Navigator.pop(ctx), child: const Text('Cancel'))],
          );
        });
      },
    );
    if (picked == null || !mounted) return;
    try {
      await api.addStudent(widget.course.id, picked.id);
      if (mounted) snack(context, '${picked.fullName} enrolled.');
      _reload();
    } catch (e) {
      if (mounted) snack(context, errText(e), error: true);
    }
  }

  Future<void> _remove(AppUser u) async {
    if (!await confirm(context, 'Remove student?', 'Remove ${u.fullName} from this course?', action: 'Remove')) return;
    try {
      await api.removeStudent(widget.course.id, u.id);
      if (mounted) snack(context, '${u.fullName} removed.');
      _reload();
    } catch (e) {
      if (mounted) snack(context, errText(e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    return FutureView<List<AppUser>>(
      future: _f,
      onRetry: _reload,
      builder: (context, list) => Scaffold(
        floatingActionButton: FloatingActionButton.extended(
          key: const Key('addStudent'),
          onPressed: () => _add(list),
          icon: const Icon(Icons.person_add),
          label: const Text('Add student'),
        ),
        body: list.isEmpty
            ? const EmptyView('No students enrolled yet.')
            : ListView.builder(
                padding: const EdgeInsets.only(bottom: 88),
                itemCount: list.length,
                itemBuilder: (context, i) => ListTile(
                  leading: InitialBadge(list[i].fullName),
                  title: Text(list[i].fullName),
                  subtitle: Text(list[i].email),
                  trailing: IconButton(
                    tooltip: 'Remove',
                    icon: const Icon(Icons.person_remove_outlined),
                    onPressed: () => _remove(list[i]),
                  ),
                ),
              ),
      ),
    );
  }
}

// ============================================================ Attendance

class AttendanceTab extends StatefulWidget {
  const AttendanceTab({super.key, required this.course});
  final Course course;
  @override
  State<AttendanceTab> createState() => _AttendanceTabState();
}

class _StartRequest {
  final int minutes;
  final String location;
  const _StartRequest(this.minutes, this.location);
}

class _AttendanceTabState extends State<AttendanceTab> {
  late Future<List<SessionInfo>> _f = api.sessions(widget.course.id);

  void _reload() => setState(() => _f = api.sessions(widget.course.id));

    Future<void> _start() async {
    final c = TextEditingController(text: '90');
    final loc = TextEditingController();
    final req = await showDialog<_StartRequest>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Start attendance session'),
        content: Column(mainAxisSize: MainAxisSize.min, children: [
          TextField(
            key: const Key('durationField'),
            controller: c,
            keyboardType: TextInputType.number,
            decoration: const InputDecoration(labelText: 'Duration in minutes (1-600)'),
          ),
          const SizedBox(height: Gap.m),
          TextField(
            key: const Key('locationField'),
            controller: loc,
            textCapitalization: TextCapitalization.words,
            decoration: const InputDecoration(
              labelText: 'Lecture location (optional)',
              hintText: 'Room B204, Building 3',
            ),
          ),
        ]),
        actions: [
          TextButton(onPressed: () => Navigator.pop(ctx), child: const Text('Cancel')),
          FilledButton(
            onPressed: () {
              final v = int.tryParse(c.text.trim());
              if (v == null || v < 1 || v > 600) return;
              Navigator.pop(ctx, _StartRequest(v, loc.text.trim()));
            },
            child: const Text('Start'),
          ),
        ],
      ),
    );
    if (req == null || !mounted) return;
    try {
      final s = await api.startSession(widget.course.id, req.minutes, req.location);
      if (!mounted) return;
      await Navigator.push(
          context,
          MaterialPageRoute(
              builder: (_) => LiveQrScreen(
                  sessionId: s.sessionId,
                  courseTitle: widget.course.title,
                  firstToken: s.token,
                  location: req.location)));
      _reload();
    } catch (e) {
      if (mounted) snack(context, errText(e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    return FutureView<List<SessionInfo>>(
      future: _f,
      onRetry: _reload,
      builder: (context, list) => Scaffold(
        floatingActionButton: FloatingActionButton.extended(
          key: const Key('startSession'),
          onPressed: _start,
          icon: const Icon(Icons.qr_code_2),
          label: const Text('Start session'),
        ),
        body: list.isEmpty
            ? EmptyView('No sessions yet. Start one to take attendance.',
                icon: Icons.event_available_outlined,
                actionLabel: 'Start session',
                actionIcon: Icons.qr_code_2,
                onAction: _start)
            : RefreshIndicator(
                onRefresh: () async {
                  _reload();
                  await _f;
                },
                child: ListView.builder(
                  padding: const EdgeInsets.only(bottom: 88),
                  itemCount: list.length,
                  itemBuilder: (context, i) {
                    final s = list[i];
                    return ListTile(
                      leading: Icon(s.isActive ? Icons.radio_button_checked : Icons.check_circle_outline,
                          color: s.isActive ? Colors.green : null),
                      title: Text('Session #${s.id}${s.isActive ? '  (live)' : ''}'),
                                            subtitle: Text('${fmtDateTime(s.startsAt)}${s.location.isEmpty ? '' : '  \u00b7  ${s.location}'}\n${s.presentCount} of ${s.enrolledCount} present'),
                      isThreeLine: true,
                      trailing: const Icon(Icons.chevron_right),
                      onTap: () async {
                        await Navigator.push(
                            context, MaterialPageRoute(builder: (_) => SessionRecordsScreen(session: s)));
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

class SessionRecordsScreen extends StatefulWidget {
  const SessionRecordsScreen({super.key, required this.session});
  final SessionInfo session;
  @override
  State<SessionRecordsScreen> createState() => _SessionRecordsScreenState();
}

class _SessionRecordsScreenState extends State<SessionRecordsScreen> {
  late Future<List<AttendanceRecord>> _f = api.sessionRecords(widget.session.id);
  late bool _active = widget.session.isActive && widget.session.expiresAt.isAfter(DateTime.now());

  void _reload() => setState(() => _f = api.sessionRecords(widget.session.id));

  Future<void> _close() async {
    if (!await confirm(context, 'Close session?', 'Students will no longer be able to check in.', action: 'Close')) {
      return;
    }
    try {
      await api.closeSession(widget.session.id);
      if (!mounted) return;
      setState(() => _active = false);
      snack(context, 'Session closed.');
    } catch (e) {
      if (mounted) snack(context, errText(e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = widget.session;
    return Scaffold(
      appBar: AppBar(title: Text('Session #${s.id}'), actions: [
        if (_active)
          IconButton(
            tooltip: 'Show QR',
            icon: const Icon(Icons.qr_code_2),
            onPressed: () async {
              await Navigator.push(
                  context,
                  MaterialPageRoute(
                      builder: (_) => LiveQrScreen(sessionId: s.id, courseTitle: s.courseTitle)));
              _reload();
            },
          ),
        if (_active) IconButton(tooltip: 'Close session', icon: const Icon(Icons.stop_circle_outlined), onPressed: _close),
      ]),
      body: FutureView<List<AttendanceRecord>>(
        future: _f,
        onRetry: _reload,
        builder: (context, list) => Column(children: [
          ListTile(
            title: Text(s.courseTitle),
            subtitle: Text('Started ${fmtDateTime(s.startsAt)}  |  ${_active ? 'live' : 'closed'}'),
            trailing: Text('${list.length} / ${s.enrolledCount}'),
          ),
          const Divider(height: 1),
          Expanded(
            child: list.isEmpty
                ? const EmptyView('Nobody has checked in yet.')
                : RefreshIndicator(
                    onRefresh: () async {
                      _reload();
                      await _f;
                    },
                    child: ListView.builder(
                      itemCount: list.length,
                      itemBuilder: (context, i) => ListTile(
                        leading: Text('${i + 1}'),
                        title: Text(list[i].studentName),
                        trailing: Text(fmtDateTime(list[i].markedAt)),
                      ),
                    ),
                  ),
          ),
        ]),
      ),
    );
  }
}

/// Live QR screen. It asks the server for the current code every second (the
/// code itself changes every 5 seconds) and redraws the QR when it changes.
class LiveQrScreen extends StatefulWidget {
    const LiveQrScreen({super.key, required this.sessionId, required this.courseTitle, this.firstToken, this.location = ''});
  final int sessionId;
  final String courseTitle;
  final String? firstToken;
  final String location;
  @override
  State<LiveQrScreen> createState() => _LiveQrScreenState();
}

class _LiveQrScreenState extends State<LiveQrScreen> {
  Timer? _timer;
  String? _token;
  double _remaining = 0;
  int? _present;
  bool _ended = false;
  String? _error;
  int _tick = 0;
  bool _polling = false;

  @override
  void initState() {
    super.initState();
    _token = widget.firstToken;
    _poll();
    _timer = Timer.periodic(const Duration(seconds: 1), (_) => _poll());
  }

  @override
  void dispose() {
    _timer?.cancel();
    super.dispose();
  }

  Future<void> _poll() async {
    if (_polling || _ended || !mounted) return;
    _polling = true;
    try {
      final t = await api.sessionToken(widget.sessionId);
      _tick++;
      if (_tick % 5 == 1) {
        try {
          final r = await api.sessionRecords(widget.sessionId);
          _present = r.length;
        } catch (_) {}
      }
      if (!mounted) return;
      setState(() {
        _token = t.token;
        _remaining = t.secondsRemaining;
        _error = null;
      });
    } on ApiException catch (e) {
      if (!mounted) return;
      if (e.status == 410 || e.status == 404) {
        _timer?.cancel();
        setState(() {
          _ended = true;
          _error = null;
        });
      } else if (e.status == 401) {
        _timer?.cancel();
      } else {
        setState(() => _error = e.message);
      }
    } finally {
      _polling = false;
    }
  }

  Future<void> _close() async {
    if (!await confirm(context, 'Close session?', 'Students will no longer be able to check in.', action: 'Close')) {
      return;
    }
    try {
      await api.closeSession(widget.sessionId);
      _timer?.cancel();
      if (mounted) setState(() => _ended = true);
    } catch (e) {
      if (mounted) snack(context, errText(e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final scheme = theme.colorScheme;
    return Scaffold(
      appBar: AppBar(title: Text('Live QR  |  #${widget.sessionId}')),
      body: Center(
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(Gap.l),
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 520),
            child: _ended
                ? Card(
                    margin: EdgeInsets.zero,
                    child: Padding(
                      padding: const EdgeInsets.all(Gap.l + Gap.s),
                      child: Column(mainAxisSize: MainAxisSize.min, children: [
                        const Icon(Icons.check_circle, size: 72, color: Color(0xFF1E7B34)),
                        const SizedBox(height: Gap.m),
                        Text('This session has ended.', style: theme.textTheme.titleLarge),
                        if (_present != null) ...[
                          const SizedBox(height: Gap.s),
                          Text('$_present students checked in.'),
                        ],
                        const SizedBox(height: Gap.l),
                        FilledButton(onPressed: () => Navigator.pop(context), child: const Text('Back')),
                      ]),
                    ),
                  )
                : Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                    Text(widget.courseTitle, textAlign: TextAlign.center, style: theme.textTheme.headlineSmall),
                    const SizedBox(height: Gap.s),
                    Wrap(alignment: WrapAlignment.center, spacing: Gap.s, children: [
                                            Chip(
                        avatar: const Icon(Icons.tag, size: 16),
                        label: Text('Session ${widget.sessionId}'),
                      ),
                      if (widget.location.isNotEmpty)
                        Chip(
                          key: const Key('locationChip'),
                          avatar: const Icon(Icons.place_outlined, size: 16),
                          label: Text(widget.location),
                        ),
                      Chip(
                        key: const Key('checkedInChip'),
                        avatar: const Icon(Icons.people_outline, size: 16),
                        label: Text('Checked in: ${_present ?? 0}'),
                      ),
                    ]),
                    const SizedBox(height: Gap.m),
                    Container(
                      padding: const EdgeInsets.all(Gap.l),
                      decoration: BoxDecoration(
                        color: Colors.white,
                        borderRadius: BorderRadius.circular(24),
                        border: Border.all(color: scheme.outlineVariant),
                        boxShadow: const [BoxShadow(color: Color(0x14000000), blurRadius: 24, offset: Offset(0, 8))],
                      ),
                      child: Column(children: [
                        if (_token == null)
                          const SizedBox(height: 280, child: Center(child: CircularProgressIndicator()))
                        else
                          QrImageView(
                            key: const Key('qrImage'),
                            data: '${widget.sessionId}:$_token',
                            size: 280,
                            backgroundColor: Colors.white,
                          ),
                        const SizedBox(height: Gap.m),
                        Text(_token ?? '-',
                            key: const Key('tokenText'),
                            style: theme.textTheme.headlineMedium
                                ?.copyWith(letterSpacing: 4, fontFamily: 'monospace', color: Colors.black87)),
                        const SizedBox(height: Gap.m),
                        ClipRRect(
                          borderRadius: BorderRadius.circular(4),
                          child: LinearProgressIndicator(value: (_remaining / 5).clamp(0.0, 1.0), minHeight: 8),
                        ),
                        const SizedBox(height: Gap.s),
                        Text('New code in ${_remaining.ceil()} s',
                            style: theme.textTheme.bodyMedium?.copyWith(color: Colors.black54)),
                      ]),
                    ),
                    if (_error != null) ...[
                      const SizedBox(height: Gap.m),
                      ErrorBanner(_error!),
                    ],
                    const SizedBox(height: Gap.m),
                    Text(
                      'Students scan this code with the app, or type the session ID and code.',
                      textAlign: TextAlign.center,
                      style: theme.textTheme.bodyMedium?.copyWith(color: scheme.onSurfaceVariant),
                    ),
                    const SizedBox(height: Gap.m),
                    OutlinedButton.icon(
                      onPressed: _close,
                      icon: const Icon(Icons.stop_circle_outlined),
                      label: const Text('Close session'),
                    ),
                  ]),
          ),
        ),
      ),
    );
  }
}

// =============================================================== Report

class ReportTab extends StatefulWidget {
  const ReportTab({super.key, required this.course});
  final Course course;
  @override
  State<ReportTab> createState() => _ReportTabState();
}

class _ReportTabState extends State<ReportTab> {
  late Future<_Report> _f = _load();

  void _reload() => setState(() => _f = _load());

  Future<_Report> _load() async {
    final id = widget.course.id;
    if (WebBridge.supported) {
      try {
        final r = await api.web.courseReport(id);
        return _Report(r.subtitle, const ['#', 'Student', 'Email', 'Attendance', 'Attendance %', 'Quizzes', 'Quiz avg %'], r.rows, true);
      } on NeedPasswordException {
        if (!mounted) rethrow;
        final pw = await askPassword(context);
        if (pw == null) throw const ApiException(0, 'Password needed to load the full report. Pull to retry.');
        api.sessionPassword = pw;
        api.web.reset();
        final r = await api.web.courseReport(id);
        return _Report(r.subtitle, const ['#', 'Student', 'Email', 'Attendance', 'Attendance %', 'Quizzes', 'Quiz avg %'], r.rows, true);
      }
    }
    // Browser build: attendance-only report computed from the API.
    final students = await api.courseStudents(id);
    final sessions = await api.sessions(id);
    final counts = <int, int>{};
    for (final s in sessions) {
      for (final r in await api.sessionRecords(s.id)) {
        counts[r.studentId] = (counts[r.studentId] ?? 0) + 1;
      }
    }
    final rows = <List<String>>[];
    for (var i = 0; i < students.length; i++) {
      final a = counts[students[i].id] ?? 0;
      final pct = sessions.isEmpty ? 0.0 : (a * 1000 / sessions.length).round() / 10;
      rows.add(['${i + 1}', students[i].fullName, students[i].email, '$a / ${sessions.length}', '$pct%']);
    }
    return _Report('${sessions.length} sessions, ${students.length} students (quiz columns need the Android or Linux app)',
        const ['#', 'Student', 'Email', 'Attendance', 'Attendance %'], rows, false);
  }

  @override
  Widget build(BuildContext context) {
    return FutureView<_Report>(
      future: _f,
      onRetry: _reload,
      builder: (context, r) => RefreshIndicator(
        onRefresh: () async {
          _reload();
          await _f;
        },
        child: ListView(padding: const EdgeInsets.all(12), children: [
          Text(widget.course.title, style: Theme.of(context).textTheme.titleLarge),
          Text(r.subtitle),
          const SizedBox(height: 12),
          if (r.rows.isEmpty) const EmptyView('No students are enrolled in this course.') else DataGrid(headers: r.headers, rows: r.rows),
        ]),
      ),
    );
  }
}

class _Report {
  _Report(this.subtitle, this.headers, this.rows, this.full);
  final String subtitle;
  final List<String> headers;
  final List<List<String>> rows;
  final bool full;
}

import 'package:material_ui/material_ui.dart';

import '../theme.dart';
import '../widgets.dart';

String _n(dynamic v) {
  if (v is double) return v == v.roundToDouble() ? v.toInt().toString() : v.toString();
  return '${v ?? 0}';
}

class DashboardView extends StatefulWidget {
  const DashboardView({super.key, required this.role});
  final String role;
  @override
  State<DashboardView> createState() => _DashboardViewState();
}

class _DashboardViewState extends State<DashboardView> {
  late Future<Map<String, dynamic>> _f = api.dashboard(widget.role);

  void _reload() => setState(() => _f = api.dashboard(widget.role));

  @override
  Widget build(BuildContext context) {
    return FutureView<Map<String, dynamic>>(
      future: _f,
      onRetry: _reload,
      builder: (context, d) => RefreshIndicator(
        onRefresh: () async {
          _reload();
          await _f;
        },
        child: ListView(
          padding: const EdgeInsets.all(Gap.m),
          physics: const AlwaysScrollableScrollPhysics(),
          children: [
            _hero(context),
            const SizedBox(height: Gap.m),
            ..._body(context, d),
            const SizedBox(height: Gap.l),
          ],
        ),
      ),
    );
  }

  Widget _hero(BuildContext context) {
    final tt = Theme.of(context).textTheme;
    return Container(
      padding: const EdgeInsets.all(Gap.l),
      clipBehavior: Clip.antiAlias,
      decoration: BoxDecoration(
        gradient: kHeroGradient,
        borderRadius: BorderRadius.circular(22),
        boxShadow: const [BoxShadow(color: Color(0x404F46E5), blurRadius: 24, offset: Offset(0, 10))],
      ),
      child: Stack(children: [
        Positioned(
          right: -40,
          top: -50,
          child: Container(
            width: 140,
            height: 140,
            decoration: BoxDecoration(shape: BoxShape.circle, color: Colors.white.withValues(alpha: 0.12)),
          ),
        ),
        Row(children: [
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text('Welcome back,',
                  style: tt.bodyMedium?.copyWith(color: Colors.white.withValues(alpha: 0.85))),
              const SizedBox(height: 2),
              Text(api.user!.fullName,
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  style: tt.headlineSmall?.copyWith(color: Colors.white)),
              const SizedBox(height: Gap.s),
              Text('Here is your ${widget.role.toLowerCase()} overview.',
                  style: tt.bodyMedium?.copyWith(color: Colors.white.withValues(alpha: 0.85))),
            ]),
          ),
          Container(
            padding: const EdgeInsets.all(12),
            decoration: BoxDecoration(color: Colors.white.withValues(alpha: 0.18), borderRadius: BorderRadius.circular(16)),
            child: const Icon(Icons.insights, size: 30, color: Colors.white),
          ),
        ]),
      ]),
    );
  }

  Widget _rate(dynamic v) {
    final n = (v is num) ? v.toDouble() : double.tryParse('$v') ?? 0;
    return Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.end, children: [
      Text('${_n(v)}%', style: Theme.of(context).textTheme.titleMedium),
      const SizedBox(height: 4),
      SizedBox(
        width: 72,
        child: ClipRRect(
          borderRadius: BorderRadius.circular(4),
          child: LinearProgressIndicator(value: (n / 100).clamp(0.0, 1.0), minHeight: 6),
        ),
      ),
    ]);
  }

  Widget _empty(String text, IconData icon) => Card(
        margin: EdgeInsets.zero,
        child: Padding(
          padding: const EdgeInsets.all(Gap.l),
          child: Row(children: [
            Icon(icon, color: Theme.of(context).colorScheme.onSurfaceVariant),
            const SizedBox(width: Gap.m),
            Expanded(child: Text(text)),
          ]),
        ),
      );

  List<Widget> _body(BuildContext context, Map<String, dynamic> d) {
    switch (widget.role) {
      case 'Admin':
        return [
          StatGrid([
            StatCard('Users', _n(d['totalUsers']), icon: Icons.people),
            StatCard('Admins', _n(d['admins']), icon: Icons.admin_panel_settings),
            StatCard('Instructors', _n(d['instructors']), icon: Icons.co_present),
            StatCard('Students', _n(d['students']), icon: Icons.school),
            StatCard('Courses', _n(d['totalCourses']), icon: Icons.menu_book),
            StatCard('Enrollments', _n(d['totalEnrollments']), icon: Icons.how_to_reg),
            StatCard('Materials', _n(d['totalMaterials']), icon: Icons.folder),
            StatCard('Quizzes', _n(d['totalQuizzes']), icon: Icons.quiz),
            StatCard('Attendance sessions', _n(d['attendanceSessions']), icon: Icons.event),
            StatCard('Check-ins', _n(d['checkIns']), icon: Icons.check_circle),
            StatCard('Attendance rate', '${_n(d['attendanceRatePercent'])}%', icon: Icons.percent),
          ]),
        ];
      case 'Instructor':
        final courses = (d['courses'] as List? ?? const []).cast<Map<String, dynamic>>();
        return [
          StatGrid([
            StatCard('Courses', _n(d['courseCount']), icon: Icons.menu_book),
            StatCard('Students', _n(d['totalStudents']), icon: Icons.school),
            StatCard('Sessions', _n(d['totalSessions']), icon: Icons.event),
            StatCard('Materials', _n(d['totalMaterials']), icon: Icons.folder),
            StatCard('Quizzes', _n(d['totalQuizzes']), icon: Icons.quiz),
            StatCard('Attendance rate', '${_n(d['overallAttendanceRatePercent'])}%', icon: Icons.percent),
          ]),
          const SectionTitle('Attendance by course'),
          if (courses.isEmpty) _empty('No courses yet.', Icons.menu_book_outlined),
          for (final c in courses)
            Card(
              margin: const EdgeInsets.symmetric(vertical: Gap.s / 2),
              clipBehavior: Clip.antiAlias,
              child: ExpansionTile(
                shape: const Border(),
                collapsedShape: const Border(),
                title: Text('${c['title']} (${c['code']})'),
                subtitle: Text('${_n(c['studentCount'])} students, ${((c['sessions'] as List?) ?? const []).length} sessions'),
                children: [
                  for (final s in ((c['sessions'] as List?) ?? const []).cast<Map<String, dynamic>>())
                    ListTile(
                      dense: true,
                      title: Text('Session #${s['sessionId']}${s['isActive'] == true ? '  (live)' : ''}'),
                      subtitle: Text('${_n(s['present'])} / ${_n(s['enrolled'])} present'),
                      trailing: _rate(s['ratePercent']),
                    ),
                ],
              ),
            ),
        ];
      default:
        final q = (d['quizzes'] as Map<String, dynamic>?) ?? const {};
        final courses = (d['courses'] as List? ?? const []).cast<Map<String, dynamic>>();
        final attempts = (q['attempts'] as List? ?? const []).cast<Map<String, dynamic>>();
        return [
          StatGrid([
            StatCard('Enrolled courses', _n(d['enrolledCourseCount']), icon: Icons.menu_book),
            StatCard('Sessions held', _n(d['totalSessionsHeld']), icon: Icons.event),
            StatCard('Attended', _n(d['totalAttended']), icon: Icons.check_circle),
            StatCard('Attendance rate', '${_n(d['overallAttendanceRatePercent'])}%', icon: Icons.percent),
            StatCard('Quizzes available', _n(q['available']), icon: Icons.quiz),
            StatCard('Quizzes taken', _n(q['attempted']), icon: Icons.task_alt),
            StatCard('Average score', '${_n(q['averageScorePercent'])}%', icon: Icons.grade),
          ]),
          const SectionTitle('My courses'),
          if (courses.isEmpty) _empty('You are not enrolled in any course yet.', Icons.menu_book_outlined),
          for (final c in courses)
            Card(
              margin: const EdgeInsets.symmetric(vertical: Gap.s / 2),
              child: ListTile(
                title: Text('${c['title']} (${c['code']})'),
                subtitle: Text('Attended ${_n(c['attended'])} of ${_n(c['sessionsHeld'])} sessions'),
                trailing: _rate(c['ratePercent']),
              ),
            ),
          const SectionTitle('Quiz attempts'),
          if (attempts.isEmpty) _empty('No quiz attempts yet.', Icons.quiz_outlined),
          for (final a in attempts)
            Card(
              margin: const EdgeInsets.symmetric(vertical: Gap.s / 2),
              child: ListTile(
                leading: const Icon(Icons.task_alt),
                title: Text('${a['quizTitle']}'),
                trailing: Text('${_n(a['score'])} / ${_n(a['total'])}'),
              ),
            ),
        ];
    }
  }
}

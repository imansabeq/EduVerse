import 'dart:convert';

import 'package:http/http.dart' as http;
import 'package:material_ui/material_ui.dart';

import '../models.dart';
import '../theme.dart';
import '../widgets.dart';

// Course calendar. Uses /api/calendar/* with the logged-in token.

Map<String, String> _calHeaders() => {
      'Authorization': 'Bearer ${api.token ?? ''}',
      'Content-Type': 'application/json',
      'Accept': 'application/json',
    };

String _calError(http.Response res) {
  try {
    final j = jsonDecode(utf8.decode(res.bodyBytes));
    if (j is Map && (j['detail'] ?? j['title']) != null) return (j['detail'] ?? j['title']).toString();
  } catch (_) {}
  return 'Request failed (HTTP ${res.statusCode}).';
}

Future<List<Map<String, dynamic>>> _calLoad() async {
  final res = await http.get(Uri.parse('${api.baseUrl}/api/calendar/my'), headers: _calHeaders());
  if (res.statusCode < 200 || res.statusCode >= 300) throw Exception(_calError(res));
  final j = jsonDecode(utf8.decode(res.bodyBytes));
  return (j as List).map((e) => (e as Map).cast<String, dynamic>()).toList();
}

String _two2(int n) => n.toString().padLeft(2, '0');
const _days = ['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun'];
const _months = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

String _when(DateTime s, DateTime e) {
  final day = '${_days[s.weekday - 1]} ${s.day} ${_months[s.month - 1]}';
  final t = '${_two2(s.hour)}:${_two2(s.minute)}';
  if (e.isAfter(s)) return '$day, $t - ${_two2(e.hour)}:${_two2(e.minute)}';
  return '$day, $t';
}

Color _kindColor(String t) => t == 'exam' ? kRose : (t == 'deadline' ? kGold : kAccent);
IconData _kindIcon(String t) =>
    t == 'exam' ? Icons.assignment_outlined : (t == 'deadline' ? Icons.flag_outlined : Icons.co_present_outlined);
String _kindLabel(String t) => t == 'exam' ? 'Exam' : (t == 'deadline' ? 'Deadline' : 'Lecture');

class CourseCalendarScreen extends StatefulWidget {
  const CourseCalendarScreen({super.key});
  @override
  State<CourseCalendarScreen> createState() => _CourseCalendarScreenState();
}

class _CourseCalendarScreenState extends State<CourseCalendarScreen> {
  late Future<List<Map<String, dynamic>>> _f = _calLoad();
  String _type = '';
  String _course = '';

  bool get _canAdd => api.user?.role == 'Instructor';

  void _reload() => setState(() => _f = _calLoad());

  Future<void> _delete(Map<String, dynamic> e) async {
    final ok = await confirm(context, 'Remove this event?', '${e['title']} will disappear for every student.', action: 'Remove');
    if (!ok || !mounted) return;
    try {
      final res = await http.delete(Uri.parse('${api.baseUrl}/api/calendar/${e['id']}'), headers: _calHeaders());
      if (res.statusCode < 200 || res.statusCode >= 300) throw Exception(_calError(res));
      if (mounted) snack(context, 'Removed from the calendar.');
      _reload();
    } catch (err) {
      if (mounted) snack(context, err.toString().replaceFirst('Exception: ', ''), error: true);
    }
  }

  Future<void> _add() async {
    List<Course> courses;
    try {
      courses = await api.courses();
    } catch (err) {
      if (mounted) snack(context, 'Could not load your courses.', error: true);
      return;
    }
    if (!mounted) return;
    if (courses.isEmpty) return snack(context, 'You have no courses yet.');
    final added = await showDialog<bool>(context: context, builder: (_) => _AddEventDialog(courses: courses));
    if (added == true) {
      if (mounted) snack(context, 'Added to the calendar.');
      _reload();
    }
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Scaffold(
      backgroundColor: Colors.transparent,
      floatingActionButton: _canAdd
          ? FloatingActionButton.extended(
              key: const Key('addEventButton'),
              onPressed: _add,
              icon: const Icon(Icons.add),
              label: const Text('Add event'),
            )
          : null,
      body: FutureView<List<Map<String, dynamic>>>(
        future: _f,
        onRetry: _reload,
        builder: (context, all) {
          final now = DateTime.now();
          final courses = <String>{for (final e in all) (e['courseCode'] ?? '').toString()}.toList()..sort();
          final list = all.where((e) {
            if (_type.isNotEmpty && e['type'] != _type) return false;
            if (_course.isNotEmpty && e['courseCode'] != _course) return false;
            return true;
          }).toList();
          final upcoming = list.where((e) => !parseDate(e['startsAt']).isBefore(now)).toList();
          final past = list.where((e) => parseDate(e['startsAt']).isBefore(now)).toList().reversed.toList();
          Widget chip(String label, String value, String current, void Function(String) set) => Padding(
                padding: const EdgeInsets.only(right: 6),
                child: ChoiceChip(
                  label: Text(label),
                  selected: current == value,
                  onSelected: (_) => set(value),
                ),
              );
          Widget card(Map<String, dynamic> e, {bool dim = false}) {
            final type = (e['type'] ?? 'lecture').toString();
            final s = parseDate(e['startsAt']);
            final en = parseDate(e['endsAt']);
            final room = (e['location'] ?? '').toString();
            final note = (e['notes'] ?? '').toString();
            final tone = _kindColor(type);
            return Opacity(
              opacity: dim ? 0.6 : 1,
              child: Card(
                key: Key('event${e['id']}'),
                margin: const EdgeInsets.symmetric(horizontal: 12, vertical: 4),
                child: ListTile(
                  leading: IconBadge(_kindIcon(type), tone: tone),
                  title: Text('${e['title']}', style: const TextStyle(fontWeight: FontWeight.w700)),
                  subtitle: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Text('${_kindLabel(type)}  \u00b7  ${e['courseCode']}', style: TextStyle(color: tone, fontWeight: FontWeight.w600)),
                    Text(_when(s, en)),
                    if (room.isNotEmpty) Text(room),
                    if (note.isNotEmpty) Text(note, style: theme.textTheme.bodySmall?.copyWith(color: kMuted)),
                  ]),
                  isThreeLine: true,
                  trailing: e['canManage'] == true
                      ? IconButton(
                          tooltip: 'Remove',
                          icon: const Icon(Icons.delete_outline),
                          onPressed: () => _delete(e),
                        )
                      : null,
                ),
              ),
            );
          }

          return RefreshIndicator(
            onRefresh: () async {
              _reload();
              await _f;
            },
            child: ListView(
              padding: const EdgeInsets.only(top: 8, bottom: 90),
              children: [
                SingleChildScrollView(
                  scrollDirection: Axis.horizontal,
                  padding: const EdgeInsets.symmetric(horizontal: 12),
                  child: Row(children: [
                    chip('Everything', '', _type, (v) => setState(() => _type = v)),
                    chip('Lectures', 'lecture', _type, (v) => setState(() => _type = v)),
                    chip('Exams', 'exam', _type, (v) => setState(() => _type = v)),
                    chip('Deadlines', 'deadline', _type, (v) => setState(() => _type = v)),
                  ]),
                ),
                if (courses.length > 1)
                  SingleChildScrollView(
                    scrollDirection: Axis.horizontal,
                    padding: const EdgeInsets.fromLTRB(12, 4, 12, 0),
                    child: Row(children: [
                      chip('All courses', '', _course, (v) => setState(() => _course = v)),
                      for (final c in courses) chip(c, c, _course, (v) => setState(() => _course = v)),
                    ]),
                  ),
                const SectionTitle('Coming up'),
                if (upcoming.isEmpty)
                  const Padding(padding: EdgeInsets.all(Gap.m), child: Text('Nothing coming up here.')),
                for (final e in upcoming) card(e),
                if (past.isNotEmpty) ...[
                  const SectionTitle('Past'),
                  for (final e in past.take(10)) card(e, dim: true),
                ],
              ],
            ),
          );
        },
      ),
    );
  }
}

class _AddEventDialog extends StatefulWidget {
  const _AddEventDialog({required this.courses});
  final List<Course> courses;
  @override
  State<_AddEventDialog> createState() => _AddEventDialogState();
}

class _AddEventDialogState extends State<_AddEventDialog> {
  late int _courseId = widget.courses.first.id;
  String _type = 'lecture';
  DateTime _date = DateTime.now().add(const Duration(days: 1));
  TimeOfDay _time = const TimeOfDay(hour: 10, minute: 0);
  final _title = TextEditingController();
  final _minutes = TextEditingController(text: '90');
  final _room = TextEditingController();
  final _note = TextEditingController();
  bool _busy = false;
  String? _err;

  Future<void> _save() async {
    setState(() {
      _busy = true;
      _err = null;
    });
    final local = DateTime(_date.year, _date.month, _date.day, _time.hour, _time.minute);
    final minutes = int.tryParse(_minutes.text.trim()) ?? (_type == 'deadline' ? 0 : 90);
    try {
      final res = await http.post(Uri.parse('${api.baseUrl}/api/calendar'),
          headers: _calHeaders(),
          body: jsonEncode({
            'courseId': _courseId,
            'title': _title.text.trim(),
            'type': _type,
            'startsAt': local.toUtc().toIso8601String(),
            'durationMinutes': minutes,
            'location': _room.text.trim(),
            'notes': _note.text.trim(),
          }));
      if (res.statusCode < 200 || res.statusCode >= 300) throw Exception(_calError(res));
      if (mounted) Navigator.pop(context, true);
    } catch (e) {
      setState(() {
        _busy = false;
        _err = e.toString().replaceFirst('Exception: ', '');
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    final d = '${_date.year}-${_two2(_date.month)}-${_two2(_date.day)}';
    return AlertDialog(
      title: const Text('Add to the calendar'),
      content: SingleChildScrollView(
        child: Column(mainAxisSize: MainAxisSize.min, children: [
          DropdownButtonFormField<int>(
            initialValue: _courseId,
            isExpanded: true,
            decoration: const InputDecoration(labelText: 'Course'),
            items: [
              for (final c in widget.courses)
                DropdownMenuItem(value: c.id, child: Text('${c.code} - ${c.title}', overflow: TextOverflow.ellipsis)),
            ],
            onChanged: (v) => setState(() => _courseId = v ?? _courseId),
          ),
          const SizedBox(height: Gap.s),
          DropdownButtonFormField<String>(
            initialValue: _type,
            decoration: const InputDecoration(labelText: 'Kind'),
            items: const [
              DropdownMenuItem(value: 'lecture', child: Text('Lecture')),
              DropdownMenuItem(value: 'exam', child: Text('Exam')),
              DropdownMenuItem(value: 'deadline', child: Text('Deadline')),
            ],
            onChanged: (v) => setState(() => _type = v ?? _type),
          ),
          const SizedBox(height: Gap.s),
          TextField(
            key: const Key('eventTitle'),
            controller: _title,
            decoration: const InputDecoration(labelText: 'Title (optional)'),
          ),
          const SizedBox(height: Gap.s),
          Row(children: [
            Expanded(
              child: OutlinedButton.icon(
                key: const Key('eventDate'),
                icon: const Icon(Icons.event_outlined),
                label: Text(d),
                onPressed: () async {
                  final p = await showDatePicker(
                    context: context,
                    initialDate: _date,
                    firstDate: DateTime.now().subtract(const Duration(days: 30)),
                    lastDate: DateTime.now().add(const Duration(days: 730)),
                  );
                  if (p != null) setState(() => _date = p);
                },
              ),
            ),
            const SizedBox(width: Gap.s),
            Expanded(
              child: OutlinedButton.icon(
                key: const Key('eventTime'),
                icon: const Icon(Icons.schedule),
                label: Text('${_two2(_time.hour)}:${_two2(_time.minute)}'),
                onPressed: () async {
                  final p = await showTimePicker(context: context, initialTime: _time);
                  if (p != null) setState(() => _time = p);
                },
              ),
            ),
          ]),
          const SizedBox(height: Gap.s),
          TextField(
            controller: _minutes,
            keyboardType: TextInputType.number,
            decoration: const InputDecoration(labelText: 'Minutes (0 for a deadline)'),
          ),
          const SizedBox(height: Gap.s),
          TextField(
            key: const Key('eventRoom'),
            controller: _room,
            decoration: const InputDecoration(labelText: 'Room (optional)', prefixIcon: Icon(Icons.place_outlined)),
          ),
          const SizedBox(height: Gap.s),
          TextField(controller: _note, decoration: const InputDecoration(labelText: 'Note (optional)')),
          if (_err != null) ...[
            const SizedBox(height: Gap.s),
            Text(_err!, style: TextStyle(color: Theme.of(context).colorScheme.error)),
          ],
        ]),
      ),
      actions: [
        TextButton(onPressed: _busy ? null : () => Navigator.pop(context, false), child: const Text('Cancel')),
        FilledButton(
          key: const Key('eventSave'),
          onPressed: _busy ? null : _save,
          child: _busy
              ? const SizedBox(height: 18, width: 18, child: CircularProgressIndicator(strokeWidth: 2))
              : const Text('Add'),
        ),
      ],
    );
  }
}

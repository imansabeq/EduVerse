import 'dart:convert';

import 'package:http/http.dart' as http;
import 'package:material_ui/material_ui.dart';

import '../models.dart';
import '../theme.dart';
import '../widgets.dart';

// Lecture rooms on the student side. Uses /api/rooms/open and /api/rooms/history with the logged-in token.

Future<List<Map<String, dynamic>>> _roomsGet(String path) async {
  final res = await http.get(Uri.parse('${api.baseUrl}$path'),
      headers: {'Authorization': 'Bearer ${api.token ?? ''}'});
  if (res.statusCode < 200 || res.statusCode >= 300) {
    throw Exception('Could not load the lecture rooms (HTTP ${res.statusCode}).');
  }
  final j = jsonDecode(utf8.decode(res.bodyBytes));
  return (j as List).map((e) => (e as Map).cast<String, dynamic>()).toList();
}

/// "Open now" list for the check-in screen: course, room and time left. Tap one to fill the session number.
class OpenSessionsCard extends StatefulWidget {
  const OpenSessionsCard({super.key, required this.onPick});
  final void Function(int sessionId) onPick;
  @override
  State<OpenSessionsCard> createState() => _OpenSessionsCardState();
}

class _OpenSessionsCardState extends State<OpenSessionsCard> {
  final Future<List<Map<String, dynamic>>> _f = _roomsGet("/api/rooms/open");

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return FutureBuilder<List<Map<String, dynamic>>>(
      future: _f,
      builder: (context, snap) {
        final list = snap.data ?? const <Map<String, dynamic>>[];
        if (list.isEmpty) return const SizedBox.shrink();
        return Padding(
          padding: const EdgeInsets.only(bottom: Gap.m),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text('Open now', style: theme.textTheme.titleSmall?.copyWith(fontWeight: FontWeight.w700)),
            const SizedBox(height: 4),
            for (final s in list)
              Builder(builder: (context) {
                final room = (s['location'] ?? '').toString();
                final id = (s['sessionId'] as num?)?.toInt() ?? 0;
                return Card(
                  key: Key('openSession$id'),
                  margin: const EdgeInsets.only(bottom: 6),
                  child: ListTile(
                    dense: true,
                    onTap: () => widget.onPick(id),
                    leading: const Icon(Icons.place_outlined, color: kAccent),
                    title: Text((s['courseTitle'] ?? '').toString()),
                    subtitle: Text('Session #$id  \u00b7  ${room.isEmpty ? 'room not set' : room}'),
                    trailing: const Icon(Icons.chevron_right),
                  ),
                );
              }),
          ]),
        );
      },
    );
  }
}

/// Attendance history with the room under each lecture.
class MyAttendanceRoomsScreen extends StatefulWidget {
  const MyAttendanceRoomsScreen({super.key});
  @override
  State<MyAttendanceRoomsScreen> createState() => _MyAttendanceRoomsScreenState();
}

class _MyAttendanceRoomsScreenState extends State<MyAttendanceRoomsScreen> {
  late Future<List<Map<String, dynamic>>> _f = _roomsGet('/api/rooms/history');
  void _reload() => setState(() => _f = _roomsGet('/api/rooms/history'));

  @override
  Widget build(BuildContext context) {
    return FutureView<List<Map<String, dynamic>>>(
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
                itemBuilder: (context, i) {
                  final r = list[i];
                  final room = (r['location'] ?? '').toString();
                  return ListTile(
                    leading: const Icon(Icons.check_circle_outline, color: Colors.green),
                    title: Text((r['courseTitle'] ?? '').toString()),
                    subtitle: Text('Session #${r['sessionId']}${room.isEmpty ? '' : '  \u00b7  $room'}'),
                    trailing: Text(fmtDateTime(parseDate(r['markedAt']))),
                  );
                },
              ),
            ),
    );
  }
}

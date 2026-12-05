import 'package:material_ui/material_ui.dart';

import 'models.dart';
import 'theme.dart';

/// "About" tab of a course: the written course text (what the course is, what
/// you will learn, the outline) plus the basic facts. The text comes from the
/// course description; lines are grouped under the headings it contains.
class CourseAboutTab extends StatelessWidget {
  const CourseAboutTab({super.key, required this.course});
  final Course course;

  List<MapEntry<String, List<String>>> _sections() {
    final out = <MapEntry<String, List<String>>>[];
    String? title;
    var lines = <String>[];
    void flush() {
      if (title != null || lines.isNotEmpty) out.add(MapEntry(title ?? 'About this course', lines));
      title = null;
      lines = <String>[];
    }

    const headings = {'about this course', 'what you will learn', 'course outline', 'objectives', 'syllabus'};
    for (final raw in course.description.split('\n')) {
      final l = raw.trim();
      if (l.isEmpty) continue;
      if (headings.contains(l.toLowerCase())) {
        flush();
        title = l;
      } else {
        lines.add(l);
      }
    }
    flush();
    return out;
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final sections = _sections();
    return ListView(
      padding: const EdgeInsets.all(Gap.m),
      children: [
        Card(
          child: Padding(
            padding: const EdgeInsets.all(Gap.m),
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(course.title, style: theme.textTheme.titleLarge),
              const SizedBox(height: 4),
              Wrap(spacing: 8, runSpacing: 4, children: [
                Chip(label: Text(course.code), visualDensity: VisualDensity.compact),
                Chip(
                    avatar: const Icon(Icons.person_outline, size: 16),
                    label: Text(course.instructorName),
                    visualDensity: VisualDensity.compact),
                Chip(
                    avatar: const Icon(Icons.groups_outlined, size: 16),
                    label: Text('${course.studentCount} students'),
                    visualDensity: VisualDensity.compact),
              ]),
            ]),
          ),
        ),
        if (sections.isEmpty)
          const Padding(padding: EdgeInsets.all(Gap.m), child: Text('No course text has been written yet.')),
        for (final s in sections)
          Card(
            child: Padding(
              padding: const EdgeInsets.all(Gap.m),
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(s.key, style: theme.textTheme.titleMedium?.copyWith(color: kAccent, fontWeight: FontWeight.w700)),
                const SizedBox(height: 8),
                for (final line in s.value)
                  Padding(
                    padding: const EdgeInsets.only(bottom: 6),
                    child: line.startsWith('- ')
                        ? Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                            const Padding(
                                padding: EdgeInsets.only(top: 3, right: 8),
                                child: Icon(Icons.check_circle_outline, size: 16, color: kAccent)),
                            Expanded(child: Text(line.substring(2))),
                          ])
                        : Text(line),
                  ),
              ]),
            ),
          ),
      ],
    );
  }
}

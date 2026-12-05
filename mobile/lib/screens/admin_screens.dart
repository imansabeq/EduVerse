import 'package:material_ui/material_ui.dart';

import '../models.dart';
import '../web_bridge.dart';
import '../widgets.dart';

const _roles = ['Admin', 'Instructor', 'Student'];

// ================================================================== Users

class AdminUsersScreen extends StatefulWidget {
  const AdminUsersScreen({super.key});
  @override
  State<AdminUsersScreen> createState() => _AdminUsersScreenState();
}

class _AdminUsersScreenState extends State<AdminUsersScreen> {
  late Future<List<AppUser>> _f = api.users();
  String _q = '';
  String? _role;

  void _reload() => setState(() => _f = api.users());

  Future<void> _open(Widget screen) async {
    final changed = await Navigator.push<bool>(context, MaterialPageRoute(builder: (_) => screen));
    if (changed == true) _reload();
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      floatingActionButton: FloatingActionButton.extended(
        key: const Key('addUser'),
        onPressed: () => _open(const UserFormScreen()),
        icon: const Icon(Icons.person_add),
        label: const Text('New user'),
      ),
      body: Column(children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(12, 12, 12, 4),
          child: TextField(
            key: const Key('userSearch'),
            decoration: const InputDecoration(
                hintText: 'Search by name or email', prefixIcon: Icon(Icons.search), isDense: true),
            onChanged: (v) => setState(() => _q = v.trim().toLowerCase()),
          ),
        ),
        SizedBox(
          height: 48,
          child: ListView(scrollDirection: Axis.horizontal, padding: const EdgeInsets.symmetric(horizontal: 8), children: [
            for (final r in [null, ..._roles])
              Padding(
                padding: const EdgeInsets.all(4),
                child: ChoiceChip(
                  label: Text(r ?? 'All'),
                  selected: _role == r,
                  onSelected: (_) => setState(() => _role = r),
                ),
              ),
          ]),
        ),
        Expanded(
          child: FutureView<List<AppUser>>(
            future: _f,
            onRetry: _reload,
            builder: (context, all) {
              final list = all
                  .where((u) =>
                      (_role == null || u.role == _role) &&
                      (_q.isEmpty || u.fullName.toLowerCase().contains(_q) || u.email.toLowerCase().contains(_q)))
                  .toList();
              if (list.isEmpty) return const EmptyView('No users match.');
              return RefreshIndicator(
                onRefresh: () async {
                  _reload();
                  await _f;
                },
                child: ListView.builder(
                  padding: const EdgeInsets.only(bottom: 88),
                  itemCount: list.length,
                  itemBuilder: (context, i) {
                    final u = list[i];
                    return ListTile(
                      leading: InitialBadge(u.fullName),
                      title: Text(u.fullName),
                      subtitle: Text('${u.email}\n${u.role}${u.number > 0 ? ' · #${u.number}' : ''}'),
                      isThreeLine: true,
                      trailing: const Icon(Icons.edit_outlined),
                      onTap: () => _open(UserFormScreen(user: u)),
                    );
                  },
                ),
              );
            },
          ),
        ),
      ]),
    );
  }
}

/// Create (user == null) or edit/delete/reset password (user != null).
class UserFormScreen extends StatefulWidget {
  const UserFormScreen({super.key, this.user});
  final AppUser? user;
  @override
  State<UserFormScreen> createState() => _UserFormScreenState();
}

class _UserFormScreenState extends State<UserFormScreen> {
  late final _name = TextEditingController(text: widget.user?.fullName ?? '');
  late final _email = TextEditingController(text: widget.user?.email ?? '');
  final _password = TextEditingController();
  late String _role = widget.user?.role ?? 'Student';
  bool _busy = false;

  bool get _editing => widget.user != null;

  Future<void> _save() async {
    final name = _name.text.trim();
    final email = _email.text.trim();
    final pw = _password.text;
    if (name.isEmpty || email.isEmpty) return snack(context, 'Name and email are required.', error: true);
    if (!email.contains('@')) return snack(context, 'Enter a valid email.', error: true);
    if (!_editing && pw.length < 6) return snack(context, 'The password must be at least 6 characters.', error: true);
    if (_editing && pw.isNotEmpty && pw.length < 6) {
      return snack(context, 'The new password must be at least 6 characters.', error: true);
    }
    setState(() => _busy = true);
    if (_editing) {
      final r = await runWeb(
          context, () => api.web.editUser(widget.user!.id, fullName: name, email: email, role: _role, newPassword: pw));
      if (!mounted) return;
      setState(() => _busy = false);
      if (r == null) return;
      snack(context, r.message, error: !r.ok);
      if (r.ok) Navigator.pop(context, true);
    } else {
      try {
        await api.createUser(fullName: name, email: email, password: pw, role: _role);
        if (!mounted) return;
        snack(context, 'User created: $email');
        Navigator.pop(context, true);
      } catch (e) {
        if (mounted) {
          setState(() => _busy = false);
          snack(context, errText(e), error: true);
        }
      }
    }
  }

  Future<void> _delete() async {
    final u = widget.user!;
    if (!await confirm(context, 'Delete user?', 'Delete ${u.fullName} (${u.email})? This cannot be undone.')) return;
    if (!mounted) return;
    setState(() => _busy = true);
    final r = await runWeb(context, () => api.web.deleteUser(u.id));
    if (!mounted) return;
    setState(() => _busy = false);
    if (r == null) return;
    snack(context, r.message, error: !r.ok);
    if (r.ok) Navigator.pop(context, true);
  }

  @override
  Widget build(BuildContext context) {
    final needsBridge = _editing && !WebBridge.supported;
    return Scaffold(
      appBar: AppBar(title: Text(_editing ? 'Edit user' : 'New user')),
      body: ListView(padding: const EdgeInsets.all(16), children: [
        if (needsBridge)
          const Padding(
            padding: EdgeInsets.only(bottom: 12),
            child: Text('Editing users is available in the Android and Linux apps, not in the browser version.'),
          ),
        TextField(key: const Key('userName'), controller: _name, decoration: const InputDecoration(labelText: 'Full name')),
        const SizedBox(height: 12),
        TextField(
            key: const Key('userEmail'),
            controller: _email,
            keyboardType: TextInputType.emailAddress,
            decoration: const InputDecoration(labelText: 'Email')),
        const SizedBox(height: 12),
        DropdownButtonFormField<String>(
          initialValue: _role,
          decoration: const InputDecoration(labelText: 'Role'),
          items: [for (final r in _roles) DropdownMenuItem(value: r, child: Text(r))],
          onChanged: (v) => setState(() => _role = v ?? _role),
        ),
        const SizedBox(height: 12),
        TextField(
          key: const Key('userPassword'),
          controller: _password,
          decoration: InputDecoration(
            labelText: _editing ? 'Reset password (leave empty to keep it)' : 'Password (min 6 characters)',
          ),
        ),
        const SizedBox(height: 20),
        FilledButton(
          key: const Key('saveUser'),
          onPressed: (_busy || needsBridge) ? null : _save,
          child: _busy
              ? const SizedBox(height: 20, width: 20, child: CircularProgressIndicator(strokeWidth: 2))
              : Text(_editing ? 'Save changes' : 'Create user'),
        ),
        if (_editing) ...[
          const SizedBox(height: 12),
          OutlinedButton.icon(
            onPressed: (_busy || needsBridge) ? null : _delete,
            icon: const Icon(Icons.delete_outline, color: Colors.red),
            label: const Text('Delete user', style: TextStyle(color: Colors.red)),
          ),
          const SizedBox(height: 8),
          const Text('A user who has courses, enrollments, attendance or quiz records cannot be deleted.',
              style: TextStyle(fontSize: 12)),
        ],
      ]),
    );
  }
}

// ================================================================ Courses

class AdminCoursesScreen extends StatefulWidget {
  const AdminCoursesScreen({super.key});
  @override
  State<AdminCoursesScreen> createState() => _AdminCoursesScreenState();
}

class _AdminCoursesScreenState extends State<AdminCoursesScreen> {
  late Future<List<Course>> _f = api.courses();
  String _q = '';

  void _reload() => setState(() => _f = api.courses());

  Future<void> _open(Widget screen) async {
    final changed = await Navigator.push<bool>(context, MaterialPageRoute(builder: (_) => screen));
    if (changed == true) _reload();
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      floatingActionButton: FloatingActionButton.extended(
        key: const Key('addCourse'),
        onPressed: () => _open(const CourseFormScreen()),
        icon: const Icon(Icons.add),
        label: const Text('New course'),
      ),
      body: Column(children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(12, 12, 12, 8),
          child: TextField(
            key: const Key('courseSearch'),
            decoration: const InputDecoration(
                hintText: 'Search by title, code or instructor', prefixIcon: Icon(Icons.search), isDense: true),
            onChanged: (v) => setState(() => _q = v.trim().toLowerCase()),
          ),
        ),
        Expanded(
          child: FutureView<List<Course>>(
            future: _f,
            onRetry: _reload,
            builder: (context, all) {
              final list = all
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
                  padding: const EdgeInsets.only(bottom: 88),
                  itemCount: list.length,
                  itemBuilder: (context, i) {
                    final c = list[i];
                    return ListTile(
                      leading: const IconBadge(Icons.menu_book),
                      title: Text('${c.title} (${c.code})'),
                      subtitle: Text('${c.instructorName}  |  ${c.studentCount} students'),
                      trailing: const Icon(Icons.edit_outlined),
                      onTap: () => _open(CourseFormScreen(course: c)),
                    );
                  },
                ),
              );
            },
          ),
        ),
      ]),
    );
  }
}

class CourseFormScreen extends StatefulWidget {
  const CourseFormScreen({super.key, this.course});
  final Course? course;
  @override
  State<CourseFormScreen> createState() => _CourseFormScreenState();
}

class _CourseFormScreenState extends State<CourseFormScreen> {
  late final _title = TextEditingController(text: widget.course?.title ?? '');
  late final _code = TextEditingController(text: widget.course?.code ?? '');
  late final _desc = TextEditingController(text: widget.course?.description ?? '');
  late final Future<List<AppUser>> _instructors = api.users(role: 'Instructor');
  int? _instructorId;
  bool _busy = false;

  bool get _editing => widget.course != null;

  @override
  void initState() {
    super.initState();
    _instructorId = widget.course?.instructorId;
  }

  Future<void> _save() async {
    final title = _title.text.trim();
    final code = _code.text.trim();
    if (title.isEmpty || code.isEmpty) return snack(context, 'Title and code are required.', error: true);
    if (_instructorId == null) return snack(context, 'Choose an instructor.', error: true);
    setState(() => _busy = true);
    if (_editing) {
      final r = await runWeb(
          context,
          () => api.web.editCourse(widget.course!.id,
              title: title, code: code, description: _desc.text.trim(), instructorId: _instructorId!));
      if (!mounted) return;
      setState(() => _busy = false);
      if (r == null) return;
      snack(context, r.message, error: !r.ok);
      if (r.ok) Navigator.pop(context, true);
    } else {
      try {
        await api.createCourse(title: title, code: code, description: _desc.text.trim(), instructorId: _instructorId);
        if (!mounted) return;
        snack(context, 'Course created.');
        Navigator.pop(context, true);
      } catch (e) {
        if (mounted) {
          setState(() => _busy = false);
          snack(context, errText(e), error: true);
        }
      }
    }
  }

  Future<void> _delete() async {
    final c = widget.course!;
    if (!await confirm(context, 'Delete course?', 'Delete ${c.title} (${c.code})?')) return;
    if (!mounted) return;
    setState(() => _busy = true);
    final r = await runWeb(context, () => api.web.deleteCourse(c.id));
    if (!mounted) return;
    setState(() => _busy = false);
    if (r == null) return;
    snack(context, r.message, error: !r.ok);
    if (r.ok) Navigator.pop(context, true);
  }

  @override
  Widget build(BuildContext context) {
    final needsBridge = _editing && !WebBridge.supported;
    return Scaffold(
      appBar: AppBar(title: Text(_editing ? 'Edit course' : 'New course')),
      body: FutureView<List<AppUser>>(
        future: _instructors,
        onRetry: () => setState(() {}),
        builder: (context, instructors) => ListView(padding: const EdgeInsets.all(16), children: [
          if (needsBridge)
            const Padding(
              padding: EdgeInsets.only(bottom: 12),
              child: Text('Editing courses is available in the Android and Linux apps, not in the browser version.'),
            ),
          TextField(key: const Key('courseTitle'), controller: _title, decoration: const InputDecoration(labelText: 'Title')),
          const SizedBox(height: 12),
          TextField(key: const Key('courseCode'), controller: _code, decoration: const InputDecoration(labelText: 'Code')),
          const SizedBox(height: 12),
          TextField(controller: _desc, maxLines: 3, decoration: const InputDecoration(labelText: 'Description')),
          const SizedBox(height: 12),
          DropdownButtonFormField<int>(
            key: const Key('courseInstructor'),
            initialValue: instructors.any((i) => i.id == _instructorId) ? _instructorId : null,
            decoration: const InputDecoration(labelText: 'Instructor'),
            items: [for (final i in instructors) DropdownMenuItem(value: i.id, child: Text(i.fullName))],
            onChanged: (v) => setState(() => _instructorId = v),
          ),
          const SizedBox(height: 20),
          FilledButton(
            key: const Key('saveCourse'),
            onPressed: (_busy || needsBridge) ? null : _save,
            child: _busy
                ? const SizedBox(height: 20, width: 20, child: CircularProgressIndicator(strokeWidth: 2))
                : Text(_editing ? 'Save changes' : 'Create course'),
          ),
          if (_editing) ...[
            const SizedBox(height: 12),
            OutlinedButton.icon(
              onPressed: (_busy || needsBridge) ? null : _delete,
              icon: const Icon(Icons.delete_outline, color: Colors.red),
              label: const Text('Delete course', style: TextStyle(color: Colors.red)),
            ),
            const SizedBox(height: 8),
            const Text('A course that has students, materials, sessions or quizzes cannot be deleted.',
                style: TextStyle(fontSize: 12)),
          ],
        ]),
      ),
    );
  }
}

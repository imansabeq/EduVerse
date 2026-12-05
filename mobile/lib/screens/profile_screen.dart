import 'package:material_ui/material_ui.dart';

import '../theme.dart';
import '../web_bridge.dart';
import '../widgets.dart';

class ProfileScreen extends StatefulWidget {
  const ProfileScreen({super.key});
  @override
  State<ProfileScreen> createState() => _ProfileScreenState();
}

class _ProfileScreenState extends State<ProfileScreen> {
  late Future<void> _f = _load();
  final _name = TextEditingController();
  final _email = TextEditingController();
  final _current = TextEditingController();
  final _new = TextEditingController();
  bool _saving = false;

  Future<void> _load() async {
    final u = await api.me();
    _name.text = u.fullName;
    _email.text = u.email;
  }

  Future<void> _save() async {
    if (_name.text.trim().isEmpty || _email.text.trim().isEmpty) {
      snack(context, 'Name and email are required.', error: true);
      return;
    }
    setState(() => _saving = true);
    final r = await runWeb(
      context,
      () => api.web.updateProfile(
        fullName: _name.text.trim(),
        email: _email.text.trim(),
        currentPassword: _current.text,
        newPassword: _new.text,
      ),
    );
    if (!mounted) return;
    setState(() => _saving = false);
    if (r == null) return;
    if (r.ok) {
      if (_new.text.isNotEmpty) api.sessionPassword = _new.text;
      _current.clear();
      _new.clear();
      api.web.reset();
      await api.me();
    }
    if (mounted) snack(context, r.message, error: !r.ok);
  }

  @override
  Widget build(BuildContext context) {
    return FutureView<void>(
      future: _f,
      onRetry: () => setState(() => _f = _load()),
      builder: (context, _) {
        final u = api.user!;
        return ListView(padding: const EdgeInsets.all(16), children: [
          Container(
            padding: const EdgeInsets.symmetric(vertical: Gap.l, horizontal: Gap.m),
            decoration: BoxDecoration(
              gradient: kHeroGradient,
              borderRadius: BorderRadius.circular(22),
              boxShadow: const [BoxShadow(color: Color(0x404F46E5), blurRadius: 24, offset: Offset(0, 10))],
            ),
            child: Column(children: [
              Container(
                padding: const EdgeInsets.all(3),
                decoration: const BoxDecoration(shape: BoxShape.circle, color: Colors.white),
                child: InitialBadge(u.fullName, size: 76),
              ),
              const SizedBox(height: Gap.s + 4),
              Text(u.fullName,
                  textAlign: TextAlign.center,
                  style: Theme.of(context).textTheme.titleLarge?.copyWith(color: Colors.white)),
              const SizedBox(height: 4),
              Text(u.email, style: TextStyle(color: Colors.white.withValues(alpha: 0.85))),
              const SizedBox(height: Gap.s + 4),
              Container(
                padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 5),
                decoration: BoxDecoration(color: Colors.white.withValues(alpha: 0.2), borderRadius: BorderRadius.circular(999)),
                child: Text(u.role.toUpperCase(),
                    style: const TextStyle(color: Colors.white, fontWeight: FontWeight.w700, fontSize: 11.5, letterSpacing: 0.8)),
              ),
            ]),
          ),
          const SizedBox(height: 8),
          const SizedBox(height: Gap.m),
          ListTile(
            leading: const IconBadge(Icons.badge_outlined, size: 40),
            title: Text(u.role == 'Student'
                ? 'Student no.'
                : u.role == 'Instructor'
                    ? 'Instructor no.'
                    : 'Admin no.'),
            subtitle: Text('${u.number > 0 ? u.number : u.id}'),
          ),
          ListTile(leading: const IconBadge(Icons.email_outlined, tone: kCyan, size: 40), title: const Text('Email'), subtitle: Text(u.email)),
          ListTile(leading: const IconBadge(Icons.dns_outlined, tone: kViolet, size: 40), title: const Text('Server'), subtitle: Text(api.baseUrl)),
          const Divider(),
          Text('Edit profile', style: Theme.of(context).textTheme.titleMedium),
          const SizedBox(height: 8),
          if (!WebBridge.supported)
            const Padding(
              padding: EdgeInsets.only(bottom: 8),
              child: Text('Editing the profile is available in the Android and Linux apps, not in the browser version.'),
            ),
          TextField(controller: _name, decoration: const InputDecoration(labelText: 'Full name')),
          const SizedBox(height: 12),
          TextField(controller: _email, decoration: const InputDecoration(labelText: 'Email')),
          const SizedBox(height: 12),
          TextField(
              controller: _current,
              obscureText: true,
              decoration: const InputDecoration(labelText: 'Current password (only to change it)')),
          const SizedBox(height: 12),
          TextField(
              controller: _new,
              obscureText: true,
              decoration: const InputDecoration(labelText: 'New password (min 6 characters, optional)')),
          const SizedBox(height: 16),
          FilledButton(
            onPressed: (_saving || !WebBridge.supported) ? null : _save,
            child: _saving
                ? const SizedBox(height: 20, width: 20, child: CircularProgressIndicator(strokeWidth: 2))
                : const Text('Save changes'),
          ),
          const SizedBox(height: 24),
          OutlinedButton.icon(
            onPressed: () => api.logout(),
            icon: const Icon(Icons.logout),
            label: const Text('Log out'),
          ),
        ]);
      },
    );
  }
}

import 'package:material_ui/material_ui.dart';

import '../theme.dart';
import '../widgets.dart';
import 'admin_screens.dart';
import 'dashboard_view.dart';
import 'instructor_screens.dart';
import 'profile_screen.dart';
import 'student_screens.dart';

class _Dest {
  const _Dest(this.title, this.icon, this.builder);
  final String title;
  final IconData icon;
  final Widget Function() builder;
}

/// Signed-in layout: a drawer whose entries depend on the user's role.
class HomeShell extends StatefulWidget {
  const HomeShell({super.key});
  @override
  State<HomeShell> createState() => _HomeShellState();
}

class _HomeShellState extends State<HomeShell> {
  int _index = 0;

  List<_Dest> get _dests {
    final role = api.user!.role;
    final dash = _Dest('Dashboard', Icons.dashboard_outlined, () => DashboardView(role: role));
    final profile = _Dest('Profile', Icons.person_outline, () => const ProfileScreen());
    switch (role) {
      case 'Admin':
        return [
          dash,
          _Dest('Users', Icons.people_outline, () => const AdminUsersScreen()),
          _Dest('Courses', Icons.menu_book_outlined, () => const AdminCoursesScreen()),
          profile,
        ];
      case 'Instructor':
        return [
          dash,
          _Dest('My courses', Icons.menu_book_outlined, () => const InstructorCoursesScreen()),
          profile,
        ];
      default:
        return [
          dash,
          _Dest('Course catalog', Icons.storefront_outlined, () => const CatalogScreen()),
          _Dest('My courses', Icons.menu_book_outlined, () => const MyCoursesScreen()),
          _Dest('Check in', Icons.qr_code_scanner, () => const CheckInScreen()),
          _Dest('My attendance', Icons.fact_check_outlined, () => const MyAttendanceScreen()),
          _Dest('AI assistant', Icons.smart_toy_outlined, () => const AssistantScreen()),
          profile,
        ];
    }
  }

  Future<void> _logout() async {
    await api.logout();
  }

  Widget _drawer(List<_Dest> dests, {required bool embedded}) {
    final user = api.user!;
    return NavigationDrawer(
      selectedIndex: _index.clamp(0, dests.length - 1),
      onDestinationSelected: (i) {
        if (!embedded) Navigator.pop(context);
        setState(() => _index = i);
      },
      children: [
        Container(
          margin: const EdgeInsets.fromLTRB(Gap.m, Gap.m, Gap.m, Gap.s),
          padding: const EdgeInsets.all(Gap.m),
          decoration: BoxDecoration(
            gradient: kHeroGradient,
            borderRadius: BorderRadius.circular(22),
            boxShadow: const [BoxShadow(color: Color(0x334F46E5), blurRadius: 18, offset: Offset(0, 8))],
          ),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Row(children: [
              Container(
                padding: const EdgeInsets.all(6),
                decoration: BoxDecoration(color: Colors.white.withValues(alpha: 0.2), borderRadius: BorderRadius.circular(10)),
                child: const Icon(Icons.school, size: 18, color: Colors.white),
              ),
              const SizedBox(width: Gap.s),
              const Text('EduVerse',
                  style: TextStyle(color: Colors.white, fontWeight: FontWeight.w800, fontSize: 17, letterSpacing: -0.3)),
            ]),
            const SizedBox(height: Gap.m),
            Row(children: [
              CircleAvatar(
                radius: 22,
                backgroundColor: Colors.white.withValues(alpha: 0.22),
                child: Text(user.fullName.isEmpty ? '?' : user.fullName[0].toUpperCase(),
                    style: const TextStyle(color: Colors.white, fontSize: 18, fontWeight: FontWeight.w700)),
              ),
              const SizedBox(width: Gap.s + 4),
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(user.fullName,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: const TextStyle(color: Colors.white, fontWeight: FontWeight.w700, fontSize: 15)),
                  Text(user.email,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(color: Colors.white.withValues(alpha: 0.8), fontSize: 12)),
                ]),
              ),
            ]),
          ]),
        ),
        const Divider(indent: Gap.l, endIndent: Gap.l),
        const SizedBox(height: Gap.s),
        for (final d in dests)
          NavigationDrawerDestination(icon: Icon(d.icon), label: Text(d.title)),
        const SizedBox(height: Gap.s),
        const Divider(indent: Gap.l, endIndent: Gap.l),
        Padding(
          padding: const EdgeInsets.symmetric(horizontal: Gap.m, vertical: Gap.s),
          child: ListTile(
            key: const Key('logoutTile'),
            leading: const Icon(Icons.logout, color: kRose),
            title: const Text('Log out', style: TextStyle(color: kRose, fontWeight: FontWeight.w600)),
            onTap: () {
              if (!embedded) Navigator.pop(context);
              _logout();
            },
          ),
        ),
      ],
    );
  }

  @override
  Widget build(BuildContext context) {
    final dests = _dests;
    final user = api.user!;
    final theme = Theme.of(context);
    final current = dests[_index.clamp(0, dests.length - 1)];
    final wide = MediaQuery.of(context).size.width >= 900;
    final profileIndex = dests.indexWhere((d) => d.title == 'Profile');
    return Scaffold(
      appBar: AppBar(
        automaticallyImplyLeading: !wide,
        title: Text(current.title),
        actions: [
          Center(
            child: Chip(
              key: const Key('roleChip'),
              avatar: Icon(Icons.verified_user_outlined, size: 16, color: theme.colorScheme.primary),
              label: Text(user.role),
              visualDensity: VisualDensity.compact,
              backgroundColor: theme.colorScheme.primaryContainer.withValues(alpha: 0.5),
            ),
          ),
          PopupMenuButton<String>(
            key: const Key('overflowMenu'),
            tooltip: 'More',
            onSelected: (v) {
              if (v == 'profile' && profileIndex >= 0) setState(() => _index = profileIndex);
              if (v == 'logout') _logout();
            },
            itemBuilder: (_) => const [
              PopupMenuItem(value: 'profile', child: ListTile(leading: Icon(Icons.person_outline), title: Text('Profile'))),
              PopupMenuItem(value: 'logout', child: ListTile(leading: Icon(Icons.logout), title: Text('Log out'))),
            ],
          ),
          const SizedBox(width: Gap.s),
        ],
      ),
      drawer: wide ? null : _drawer(dests, embedded: false),
      body: wide
          ? Row(children: [
              SizedBox(width: 300, child: _drawer(dests, embedded: true)),
              const VerticalDivider(width: 1),
              Expanded(child: KeyedSubtree(key: ValueKey(_index), child: current.builder())),
            ])
          : KeyedSubtree(key: ValueKey(_index), child: current.builder()),
    );
  }
}

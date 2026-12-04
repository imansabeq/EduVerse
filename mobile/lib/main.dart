import 'package:material_ui/material_ui.dart';

import 'api.dart';
import 'screens/home_shell.dart';
import 'theme.dart';
import 'screens/login_screen.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  await ApiClient.instance.init();
  runApp(EduVerseApp(client: ApiClient.instance));
}

class EduVerseApp extends StatelessWidget {
  const EduVerseApp({super.key, required this.client});
  final ApiClient client;

  @override
  Widget build(BuildContext context) {
    return MaterialApp(
      title: 'EduVerse',
      debugShowCheckedModeBanner: false,
      theme: buildTheme(),
      home: ListenableBuilder(
        listenable: client,
        builder: (context, _) => client.isLoggedIn
            ? HomeShell(key: ValueKey(client.user!.id))
            : const LoginScreen(),
      ),
    );
  }
}

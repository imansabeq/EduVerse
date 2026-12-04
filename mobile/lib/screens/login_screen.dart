import 'package:material_ui/material_ui.dart';

import '../theme.dart';
import '../widgets.dart';

class LoginScreen extends StatefulWidget {
  const LoginScreen({super.key});
  @override
  State<LoginScreen> createState() => _LoginScreenState();
}

class _LoginScreenState extends State<LoginScreen> {
  final _email = TextEditingController();
  final _password = TextEditingController();
  bool _busy = false;
  bool _hide = true;
  String? _error;

  Future<void> _login() async {
    if (_email.text.trim().isEmpty || _password.text.isEmpty) {
      setState(() => _error = 'Enter your email and password.');
      return;
    }
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await api.login(_email.text, _password.text);
    } catch (e) {
      if (mounted) setState(() => _error = errText(e));
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _server() async {
    final c = TextEditingController(text: api.baseUrl);
    final v = await showDialog<String>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Server address'),
        content: Column(mainAxisSize: MainAxisSize.min, children: [
          TextField(
            key: const Key('serverField'),
            controller: c,
            keyboardType: TextInputType.url,
            decoration: const InputDecoration(labelText: 'Backend URL', prefixIcon: Icon(Icons.dns_outlined)),
          ),
          const SizedBox(height: 12),
          const Text(
            'Android emulator: http://10.0.2.2:5080\n'
            'Linux desktop or Chrome: http://localhost:5080\n'
            'Real phone: http://<your-computer-IP>:5080',
            style: TextStyle(fontSize: 12),
          ),
        ]),
        actions: [
          TextButton(onPressed: () => Navigator.pop(ctx), child: const Text('Cancel')),
          FilledButton(onPressed: () => Navigator.pop(ctx, c.text), child: const Text('Save')),
        ],
      ),
    );
    if (v != null && v.trim().isNotEmpty) {
      await api.setBaseUrl(v);
      if (mounted) setState(() {});
    }
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final scheme = theme.colorScheme;
    return Scaffold(
      backgroundColor: kAccent,
      body: Container(
        decoration: const BoxDecoration(gradient: kHeroGradient),
        child: SafeArea(
          child: Stack(children: [
            Positioned(
              top: -70,
              right: -50,
              child: Container(
                width: 220,
                height: 220,
                decoration: BoxDecoration(shape: BoxShape.circle, color: Colors.white.withValues(alpha: 0.10)),
              ),
            ),
            Positioned(
              bottom: -90,
              left: -60,
              child: Container(
                width: 260,
                height: 260,
                decoration: BoxDecoration(shape: BoxShape.circle, color: Colors.white.withValues(alpha: 0.07)),
              ),
            ),
            Center(
              child: SingleChildScrollView(
                padding: const EdgeInsets.all(Gap.l),
                child: ConstrainedBox(
                  constraints: const BoxConstraints(maxWidth: 420),
                  child: Column(mainAxisSize: MainAxisSize.min, children: [
                    Container(
                      width: 84,
                      height: 84,
                      decoration: BoxDecoration(
                        color: Colors.white,
                        borderRadius: BorderRadius.circular(26),
                        boxShadow: const [BoxShadow(color: Color(0x40000000), blurRadius: 24, offset: Offset(0, 10))],
                      ),
                      child: const Icon(Icons.school, size: 46, color: kAccent),
                    ),
                    const SizedBox(height: Gap.m),
                    Text('EduVerse',
                        style: theme.textTheme.headlineMedium?.copyWith(color: Colors.white)),
                    const SizedBox(height: 4),
                    Text('Teach smarter. Learn faster.',
                        style: theme.textTheme.bodyLarge?.copyWith(color: Colors.white.withValues(alpha: 0.85))),
                    const SizedBox(height: Gap.l + Gap.s),
                    Container(
                      padding: const EdgeInsets.all(Gap.l),
                      decoration: BoxDecoration(
                        color: Colors.white,
                        borderRadius: BorderRadius.circular(28),
                        boxShadow: const [BoxShadow(color: Color(0x33000000), blurRadius: 40, offset: Offset(0, 18))],
                      ),
                      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                        Text('Welcome back', style: theme.textTheme.titleLarge),
                        const SizedBox(height: 2),
                        Text('Sign in to continue to your account.',
                            style: theme.textTheme.bodyMedium?.copyWith(color: kMuted)),
                        const SizedBox(height: Gap.l),
                        TextField(
                          key: const Key('emailField'),
                          controller: _email,
                          keyboardType: TextInputType.emailAddress,
                          textInputAction: TextInputAction.next,
                          autofillHints: const [AutofillHints.email],
                          decoration: const InputDecoration(
                              labelText: 'Email', prefixIcon: Icon(Icons.email_outlined)),
                        ),
                        const SizedBox(height: Gap.m),
                        TextField(
                          key: const Key('passwordField'),
                          controller: _password,
                          obscureText: _hide,
                          onSubmitted: (_) => _login(),
                          decoration: InputDecoration(
                            labelText: 'Password',
                            prefixIcon: const Icon(Icons.lock_outline),
                            suffixIcon: IconButton(
                              tooltip: _hide ? 'Show password' : 'Hide password',
                              icon: Icon(_hide ? Icons.visibility_outlined : Icons.visibility_off_outlined),
                              onPressed: () => setState(() => _hide = !_hide),
                            ),
                          ),
                        ),
                        if (_error != null) ...[
                          const SizedBox(height: Gap.m),
                          Container(
                            padding: const EdgeInsets.all(Gap.s + 4),
                            decoration: BoxDecoration(
                              color: scheme.errorContainer,
                              borderRadius: BorderRadius.circular(14),
                            ),
                            child: Row(children: [
                              Icon(Icons.error_outline, size: 20, color: scheme.onErrorContainer),
                              const SizedBox(width: Gap.s),
                              Expanded(
                                child: Text(_error!,
                                    key: const Key('loginError'),
                                    style: TextStyle(color: scheme.onErrorContainer)),
                              ),
                            ]),
                          ),
                        ],
                        const SizedBox(height: Gap.l),
                        FilledButton(
                          key: const Key('loginButton'),
                          onPressed: _busy ? null : _login,
                          child: _busy
                              ? Row(mainAxisAlignment: MainAxisAlignment.center, mainAxisSize: MainAxisSize.min, children: [
                                  SizedBox(
                                      height: 20,
                                      width: 20,
                                      child: CircularProgressIndicator(strokeWidth: 2, color: scheme.onPrimary)),
                                  const SizedBox(width: Gap.s + 4),
                                  const Text('Signing in...'),
                                ])
                              : const Text('Sign in'),
                        ),
                      ]),
                    ),
                    const SizedBox(height: Gap.l),
                    Text('Server: ${api.baseUrl}',
                        style: theme.textTheme.bodySmall?.copyWith(color: Colors.white.withValues(alpha: 0.8))),
                    const SizedBox(height: 4),
                    Text('Accounts are created by an administrator.',
                        style: theme.textTheme.bodySmall?.copyWith(color: Colors.white.withValues(alpha: 0.8))),
                  ]),
                ),
              ),
            ),
            Positioned(
              right: Gap.s,
              top: Gap.s,
              child: IconButton(
                key: const Key('serverButton'),
                tooltip: 'Server address',
                color: Colors.white,
                icon: const Icon(Icons.settings_outlined),
                onPressed: _server,
              ),
            ),
          ]),
        ),
      ),
    );
  }
}

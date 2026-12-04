import 'dart:io' show File;
import 'dart:typed_data';

import 'package:file_picker/file_picker.dart';
import 'package:flutter/foundation.dart' show kIsWeb;
import 'package:material_ui/material_ui.dart';
import 'package:path_provider/path_provider.dart';

import 'api.dart';
import 'theme.dart';
import 'web_bridge.dart';

ApiClient get api => ApiClient.instance;

String errText(Object e) {
  if (e is ApiException) return e.message;
  if (e is NeedPasswordException) return 'Please enter your password to continue.';
  return 'Something went wrong: $e';
}

void snack(BuildContext context, String msg, {bool error = false}) {
  if (!context.mounted) return;
  final scheme = Theme.of(context).colorScheme;
  final m = ScaffoldMessenger.of(context);
  m.hideCurrentSnackBar();
  m.showSnackBar(SnackBar(
    content: Row(children: [
      Icon(error ? Icons.error_outline : Icons.check_circle_outline,
          color: error ? scheme.onError : Colors.white),
      const SizedBox(width: Gap.s + 4),
      Expanded(child: Text(msg, style: TextStyle(color: error ? scheme.onError : Colors.white))),
    ]),
    backgroundColor: error ? scheme.error : const Color(0xFF1F2937),
    duration: Duration(seconds: error ? 6 : 3),
  ));
}

Future<bool> confirm(BuildContext context, String title, String body,
    {String action = 'Delete'}) async {
  final r = await showDialog<bool>(
    context: context,
    builder: (c) => AlertDialog(
      title: Text(title),
      content: Text(body),
      actions: [
        TextButton(onPressed: () => Navigator.pop(c, false), child: const Text('Cancel')),
        FilledButton(onPressed: () => Navigator.pop(c, true), child: Text(action)),
      ],
    ),
  );
  return r == true;
}

/// Runs [fn], which uses the web bridge. If the password is needed, asks for
/// it once and retries. Shows an error snackbar on failure and returns null.
Future<T?> runWeb<T>(BuildContext context, Future<T> Function() fn) async {
  Future<T?> attempt(bool retry) async {
    try {
      return await fn();
    } on NeedPasswordException {
      if (!retry || !context.mounted) return null;
      final pw = await askPassword(context);
      if (pw == null) return null;
      api.sessionPassword = pw;
      api.web.reset();
      return attempt(false);
    } catch (e) {
      if (context.mounted) snack(context, errText(e), error: true);
      return null;
    }
  }

  return attempt(true);
}

Future<String?> askPassword(BuildContext context) {
  final c = TextEditingController();
  return showDialog<String>(
    context: context,
    builder: (ctx) => AlertDialog(
      title: const Text('Confirm your password'),
      content: Column(mainAxisSize: MainAxisSize.min, children: [
        const Text('This action needs you to sign in again. Your password is only kept in memory while the app is open.'),
        const SizedBox(height: 12),
        TextField(
          controller: c,
          obscureText: true,
          autofocus: true,
          decoration: const InputDecoration(labelText: 'Password', border: OutlineInputBorder()),
          onSubmitted: (v) => Navigator.pop(ctx, v),
        ),
      ]),
      actions: [
        TextButton(onPressed: () => Navigator.pop(ctx), child: const Text('Cancel')),
        FilledButton(onPressed: () => Navigator.pop(ctx, c.text), child: const Text('Continue')),
      ],
    ),
  );
}

/// Inline error message box with an optional retry button.
class ErrorBanner extends StatelessWidget {
  const ErrorBanner(this.message, {super.key, this.onRetry});
  final String message;
  final VoidCallback? onRetry;
  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    return Container(
      padding: const EdgeInsets.all(Gap.m),
      decoration: BoxDecoration(
        color: scheme.errorContainer,
        borderRadius: BorderRadius.circular(12),
      ),
      child: Row(children: [
        Icon(Icons.error_outline, color: scheme.onErrorContainer),
        const SizedBox(width: Gap.s + 4),
        Expanded(child: Text(message, style: TextStyle(color: scheme.onErrorContainer))),
        if (onRetry != null)
          TextButton(onPressed: onRetry, child: const Text('Retry')),
      ]),
    );
  }
}

/// Shows a loading spinner, an error with a retry button, or the data.
class FutureView<T> extends StatelessWidget {
  const FutureView({super.key, required this.future, required this.builder, required this.onRetry});
  final Future<T> future;
  final Widget Function(BuildContext, T) builder;
  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) {
    return FutureBuilder<T>(
      future: future,
      builder: (context, snap) {
        if (snap.connectionState != ConnectionState.done) {
          return const Center(child: CircularProgressIndicator());
        }
        if (snap.hasError) {
          return EmptyView(
            errText(snap.error!),
            icon: Icons.cloud_off_outlined,
            actionLabel: 'Try again',
            actionIcon: Icons.refresh,
            onAction: onRetry,
            isError: true,
          );
        }
        return builder(context, snap.data as T);
      },
    );
  }
}

class EmptyView extends StatelessWidget {
  const EmptyView(this.message,
      {super.key,
      this.icon = Icons.inbox_outlined,
      this.actionLabel,
      this.actionIcon,
      this.onAction,
      this.isError = false});
  final String message;
  final IconData icon;
  final String? actionLabel;
  final IconData? actionIcon;
  final VoidCallback? onAction;
  final bool isError;
  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    final tone = isError ? scheme.error : kAccent;
    return Center(
      child: Padding(
        padding: const EdgeInsets.all(Gap.l + Gap.s),
        child: Column(mainAxisSize: MainAxisSize.min, children: [
          Container(
            width: 96,
            height: 96,
            decoration: BoxDecoration(shape: BoxShape.circle, color: tone.withValues(alpha: 0.08)),
            child: Center(
              child: Container(
                width: 68,
                height: 68,
                decoration: BoxDecoration(shape: BoxShape.circle, color: tone.withValues(alpha: 0.14)),
                child: Icon(icon, size: 32, color: tone),
              ),
            ),
          ),
          const SizedBox(height: Gap.m),
          Text(message,
              textAlign: TextAlign.center,
              style: Theme.of(context).textTheme.bodyLarge?.copyWith(color: kMuted)),
          if (onAction != null && actionLabel != null) ...[
            const SizedBox(height: Gap.m),
            FilledButton.icon(
              onPressed: onAction,
              icon: Icon(actionIcon ?? Icons.add),
              label: Text(actionLabel!),
            ),
          ],
        ]),
      ),
    );
  }
}

class StatCard extends StatelessWidget {
  const StatCard(this.label, this.value, {super.key, this.icon, this.tone});
  final String label;
  final String value;
  final IconData? icon;
  final Color? tone;
  @override
  Widget build(BuildContext context) {
    final c = tone ?? toneOf(icon?.codePoint ?? label.length);
    return Card(
      margin: EdgeInsets.zero,
      child: Padding(
        padding: const EdgeInsets.all(Gap.m),
        child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.start, children: [
          if (icon != null) IconBadge(icon!, tone: c, size: 40),
          const SizedBox(height: Gap.s + 4),
          Text(value, style: Theme.of(context).textTheme.headlineSmall),
          const SizedBox(height: 2),
          Text(label,
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
              style: Theme.of(context).textTheme.bodySmall?.copyWith(color: kMuted, fontWeight: FontWeight.w500)),
        ]),
      ),
    );
  }
}

/// Responsive grid of stat cards: 2 columns on phones, 3 on tablets, 4 on desktop.
class StatGrid extends StatelessWidget {
  const StatGrid(this.cards, {super.key});
  final List<Widget> cards;
  @override
  Widget build(BuildContext context) {
    return LayoutBuilder(builder: (context, c) {
      final cols = c.maxWidth > 900 ? 4 : (c.maxWidth > 600 ? 3 : 2);
      const gap = Gap.s + 4;
      final w = (c.maxWidth - (cols - 1) * gap) / cols;
      return Wrap(
        spacing: gap,
        runSpacing: gap,
        children: [for (final x in cards) SizedBox(width: w, child: x)],
      );
    });
  }
}

class SectionTitle extends StatelessWidget {
  const SectionTitle(this.text, {super.key});
  final String text;
  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.fromLTRB(Gap.s / 2, Gap.l, Gap.s / 2, Gap.s),
        child: Row(children: [
          Container(
            width: 4,
            height: 18,
            decoration: BoxDecoration(color: kAccent, borderRadius: BorderRadius.circular(4)),
          ),
          const SizedBox(width: Gap.s),
          Text(text, style: Theme.of(context).textTheme.titleMedium),
        ]),
      );
}

/// Rows of a report shown as cards (first column is the title, the other
/// columns are labelled values).
class DataGrid extends StatelessWidget {
  const DataGrid({super.key, required this.headers, required this.rows});
  final List<String> headers;
  final List<List<String>> rows;
  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    // Prefer a human column as the title: skip a leading "#" column.
    final titleCol = headers.isNotEmpty && headers.first.trim() == '#' && headers.length > 1 ? 1 : 0;
    return Column(children: [
      for (final r in rows)
        Card(
          margin: const EdgeInsets.symmetric(vertical: Gap.s / 2),
          child: Padding(
            padding: const EdgeInsets.all(Gap.m),
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(r.length > titleCol ? r[titleCol] : '', style: theme.textTheme.titleMedium),
              const SizedBox(height: Gap.s),
              Wrap(spacing: Gap.l, runSpacing: Gap.s, children: [
                for (var i = 0; i < r.length && i < headers.length; i++)
                  if (i != titleCol && r[i].trim().isNotEmpty)
                    Column(crossAxisAlignment: CrossAxisAlignment.start, mainAxisSize: MainAxisSize.min, children: [
                      Text(headers[i],
                          style: theme.textTheme.labelSmall?.copyWith(color: theme.colorScheme.onSurfaceVariant)),
                      Text(r[i], style: theme.textTheme.bodyMedium),
                    ]),
              ]),
            ]),
          ),
        ),
    ]);
  }
}

/// Lets the user choose where to save [bytes]. Falls back to the app's
/// downloads folder if no save dialog is available.
Future<String?> saveDownloaded(String fileName, Uint8List bytes) async {
  try {
    final uri = await FilePicker.saveFile(fileName: fileName, bytes: bytes);
    if (uri == null) return null;
    return uri.scheme == 'file' ? uri.toFilePath() : fileName;
  } catch (_) {
    if (kIsWeb) rethrow;
  }
  final dir = await getDownloadsDirectory() ?? await getApplicationDocumentsDirectory();
  final f = File('${dir.path}/$fileName');
  await f.writeAsBytes(bytes);
  return f.path;
}

// ---- Shared visual building blocks ---------------------------------------

const List<Color> kTones = [kAccent, kCyan, kGreen, kAmber, kViolet, kRose];

/// Picks a stable accent colour from a number (so the same icon always
/// gets the same colour).
Color toneOf(int seed) => kTones[seed.abs() % kTones.length];

/// Rounded square with a tinted background and a coloured icon.
class IconBadge extends StatelessWidget {
  const IconBadge(this.icon, {super.key, this.tone, this.size = 44});
  final IconData icon;
  final Color? tone;
  final double size;
  @override
  Widget build(BuildContext context) {
    final c = tone ?? Theme.of(context).colorScheme.primary;
    return Container(
      width: size,
      height: size,
      decoration: BoxDecoration(
        color: c.withValues(alpha: 0.12),
        borderRadius: BorderRadius.circular(size * 0.32),
      ),
      child: Icon(icon, size: size * 0.5, color: c),
    );
  }
}

/// Round gradient avatar showing the first letter of a name.
class InitialBadge extends StatelessWidget {
  const InitialBadge(this.name, {super.key, this.size = 44});
  final String name;
  final double size;
  @override
  Widget build(BuildContext context) {
    final letter = name.trim().isEmpty ? '?' : name.trim()[0].toUpperCase();
    final c = toneOf(name.hashCode);
    return Container(
      width: size,
      height: size,
      alignment: Alignment.center,
      decoration: BoxDecoration(
        shape: BoxShape.circle,
        gradient: LinearGradient(
          begin: Alignment.topLeft,
          end: Alignment.bottomRight,
          colors: [c, c.withValues(alpha: 0.65)],
        ),
      ),
      child: Text(letter,
          style: TextStyle(color: Colors.white, fontWeight: FontWeight.w700, fontSize: size * 0.42)),
    );
  }
}

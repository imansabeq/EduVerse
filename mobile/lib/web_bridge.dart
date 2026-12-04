import 'package:flutter/foundation.dart' show kIsWeb;
import 'package:http/http.dart' as http;

import 'api.dart';

/// Thrown when the bridge needs the user's password again (for example after
/// the app was restarted, because passwords are never stored on the phone).
class NeedPasswordException implements Exception {
  const NeedPasswordException();
}

class BridgeResult {
  final bool ok;
  final String message;
  const BridgeResult(this.ok, this.message);
}

class QuizResultsPage {
  final String subtitle;
  final List<List<String>> rows; // #, student, email, score, %, submitted
  const QuizResultsPage(this.subtitle, this.rows);
}

class CourseReportPage {
  final String title;
  final String subtitle;
  final List<List<String>> rows; // #, student, email, attendance, attendance %, quizzes, quiz avg %
  const CourseReportPage(this.title, this.subtitle, this.rows);
}

/// The EduVerse backend offers a few things only through its web pages (cookie
/// login), not through the JSON API: editing and deleting users and courses,
/// resetting a password, editing your own profile, quiz results and the course
/// report. This class signs in to those pages the same way a browser does and
/// uses them, so the mobile app can do everything the web app can.
///
/// It does not work inside a web browser build (browsers hide cookies from
/// code). It works on Android, Linux and the other native targets.
class WebBridge {
  WebBridge(this._api);

  final ApiClient _api;
  final Map<String, String> _cookies = {};
  bool _signedIn = false;

  static bool get supported => !kIsWeb;

  void reset() {
    _cookies.clear();
    _signedIn = false;
  }

  // ------------------------------------------------------------ low level

  void _storeCookies(http.BaseResponse res) {
    final raw = res.headers['set-cookie'];
    if (raw == null || raw.isEmpty) return;
    final parts = raw.split(RegExp(r',(?=\s*[A-Za-z0-9_.\-]+=)'));
    for (final p in parts) {
      final first = p.split(';').first.trim();
      final i = first.indexOf('=');
      if (i <= 0) continue;
      final name = first.substring(0, i);
      final value = first.substring(i + 1);
      if (value.isEmpty) {
        _cookies.remove(name);
      } else {
        _cookies[name] = value;
      }
    }
  }

  Future<http.Response> _send(String method, String path, {Map<String, String>? form}) async {
    if (!supported) {
      throw const ApiException(0,
          'This action is not available in the browser version. Use the Android or Linux app.');
    }
    final req = http.Request(method, Uri.parse(_api.baseUrl + path));
    req.followRedirects = false;
    req.headers['Accept'] = 'text/html';
    if (_cookies.isNotEmpty) {
      req.headers['Cookie'] = _cookies.entries.map((e) => '${e.key}=${e.value}').join('; ');
    }
    if (form != null) {
      req.bodyFields = form;
    }
    try {
      final streamed = await _api.rawClient.send(req).timeout(const Duration(seconds: 60));
      final res = await http.Response.fromStream(streamed);
      _storeCookies(res);
      return res;
    } catch (_) {
      throw ApiException(0, 'Cannot reach the server at ${_api.baseUrl}.');
    }
  }

  static String? _token(String html) {
    final tag = RegExp(r'<input[^>]*name="__RequestVerificationToken"[^>]*>').firstMatch(html);
    if (tag == null) return null;
    final v = RegExp(r'value="([^"]*)"').firstMatch(tag.group(0)!);
    return v == null ? null : decodeHtml(v.group(1)!);
  }

  static String decodeHtml(String s) {
    return s.replaceAllMapped(RegExp(r'&(#x[0-9a-fA-F]+|#\d+|amp|lt|gt|quot|apos|nbsp|mdash|middot);'), (m) {
      final e = m.group(1)!;
      if (e.startsWith('#x')) return String.fromCharCode(int.parse(e.substring(2), radix: 16));
      if (e.startsWith('#')) return String.fromCharCode(int.parse(e.substring(1)));
      switch (e) {
        case 'amp':
          return '&';
        case 'lt':
          return '<';
        case 'gt':
          return '>';
        case 'quot':
          return '"';
        case 'apos':
          return "'";
        case 'nbsp':
          return ' ';
        case 'mdash':
          return '-';
        case 'middot':
          return '.';
      }
      return m.group(0)!;
    });
  }

  static String _text(String html) =>
      decodeHtml(html.replaceAll(RegExp(r'<[^>]*>'), ' ')).replaceAll(RegExp(r'\s+'), ' ').trim();

  static BridgeResult _alertResult(String html, {required String fallback}) {
    final m = RegExp(r'alert-(success|danger)[^>]*>\s*<i[^>]*></i>\s*<div>(.*?)</div>', dotAll: true)
        .firstMatch(html);
    if (m == null) return BridgeResult(false, fallback);
    return BridgeResult(m.group(1) == 'success', _text(m.group(2)!));
  }

  Future<void> _ensureSignedIn() async {
    if (_signedIn) return;
    final password = _api.sessionPassword;
    final email = _api.user?.email;
    if (password == null || email == null) throw const NeedPasswordException();

    final page = await _send('GET', '/Account/Login');
    final token = _token(page.body);
    if (token == null) {
      throw const ApiException(0, 'The web login page did not look as expected.');
    }
    final res = await _send('POST', '/Account/Login', form: {
      'Email': email,
      'Password': password,
      'ReturnUrl': '',
      '__RequestVerificationToken': token,
    });
    if (res.statusCode == 302) {
      _signedIn = true;
      return;
    }
    // 200 means the login form came back with an error: the password is wrong
    // (for example it was changed on another device).
    _api.sessionPassword = null;
    throw const NeedPasswordException();
  }

  /// GET a page; sign in first, and once more if the web session expired.
  Future<http.Response> _page(String path) async {
    await _ensureSignedIn();
    var res = await _send('GET', path);
    if (_isLoginRedirect(res)) {
      _signedIn = false;
      await _ensureSignedIn();
      res = await _send('GET', path);
    }
    if (res.statusCode == 404) throw const ApiException(404, 'Not found.');
    if (res.statusCode == 403 || _isLoginRedirect(res)) {
      throw const ApiException(403, 'You are not allowed to open that.');
    }
    if (res.statusCode != 200) {
      throw ApiException(res.statusCode, 'The server answered HTTP ${res.statusCode}.');
    }
    return res;
  }

  bool _isLoginRedirect(http.Response res) =>
      res.statusCode == 302 && (res.headers['location'] ?? '').contains('/Account/Login');

  /// Loads [formPage] (to get a fresh anti-forgery token), posts [fields] to
  /// [postPath], then reads the success or error message the server shows.
  Future<BridgeResult> _submit(String formPage, String postPath, Map<String, String> fields) async {
    final page = await _page(formPage);
    final token = _token(page.body);
    if (token == null) {
      return const BridgeResult(false, 'The server page did not look as expected.');
    }
    final res = await _send('POST', postPath, form: {...fields, '__RequestVerificationToken': token});
    if (res.statusCode == 302) {
      final loc = res.headers['location'] ?? '/';
      if (loc.contains('/Account/Login')) {
        _signedIn = false;
        return const BridgeResult(false, 'Your web session expired. Try again.');
      }
      final next = await _send('GET', loc.startsWith('http') ? Uri.parse(loc).path : loc);
      return _alertResult(next.body, fallback: 'Done.');
    }
    if (res.statusCode == 200) {
      return _alertResult(res.body, fallback: 'The server rejected the change.');
    }
    if (res.statusCode == 400) {
      return const BridgeResult(false, 'The server rejected the request (security token). Try again.');
    }
    return BridgeResult(false, 'The server answered HTTP ${res.statusCode}.');
  }

  // ------------------------------------------------------------- actions

  Future<BridgeResult> editUser(int id,
      {required String fullName,
      required String email,
      required String role,
      String newPassword = ''}) {
    return _submit('/AdminEdit/User/$id', '/AdminEdit/User/$id', {
      'FullName': fullName,
      'Email': email,
      'Role': role,
      'NewPassword': newPassword,
    });
  }

  Future<BridgeResult> deleteUser(int id) =>
      _submit('/AdminEdit/User/$id', '/AdminEdit/User/$id/delete', {});

  Future<BridgeResult> editCourse(int id,
      {required String title,
      required String code,
      required String description,
      required int instructorId}) {
    return _submit('/AdminEdit/Course/$id', '/AdminEdit/Course/$id', {
      'Title': title,
      'Code': code,
      'Description': description,
      'InstructorId': '$instructorId',
    });
  }

  Future<BridgeResult> deleteCourse(int id) =>
      _submit('/AdminEdit/Course/$id', '/AdminEdit/Course/$id/delete', {});

  Future<BridgeResult> updateProfile(
      {required String fullName,
      required String email,
      String currentPassword = '',
      String newPassword = ''}) {
    return _submit('/Profile', '/Profile', {
      'FullName': fullName,
      'Email': email,
      'CurrentPassword': currentPassword,
      'NewPassword': newPassword,
    });
  }

  List<List<String>> _tableRows(String html) {
    final body = RegExp(r'<tbody>(.*?)</tbody>', dotAll: true).firstMatch(html)?.group(1) ?? '';
    final rows = <List<String>>[];
    for (final tr in RegExp(r'<tr[^>]*>(.*?)</tr>', dotAll: true).allMatches(body)) {
      final cells = RegExp(r'<td[^>]*>(.*?)</td>', dotAll: true)
          .allMatches(tr.group(1)!)
          .map((c) => _text(c.group(1)!))
          .toList();
      if (cells.length > 2) rows.add(cells); // skips the "nobody yet" placeholder row
    }
    return rows;
  }

  String _firstMatch(String html, RegExp re) {
    final m = re.firstMatch(html);
    return m == null ? '' : _text(m.group(1)!);
  }

  Future<QuizResultsPage> quizResults(int quizId) async {
    final res = await _page('/Quiz/$quizId/results');
    final sub = _firstMatch(res.body, RegExp(r'<p class="text-muted mb-0">(.*?)</p>', dotAll: true));
    return QuizResultsPage(sub, _tableRows(res.body));
  }

  Future<CourseReportPage> courseReport(int courseId) async {
    final res = await _page('/Report/Course/$courseId');
    final title = _firstMatch(res.body, RegExp(r'<h3 class="mb-0">(.*?)</h3>', dotAll: true));
    final sub = _firstMatch(res.body, RegExp(r'<p class="text-muted mb-0">(.*?)</p>', dotAll: true));
    return CourseReportPage(title, sub, _tableRows(res.body));
  }
}

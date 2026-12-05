import 'dart:async';
import 'dart:convert';
import 'dart:typed_data';

import 'package:http/http.dart' as http;
import 'package:material_ui/material_ui.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'config.dart';
import 'models.dart';
import 'web_bridge.dart';

/// An error shown to the user. [status] is the HTTP status, or 0 when the
/// server could not be reached at all.
class ApiException implements Exception {
  final int status;
  final String message;
  const ApiException(this.status, this.message);
  @override
  String toString() => message;
}

/// All communication with the EduVerse backend. One instance for the whole app.
class ApiClient extends ChangeNotifier {
  ApiClient({http.Client? client, String? baseUrl})
      : _http = client ?? http.Client(),
        baseUrl = baseUrl ?? defaultApiBaseUrl {
    web = WebBridge(this);
  }

  static ApiClient instance = ApiClient();

  static const _kBase = 'baseUrl';
  static const _kToken = 'token';
  static const _kUser = 'user';

  final http.Client _http;
  late final WebBridge web;

  String baseUrl;
  String? token;
  AppUser? user;

  /// Kept in memory only (never written to disk). Needed for the few actions
  /// that the backend only offers through its web pages.
  String? sessionPassword;

  bool get isLoggedIn => token != null && user != null;

  // ---------------------------------------------------------------- session

  Future<void> init() async {
    final prefs = await SharedPreferences.getInstance();
    baseUrl = prefs.getString(_kBase) ?? defaultApiBaseUrl;
    token = prefs.getString(_kToken);
    final u = prefs.getString(_kUser);
    if (u != null) {
      try {
        user = AppUser.fromJson(jsonDecode(u) as Map<String, dynamic>);
      } catch (_) {
        user = null;
      }
    }
    if (user == null) token = null;
  }

  Future<void> setBaseUrl(String value) async {
    var v = value.trim();
    while (v.endsWith('/')) {
      v = v.substring(0, v.length - 1);
    }
    if (!v.startsWith('http://') && !v.startsWith('https://')) v = 'http://$v';
    baseUrl = v;
    web.reset();
    final prefs = await SharedPreferences.getInstance();
    await prefs.setString(_kBase, v);
    notifyListeners();
  }

  Future<void> _saveSession() async {
    final prefs = await SharedPreferences.getInstance();
    if (token == null || user == null) {
      await prefs.remove(_kToken);
      await prefs.remove(_kUser);
    } else {
      await prefs.setString(_kToken, token!);
      await prefs.setString(_kUser, jsonEncode(user!.toJson()));
    }
  }

  Future<void> login(String email, String password) async {
    final data = await _request('POST', '/api/auth/login',
        body: {'email': email.trim(), 'password': password}, auth: false);
    token = data['token'] as String;
    user = AppUser.fromJson(data['user'] as Map<String, dynamic>);
    sessionPassword = password;
    web.reset();
    await _saveSession();
    notifyListeners();
  }

  Future<void> logout() async {
    token = null;
    user = null;
    sessionPassword = null;
    web.reset();
    await _saveSession();
    notifyListeners();
  }

  Future<AppUser> me() async {
    final data = await _request('GET', '/api/auth/me');
    final u = AppUser.fromJson(data as Map<String, dynamic>);
    user = u;
    await _saveSession();
    notifyListeners();
    return u;
  }

  // ------------------------------------------------------------------- core

  Uri _uri(String path, [Map<String, String>? query]) {
    final u = Uri.parse(baseUrl + path);
    return query == null ? u : u.replace(queryParameters: query);
  }

  Map<String, String> _headers({bool json = true, bool auth = true}) => {
        if (json) 'Content-Type': 'application/json',
        'Accept': 'application/json',
        if (auth && token != null) 'Authorization': 'Bearer $token',
      };

  Future<dynamic> _request(String method, String path,
      {Object? body, Map<String, String>? query, bool auth = true}) async {
    final res = await _guard(() async {
      final req = http.Request(method, _uri(path, query));
      req.headers.addAll(_headers(json: body != null, auth: auth));
      if (body != null) req.body = jsonEncode(body);
      final streamed = await _http.send(req).timeout(const Duration(seconds: 120));
      return http.Response.fromStream(streamed);
    });
    return _handle(res, auth: auth);
  }

  Future<http.Response> _guard(Future<http.Response> Function() call) async {
    try {
      return await call();
    } on TimeoutException {
      throw const ApiException(0, 'The server took too long to answer. Try again.');
    } on ApiException {
      rethrow;
    } catch (_) {
      throw ApiException(0,
          'Cannot reach the server at $baseUrl. Make sure the backend is running and the server address is correct (login screen, gear icon).');
    }
  }

  dynamic _handle(http.Response res, {bool auth = true}) {
    if (res.statusCode >= 200 && res.statusCode < 300) {
      if (res.bodyBytes.isEmpty) return <String, dynamic>{};
      try {
        return jsonDecode(utf8.decode(res.bodyBytes));
      } catch (_) {
        return <String, dynamic>{};
      }
    }
    final message = _errorMessage(res);
    if (res.statusCode == 401 && auth) {
      // Session expired or token rejected: go back to the login screen.
      token = null;
      user = null;
      sessionPassword = null;
      _saveSession();
      notifyListeners();
      throw const ApiException(401, 'Your session expired. Please sign in again.');
    }
    throw ApiException(res.statusCode, message);
  }

  String _errorMessage(http.Response res) {
    try {
      final j = jsonDecode(utf8.decode(res.bodyBytes));
      if (j is Map) {
        final errors = j['errors'];
        if (errors is Map && errors.isNotEmpty) {
          final first = errors.values.first;
          if (first is List && first.isNotEmpty) return first.first.toString();
        }
        final detail = j['detail'] ?? j['title'] ?? j['message'];
        if (detail != null && detail.toString().isNotEmpty) return detail.toString();
      }
    } catch (_) {}
    switch (res.statusCode) {
      case 401:
        return 'Wrong email or password.';
      case 403:
        return 'You are not allowed to do that.';
      case 404:
        return 'Not found.';
      default:
        return 'Something went wrong (HTTP ${res.statusCode}).';
    }
  }

  List<Map<String, dynamic>> _list(dynamic data) =>
      (data as List).map((e) => e as Map<String, dynamic>).toList();

  // -------------------------------------------------------------- dashboard

  Future<Map<String, dynamic>> dashboard(String role) async {
    final data = await _request('GET', '/api/dashboard/${role.toLowerCase()}');
    return data as Map<String, dynamic>;
  }

  // ------------------------------------------------------------------ users

  Future<List<AppUser>> users({String? role}) async {
    final data = await _request('GET', '/api/users',
        query: role == null ? null : {'role': role});
    return _list(data).map(AppUser.fromJson).toList();
  }

  Future<AppUser> createUser(
      {required String fullName,
      required String email,
      required String password,
      required String role}) async {
    final data = await _request('POST', '/api/users',
        body: {'fullName': fullName, 'email': email, 'password': password, 'role': role});
    return AppUser.fromJson(data as Map<String, dynamic>);
  }

  // ---------------------------------------------------------------- courses

  Future<List<Course>> courses() async =>
      _list(await _request('GET', '/api/courses')).map(Course.fromJson).toList();

  Future<List<Course>> catalog() async =>
      _list(await _request('GET', '/api/courses/catalog')).map(Course.fromJson).toList();

  Future<Course> course(int id) async =>
      Course.fromJson(await _request('GET', '/api/courses/$id') as Map<String, dynamic>);

  Future<Course> createCourse(
      {required String title,
      required String code,
      required String description,
      int? instructorId}) async {
    final data = await _request('POST', '/api/courses', body: {
      'title': title,
      'code': code,
      'description': description,
      'instructorId': ?instructorId,
    });
    return Course.fromJson(data as Map<String, dynamic>);
  }

  Future<void> enrollSelf(int courseId) async =>
      _request('POST', '/api/courses/$courseId/enroll');

  Future<List<AppUser>> courseStudents(int courseId) async =>
      _list(await _request('GET', '/api/courses/$courseId/students'))
          .map(AppUser.fromJson)
          .toList();

  Future<void> addStudent(int courseId, int studentId) async =>
      _request('POST', '/api/courses/$courseId/students', body: {'studentId': studentId});

  Future<void> removeStudent(int courseId, int studentId) async =>
      _request('DELETE', '/api/courses/$courseId/students/$studentId');

  // ------------------------------------------------------------- attendance

    Future<SessionCreated> startSession(int courseId, int minutes, [String location = '']) async {
    final data = await _request('POST', '/api/attendance/sessions',
        body: {'courseId': courseId, 'durationMinutes': minutes, 'location': location});
    return SessionCreated.fromJson(data as Map<String, dynamic>);
  }

  Future<TokenInfo> sessionToken(int sessionId) async => TokenInfo.fromJson(
      await _request('GET', '/api/attendance/sessions/$sessionId/token') as Map<String, dynamic>);

  Future<void> closeSession(int sessionId) async =>
      _request('POST', '/api/attendance/sessions/$sessionId/close');

  Future<List<SessionInfo>> sessions(int courseId) async =>
      _list(await _request('GET', '/api/attendance/sessions', query: {'courseId': '$courseId'}))
          .map(SessionInfo.fromJson)
          .toList();

  Future<List<AttendanceRecord>> sessionRecords(int sessionId) async =>
      _list(await _request('GET', '/api/attendance/sessions/$sessionId/records'))
          .map(AttendanceRecord.fromJson)
          .toList();

  Future<String> checkIn(int sessionId, String code) async {
    final data = await _request('POST', '/api/attendance/checkin',
        body: {'sessionId': sessionId, 'token': code.trim()});
    return (data is Map && data['message'] != null)
        ? data['message'].toString()
        : 'Attendance recorded.';
  }

  Future<List<MyAttendance>> myAttendance() async =>
      _list(await _request('GET', '/api/attendance/my')).map(MyAttendance.fromJson).toList();

  // -------------------------------------------------------------- materials

  Future<List<CourseMaterial>> materials(int courseId) async =>
      _list(await _request('GET', '/api/courses/$courseId/materials'))
          .map(CourseMaterial.fromJson)
          .toList();

  Future<void> uploadMaterial(
      {required int courseId,
      required String title,
      required String fileName,
      required Uint8List bytes}) async {
    final res = await _guard(() async {
      final req = http.MultipartRequest('POST', _uri('/api/courses/$courseId/materials'));
      req.headers.addAll(_headers(json: false));
      req.fields['Title'] = title;
      req.files.add(http.MultipartFile.fromBytes('File', bytes, filename: fileName));
      final streamed = await _http.send(req).timeout(const Duration(minutes: 5));
      return http.Response.fromStream(streamed);
    });
    _handle(res);
  }

  Future<Uint8List> downloadMaterial(int id) async {
    final res = await _guard(() async {
      final req = http.Request('GET', _uri('/api/materials/$id/download'));
      req.headers['Authorization'] = 'Bearer ${token ?? ''}';
      final streamed = await _http.send(req).timeout(const Duration(minutes: 5));
      return http.Response.fromStream(streamed);
    });
    if (res.statusCode >= 200 && res.statusCode < 300) return res.bodyBytes;
    _handle(res);
    return Uint8List(0);
  }

  Future<void> deleteMaterial(int id) async => _request('DELETE', '/api/materials/$id');

  // ---------------------------------------------------------------- quizzes

  Future<List<QuizSummary>> quizzes(int courseId) async =>
      _list(await _request('GET', '/api/quizzes', query: {'courseId': '$courseId'}))
          .map(QuizSummary.fromJson)
          .toList();

  Future<Quiz> quiz(int id) async =>
      Quiz.fromJson(await _request('GET', '/api/quizzes/$id') as Map<String, dynamic>);

  Future<QuizResult> submitQuiz(int id, Map<int, int> answers) async {
    final data = await _request('POST', '/api/quizzes/$id/submit', body: {
      'answers': answers.entries
          .map((e) => {'questionId': e.key, 'optionId': e.value})
          .toList(),
    });
    return QuizResult.fromJson(data as Map<String, dynamic>);
  }

  // --------------------------------------------------------------------- AI

  Future<Quiz> generateQuiz(
      {required int courseId, int? materialId, required int numQuestions}) async {
    final data = await _request('POST', '/api/ai/quiz', body: {
      'courseId': courseId,
      'materialId': ?materialId,
      'numQuestions': numQuestions,
    });
    return Quiz.fromJson(data as Map<String, dynamic>);
  }

  Future<String> summarize(int materialId) async {
    final data = await _request('POST', '/api/ai/summarize', body: {'materialId': materialId});
    return (data as Map<String, dynamic>)['summary'].toString();
  }

  Future<AiAnswer> ask(int courseId, String question) async {
    final data = await _request('POST', '/api/ai/ask',
        body: {'courseId': courseId, 'question': question}) as Map<String, dynamic>;
    return AiAnswer(
      data['answer'].toString(),
      ((data['materialsUsed'] as List?) ?? const []).map((e) => e.toString()).toList(),
    );
  }

  // Used by the web bridge: a plain client that does not follow redirects.
  http.Client get rawClient => _http;
}

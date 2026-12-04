import 'dart:convert';

import 'package:eduverse_mobile/api.dart';
import 'package:eduverse_mobile/models.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:shared_preferences/shared_preferences.dart';

http.Response json(Object body, [int status = 200]) =>
    http.Response(jsonEncode(body), status, headers: {'content-type': 'application/json'});

const userJson = {'id': 7, 'fullName': 'Mona Ahmed', 'email': 'mona@eduverse.local', 'role': 'Student'};

void main() {
  setUp(() => SharedPreferences.setMockInitialValues({}));

  test('login stores the token and later calls send it as a Bearer header', () async {
    final seen = <http.BaseRequest>[];
    final client = MockClient((req) async {
      seen.add(req);
      if (req.url.path == '/api/auth/login') {
        final body = jsonDecode(req.body) as Map<String, dynamic>;
        expect(body['email'], 'mona@eduverse.local');
        expect(body['password'], 'Student@123');
        return json({'token': 'abc.def.ghi', 'expiresAt': '2026-12-04T00:00:00Z', 'user': userJson});
      }
      return json([
        {
          'id': 1,
          'title': 'Databases',
          'code': 'CS230',
          'description': 'SQL',
          'instructorId': 2,
          'instructorName': 'Dr. Sara',
          'studentCount': 4
        }
      ]);
    });
    final api = ApiClient(client: client, baseUrl: 'http://10.0.2.2:5080');
    await api.login(' mona@eduverse.local ', 'Student@123');
    expect(api.isLoggedIn, true);
    expect(api.user!.role, 'Student');
    final courses = await api.courses();
    expect(courses.single.code, 'CS230');
    expect(seen.last.url.toString(), 'http://10.0.2.2:5080/api/courses');
    expect(seen.last.headers['Authorization'], 'Bearer abc.def.ghi');
    // the login call itself carries no Authorization header
    expect(seen.first.headers.containsKey('Authorization'), false);
  });

  test('a 401 on a normal call logs the user out', () async {
    final client = MockClient((req) async {
      if (req.url.path == '/api/auth/login') {
        return json({'token': 't', 'expiresAt': '2026-12-04T00:00:00Z', 'user': userJson});
      }
      return json({'status': 401, 'title': 'Unauthorized'}, 401);
    });
    final api = ApiClient(client: client, baseUrl: 'http://x');
    var notified = 0;
    api.addListener(() => notified++);
    await api.login('a@b.c', 'pw');
    final before = notified;
    await expectLater(api.courses(), throwsA(isA<ApiException>().having((e) => e.status, 'status', 401)));
    expect(api.isLoggedIn, false);
    expect(notified, greaterThan(before));
  });

  test('wrong password shows the server message and does not log in', () async {
    final client = MockClient((req) async =>
        json({'status': 401, 'title': 'Wrong email or password.', 'detail': 'Wrong email or password.'}, 401));
    final api = ApiClient(client: client, baseUrl: 'http://x');
    await expectLater(api.login('a@b.c', 'bad'),
        throwsA(isA<ApiException>().having((e) => e.message, 'message', 'Wrong email or password.')));
    expect(api.isLoggedIn, false);
  });

  test('validation errors and conflicts surface a readable message', () async {
    final client = MockClient((req) async {
      if (req.method == 'POST') {
        return json({'title': 'One or more validation errors occurred.', 'errors': {'Password': ['The field Password must be a string with a minimum length of 6.']}}, 400);
      }
      return json({'status': 409, 'detail': 'Already enrolled.'}, 409);
    });
    final api = ApiClient(client: client, baseUrl: 'http://x')
      ..token = 't'
      ..user = const AppUser(1, 'A', 'a@b.c', 'Admin');
    await expectLater(api.createUser(fullName: 'x', email: 'y@z.c', password: '1', role: 'Student'),
        throwsA(isA<ApiException>().having((e) => e.message, 'message', contains('minimum length'))));
    await expectLater(api.course(1),
        throwsA(isA<ApiException>().having((e) => e.message, 'message', 'Already enrolled.')));
  });

  test('network failure explains how to fix the server address', () async {
    final client = MockClient((req) async => throw http.ClientException('connection refused'));
    final api = ApiClient(client: client, baseUrl: 'http://10.0.2.2:5080');
    await expectLater(
        api.login('a@b.c', 'pw'),
        throwsA(isA<ApiException>()
            .having((e) => e.status, 'status', 0)
            .having((e) => e.message, 'message', allOf(contains('10.0.2.2:5080'), contains('backend')))));
  });

  test('check-in, quiz submit and AI calls send the documented bodies', () async {
    final bodies = <String, Map<String, dynamic>>{};
    final client = MockClient((req) async {
      if (req.body.isNotEmpty) bodies[req.url.path] = jsonDecode(req.body) as Map<String, dynamic>;
      switch (req.url.path) {
        case '/api/attendance/checkin':
          return json({'message': 'Attendance recorded.'});
        case '/api/quizzes/3/submit':
          return json({'quizId': 3, 'score': 2, 'total': 3, 'percent': 66.7});
        case '/api/ai/ask':
          return json({'courseId': 1, 'answer': 'Because.', 'materialsUsed': ['Week 1']});
        default:
          return json({}, 404);
      }
    });
    final api = ApiClient(client: client, baseUrl: 'http://x')
      ..token = 't'
      ..user = const AppUser(1, 'A', 'a@b.c', 'Student');
    expect(await api.checkIn(12, ' ABCDEF123456 '), 'Attendance recorded.');
    expect(bodies['/api/attendance/checkin'], {'sessionId': 12, 'token': 'ABCDEF123456'});
    final r = await api.submitQuiz(3, {10: 100, 11: 104});
    expect(r.score, 2);
    expect(r.percent, 66.7);
    expect(bodies['/api/quizzes/3/submit']!['answers'], [
      {'questionId': 10, 'optionId': 100},
      {'questionId': 11, 'optionId': 104}
    ]);
    final a = await api.ask(1, 'why?');
    expect(a.answer, 'Because.');
    expect(a.materialsUsed, ['Week 1']);
  });

  test('server times without a zone are read as UTC', () {
    final d = parseDate('2026-12-03T10:00:00');
    expect(d.toUtc().hour, 10);
    expect(parseDate('2026-12-03T10:00:00Z').toUtc().hour, 10);
    expect(fmtSize(2048), '2.0 KB');
  });
}

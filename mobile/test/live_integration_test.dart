// Runs against a REAL EduVerse backend. Skipped unless EDUVERSE_TEST_URL is set:
//   EDUVERSE_TEST_URL=http://localhost:5080 flutter test test/live_integration_test.dart
import 'dart:io';
import 'dart:typed_data';

import 'package:eduverse_mobile/api.dart';
import 'package:eduverse_mobile/web_bridge.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:shared_preferences/shared_preferences.dart';

Future<ApiClient> loginAs(String url, String email, String pw) async {
  final c = ApiClient(baseUrl: url);
  await c.login(email, pw);
  return c;
}

void main() {
  final url = Platform.environment['EDUVERSE_TEST_URL'];
  final skip = url == null ? 'set EDUVERSE_TEST_URL to run' : false;
  SharedPreferences.setMockInitialValues({});

  test('login, me, wrong password, dashboards', () async {
    final admin = await loginAs(url!, 'admin@eduverse.local', 'Admin@123');
    expect(admin.user!.role, 'Admin');
    expect((await admin.me()).email, 'admin@eduverse.local');
    expect((await admin.dashboard('Admin'))['totalUsers'], greaterThan(0));
    final ins = await loginAs(url, 'sara@eduverse.local', 'Instructor@123');
    expect((await ins.dashboard('Instructor'))['courseCount'], isNotNull);
    final st = await loginAs(url, 'mona@eduverse.local', 'Student@123');
    expect((await st.dashboard('Student'))['enrolledCourseCount'], isNotNull);
    await expectLater(
        ApiClient(baseUrl: url).login('admin@eduverse.local', 'nope'),
        throwsA(isA<ApiException>().having((e) => e.message, 'message', 'Wrong email or password.')));
    // Token rejected -> session cleared (401 handling)
    final bad = ApiClient(baseUrl: url)..token = 'garbage'..user = admin.user;
    await expectLater(bad.users(), throwsA(isA<ApiException>()));
    expect(bad.isLoggedIn, false);
  }, skip: skip);

  test('admin: users + courses via API and web bridge', () async {
    final admin = await loginAs(url!, 'admin@eduverse.local', 'Admin@123');
    final stamp = DateTime.now().millisecondsSinceEpoch;
    final email = 'tmp$stamp@eduverse.local';
    final u = await admin.createUser(fullName: 'Tmp User', email: email, password: 'secret1', role: 'Student');
    expect((await admin.users()).any((x) => x.id == u.id), true);
    await expectLater(admin.createUser(fullName: 'x', email: email, password: 'secret1', role: 'Student'),
        throwsA(isA<ApiException>()));

    var r = await admin.web.editUser(u.id, fullName: 'Tmp Renamed', email: email, role: 'Student', newPassword: 'newpass1');
    expect(r.ok, true, reason: r.message);
    expect((await admin.users()).firstWhere((x) => x.id == u.id).fullName, 'Tmp Renamed');
    // the reset password really works
    await loginAs(url, email, 'newpass1');
    r = await admin.web.editUser(u.id, fullName: 'Tmp Renamed', email: email, role: 'Student', newPassword: '123');
    expect(r.ok, false);

    final instructors = await admin.users(role: 'Instructor');
    final c = await admin.createCourse(
        title: 'Tmp Course $stamp', code: 'TMP$stamp', description: 'd', instructorId: instructors.first.id);
    r = await admin.web.editCourse(c.id,
        title: 'Tmp Course Edited', code: 'TMP$stamp', description: 'd2', instructorId: instructors.last.id);
    expect(r.ok, true, reason: r.message);
    final edited = (await admin.courses()).firstWhere((x) => x.id == c.id);
    expect(edited.title, 'Tmp Course Edited');
    expect(edited.instructorId, instructors.last.id);
    r = await admin.web.deleteCourse(c.id);
    expect(r.ok, true, reason: r.message);
    expect((await admin.courses()).any((x) => x.id == c.id), false);
    r = await admin.web.deleteUser(u.id);
    expect(r.ok, true, reason: r.message);
    expect((await admin.users()).any((x) => x.id == u.id), false);
    // deleting a user with data is refused with the server's message
    final mona = (await admin.users()).firstWhere((x) => x.email == 'mona@eduverse.local');
    r = await admin.web.deleteUser(mona.id);
    expect(r.ok, false);
    expect(r.message, isNotEmpty);
    // deleting yourself is refused
    final me = admin.user!;
    r = await admin.web.deleteUser(me.id);
    expect(r.ok, false);
  }, skip: skip);

  test('instructor + student: enroll, QR attendance, materials, quizzes, report', () async {
    final ins = await loginAs(url!, 'sara@eduverse.local', 'Instructor@123');
    final st = await loginAs(url, 'karim@eduverse.local', 'Student@123');
    final course = (await ins.courses()).firstWhere((c) => c.code == 'CS101');

    // catalog + enroll (idempotent: ignore "already enrolled")
    final catalog = await st.catalog();
    expect(catalog.any((c) => c.id == course.id), true);
    try {
      await st.enrollSelf(course.id);
    } on ApiException catch (e) {
      expect(e.status, 409);
    }
    expect((await st.courses()).any((c) => c.id == course.id), true);
    final students = await ins.courseStudents(course.id);
    expect(students.any((s) => s.id == st.user!.id), true);

    // remove + add student
    await ins.removeStudent(course.id, st.user!.id);
    expect((await ins.courseStudents(course.id)).any((s) => s.id == st.user!.id), false);
    await ins.addStudent(course.id, st.user!.id);

    // attendance
    final s = await ins.startSession(course.id, 30);
    final t = await ins.sessionToken(s.sessionId);
    expect(t.token.length, 12);
    expect(t.secondsRemaining, lessThanOrEqualTo(5));
    await expectLater(st.checkIn(s.sessionId, 'WRONGCODE000'), throwsA(isA<ApiException>()));
    final msg = await st.checkIn(s.sessionId, (await ins.sessionToken(s.sessionId)).token);
    expect(msg, contains('recorded'));
    await expectLater(st.checkIn(s.sessionId, (await ins.sessionToken(s.sessionId)).token),
        throwsA(isA<ApiException>().having((e) => e.status, 'status', 409)));
    final recs = await ins.sessionRecords(s.sessionId);
    expect(recs.any((r) => r.studentId == st.user!.id), true);
    final mine = await st.myAttendance();
    expect(mine.any((m) => m.sessionId == s.sessionId), true);
    final sessions = await ins.sessions(course.id);
    expect(sessions.firstWhere((x) => x.id == s.sessionId).isActive, true);
    await ins.closeSession(s.sessionId);
    await expectLater(ins.sessionToken(s.sessionId),
        throwsA(isA<ApiException>().having((e) => e.status, 'status', 410)));

    // materials
    final bytes = Uint8List.fromList('hello eduverse'.codeUnits);
    await ins.uploadMaterial(courseId: course.id, title: 'Live test', fileName: 'live.txt', bytes: bytes);
    final mats = await st.materials(course.id);
    final m = mats.firstWhere((x) => x.title == 'Live test');
    expect(String.fromCharCodes(await st.downloadMaterial(m.id)), 'hello eduverse');
    // AI without a Gemini key answers with a readable message
    try {
      await st.summarize(m.id);
    } on ApiException catch (e) {
      expect([503, 502, 400], contains(e.status));
      expect(e.message, isNotEmpty);
    }
    await ins.deleteMaterial(m.id);
    expect((await ins.materials(course.id)).any((x) => x.title == 'Live test'), false);

    // quizzes
    final quizzes = await st.quizzes(course.id);
    expect(quizzes, isNotEmpty);
    {
      final q = await st.quiz(quizzes.first.id);
      expect(q.questions.first.options.first.isCorrect, isNull); // hidden from students
      final iq = await ins.quiz(quizzes.first.id);
      expect(iq.questions.first.options.any((o) => o.isCorrect == true), true);
      final answers = {for (final qq in q.questions) qq.id: qq.options.first.id};
      try {
        final res = await st.submitQuiz(q.id, answers);
        expect(res.total, q.questions.length);
        final results = await ins.web.quizResults(q.id);
        expect(results.rows.any((r) => r[1].contains('Karim')), true);
      } on ApiException catch (e) {
        expect(e.status, 409); // already submitted in an earlier run
        final results = await ins.web.quizResults(q.id);
        expect(results.rows, isNotEmpty);
      }
    }
    final report = await ins.web.courseReport(course.id);
    expect(report.rows, isNotEmpty);
    expect(report.rows.first.length, 7);
  }, skip: skip);

  test('profile update through the web bridge', () async {
    final st = await loginAs(url!, 'nour@eduverse.local', 'Student@123');
    var r = await st.web.updateProfile(fullName: 'Nour Ibrahim', email: 'nour@eduverse.local');
    expect(r.ok, true, reason: r.message);
    r = await st.web.updateProfile(
        fullName: 'Nour Ibrahim', email: 'nour@eduverse.local', currentPassword: 'wrong', newPassword: 'abcdef');
    expect(r.ok, false);
    // password missing from memory -> asks for it
    st.sessionPassword = null;
    st.web.reset();
    await expectLater(st.web.quizResults(1), throwsA(isA<NeedPasswordException>()));
  }, skip: skip);
}

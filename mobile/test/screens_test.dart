import 'dart:convert';

import 'package:eduverse_mobile/api.dart';
import 'package:eduverse_mobile/main.dart';
import 'package:eduverse_mobile/screens/quiz_screens.dart';
import 'package:eduverse_mobile/screens/student_screens.dart';
import 'package:flutter/foundation.dart' show TargetPlatform, debugDefaultTargetPlatformOverride;
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:material_ui/material_ui.dart';
import 'package:shared_preferences/shared_preferences.dart';

http.Response json(Object body, [int status = 200]) =>
    http.Response(jsonEncode(body), status, headers: {'content-type': 'application/json'});

MockClient fakeServer() => MockClient((req) async {
      switch (req.url.path) {
        case '/api/auth/login':
          final b = jsonDecode(req.body) as Map<String, dynamic>;
          if (b['password'] != 'Student@123') {
            return json({'status': 401, 'detail': 'Wrong email or password.'}, 401);
          }
          return json({
            'token': 'tok',
            'expiresAt': '2026-12-04T00:00:00Z',
            'user': {'id': 7, 'fullName': 'Mona Ahmed', 'email': 'mona@eduverse.local', 'role': 'Student'}
          });
        case '/api/dashboard/student':
          return json({
            'enrolledCourseCount': 1,
            'totalSessionsHeld': 4,
            'totalAttended': 3,
            'overallAttendanceRatePercent': 75.0,
            'quizzes': {'available': 2, 'attempted': 1, 'averageScorePercent': 80.0, 'attempts': []},
            'courses': [
              {'courseId': 1, 'title': 'Databases', 'code': 'CS230', 'sessionsHeld': 4, 'attended': 3, 'ratePercent': 75.0}
            ]
          });
        case '/api/quizzes/3':
          return json({
            'id': 3,
            'courseId': 1,
            'title': 'SQL basics',
            'createdAt': '2026-12-01T10:00:00',
            'questions': [
              {'id': 10, 'text': 'Which keyword reads rows?', 'options': [{'id': 100, 'text': 'SELECT'}, {'id': 101, 'text': 'DROP'}]},
              {'id': 11, 'text': 'Which keyword removes a table?', 'options': [{'id': 102, 'text': 'DROP'}, {'id': 103, 'text': 'SELECT'}]},
            ]
          });
        case '/api/quizzes/3/submit':
          final b = jsonDecode(req.body) as Map<String, dynamic>;
          final answers = (b['answers'] as List).length;
          return json({'quizId': 3, 'score': answers, 'total': 2, 'percent': 100.0});
        case '/api/attendance/checkin':
          final b = jsonDecode(req.body) as Map<String, dynamic>;
          if (b['token'] == 'GOODCODE1234' && b['sessionId'] == 5) {
            return json({'message': 'Attendance recorded.'});
          }
          return json({'status': 400, 'detail': 'Invalid or expired code. Scan the screen again.'}, 400);
        default:
          return json({'status': 404, 'detail': 'Not found.'}, 404);
      }
    });

void main() {
  setUp(() {
    SharedPreferences.setMockInitialValues({});
    ApiClient.instance = ApiClient(client: fakeServer(), baseUrl: 'http://10.0.2.2:5080');
  });

  testWidgets('login: wrong password shows the error, right password opens the student dashboard',
      (tester) async {
    // phone-sized screen: the login card with the logo is taller than the default 800x600 test window
    tester.view.physicalSize = const Size(460, 900);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);
    await tester.pumpWidget(EduVerseApp(client: ApiClient.instance));
    expect(find.text('Sign in to continue to your account.'), findsOneWidget);
    expect(find.textContaining('Sign up'), findsNothing); // no self-registration

    await tester.tap(find.byKey(const Key('loginButton')));
    await tester.pump();
    expect(find.text('Enter your email and password.'), findsOneWidget);

    await tester.enterText(find.byKey(const Key('emailField')), 'mona@eduverse.local');
    await tester.enterText(find.byKey(const Key('passwordField')), 'wrong');
    await tester.tap(find.byKey(const Key('loginButton')));
    await tester.pumpAndSettle();
    expect(find.text('Wrong email or password.'), findsOneWidget);

    await tester.enterText(find.byKey(const Key('passwordField')), 'Student@123');
    await tester.tap(find.byKey(const Key('loginButton')));
    await tester.pumpAndSettle();
    expect(find.text('Welcome back,'), findsOneWidget);
    expect(find.text('Mona Ahmed'), findsWidgets);
    expect(find.text('Attendance rate'), findsOneWidget);
    expect(find.text('75%'), findsWidgets);
    expect(ApiClient.instance.isLoggedIn, true);

    // drawer shows the student menu, then log out returns to the login screen
    await tester.tap(find.byIcon(Icons.menu));
    await tester.pumpAndSettle();
    expect(find.text('Course catalog'), findsOneWidget);
    expect(find.text('Check in'), findsOneWidget);
    expect(find.text('Users'), findsNothing);
    await tester.tap(find.byKey(const Key('logoutTile')));
    await tester.pumpAndSettle();
    expect(find.text('Sign in to continue to your account.'), findsOneWidget);
  });

  testWidgets('check-in screen: success and error messages', (tester) async {
    ApiClient.instance
      ..token = 'tok'
      ..user = null;
    await tester.pumpWidget(const MaterialApp(home: Scaffold(body: CheckInScreen())));

    await tester.tap(find.byKey(const Key('checkInButton')));
    await tester.pump();
    expect(find.byKey(const Key('checkInError')), findsOneWidget);

    await tester.enterText(find.byKey(const Key('sessionIdField')), '5');
    await tester.enterText(find.byKey(const Key('codeField')), 'BADCODE');
    await tester.tap(find.byKey(const Key('checkInButton')));
    await tester.pumpAndSettle();
    expect(find.text('Invalid or expired code. Scan the screen again.'), findsOneWidget);

    await tester.enterText(find.byKey(const Key('codeField')), 'GOODCODE1234');
    await tester.tap(find.byKey(const Key('checkInButton')));
    await tester.pumpAndSettle();
    expect(find.text('Attendance recorded.'), findsOneWidget);

    // pasting the QR text "<sessionId>:<code>" also works
    await tester.enterText(find.byKey(const Key('sessionIdField')), '');
    await tester.enterText(find.byKey(const Key('codeField')), '5:GOODCODE1234');
    await tester.tap(find.byKey(const Key('checkInButton')));
    await tester.pumpAndSettle();
    expect(find.text('Attendance recorded.'), findsOneWidget);
  });

  testWidgets('quiz: must answer everything, then submit and see the score', (tester) async {
    ApiClient.instance
      ..token = 'tok'
      ..user = null;
    await tester.pumpWidget(const MaterialApp(home: TakeQuizScreen(quizId: 3)));
    await tester.pumpAndSettle();
    expect(find.text('SQL basics'), findsOneWidget);

    await tester.tap(find.byKey(const Key('opt_100')));
    await tester.pump();
    await tester.ensureVisible(find.byKey(const Key('submitQuiz')));
    await tester.tap(find.byKey(const Key('submitQuiz')));
    await tester.pump();
    expect(find.textContaining('Answer every question first'), findsOneWidget);

    await tester.tap(find.byKey(const Key('opt_102')));
    await tester.pump();
    await tester.ensureVisible(find.byKey(const Key('submitQuiz')));
    await tester.tap(find.byKey(const Key('submitQuiz')));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Submit').last);
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('scoreText')), findsOneWidget);
    expect(find.text('2 / 2'), findsOneWidget);
  });

  testWidgets('check-in: scan button is hidden on Linux desktop, shown on Android', (tester) async {
    ApiClient.instance
      ..token = 'tok'
      ..user = null;
    debugDefaultTargetPlatformOverride = TargetPlatform.linux;
    await tester.pumpWidget(const MaterialApp(home: Scaffold(body: CheckInScreen())));
    expect(find.byKey(const Key('scanButton')), findsNothing);
    expect(find.byKey(const Key('sessionIdField')), findsOneWidget);

    debugDefaultTargetPlatformOverride = TargetPlatform.android;
    await tester.pumpWidget(const MaterialApp(home: Scaffold(body: SizedBox())));
    await tester.pumpWidget(const MaterialApp(home: Scaffold(body: CheckInScreen())));
    expect(find.byKey(const Key('scanButton')), findsOneWidget);
    expect(find.byKey(const Key('sessionIdField')), findsOneWidget); // typing still works
    debugDefaultTargetPlatformOverride = null;
  });

  testWidgets('wide window: side navigation, role chip and overflow menu with Profile and Log out',
      (tester) async {
    tester.view.physicalSize = const Size(1400, 900);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);
    await tester.pumpWidget(EduVerseApp(client: ApiClient.instance));
    await tester.enterText(find.byKey(const Key('emailField')), 'mona@eduverse.local');
    await tester.enterText(find.byKey(const Key('passwordField')), 'Student@123');
    await tester.tap(find.byKey(const Key('loginButton')));
    await tester.pumpAndSettle();
    expect(find.text('Welcome back,'), findsOneWidget);
    expect(find.text('Mona Ahmed'), findsWidgets);
    expect(find.byKey(const Key('roleChip')), findsOneWidget);
    expect(find.text('Course catalog'), findsOneWidget); // permanent side navigation
    await tester.tap(find.byKey(const Key('overflowMenu')));
    await tester.pumpAndSettle();
    expect(find.text('Profile'), findsWidgets);
    await tester.tap(find.text('Log out').last);
    await tester.pumpAndSettle();
    expect(find.text('Sign in to continue to your account.'), findsOneWidget);
  });
}

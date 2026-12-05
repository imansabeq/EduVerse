/// Parses a server timestamp. The API sends UTC times without a "Z" suffix,
/// so one is added before parsing, then the time is shown in local time.
DateTime parseDate(dynamic v) {
  if (v == null) return DateTime.fromMillisecondsSinceEpoch(0);
  var s = v.toString();
  final hasZone = s.endsWith('Z') || RegExp(r'[+-]\d\d:\d\d$').hasMatch(s);
  if (!hasZone) s = '${s}Z';
  return (DateTime.tryParse(s) ?? DateTime.fromMillisecondsSinceEpoch(0)).toLocal();
}

String _two(int n) => n.toString().padLeft(2, '0');

String fmtDateTime(DateTime d) =>
    '${d.year}-${_two(d.month)}-${_two(d.day)} ${_two(d.hour)}:${_two(d.minute)}';

String fmtSize(int bytes) {
  if (bytes < 1024) return '$bytes B';
  if (bytes < 1024 * 1024) return '${(bytes / 1024).toStringAsFixed(1)} KB';
  return '${(bytes / (1024 * 1024)).toStringAsFixed(1)} MB';
}

int _int(dynamic v) => v is int ? v : (v is num ? v.toInt() : int.tryParse('$v') ?? 0);
double _dbl(dynamic v) => v is num ? v.toDouble() : double.tryParse('$v') ?? 0;
String _str(dynamic v) => v == null ? '' : v.toString();

class AppUser {
  final int id;
  final String fullName;
  final String email;
  final String role;

  /// Tidy per-role number from the server (student 1..N, instructor 1..N).
  /// 0 when the server did not send one; the screens then fall back to the id.
  final int number;
  const AppUser(this.id, this.fullName, this.email, this.role, [this.number = 0]);
  factory AppUser.fromJson(Map<String, dynamic> j) => AppUser(
      _int(j['id']), _str(j['fullName']), _str(j['email']), _str(j['role']), _int(j['number']));
  Map<String, dynamic> toJson() =>
      {'id': id, 'fullName': fullName, 'email': email, 'role': role, 'number': number};
}

class Course {
  final int id;
  final String title;
  final String code;
  final String description;
  final int instructorId;
  final String instructorName;
  final int studentCount;
  const Course(this.id, this.title, this.code, this.description, this.instructorId,
      this.instructorName, this.studentCount);
  factory Course.fromJson(Map<String, dynamic> j) => Course(
      _int(j['id']),
      _str(j['title']),
      _str(j['code']),
      _str(j['description']),
      _int(j['instructorId']),
      _str(j['instructorName']),
      _int(j['studentCount']));
}

class SessionInfo {
  final int id;
  final int courseId;
  final String courseTitle;
  final DateTime startsAt;
  final DateTime expiresAt;
  final bool isActive;
    final int presentCount;
  final int enrolledCount;
  final String location;
  const SessionInfo(this.id, this.courseId, this.courseTitle, this.startsAt, this.expiresAt,
      this.isActive, this.presentCount, this.enrolledCount, [this.location = '']);
  factory SessionInfo.fromJson(Map<String, dynamic> j) => SessionInfo(
      _int(j['id']),
      _int(j['courseId']),
      _str(j['courseTitle']),
      parseDate(j['startsAt']),
      parseDate(j['expiresAt']),
            j['isActive'] == true,
      _int(j['presentCount']),
      _int(j['enrolledCount']),
      _str(j['location']));
}

class SessionCreated {
  final int sessionId;
  final String token;
  final DateTime sessionExpiresAt;
  const SessionCreated(this.sessionId, this.token, this.sessionExpiresAt);
  factory SessionCreated.fromJson(Map<String, dynamic> j) => SessionCreated(
      _int(j['sessionId']), _str(j['token']), parseDate(j['sessionExpiresAt']));
}

class TokenInfo {
  final int sessionId;
  final String token;
  final double secondsRemaining;
  const TokenInfo(this.sessionId, this.token, this.secondsRemaining);
  factory TokenInfo.fromJson(Map<String, dynamic> j) =>
      TokenInfo(_int(j['sessionId']), _str(j['token']), _dbl(j['secondsRemaining']));
}

class AttendanceRecord {
  final int studentId;
  final String studentName;
  final DateTime markedAt;
  const AttendanceRecord(this.studentId, this.studentName, this.markedAt);
  factory AttendanceRecord.fromJson(Map<String, dynamic> j) => AttendanceRecord(
      _int(j['studentId']), _str(j['studentName']), parseDate(j['markedAt']));
}

class MyAttendance {
  final int sessionId;
  final int courseId;
  final String courseTitle;
  final DateTime markedAt;
  const MyAttendance(this.sessionId, this.courseId, this.courseTitle, this.markedAt);
  factory MyAttendance.fromJson(Map<String, dynamic> j) => MyAttendance(
      _int(j['sessionId']), _int(j['courseId']), _str(j['courseTitle']), parseDate(j['markedAt']));
}

class CourseMaterial {
  final int id;
  final int courseId;
  final String title;
  final String fileName;
  final int sizeBytes;
  final DateTime uploadedAt;
  final String uploadedBy;
  const CourseMaterial(this.id, this.courseId, this.title, this.fileName, this.sizeBytes,
      this.uploadedAt, this.uploadedBy);
  factory CourseMaterial.fromJson(Map<String, dynamic> j) => CourseMaterial(
      _int(j['id']),
      _int(j['courseId']),
      _str(j['title']),
      _str(j['fileName']),
      _int(j['sizeBytes']),
      parseDate(j['uploadedAt']),
      _str(j['uploadedBy']));
}

class QuizSummary {
  final int id;
  final String title;
  final DateTime createdAt;
  final int questionCount;
  const QuizSummary(this.id, this.title, this.createdAt, this.questionCount);
  factory QuizSummary.fromJson(Map<String, dynamic> j) => QuizSummary(
      _int(j['id']), _str(j['title']), parseDate(j['createdAt']), _int(j['questionCount']));
}

class QuizOption {
  final int id;
  final String text;
  final bool? isCorrect;
  const QuizOption(this.id, this.text, this.isCorrect);
  factory QuizOption.fromJson(Map<String, dynamic> j) =>
      QuizOption(_int(j['id']), _str(j['text']), j['isCorrect'] is bool ? j['isCorrect'] as bool : null);
}

class QuizQuestion {
  final int id;
  final String text;
  final List<QuizOption> options;
  const QuizQuestion(this.id, this.text, this.options);
  factory QuizQuestion.fromJson(Map<String, dynamic> j) => QuizQuestion(
      _int(j['id']),
      _str(j['text']),
      ((j['options'] as List?) ?? const [])
          .map((o) => QuizOption.fromJson(o as Map<String, dynamic>))
          .toList());
}

class Quiz {
  final int id;
  final int courseId;
  final String title;
  final List<QuizQuestion> questions;
  const Quiz(this.id, this.courseId, this.title, this.questions);
  factory Quiz.fromJson(Map<String, dynamic> j) => Quiz(
      _int(j['id']),
      _int(j['courseId']),
      _str(j['title']),
      ((j['questions'] as List?) ?? const [])
          .map((q) => QuizQuestion.fromJson(q as Map<String, dynamic>))
          .toList());
}

class QuizResult {
  final int quizId;
  final int score;
  final int total;
  final double percent;
  const QuizResult(this.quizId, this.score, this.total, this.percent);
  factory QuizResult.fromJson(Map<String, dynamic> j) =>
      QuizResult(_int(j['quizId']), _int(j['score']), _int(j['total']), _dbl(j['percent']));
}

class QuizAttemptInfo {
  final int quizId;
  final String quizTitle;
  final int score;
  final int total;
  final DateTime submittedAt;
  const QuizAttemptInfo(this.quizId, this.quizTitle, this.score, this.total, this.submittedAt);
  factory QuizAttemptInfo.fromJson(Map<String, dynamic> j) => QuizAttemptInfo(
      _int(j['quizId']),
      _str(j['quizTitle']),
      _int(j['score']),
      _int(j['total']),
      parseDate(j['submittedAt']));
}

class AiAnswer {
  final String answer;
  final List<String> materialsUsed;
  const AiAnswer(this.answer, this.materialsUsed);
}

/// Simple name/value pair list used by the dashboards.
class StatItem {
  final String label;
  final String value;
  const StatItem(this.label, this.value);
}

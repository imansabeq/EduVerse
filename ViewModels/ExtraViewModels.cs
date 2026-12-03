using Microsoft.AspNetCore.Mvc.Rendering;

namespace EduVerse.Api.ViewModels;

// ---------- Quiz results (instructor) ----------
public class QuizResultRowVm
{
    public string StudentName { get; set; } = "";
    public string Email { get; set; } = "";
    public int Score { get; set; }
    public int Total { get; set; }
    public double Percent { get; set; }
    public DateTime SubmittedAt { get; set; }
}

public class QuizResultsVm
{
    public int QuizId { get; set; }
    public string QuizTitle { get; set; } = "";
    public int CourseId { get; set; }
    public string CourseTitle { get; set; } = "";
    public int EnrolledCount { get; set; }
    public List<QuizResultRowVm> Rows { get; set; } = new();
}

// ---------- Session attendance (instructor) ----------
public class SessionAttendanceRowVm
{
    public int StudentId { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public bool Present { get; set; }
    public DateTime? MarkedAt { get; set; }
}

public class SessionAttendanceVm
{
    public int SessionId { get; set; }
    public int CourseId { get; set; }
    public string CourseTitle { get; set; } = "";
    public DateTime StartsAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public bool IsActive { get; set; }
    public int Present { get; set; }
    public int Enrolled { get; set; }
    public List<SessionAttendanceRowVm> Rows { get; set; } = new();
}

// ---------- Admin edit ----------
public class AdminCourseEditVm
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Code { get; set; } = "";
    public string Description { get; set; } = "";
    public int InstructorId { get; set; }
    public int Enrolled { get; set; }
    public int Materials { get; set; }
    public List<SelectListItem> Instructors { get; set; } = new();
}

public class AdminUserEditVm
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Role { get; set; } = "";
    public string? NewPassword { get; set; }
    public List<SelectListItem> Roles { get; set; } = new();
}

// ---------- Profile ----------
public class ProfileVm
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Role { get; set; } = "";
    public string? CurrentPassword { get; set; }
    public string? NewPassword { get; set; }
}

// ---------- Course report ----------
public class CourseReportRowVm
{
    public int StudentId { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public int Attended { get; set; }
    public int Sessions { get; set; }
    public double AttendancePercent { get; set; }
    public int QuizzesTaken { get; set; }
    public int QuizzesAvailable { get; set; }
    public double QuizAveragePercent { get; set; }
}

public class CourseReportVm
{
    public int CourseId { get; set; }
    public string CourseTitle { get; set; } = "";
    public string CourseCode { get; set; } = "";
    public int Sessions { get; set; }
    public int Quizzes { get; set; }
    public List<CourseReportRowVm> Rows { get; set; } = new();
}

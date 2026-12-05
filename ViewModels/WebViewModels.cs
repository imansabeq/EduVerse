using Microsoft.AspNetCore.Mvc.Rendering;

namespace EduVerse.Api.ViewModels;

// ---------- Account ----------
public class LoginVm
{
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
    public string? ReturnUrl { get; set; }
    public string? Error { get; set; }
}

// ---------- Shared rows ----------
public class UserRowVm
{
    public int Id { get; set; }
    /// <summary>Tidy per-role number shown in the tables (student 1..N, instructor 1..N).</summary>
    public int Number { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Role { get; set; } = "";
}

public class CourseRowVm
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Code { get; set; } = "";
    public string Description { get; set; } = "";
    public string InstructorName { get; set; } = "";
    public int StudentCount { get; set; }
    public int MaterialCount { get; set; }
    /// <summary>Student catalog only: true when the current student is already enrolled.</summary>
    public bool Enrolled { get; set; }
}

public class MaterialRowVm
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string FileName { get; set; } = "";
    public string SizeText { get; set; } = "";
    public DateTime UploadedAt { get; set; }
    public string UploadedBy { get; set; } = "";
}

// ---------- Admin ----------
public class AdminDashboardVm
{
    public int TotalUsers { get; set; }
    public int Admins { get; set; }
    public int Instructors { get; set; }
    public int Students { get; set; }
    public int TotalCourses { get; set; }
    public int TotalEnrollments { get; set; }
    public int TotalMaterials { get; set; }
    public int TotalQuizzes { get; set; }
    public int AttendanceSessions { get; set; }
    public int CheckIns { get; set; }
    public double AttendanceRatePercent { get; set; }
}

public class UsersPageVm
{
    public List<UserRowVm> Users { get; set; } = new();
    public string? RoleFilter { get; set; }
}

public class CreateUserVm
{
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
    public string Role { get; set; } = "Student";
}

public class CreateCourseVm
{
    public string Title { get; set; } = "";
    public string Code { get; set; } = "";
    public string? Description { get; set; }
    public int InstructorId { get; set; }
    public List<SelectListItem> Instructors { get; set; } = new();
}

// ---------- Instructor ----------
public class StudentsPageVm
{
    public int CourseId { get; set; }
    public string CourseTitle { get; set; } = "";
    public List<UserRowVm> Students { get; set; } = new();
}

public class SessionRowVm
{
    public string Location { get; set; } = "";
    public int Id { get; set; }
    public DateTime StartsAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public bool IsActive { get; set; }
    public int Present { get; set; }
    public int Enrolled { get; set; }
}

public class SessionsPageVm
{
    public int CourseId { get; set; }
    public string CourseTitle { get; set; } = "";
    public List<SessionRowVm> Sessions { get; set; } = new();
}

public class SessionQrVm
{
    public string Location { get; set; } = "";
    public int SessionId { get; set; }
    public string CourseTitle { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
}

public class MaterialsPageVm
{
    public int CourseId { get; set; }
    public string CourseTitle { get; set; } = "";
    public List<MaterialRowVm> Materials { get; set; } = new();
}

public class QuizRowVm
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public int QuestionCount { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class QuizzesPageVm
{
    public int CourseId { get; set; }
    public string CourseTitle { get; set; } = "";
    public List<QuizRowVm> Quizzes { get; set; } = new();
    public List<SelectListItem> Materials { get; set; } = new();
}

// ---------- Student ----------
public class MyCourseRowVm
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Code { get; set; } = "";
    public string InstructorName { get; set; } = "";
    public int SessionsHeld { get; set; }
    public int Attended { get; set; }
    public double RatePercent { get; set; }
}

public class ActiveSessionVm
{
    public string Location { get; set; } = "";
    public int Id { get; set; }
    public string CourseTitle { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
}

public class CheckInVm
{
    public int? SessionId { get; set; }
    public string Token { get; set; } = "";
    public List<ActiveSessionVm> ActiveSessions { get; set; } = new();
}

public class MyAttendanceRowVm
{
    public string Location { get; set; } = "";
    public int SessionId { get; set; }
    public string CourseTitle { get; set; } = "";
    public DateTime MarkedAt { get; set; }
}

public class AssistantVm
{
    public int CourseId { get; set; }
    public string Question { get; set; } = "";
    public string? Answer { get; set; }
    public List<string> MaterialsUsed { get; set; } = new();
    public List<SelectListItem> Courses { get; set; } = new();
}

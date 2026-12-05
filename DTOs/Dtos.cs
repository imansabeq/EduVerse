using System.ComponentModel.DataAnnotations;

namespace EduVerse.Api.DTOs;

// ---------- Auth / users ----------
public class RegisterRequest
{
    [Required, StringLength(100)] public string FullName { get; set; } = "";
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required, MinLength(6)] public string Password { get; set; } = "";
}

public class LoginRequest
{
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required] public string Password { get; set; } = "";
}

public class CreateUserRequest : RegisterRequest
{
    /// <summary>Admin, Instructor or Student.</summary>
    [Required] public string Role { get; set; } = "";
}

public record UserDto(int Id, string FullName, string Email, string Role, int Number = 0);
public record AuthResponse(string Token, DateTime ExpiresAt, UserDto User);

// ---------- Courses ----------
public class CreateCourseRequest
{
    [Required, StringLength(200)] public string Title { get; set; } = "";
    [Required, StringLength(30)] public string Code { get; set; } = "";
    [StringLength(2000)] public string? Description { get; set; }
    /// <summary>Only used when an Admin creates the course. Instructors always own what they create.</summary>
    public int? InstructorId { get; set; }
}

public class EnrollRequest
{
    public int StudentId { get; set; }
}

public record CourseDto(int Id, string Title, string Code, string Description, int InstructorId, string InstructorName, int StudentCount);

// ---------- Attendance ----------
public class CreateSessionRequest
{
    public string Location { get; set; } = "";
    public int CourseId { get; set; }
    [Range(1, 600)] public int DurationMinutes { get; set; } = 90;
}

public class CheckInRequest
{
    public int SessionId { get; set; }
    [Required] public string Token { get; set; } = "";
}

public record SessionCreatedDto(int SessionId, string Token, DateTime TokenExpiresAt, DateTime SessionExpiresAt, int TokenWindowSeconds);
public record TokenDto(int SessionId, string Token, DateTime TokenExpiresAt, double SecondsRemaining);
public record SessionDto(int Id, int CourseId, string CourseTitle, DateTime StartsAt, DateTime ExpiresAt, bool IsActive, int PresentCount, int EnrolledCount, string Location);
public record AttendanceRecordDto(int StudentId, string StudentName, DateTime MarkedAt);
public record MyAttendanceDto(int SessionId, int CourseId, string CourseTitle, DateTime MarkedAt);

// ---------- Materials ----------
public class UploadMaterialRequest
{
    [Required, StringLength(200)] public string Title { get; set; } = "";
    [Required] public IFormFile File { get; set; } = null!;
}

public record MaterialDto(int Id, int CourseId, string Title, string FileName, long SizeBytes, DateTime UploadedAt, string UploadedBy);

// ---------- Quizzes ----------
public record OptionDto(int Id, string Text, bool? IsCorrect);
public record QuestionDto(int Id, string Text, List<OptionDto> Options);
public record QuizDto(int Id, int CourseId, int? MaterialId, string Title, DateTime CreatedAt, List<QuestionDto> Questions);

public class AnswerItem
{
    public int QuestionId { get; set; }
    public int OptionId { get; set; }
}

public class SubmitQuizRequest
{
    [Required] public List<AnswerItem> Answers { get; set; } = new();
}

public record QuizResultDto(int QuizId, int Score, int Total, double Percent);

// ---------- AI ----------
public class GenerateQuizRequest
{
    public int CourseId { get; set; }
    /// <summary>Optional. Leave empty to build the quiz from every material in the course.</summary>
    public int? MaterialId { get; set; }
    [Range(1, 20)] public int NumQuestions { get; set; } = 5;
}

public class SummarizeRequest
{
    public int MaterialId { get; set; }
}

public class AskRequest
{
    public int CourseId { get; set; }
    [Required, StringLength(2000)] public string Question { get; set; } = "";
}

public record SummaryDto(int MaterialId, string Summary);
public record AnswerDto(int CourseId, string Answer, List<string> MaterialsUsed);

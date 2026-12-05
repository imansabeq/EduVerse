namespace EduVerse.Api.Models;

public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Instructor = "Instructor";
    public const string Student = "Student";
    public static readonly string[] All = { Admin, Instructor, Student };
}

public class User
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = AppRoles.Student;
}

public class Course
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Code { get; set; } = "";
    public string Description { get; set; } = "";
    public int InstructorId { get; set; }
    public User? Instructor { get; set; }
    public List<Enrollment> Enrollments { get; set; } = new();
    public List<Material> Materials { get; set; } = new();
}

public class Enrollment
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    public int StudentId { get; set; }
    public User? Student { get; set; }
    public DateTime EnrolledAt { get; set; } = DateTime.UtcNow;
}

public class Material
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    public string Title { get; set; } = "";
    /// <summary>Generated file name inside the uploads folder (never the user's file name).</summary>
    public string FilePath { get; set; } = "";
    public string OriginalFileName { get; set; } = "";
    public string ContentType { get; set; } = "application/octet-stream";
    public long SizeBytes { get; set; }
    public int UploadedById { get; set; }
    public User? UploadedBy { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}

public class AttendanceSession
{
    public string Location { get; set; } = "";
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    public int InstructorId { get; set; }
    public User? Instructor { get; set; }
    public DateTime StartsAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    /// <summary>Per-session random secret used as the HMAC key for the rotating QR token. Never sent to clients.</summary>
    public string Secret { get; set; } = "";
}

public class AttendanceRecord
{
    public int Id { get; set; }
    public int SessionId { get; set; }
    public AttendanceSession? Session { get; set; }
    public int StudentId { get; set; }
    public User? Student { get; set; }
    public DateTime MarkedAt { get; set; } = DateTime.UtcNow;
}

public class Quiz
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    /// <summary>Null means the quiz covers the whole course.</summary>
    public int? MaterialId { get; set; }
    public Material? Material { get; set; }
    public int CreatedById { get; set; }
    public User? CreatedBy { get; set; }
    public string Title { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<Question> Questions { get; set; } = new();
}

public class Question
{
    public int Id { get; set; }
    public int QuizId { get; set; }
    public Quiz? Quiz { get; set; }
    public string Text { get; set; } = "";
    public List<QuestionOption> Options { get; set; } = new();
}

public class QuestionOption
{
    public int Id { get; set; }
    public int QuestionId { get; set; }
    public Question? Question { get; set; }
    public string Text { get; set; } = "";
    public bool IsCorrect { get; set; }
}

public class QuizAttempt
{
    public int Id { get; set; }
    public int QuizId { get; set; }
    public Quiz? Quiz { get; set; }
    public int StudentId { get; set; }
    public User? Student { get; set; }
    public int Score { get; set; }
    public int Total { get; set; }
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
}

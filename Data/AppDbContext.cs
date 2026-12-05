using EduVerse.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace EduVerse.Api.Data;

/// <summary>Makes every DateTime come back from the database marked as UTC, so JSON shows "Z".</summary>
public class UtcDateTimeConverter : ValueConverter<DateTime, DateTime>
{
    public UtcDateTimeConverter()
        : base(v => v.ToUniversalTime(), v => DateTime.SpecifyKind(v, DateTimeKind.Utc))
    {
    }
}

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<Material> Materials => Set<Material>();
    public DbSet<AttendanceSession> AttendanceSessions => Set<AttendanceSession>();
    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();
    public DbSet<Quiz> Quizzes => Set<Quiz>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<QuestionOption> QuestionOptions => Set<QuestionOption>();
    public DbSet<QuizAttempt> QuizAttempts => Set<QuizAttempt>();
    public DbSet<CourseEvent> CourseEvents => Set<CourseEvent>();
    public DbSet<CourseFeedback> CourseFeedbacks => Set<CourseFeedback>();
    public DbSet<GradeItem> GradeItems => Set<GradeItem>();
    public DbSet<GradeEntry> GradeEntries => Set<GradeEntry>();
    public DbSet<CourseSurvey> CourseSurveys => Set<CourseSurvey>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>().HasIndex(u => u.Email).IsUnique();
        modelBuilder.Entity<Course>().HasIndex(c => c.Code).IsUnique();
        modelBuilder.Entity<Enrollment>().HasIndex(e => new { e.CourseId, e.StudentId }).IsUnique();
        modelBuilder.Entity<CourseFeedback>().HasIndex(f => new { f.CourseId, f.StudentId }).IsUnique();
        modelBuilder.Entity<CourseSurvey>().HasIndex(f => new { f.CourseId, f.StudentId }).IsUnique();
        modelBuilder.Entity<GradeEntry>().HasIndex(e => new { e.GradeItemId, e.StudentId }).IsUnique();

        // One check-in per student per session, enforced by the database itself.
        modelBuilder.Entity<AttendanceRecord>().HasIndex(r => new { r.SessionId, r.StudentId }).IsUnique();

        // One attempt per student per quiz.
        modelBuilder.Entity<QuizAttempt>().HasIndex(a => new { a.QuizId, a.StudentId }).IsUnique();

        // SQL Server rejects tables with several cascade-delete paths, so no cascades anywhere.
        foreach (var fk in modelBuilder.Model.GetEntityTypes().SelectMany(t => t.GetForeignKeys()))
        {
            fk.DeleteBehavior = DeleteBehavior.Restrict;
        }
    }
}

using EduVerse.Api.Data;
using EduVerse.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.Services;

/// <summary>The survey questions, the survey table (also in an older database) and demo answers.</summary>
public static class FeedbackSetup
{
    public static readonly (string Group, string Text)[] Questions =
    {
        ("Materials", "The materials were clear and easy to follow"),
        ("Materials", "The materials covered everything I needed"),
        ("Materials", "The materials were up to date and well organised"),
        ("Course", "The course content was useful"),
        ("Course", "The pace of the course was right"),
        ("Course", "The quizzes and tasks matched what was taught"),
        ("Instructor", "The instructor explained the topics clearly"),
        ("Instructor", "The instructor answered questions well"),
        ("Instructor", "The instructor was organised and on time"),
    };
    public static readonly string[] Groups = { "Materials", "Course", "Instructor" };

    public static async Task EnsureAsync(AppDbContext db)
    {
        if (!db.Database.IsSqlite()) return;
        await db.Database.ExecuteSqlRawAsync(@"CREATE TABLE IF NOT EXISTS ""CourseFeedbacks"" (
            ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_CourseFeedbacks"" PRIMARY KEY AUTOINCREMENT,
            ""CourseId"" INTEGER NOT NULL,
            ""StudentId"" INTEGER NOT NULL,
            ""Rating"" INTEGER NOT NULL,
            ""Comment"" TEXT NOT NULL,
            ""Anonymous"" INTEGER NOT NULL,
            ""CreatedAt"" TEXT NOT NULL,
            ""UpdatedAt"" TEXT NOT NULL,
            CONSTRAINT ""FK_CourseFeedbacks_Courses_CourseId"" FOREIGN KEY (""CourseId"") REFERENCES ""Courses"" (""Id"") ON DELETE RESTRICT,
            CONSTRAINT ""FK_CourseFeedbacks_Users_StudentId"" FOREIGN KEY (""StudentId"") REFERENCES ""Users"" (""Id"") ON DELETE RESTRICT)");
        await db.Database.ExecuteSqlRawAsync(
            @"CREATE UNIQUE INDEX IF NOT EXISTS ""IX_CourseFeedbacks_CourseId_StudentId"" ON ""CourseFeedbacks"" (""CourseId"", ""StudentId"")");
        await db.Database.ExecuteSqlRawAsync(@"CREATE TABLE IF NOT EXISTS ""CourseSurveys"" (
            ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_CourseSurveys"" PRIMARY KEY AUTOINCREMENT,
            ""CourseId"" INTEGER NOT NULL,
            ""StudentId"" INTEGER NOT NULL,
            ""Answers"" TEXT NOT NULL,
            ""Anonymous"" INTEGER NOT NULL,
            ""UpdatedAt"" TEXT NOT NULL,
            CONSTRAINT ""FK_CourseSurveys_Courses_CourseId"" FOREIGN KEY (""CourseId"") REFERENCES ""Courses"" (""Id"") ON DELETE RESTRICT,
            CONSTRAINT ""FK_CourseSurveys_Users_StudentId"" FOREIGN KEY (""StudentId"") REFERENCES ""Users"" (""Id"") ON DELETE RESTRICT)");
        await db.Database.ExecuteSqlRawAsync(
            @"CREATE UNIQUE INDEX IF NOT EXISTS ""IX_CourseSurveys_CourseId_StudentId"" ON ""CourseSurveys"" (""CourseId"", ""StudentId"")");
    }

    public static string Normalize(IEnumerable<bool>? answers)
    {
        var list = (answers ?? Enumerable.Empty<bool>()).Take(Questions.Length).ToList();
        while (list.Count < Questions.Length) list.Add(false);
        return new string(list.Select(a => a ? '1' : '0').ToArray());
    }

    /// <summary>Adds demo answers for about two thirds of the enrolled students. Safe to run again.</summary>
    public static async Task<string> SeedDemoAsync(AppDbContext db)
    {
        var enrollments = await db.Enrollments.AsNoTracking().Select(e => new { e.CourseId, e.StudentId }).ToListAsync();
        var have = (await db.Set<CourseSurvey>().AsNoTracking().Select(f => new { f.CourseId, f.StudentId }).ToListAsync())
            .Select(x => (x.CourseId, x.StudentId)).ToHashSet();
        var added = 0;
        foreach (var e in enrollments)
        {
            var h = (e.CourseId * 31 + e.StudentId * 17) % 12;
            if (h % 3 == 0) continue;
            if (have.Contains((e.CourseId, e.StudentId))) continue;
            // each course has a "mood" per group so the results differ between courses and groups
            var chars = new char[Questions.Length];
            for (var q = 0; q < Questions.Length; q++)
            {
                var g = q / 3;
                var bias = 55 + (e.CourseId * 13 + g * 17) % 40;           // 55..94 % yes
                var roll = (e.StudentId * 29 + q * 41 + e.CourseId * 7) % 100;
                chars[q] = roll < bias ? '1' : '0';
            }
            db.Set<CourseSurvey>().Add(new CourseSurvey
            {
                CourseId = e.CourseId, StudentId = e.StudentId, Answers = new string(chars), Anonymous = h % 4 == 0,
                UpdatedAt = DateTime.UtcNow.AddDays(-(h + e.StudentId % 9))
            });
            added++;
        }
        await db.SaveChangesAsync();
        return $"survey answers added: {added}, total: {await db.Set<CourseSurvey>().CountAsync()}";
    }
}

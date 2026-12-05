using EduVerse.Api.Data;
using EduVerse.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.Services;

/// <summary>Creates the gradebook tables (also in an older database), grade maths and demo grades.</summary>
public static class GradebookSetup
{
    public static async Task EnsureAsync(AppDbContext db)
    {
        if (!db.Database.IsSqlite()) return;
        await db.Database.ExecuteSqlRawAsync(@"CREATE TABLE IF NOT EXISTS ""GradeItems"" (
            ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_GradeItems"" PRIMARY KEY AUTOINCREMENT,
            ""CourseId"" INTEGER NOT NULL,
            ""Title"" TEXT NOT NULL,
            ""MaxScore"" REAL NOT NULL,
            ""CreatedAt"" TEXT NOT NULL,
            CONSTRAINT ""FK_GradeItems_Courses_CourseId"" FOREIGN KEY (""CourseId"") REFERENCES ""Courses"" (""Id"") ON DELETE RESTRICT)");
        await db.Database.ExecuteSqlRawAsync(@"CREATE TABLE IF NOT EXISTS ""GradeEntries"" (
            ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_GradeEntries"" PRIMARY KEY AUTOINCREMENT,
            ""GradeItemId"" INTEGER NOT NULL,
            ""StudentId"" INTEGER NOT NULL,
            ""Score"" REAL NOT NULL,
            ""UpdatedAt"" TEXT NOT NULL,
            CONSTRAINT ""FK_GradeEntries_GradeItems_GradeItemId"" FOREIGN KEY (""GradeItemId"") REFERENCES ""GradeItems"" (""Id"") ON DELETE RESTRICT,
            CONSTRAINT ""FK_GradeEntries_Users_StudentId"" FOREIGN KEY (""StudentId"") REFERENCES ""Users"" (""Id"") ON DELETE RESTRICT)");
        await db.Database.ExecuteSqlRawAsync(
            @"CREATE UNIQUE INDEX IF NOT EXISTS ""IX_GradeEntries_GradeItemId_StudentId"" ON ""GradeEntries"" (""GradeItemId"", ""StudentId"")");
        await db.Database.ExecuteSqlRawAsync(
            @"CREATE INDEX IF NOT EXISTS ""IX_GradeItems_CourseId"" ON ""GradeItems"" (""CourseId"")");
    }

    public static string Letter(double percent)
    {
        if (percent >= 90) return "A";
        if (percent >= 80) return "B";
        if (percent >= 70) return "C";
        if (percent >= 60) return "D";
        return "F";
    }

    /// <summary>Percent over the items that student has a score for. Null when nothing is graded yet.</summary>
    public static double? Percent(IEnumerable<GradeItem> items, IDictionary<int, double> scores)
    {
        double got = 0, max = 0;
        foreach (var i in items)
        {
            if (!scores.TryGetValue(i.Id, out var s)) continue;
            got += s;
            max += i.MaxScore;
        }
        return max <= 0 ? null : Math.Round(100.0 * got / max, 1);
    }

    /// <summary>Adds Midterm / Assignment / Project / Final to every course that has none, with scores. Safe to repeat.</summary>
    public static async Task<string> SeedDemoAsync(AppDbContext db)
    {
        var courses = await db.Courses.AsNoTracking().Select(c => c.Id).ToListAsync();
        var withItems = (await db.Set<GradeItem>().AsNoTracking().Select(i => i.CourseId).Distinct().ToListAsync()).ToHashSet();
        var plan = new (string Title, double Max)[] { ("Assignment 1", 10), ("Midterm exam", 30), ("Project", 20), ("Final exam", 40) };
        var itemsAdded = 0;
        foreach (var cid in courses.Where(c => !withItems.Contains(c)))
        {
            foreach (var p in plan) db.Set<GradeItem>().Add(new GradeItem { CourseId = cid, Title = p.Title, MaxScore = p.Max });
            itemsAdded += plan.Length;
        }
        await db.SaveChangesAsync();

        var items = await db.Set<GradeItem>().AsNoTracking().ToListAsync();
        var have = (await db.Set<GradeEntry>().AsNoTracking().Select(e => new { e.GradeItemId, e.StudentId }).ToListAsync())
            .Select(x => (x.GradeItemId, x.StudentId)).ToHashSet();
        var enrollments = await db.Enrollments.AsNoTracking().Select(e => new { e.CourseId, e.StudentId }).ToListAsync();
        var entries = 0;
        foreach (var cid in courses.Where(c => !withItems.Contains(c)))
        {
            var courseItems = items.Where(i => i.CourseId == cid).OrderBy(i => i.Id).ToList();
            foreach (var e in enrollments.Where(x => x.CourseId == cid))
            {
                // each student has a steady "level" so the grades look believable
                var level = 52 + (e.StudentId * 37 + cid * 11) % 46;      // 52..97
                for (var k = 0; k < courseItems.Count; k++)
                {
                    // the final exam is not graded for about one student in five
                    if (k == courseItems.Count - 1 && (e.StudentId + cid) % 5 == 0) continue;
                    var it = courseItems[k];
                    if (have.Contains((it.Id, e.StudentId))) continue;
                    var wobble = ((e.StudentId * 13 + k * 7 + cid) % 15) - 7;
                    var pct = Math.Clamp(level + wobble, 30, 100);
                    db.Set<GradeEntry>().Add(new GradeEntry
                    {
                        GradeItemId = it.Id,
                        StudentId = e.StudentId,
                        Score = Math.Round(it.MaxScore * pct / 100.0 * 2, MidpointRounding.AwayFromZero) / 2
                    });
                    entries++;
                }
            }
        }
        await db.SaveChangesAsync();
        return $"grade items added: {itemsAdded}, scores added: {entries}";
    }
}

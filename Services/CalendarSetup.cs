using System.Text;
using EduVerse.Api.Data;
using EduVerse.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.Services;

/// <summary>
/// Makes sure the CourseEvents table exists, also in a database that was created before the
/// calendar existed (EnsureCreated never changes an existing database), and can report on it.
/// </summary>
public static class CalendarSetup
{
    private static readonly (string Name, string Sql)[] Columns =
    {
        ("CourseId", "INTEGER NOT NULL DEFAULT 0"),
        ("Title", "TEXT NOT NULL DEFAULT ''"),
        ("Type", "TEXT NOT NULL DEFAULT 'lecture'"),
        ("StartsAt", "TEXT NOT NULL DEFAULT ''"),
        ("EndsAt", "TEXT NOT NULL DEFAULT ''"),
        ("Location", "TEXT NOT NULL DEFAULT ''"),
        ("Notes", "TEXT NOT NULL DEFAULT ''"),
        ("CreatedById", "INTEGER NOT NULL DEFAULT 0"),
        ("CreatedAt", "TEXT NOT NULL DEFAULT ''")
    };

    public static async Task EnsureAsync(AppDbContext db)
    {
        if (!db.Database.IsSqlite()) return;
        await db.Database.ExecuteSqlRawAsync(
            "CREATE TABLE IF NOT EXISTS \"CourseEvents\" (" +
            "\"Id\" INTEGER NOT NULL CONSTRAINT \"PK_CourseEvents\" PRIMARY KEY AUTOINCREMENT, " +
            "\"CourseId\" INTEGER NOT NULL DEFAULT 0, " +
            "\"Title\" TEXT NOT NULL DEFAULT '', " +
            "\"Type\" TEXT NOT NULL DEFAULT 'lecture', " +
            "\"StartsAt\" TEXT NOT NULL DEFAULT '', " +
            "\"EndsAt\" TEXT NOT NULL DEFAULT '', " +
            "\"Location\" TEXT NOT NULL DEFAULT '', " +
            "\"Notes\" TEXT NOT NULL DEFAULT '', " +
            "\"CreatedById\" INTEGER NOT NULL DEFAULT 0, " +
            "\"CreatedAt\" TEXT NOT NULL DEFAULT '')");
        var have = await db.Database
            .SqlQueryRaw<string>("SELECT name AS Value FROM pragma_table_info('CourseEvents')")
            .ToListAsync();
        foreach (var (name, sql) in Columns)
        {
            if (!have.Contains(name, StringComparer.OrdinalIgnoreCase))
                await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"CourseEvents\" ADD COLUMN \"" + name + "\" " + sql);
        }
        await db.Database.ExecuteSqlRawAsync(
            "CREATE INDEX IF NOT EXISTS \"IX_CourseEvents_CourseId_StartsAt\" ON \"CourseEvents\" (\"CourseId\", \"StartsAt\")");
    }

    /// <summary>Adds a few realistic entries to an empty calendar so the screens are not blank.</summary>
    public static async Task<int> SeedDemoAsync(AppDbContext db)
    {
        if (await db.CourseEvents.AnyAsync()) return 0;
        var courses = await db.Courses.AsNoTracking().OrderBy(c => c.Id).Take(8).ToListAsync();
        if (courses.Count == 0) return 0;
        var today = DateTime.UtcNow.Date;
        var rooms = new[] { "Hall A1", "Room B204, Building 3", "Lab 3", "Hall C2" };
        var added = 0;
        for (var i = 0; i < courses.Count; i++)
        {
            var c = courses[i];
            var room = rooms[i % rooms.Length];
            void Add(string title, string type, int dayOffset, int hour, int minutes, string where, string notes)
            {
                var start = today.AddDays(dayOffset).AddHours(hour);
                db.CourseEvents.Add(new CourseEvent
                {
                    CourseId = c.Id,
                    Title = title,
                    Type = type,
                    StartsAt = start,
                    EndsAt = start.AddMinutes(minutes),
                    Location = where,
                    Notes = notes,
                    CreatedById = c.InstructorId,
                    CreatedAt = DateTime.UtcNow
                });
                added++;
            }
            Add("Lecture: " + c.Code, CourseEventTypes.Lecture, 1, 10, 90, room, "Bring the lecture slides.");
            Add("Lecture: " + c.Code, CourseEventTypes.Lecture, 8, 10, 90, room, "");
            Add("Midterm exam", CourseEventTypes.Exam, 12, 9, 120, room, "Closed book. Arrive 15 minutes early.");
            Add("Assignment due", CourseEventTypes.Deadline, 5, 21, 0, "", "Submit on EduVerse before the deadline.");
            if (i == 0) Add("Lecture: " + c.Code, CourseEventTypes.Lecture, 0, 14, 90, room, "");
        }
        await db.SaveChangesAsync();
        return added;
    }

    /// <summary>Creates/repairs the table, proves it can store and read an entry, and returns a report.</summary>
    public static async Task<string> ReportAsync(AppDbContext db)
    {
        await EnsureAsync(db);
        var sb = new StringBuilder();
        var cols = await db.Database
            .SqlQueryRaw<string>("SELECT name AS Value FROM pragma_table_info('CourseEvents')")
            .ToListAsync();
        var missing = Columns.Select(c => c.Name).Where(n => !cols.Contains(n, StringComparer.OrdinalIgnoreCase)).ToList();
        sb.AppendLine("table: CourseEvents " + (cols.Count > 0 && missing.Count == 0 ? "ok (" + cols.Count + " columns)" : "BROKEN, missing " + string.Join(",", missing)));
        var before = await db.CourseEvents.AsNoTracking().CountAsync();
        sb.AppendLine("database: " + before + " calendar entries");
        var courseId = await db.Courses.AsNoTracking().Select(c => (int?)c.Id).FirstOrDefaultAsync() ?? 0;
        if (courseId == 0)
        {
            sb.AppendLine("insert/read/delete: no course to test with");
            return sb.ToString().TrimEnd();
        }
        var probe = new CourseEvent
        {
            CourseId = courseId,
            Title = "Self-check (temporary)",
            Type = CourseEventTypes.Lecture,
            StartsAt = DateTime.UtcNow,
            EndsAt = DateTime.UtcNow.AddMinutes(60),
            CreatedAt = DateTime.UtcNow
        };
        db.CourseEvents.Add(probe);
        await db.SaveChangesAsync();
        var back = await db.CourseEvents.AsNoTracking().FirstOrDefaultAsync(e => e.Id == probe.Id);
        var ok = back != null && back.Title == "Self-check (temporary)" && back.CourseId == courseId;
        db.CourseEvents.Remove(probe);
        await db.SaveChangesAsync();
        var after = await db.CourseEvents.AsNoTracking().CountAsync();
        sb.AppendLine("insert/read/delete: " + (ok && after == before ? "ok" : "FAILED"));
        return sb.ToString().TrimEnd();
    }
}

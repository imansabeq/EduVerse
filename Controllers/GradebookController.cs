using EduVerse.Api.Data;
using EduVerse.Api.Models;
using EduVerse.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.Controllers;

public record GradeItemDto(int Id, string Title, double MaxScore);
public record GradeRowDto(int StudentId, string StudentName, Dictionary<int, double> Scores, double? Percent, string Letter);
public record GradebookDto(bool IsManager, List<GradeItemDto> Items, List<GradeRowDto> Rows, double? ClassAverage);
public record GradeItemInput(string Title, double MaxScore);
public record GradeScoreInput(int StudentId, double? Score);

public record ProgressCourseDto(int CourseId, string Title, string Code, int Attended, int Sessions, double AttendancePercent,
    int QuizzesTaken, int Quizzes, double QuizAveragePercent, double? GradePercent, string GradeLetter, int Materials, double Overall);
public record ProgressDto(double Overall, double AttendancePercent, double QuizAveragePercent, double? GradePercent, List<ProgressCourseDto> Courses);

/// <summary>
/// Gradebook: an instructor defines graded items for a course (Midterm out of 30) and enters a score per
/// student. A student sees only their own scores. Percent and letter are worked out on the server.
/// </summary>
[Route("api/courses/{courseId:int}/grades")]
[Authorize]
public class GradebookController : ApiControllerBase
{
    private readonly AppDbContext _db;
    private readonly CourseAccess _access;

    public GradebookController(AppDbContext db, CourseAccess access)
    {
        _db = db;
        _access = access;
    }

    [HttpGet]
    public async Task<IActionResult> Get(int courseId)
    {
        if (!await _access.CanView(courseId, CurrentUserId, CurrentRole)) return Fail(403, "You cannot see grades for this course.");
        return Ok(await Build(courseId, CurrentUserId, await _access.CanManage(courseId, CurrentUserId, CurrentRole)));
    }

    [HttpPost("items")]
    public async Task<IActionResult> AddItem(int courseId, [FromBody] GradeItemInput input)
    {
        if (!await _access.CanManage(courseId, CurrentUserId, CurrentRole)) return Fail(403, "Only the course instructor can edit grades.");
        var title = (input.Title ?? "").Trim();
        if (title.Length == 0 || title.Length > 80) return Fail(400, "Give the grade item a title (up to 80 characters).");
        if (input.MaxScore <= 0 || input.MaxScore > 1000) return Fail(400, "Maximum score must be between 1 and 1000.");
        _db.Set<GradeItem>().Add(new GradeItem { CourseId = courseId, Title = title, MaxScore = input.MaxScore });
        await _db.SaveChangesAsync();
        return Ok(await Build(courseId, CurrentUserId, true));
    }

    [HttpDelete("items/{itemId:int}")]
    public async Task<IActionResult> DeleteItem(int courseId, int itemId)
    {
        if (!await _access.CanManage(courseId, CurrentUserId, CurrentRole)) return Fail(403, "Only the course instructor can edit grades.");
        var item = await _db.Set<GradeItem>().FirstOrDefaultAsync(i => i.Id == itemId && i.CourseId == courseId);
        if (item != null)
        {
            _db.Set<GradeEntry>().RemoveRange(_db.Set<GradeEntry>().Where(e => e.GradeItemId == itemId));
            _db.Set<GradeItem>().Remove(item);
            await _db.SaveChangesAsync();
        }
        return Ok(await Build(courseId, CurrentUserId, true));
    }

    [HttpPut("items/{itemId:int}/score")]
    public async Task<IActionResult> SetScore(int courseId, int itemId, [FromBody] GradeScoreInput input)
    {
        if (!await _access.CanManage(courseId, CurrentUserId, CurrentRole)) return Fail(403, "Only the course instructor can edit grades.");
        var item = await _db.Set<GradeItem>().FirstOrDefaultAsync(i => i.Id == itemId && i.CourseId == courseId);
        if (item == null) return Fail(404, "Grade item not found.");
        if (!await _db.Enrollments.AnyAsync(e => e.CourseId == courseId && e.StudentId == input.StudentId))
            return Fail(400, "That student is not enrolled in this course.");
        if (input.Score is < 0 || input.Score > item.MaxScore) return Fail(400, $"Score must be between 0 and {item.MaxScore:0.##}.");

        var entry = await _db.Set<GradeEntry>().FirstOrDefaultAsync(e => e.GradeItemId == itemId && e.StudentId == input.StudentId);
        if (input.Score == null)
        {
            if (entry != null) _db.Set<GradeEntry>().Remove(entry);
        }
        else
        {
            if (entry == null)
            {
                entry = new GradeEntry { GradeItemId = itemId, StudentId = input.StudentId };
                _db.Set<GradeEntry>().Add(entry);
            }
            entry.Score = input.Score.Value;
            entry.UpdatedAt = DateTime.UtcNow;
        }
        await _db.SaveChangesAsync();
        return Ok(await Build(courseId, CurrentUserId, true));
    }

    private async Task<GradebookDto> Build(int courseId, int uid, bool manager)
    {
        var items = await _db.Set<GradeItem>().AsNoTracking().Where(i => i.CourseId == courseId).OrderBy(i => i.Id).ToListAsync();
        var itemIds = items.Select(i => i.Id).ToList();
        var entries = await _db.Set<GradeEntry>().AsNoTracking().Where(e => itemIds.Contains(e.GradeItemId)).ToListAsync();
        var students = await _db.Enrollments.AsNoTracking().Where(e => e.CourseId == courseId)
            .Select(e => new { e.StudentId, e.Student!.FullName }).OrderBy(s => s.FullName).ToListAsync();
        if (!manager) students = students.Where(s => s.StudentId == uid).ToList();

        var rows = new List<GradeRowDto>();
        foreach (var s in students)
        {
            var scores = entries.Where(e => e.StudentId == s.StudentId).ToDictionary(e => e.GradeItemId, e => e.Score);
            var pct = GradebookSetup.Percent(items, scores);
            rows.Add(new GradeRowDto(s.StudentId, s.FullName, scores, pct, pct == null ? "-" : GradebookSetup.Letter(pct.Value)));
        }
        var graded = rows.Where(r => r.Percent != null).Select(r => r.Percent!.Value).ToList();
        double? avg = manager && graded.Count > 0 ? Math.Round(graded.Average(), 1) : null;
        return new GradebookDto(manager, items.Select(i => new GradeItemDto(i.Id, i.Title, i.MaxScore)).ToList(), rows, avg);
    }
}

/// <summary>The student's progress tracker: attendance, quizzes, grades and materials for each course.</summary>
[Route("api/progress")]
[Authorize]
public class ProgressController : ApiControllerBase
{
    private readonly AppDbContext _db;

    public ProgressController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Get()
    {
        if (CurrentRole != AppRoles.Student) return Fail(403, "The progress tracker is for students.");
        return Ok(await ProgressBuilder.ForStudentAsync(_db, CurrentUserId));
    }
}

public static class ProgressBuilder
{
    public static async Task<ProgressDto> ForStudentAsync(AppDbContext db, int uid)
    {
        var courses = await db.Enrollments.AsNoTracking().Where(e => e.StudentId == uid)
            .Select(e => new { e.CourseId, e.Course!.Title, e.Course.Code }).ToListAsync();
        var ids = courses.Select(c => c.CourseId).ToList();

        var held = await db.AttendanceSessions.AsNoTracking().Where(s => ids.Contains(s.CourseId))
            .GroupBy(s => s.CourseId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        var attended = await db.AttendanceRecords.AsNoTracking().Where(r => r.StudentId == uid)
            .GroupBy(r => r.Session!.CourseId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        var quizCount = await db.Quizzes.AsNoTracking().Where(q => ids.Contains(q.CourseId))
            .GroupBy(q => q.CourseId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        var attempts = await db.QuizAttempts.AsNoTracking().Where(a => a.StudentId == uid)
            .Select(a => new { a.Quiz!.CourseId, a.Score, a.Total }).ToListAsync();
        var materials = await db.Materials.AsNoTracking().Where(m => ids.Contains(m.CourseId))
            .GroupBy(m => m.CourseId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        var items = await db.Set<GradeItem>().AsNoTracking().Where(i => ids.Contains(i.CourseId)).ToListAsync();
        var itemIds = items.Select(i => i.Id).ToList();
        var entries = await db.Set<GradeEntry>().AsNoTracking().Where(e => e.StudentId == uid && itemIds.Contains(e.GradeItemId)).ToListAsync();

        var list = new List<ProgressCourseDto>();
        foreach (var c in courses.OrderBy(c => c.Title))
        {
            var sessions = held.TryGetValue(c.CourseId, out var h) ? h : 0;
            var att = attended.TryGetValue(c.CourseId, out var a) ? a : 0;
            var attPct = sessions == 0 ? 0 : Math.Round(100.0 * att / sessions, 1);
            var mine = attempts.Where(x => x.CourseId == c.CourseId && x.Total > 0).ToList();
            var quizPct = mine.Count == 0 ? 0 : Math.Round(mine.Average(x => 100.0 * x.Score / x.Total), 1);
            var courseItems = items.Where(i => i.CourseId == c.CourseId).ToList();
            var scores = entries.Where(e => courseItems.Any(i => i.Id == e.GradeItemId)).ToDictionary(e => e.GradeItemId, e => e.Score);
            var gradePct = GradebookSetup.Percent(courseItems, scores);
            // overall = average of the parts that exist for this course
            var parts = new List<double>();
            if (sessions > 0) parts.Add(attPct);
            if (mine.Count > 0) parts.Add(quizPct);
            if (gradePct != null) parts.Add(gradePct.Value);
            var overall = parts.Count == 0 ? 0 : Math.Round(parts.Average(), 1);
            list.Add(new ProgressCourseDto(c.CourseId, c.Title, c.Code, att, sessions, attPct, mine.Count,
                quizCount.TryGetValue(c.CourseId, out var q) ? q : 0, quizPct, gradePct,
                gradePct == null ? "-" : GradebookSetup.Letter(gradePct.Value),
                materials.TryGetValue(c.CourseId, out var m) ? m : 0, overall));
        }
        double Avg(IEnumerable<double> v) { var l = v.ToList(); return l.Count == 0 ? 0 : Math.Round(l.Average(), 1); }
        var gp = list.Where(x => x.GradePercent != null).Select(x => x.GradePercent!.Value).ToList();
        return new ProgressDto(
            Avg(list.Where(x => x.Overall > 0).Select(x => x.Overall)),
            Avg(list.Where(x => x.Sessions > 0).Select(x => x.AttendancePercent)),
            Avg(list.Where(x => x.QuizzesTaken > 0).Select(x => x.QuizAveragePercent)),
            gp.Count == 0 ? null : Avg(gp),
            list);
    }
}

using EduVerse.Api.Data;
using EduVerse.Api.Models;
using EduVerse.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.Controllers;

public record SurveyQuestionDto(int Index, string Text, int Yes, int Total, double Percent, bool? Mine);
public record SurveyGroupDto(string Title, double? Percent, List<SurveyQuestionDto> Questions);
public record SurveyResponderDto(string Name, DateTime UpdatedAt, int YesCount, int Total);
public record SurveyDto(int Count, bool IsManager, bool CanSubmit, bool HasMine, bool MineAnonymous,
    List<SurveyGroupDto> Groups, List<SurveyResponderDto> Responders);
public record SurveyInput(List<bool>? Answers, bool Anonymous);

/// <summary>
/// Course survey. A student who is enrolled ticks yes/no checkboxes about the materials, the course and the
/// instructor (no free text) and can change the answers later. The course instructor (and Admin) sees the
/// percent of "yes" per question and per group. A student only ever sees their own answers.
/// </summary>
[Route("api/courses/{courseId:int}/feedback")]
[Authorize]
public class FeedbackController : ApiControllerBase
{
    private readonly AppDbContext _db;
    private readonly CourseAccess _access;

    public FeedbackController(AppDbContext db, CourseAccess access)
    {
        _db = db;
        _access = access;
    }

    [HttpGet]
    public async Task<IActionResult> Get(int courseId)
    {
        if (!await _access.CanView(courseId, CurrentUserId, CurrentRole)) return Fail(403, "You cannot see feedback for this course.");
        return Ok(await Build(courseId, CurrentUserId, CurrentRole, await _access.CanManage(courseId, CurrentUserId, CurrentRole)));
    }

    [HttpPut]
    public async Task<IActionResult> Save(int courseId, [FromBody] SurveyInput input)
    {
        if (CurrentRole != AppRoles.Student) return Fail(403, "Only students can fill in the survey.");
        if (!await _access.CanView(courseId, CurrentUserId, CurrentRole)) return Fail(403, "Enroll in the course first.");
        var f = await _db.Set<CourseSurvey>().FirstOrDefaultAsync(x => x.CourseId == courseId && x.StudentId == CurrentUserId);
        if (f == null)
        {
            f = new CourseSurvey { CourseId = courseId, StudentId = CurrentUserId };
            _db.Set<CourseSurvey>().Add(f);
        }
        f.Answers = FeedbackSetup.Normalize(input.Answers);
        f.Anonymous = input.Anonymous;
        f.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return Ok(await Build(courseId, CurrentUserId, CurrentRole, false));
    }

    [HttpDelete]
    public async Task<IActionResult> Remove(int courseId)
    {
        if (CurrentRole != AppRoles.Student) return Fail(403, "Only students can remove their own answers.");
        var f = await _db.Set<CourseSurvey>().FirstOrDefaultAsync(x => x.CourseId == courseId && x.StudentId == CurrentUserId);
        if (f != null)
        {
            _db.Set<CourseSurvey>().Remove(f);
            await _db.SaveChangesAsync();
        }
        return Ok(await Build(courseId, CurrentUserId, CurrentRole, false));
    }

    public static async Task<SurveyDto> Build(AppDbContext db, int courseId, int uid, string role, bool manager)
    {
        var rows = await db.Set<CourseSurvey>().AsNoTracking().Where(x => x.CourseId == courseId)
            .Join(db.Users.AsNoTracking(), x => x.StudentId, u => u.Id,
                (x, u) => new { x.StudentId, x.Answers, x.Anonymous, x.UpdatedAt, u.FullName })
            .ToListAsync();
        var n = FeedbackSetup.Questions.Length;
        bool Yes(string a, int q) => q < a.Length && a[q] == '1';
        var mine = rows.FirstOrDefault(r => r.StudentId == uid);
        var groups = new List<SurveyGroupDto>();
        foreach (var g in FeedbackSetup.Groups)
        {
            var qs = new List<SurveyQuestionDto>();
            for (var q = 0; q < n; q++)
            {
                if (FeedbackSetup.Questions[q].Group != g) continue;
                var yes = rows.Count(r => Yes(r.Answers, q));
                bool? m = mine == null ? null : Yes(mine.Answers, q);
                qs.Add(new SurveyQuestionDto(q, FeedbackSetup.Questions[q].Text,
                    manager ? yes : 0, manager ? rows.Count : 0,
                    manager && rows.Count > 0 ? Math.Round(100.0 * yes / rows.Count, 0) : 0, m));
            }
            double? pct = manager && rows.Count > 0 ? Math.Round(qs.Average(x => x.Percent), 0) : null;
            groups.Add(new SurveyGroupDto(g, pct, qs));
        }
        var responders = manager
            ? rows.OrderByDescending(r => r.UpdatedAt).Select(r => new SurveyResponderDto(r.Anonymous ? "Anonymous" : r.FullName,
                r.UpdatedAt, Enumerable.Range(0, n).Count(q => Yes(r.Answers, q)), n)).ToList()
            : new List<SurveyResponderDto>();
        return new SurveyDto(manager ? rows.Count : (mine == null ? 0 : 1), manager, !manager && role == AppRoles.Student,
            mine != null, mine?.Anonymous ?? false, groups, responders);
    }

    private Task<SurveyDto> Build(int courseId, int uid, string role, bool manager) => Build(_db, courseId, uid, role, manager);
}

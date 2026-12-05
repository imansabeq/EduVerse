using EduVerse.Api.Data;
using EduVerse.Api.Models;
using EduVerse.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.Controllers;

public record CalendarEventDto(int Id, int CourseId, string CourseTitle, string CourseCode, string Title, string Type,
    DateTime StartsAt, DateTime EndsAt, string Location, string Notes, bool CanManage);

public record CalendarEventRequest(int CourseId, string? Title, string? Type, DateTime? StartsAt, int? DurationMinutes,
    string? Location, string? Notes);

/// <summary>The course calendar for the phone app: my upcoming entries, one course, add and delete.</summary>
[Route("api/calendar")]
[Authorize]
public class CalendarApiController : ApiControllerBase
{
    private readonly AppDbContext _db;
    private readonly CourseAccess _access;

    public CalendarApiController(AppDbContext db, CourseAccess access)
    {
        _db = db;
        _access = access;
    }

    private static string NormalizeType(string? type)
    {
        var t = (type ?? "").Trim().ToLowerInvariant();
        return CourseEventTypes.All.Contains(t) ? t : "";
    }

    private static string DefaultTitle(string type) =>
        type == CourseEventTypes.Exam ? "Exam" : type == CourseEventTypes.Deadline ? "Deadline" : "Lecture";

    private static DateTime AsUtc(DateTime d) => d.Kind == DateTimeKind.Local ? d.ToUniversalTime()
        : d.Kind == DateTimeKind.Utc ? d : DateTime.SpecifyKind(d, DateTimeKind.Utc);

    private async Task<List<CalendarEventDto>> LoadAsync(int? courseId, string type)
    {
        var uid = CurrentUserId;
        var q = _db.CourseEvents.AsNoTracking().AsQueryable();
        if (courseId.HasValue) q = q.Where(e => e.CourseId == courseId.Value);
        if (CurrentRole == AppRoles.Instructor) q = q.Where(e => e.Course!.InstructorId == uid);
        else if (CurrentRole == AppRoles.Student) q = q.Where(e => _db.Enrollments.Any(x => x.CourseId == e.CourseId && x.StudentId == uid));
        if (!string.IsNullOrEmpty(type)) q = q.Where(e => e.Type == type);
        q = q.Where(e => e.StartsAt >= DateTime.UtcNow.AddDays(-60));
        var rows = await q.OrderBy(e => e.StartsAt).Take(400)
            .Select(e => new { e, CourseTitle = e.Course!.Title, CourseCode = e.Course!.Code, OwnerId = e.Course!.InstructorId })
            .ToListAsync();
        return rows.Select(r => new CalendarEventDto(r.e.Id, r.e.CourseId, r.CourseTitle, r.CourseCode, r.e.Title, r.e.Type,
                r.e.StartsAt, r.e.EndsAt, r.e.Location, r.e.Notes,
                CurrentRole == AppRoles.Admin || r.OwnerId == CurrentUserId))
            .ToList();
    }

    /// <summary>Everything in my courses: enrolled courses for a student, own courses for an instructor.</summary>
    [HttpGet("my")]
    public async Task<IActionResult> My(string? type) => Ok(await LoadAsync(null, NormalizeType(type)));

    /// <summary>One course's calendar. A student must be enrolled in it.</summary>
    [HttpGet("course/{courseId:int}")]
    public async Task<IActionResult> Course(int courseId, string? type)
    {
        if (!await _access.CanView(courseId, CurrentUserId, CurrentRole)) return Fail(403, "You cannot see this course's calendar.");
        return Ok(await LoadAsync(courseId, NormalizeType(type)));
    }

    /// <summary>The instructor of the course adds an entry.</summary>
    [HttpPost("")]
    [Authorize(Roles = AppRoles.Instructor + "," + AppRoles.Admin)]
    public async Task<IActionResult> Create([FromBody] CalendarEventRequest req)
    {
        if (!await _access.CanManage(req.CourseId, CurrentUserId, CurrentRole)) return Fail(403, "You can only add events to your own courses.");
        var type = NormalizeType(req.Type);
        if (type == "") type = CourseEventTypes.Lecture;
        var starts = AsUtc(req.StartsAt ?? DateTime.UtcNow);
        var minutes = req.DurationMinutes is > 0 and <= 600 ? req.DurationMinutes!.Value : (type == CourseEventTypes.Deadline ? 0 : 90);
        var ev = new CourseEvent
        {
            CourseId = req.CourseId,
            Title = string.IsNullOrWhiteSpace(req.Title) ? DefaultTitle(type) : req.Title!.Trim(),
            Type = type,
            StartsAt = starts,
            EndsAt = starts.AddMinutes(minutes),
            Location = (req.Location ?? "").Trim(),
            Notes = (req.Notes ?? "").Trim(),
            CreatedById = CurrentUserId,
            CreatedAt = DateTime.UtcNow
        };
        _db.CourseEvents.Add(ev);
        await _db.SaveChangesAsync();
        var course = await _db.Courses.AsNoTracking().FirstAsync(c => c.Id == ev.CourseId);
        return Ok(new CalendarEventDto(ev.Id, ev.CourseId, course.Title, course.Code, ev.Title, ev.Type, ev.StartsAt, ev.EndsAt,
            ev.Location, ev.Notes, true));
    }

    /// <summary>The instructor of the course removes an entry.</summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = AppRoles.Instructor + "," + AppRoles.Admin)]
    public async Task<IActionResult> Delete(int id)
    {
        var ev = await _db.CourseEvents.FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null) return Fail(404, "That calendar entry no longer exists.");
        if (!await _access.CanManage(ev.CourseId, CurrentUserId, CurrentRole)) return Fail(403, "You can only change your own courses.");
        _db.CourseEvents.Remove(ev);
        await _db.SaveChangesAsync();
        return Ok(new { deleted = id });
    }
}

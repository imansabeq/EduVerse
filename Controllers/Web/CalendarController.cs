using System.Security.Claims;
using EduVerse.Api.Data;
using EduVerse.Api.Models;
using EduVerse.Api.Services;
using EduVerse.Api.ViewModels;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.WebControllers;

/// <summary>The course calendar in the web UI: /Calendar and /Calendar/Course/&lt;id&gt;.</summary>
[ApiExplorerSettings(IgnoreApi = true)]
[Route("Calendar")]
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme)]
public class CalendarController : Controller
{
    private readonly AppDbContext _db;
    private readonly CourseAccess _access;

    public CalendarController(AppDbContext db, CourseAccess access)
    {
        _db = db;
        _access = access;
    }

    private int Uid => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
    private string Role => User.FindFirstValue(ClaimTypes.Role) ?? "";
    private bool MayManage => Role == AppRoles.Admin || Role == AppRoles.Instructor;

    private static string NormalizeType(string? type)
    {
        var t = (type ?? "").Trim().ToLowerInvariant();
        return CourseEventTypes.All.Contains(t) ? t : "";
    }

    private static string DefaultTitle(string type) =>
        type == CourseEventTypes.Exam ? "Exam" : type == CourseEventTypes.Deadline ? "Deadline" : "Lecture";

    private static DateTime? ParseWhen(string? date, string? time)
    {
        if (string.IsNullOrWhiteSpace(date) || !DateTime.TryParse(date, out var day)) return null;
        var span = TimeSpan.Zero;
        if (!string.IsNullOrWhiteSpace(time)) TimeSpan.TryParse(time, out span);
        var local = DateTime.SpecifyKind(day.Date.Add(span), DateTimeKind.Local);
        return local.ToUniversalTime();
    }

    private async Task<List<CalendarCourseVm>> MyCoursesAsync()
    {
        var uid = Uid;
        var q = _db.Courses.AsNoTracking().AsQueryable();
        if (Role == AppRoles.Instructor) q = q.Where(c => c.InstructorId == uid);
        else if (Role == AppRoles.Student) q = q.Where(c => _db.Enrollments.Any(e => e.CourseId == c.Id && e.StudentId == uid));
        return await q.OrderBy(c => c.Title)
            .Select(c => new CalendarCourseVm { Id = c.Id, Title = c.Title, Code = c.Code })
            .ToListAsync();
    }

    private async Task<List<CalendarEventVm>> LoadAsync(int? courseId, string type)
    {
        var uid = Uid;
        var q = _db.CourseEvents.AsNoTracking().AsQueryable();
        if (courseId.HasValue) q = q.Where(e => e.CourseId == courseId.Value);
        if (Role == AppRoles.Instructor) q = q.Where(e => e.Course!.InstructorId == uid);
        else if (Role == AppRoles.Student) q = q.Where(e => _db.Enrollments.Any(x => x.CourseId == e.CourseId && x.StudentId == uid));
        if (!string.IsNullOrEmpty(type)) q = q.Where(e => e.Type == type);
        q = q.Where(e => e.StartsAt >= DateTime.UtcNow.AddDays(-60));
        var rows = await q.OrderBy(e => e.StartsAt).Take(400)
            .Select(e => new { e, CourseTitle = e.Course!.Title, CourseCode = e.Course!.Code, OwnerId = e.Course!.InstructorId })
            .ToListAsync();
        return rows.Select(r => new CalendarEventVm
        {
            Id = r.e.Id,
            CourseId = r.e.CourseId,
            CourseTitle = r.CourseTitle,
            CourseCode = r.CourseCode,
            Title = r.e.Title,
            Type = r.e.Type,
            StartsAt = r.e.StartsAt,
            EndsAt = r.e.EndsAt,
            Location = r.e.Location,
            Notes = r.e.Notes,
            CanManage = Role == AppRoles.Admin || r.OwnerId == uid
        }).ToList();
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(string? type)
    {
        var t = NormalizeType(type);
        var vm = new CalendarPageVm
        {
            Heading = "Calendar",
            Subtitle = Role == AppRoles.Student
                ? "Lectures, exams and deadlines in the courses you are enrolled in."
                : "Lectures, exams and deadlines in the courses you teach.",
            Role = Role,
            CanManage = MayManage,
            Type = t,
            Courses = await MyCoursesAsync(),
            Events = await LoadAsync(null, t)
        };
        return View("~/Views/Calendar/Index.cshtml", vm);
    }

    [HttpGet("Course/{courseId:int}")]
    public async Task<IActionResult> Course(int courseId, string? type)
    {
        var course = await _db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.Id == courseId);
        if (course == null) return NotFound();
        if (!await _access.CanView(courseId, Uid, Role)) return Forbid();
        var t = NormalizeType(type);
        var vm = new CalendarPageVm
        {
            Heading = course.Title,
            Subtitle = course.Code + " - lectures, exams and deadlines",
            Role = Role,
            CanManage = MayManage,
            CourseId = courseId,
            Type = t,
            Courses = await MyCoursesAsync(),
            Events = await LoadAsync(courseId, t)
        };
        return View("~/Views/Calendar/Course.cshtml", vm);
    }

    [HttpPost("Create")]
    public async Task<IActionResult> Create(int courseId, string? title, string? type, string? date, string? time,
        int durationMinutes, string? location, string? notes)
    {
        if (!await _access.CanManage(courseId, Uid, Role)) return Forbid();
        var t = NormalizeType(type);
        if (t == "") t = CourseEventTypes.Lecture;
        var starts = ParseWhen(date, time);
        if (starts == null)
        {
            TempData["err"] = "Pick a valid date (2026-12-10) and time (09:00) for the event.";
            return RedirectToAction("Course", new { courseId });
        }
        var minutes = durationMinutes <= 0 ? (t == CourseEventTypes.Deadline ? 0 : 90) : Math.Min(durationMinutes, 600);
        _db.CourseEvents.Add(new CourseEvent
        {
            CourseId = courseId,
            Title = string.IsNullOrWhiteSpace(title) ? DefaultTitle(t) : title!.Trim(),
            Type = t,
            StartsAt = starts.Value,
            EndsAt = starts.Value.AddMinutes(minutes),
            Location = (location ?? "").Trim(),
            Notes = (notes ?? "").Trim(),
            CreatedById = Uid,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        TempData["ok"] = "Added to the calendar.";
        return RedirectToAction("Course", new { courseId });
    }

    [HttpPost("Delete")]
    public async Task<IActionResult> Delete(int id, int? courseId)
    {
        var ev = await _db.CourseEvents.FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null) return NotFound();
        if (!await _access.CanManage(ev.CourseId, Uid, Role)) return Forbid();
        _db.CourseEvents.Remove(ev);
        await _db.SaveChangesAsync();
        TempData["ok"] = "Removed from the calendar.";
        if (courseId.HasValue && courseId.Value > 0) return RedirectToAction("Course", new { courseId = courseId.Value });
        return RedirectToAction("Index");
    }
}

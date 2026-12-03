using System.Security.Claims;
using System.Text;
using EduVerse.Api.Data;
using EduVerse.Api.Models;
using EduVerse.Api.Services;
using EduVerse.Api.ViewModels;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.WebControllers;

/// <summary>Who attended one attendance session, and the CSV export of it.</summary>
[ApiExplorerSettings(IgnoreApi = true)]
[Route("Session")]
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme)]
public class SessionController : Controller
{
    private readonly AppDbContext _db;
    private readonly CourseAccess _access;

    public SessionController(AppDbContext db, CourseAccess access)
    {
        _db = db;
        _access = access;
    }

    private int Uid => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
    private string Role => User.FindFirstValue(ClaimTypes.Role) ?? "";

    [HttpGet("{id:int}/attendance")]
    public async Task<IActionResult> Attendance(int id)
    {
        var vm = await Build(id);
        if (vm == null) return Forbid();
        return View("~/Views/Session/Attendance.cshtml", vm);
    }

    [HttpGet("{id:int}/attendance.csv")]
    public async Task<IActionResult> AttendanceCsv(int id)
    {
        var vm = await Build(id);
        if (vm == null) return Forbid();

        var sb = new StringBuilder();
        sb.AppendLine("Student,Email,Status,Marked at");
        foreach (var r in vm.Rows)
        {
            sb.AppendLine(string.Join(",",
                Csv(r.FullName), Csv(r.Email),
                r.Present ? "Present" : "Absent",
                r.MarkedAt.HasValue ? r.MarkedAt.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss") : ""));
        }

        var bytes = new UTF8Encoding(true).GetBytes(sb.ToString());
        return File(bytes, "text/csv", "session-" + id + "-attendance.csv");
    }

    private static string Csv(string value)
    {
        return "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
    }

    private async Task<SessionAttendanceVm?> Build(int id)
    {
        if (Role == AppRoles.Student) return null;

        var session = await _db.AttendanceSessions.Include(s => s.Course).FirstOrDefaultAsync(s => s.Id == id);
        if (session == null) return null;
        if (!await _access.CanManage(session.CourseId, Uid, Role)) return null;

        var enrolled = await _db.Enrollments.Where(e => e.CourseId == session.CourseId)
            .Include(e => e.Student)
            .OrderBy(e => e.Student!.FullName)
            .ToListAsync();

        var records = await _db.AttendanceRecords.Where(r => r.SessionId == id).ToListAsync();
        var byStudent = records.GroupBy(r => r.StudentId).ToDictionary(g => g.Key, g => g.First().MarkedAt);

        return new SessionAttendanceVm
        {
            SessionId = session.Id,
            CourseId = session.CourseId,
            CourseTitle = session.Course?.Title ?? "",
            StartsAt = session.StartsAt,
            ExpiresAt = session.ExpiresAt,
            IsActive = session.ExpiresAt > DateTime.UtcNow,
            Enrolled = enrolled.Count,
            Present = enrolled.Count(e => byStudent.ContainsKey(e.StudentId)),
            Rows = enrolled.Select(e => new SessionAttendanceRowVm
            {
                StudentId = e.StudentId,
                FullName = e.Student?.FullName ?? "",
                Email = e.Student?.Email ?? "",
                Present = byStudent.ContainsKey(e.StudentId),
                MarkedAt = byStudent.TryGetValue(e.StudentId, out var at) ? at : null
            }).ToList()
        };
    }
}

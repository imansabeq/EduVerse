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

/// <summary>Per-course report: attendance and quiz scores for every enrolled student.</summary>
[ApiExplorerSettings(IgnoreApi = true)]
[Route("Report")]
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme)]
public class ReportController : Controller
{
    private readonly AppDbContext _db;
    private readonly CourseAccess _access;

    public ReportController(AppDbContext db, CourseAccess access)
    {
        _db = db;
        _access = access;
    }

    private int Uid => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
    private string Role => User.FindFirstValue(ClaimTypes.Role) ?? "";

    [HttpGet("Course/{id:int}")]
    public async Task<IActionResult> Course(int id)
    {
        var report = await Build(id);
        if (report == null) return Forbid();
        return View("~/Views/Report/Course.cshtml", report);
    }

    [HttpGet("Course/{id:int}/export.csv")]
    public async Task<IActionResult> CourseCsv(int id)
    {
        var report = await Build(id);
        if (report == null) return Forbid();

        var sb = new StringBuilder();
        sb.AppendLine("Student,Email,Sessions attended,Sessions,Attendance %,Quizzes taken,Quizzes,Quiz average %");
        foreach (var r in report.Rows)
        {
            sb.AppendLine(string.Join(",",
                Csv(r.FullName), Csv(r.Email),
                r.Attended.ToString(), r.Sessions.ToString(), r.AttendancePercent.ToString("0.0"),
                r.QuizzesTaken.ToString(), r.QuizzesAvailable.ToString(), r.QuizAveragePercent.ToString("0.0")));
        }

        var bytes = new UTF8Encoding(true).GetBytes(sb.ToString());
        return File(bytes, "text/csv", "course-" + report.CourseCode + "-report.csv");
    }

    private static string Csv(string value)
    {
        return "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
    }

    private async Task<CourseReportVm?> Build(int courseId)
    {
        if (Role == AppRoles.Student) return null;
        if (!await _access.CanManage(courseId, Uid, Role)) return null;

        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == courseId);
        if (course == null) return null;

        var sessions = await _db.AttendanceSessions.Where(s => s.CourseId == courseId).Select(s => s.Id).ToListAsync();
        var records = await _db.AttendanceRecords.Where(r => sessions.Contains(r.SessionId)).ToListAsync();

        var quizzes = await _db.Quizzes.Where(q => q.CourseId == courseId).Select(q => q.Id).ToListAsync();
        var attempts = await _db.QuizAttempts.Where(a => quizzes.Contains(a.QuizId)).ToListAsync();

        var students = await _db.Enrollments.Where(e => e.CourseId == courseId)
            .Include(e => e.Student)
            .OrderBy(e => e.Student!.FullName)
            .ToListAsync();

        var rows = new List<CourseReportRowVm>();
        foreach (var e in students)
        {
            var attended = records.Count(r => r.StudentId == e.StudentId);
            var mine = attempts.Where(a => a.StudentId == e.StudentId).ToList();
            var average = mine.Count == 0 ? 0 : mine.Average(a => a.Total == 0 ? 0 : a.Score * 100.0 / a.Total);

            rows.Add(new CourseReportRowVm
            {
                StudentId = e.StudentId,
                FullName = e.Student?.FullName ?? "",
                Email = e.Student?.Email ?? "",
                Attended = attended,
                Sessions = sessions.Count,
                AttendancePercent = sessions.Count == 0 ? 0 : Math.Round(attended * 100.0 / sessions.Count, 1),
                QuizzesTaken = mine.Count,
                QuizzesAvailable = quizzes.Count,
                QuizAveragePercent = Math.Round(average, 1)
            });
        }

        return new CourseReportVm
        {
            CourseId = course.Id,
            CourseTitle = course.Title,
            CourseCode = course.Code,
            Sessions = sessions.Count,
            Quizzes = quizzes.Count,
            Rows = rows
        };
    }
}

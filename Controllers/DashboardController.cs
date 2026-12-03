using EduVerse.Api.Data;
using EduVerse.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.Controllers;

/// <summary>One dashboard endpoint per role.</summary>
[Route("api/dashboard")]
[Authorize]
public class DashboardController : ApiControllerBase
{
    private readonly AppDbContext _db;

    public DashboardController(AppDbContext db)
    {
        _db = db;
    }

    private static double Pct(int part, int whole)
    {
        return whole == 0 ? 0 : Math.Round(100.0 * part / whole, 1);
    }

    [HttpGet("admin")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Admin()
    {
        var byRole = await _db.Users.GroupBy(u => u.Role).Select(g => new { Role = g.Key, Count = g.Count() }).ToListAsync();
        var sessions = await _db.AttendanceSessions.Select(s => new { s.Id, s.CourseId }).ToListAsync();
        var enrolled = await _db.Enrollments.GroupBy(e => e.CourseId)
            .Select(g => new { CourseId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CourseId, x => x.Count);

        // Expected check-ins = for every session, the number of students enrolled in its course.
        var expected = sessions.Sum(s => enrolled.TryGetValue(s.CourseId, out var n) ? n : 0);
        var present = await _db.AttendanceRecords.CountAsync();

        return Ok(new
        {
            totalUsers = await _db.Users.CountAsync(),
            admins = byRole.Where(r => r.Role == AppRoles.Admin).Sum(r => r.Count),
            instructors = byRole.Where(r => r.Role == AppRoles.Instructor).Sum(r => r.Count),
            students = byRole.Where(r => r.Role == AppRoles.Student).Sum(r => r.Count),
            totalCourses = await _db.Courses.CountAsync(),
            totalEnrollments = await _db.Enrollments.CountAsync(),
            totalMaterials = await _db.Materials.CountAsync(),
            totalQuizzes = await _db.Quizzes.CountAsync(),
            attendanceSessions = sessions.Count,
            checkIns = present,
            attendanceRatePercent = Pct(present, expected)
        });
    }

    [HttpGet("instructor")]
    [Authorize(Roles = AppRoles.Instructor)]
    public async Task<IActionResult> Instructor()
    {
        var uid = CurrentUserId;
        var courses = await _db.Courses.Where(c => c.InstructorId == uid)
            .Select(c => new { c.Id, c.Title, c.Code, StudentCount = c.Enrollments.Count })
            .ToListAsync();
        var courseIds = courses.Select(c => c.Id).ToList();

        var sessions = await _db.AttendanceSessions.Where(s => courseIds.Contains(s.CourseId))
            .OrderByDescending(s => s.StartsAt)
            .Select(s => new { s.Id, s.CourseId, s.StartsAt, s.ExpiresAt })
            .ToListAsync();
        var presentBySession = await _db.AttendanceRecords.Where(r => courseIds.Contains(r.Session!.CourseId))
            .GroupBy(r => r.SessionId)
            .Select(g => new { SessionId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.SessionId, x => x.Count);

        var courseViews = courses.Select(c => new
        {
            courseId = c.Id,
            c.Title,
            c.Code,
            studentCount = c.StudentCount,
            sessions = sessions.Where(s => s.CourseId == c.Id).Select(s =>
            {
                var present = presentBySession.TryGetValue(s.Id, out var n) ? n : 0;
                return new
                {
                    sessionId = s.Id,
                    startsAt = s.StartsAt,
                    isActive = s.ExpiresAt > DateTime.UtcNow,
                    present,
                    enrolled = c.StudentCount,
                    ratePercent = Pct(present, c.StudentCount)
                };
            }).ToList()
        }).ToList();

        var totalPresent = presentBySession.Values.Sum();
        var totalExpected = sessions.Sum(s => courses.First(c => c.Id == s.CourseId).StudentCount);

        return Ok(new
        {
            courseCount = courses.Count,
            totalStudents = courses.Sum(c => c.StudentCount),
            totalSessions = sessions.Count,
            totalMaterials = await _db.Materials.CountAsync(m => courseIds.Contains(m.CourseId)),
            totalQuizzes = await _db.Quizzes.CountAsync(q => courseIds.Contains(q.CourseId)),
            overallAttendanceRatePercent = Pct(totalPresent, totalExpected),
            courses = courseViews
        });
    }

    [HttpGet("student")]
    [Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> Student()
    {
        var uid = CurrentUserId;
        var courses = await _db.Enrollments.Where(e => e.StudentId == uid)
            .Select(e => new { CourseId = e.CourseId, e.Course!.Title, e.Course.Code })
            .ToListAsync();
        var ids = courses.Select(c => c.CourseId).ToList();

        var held = await _db.AttendanceSessions.Where(s => ids.Contains(s.CourseId))
            .GroupBy(s => s.CourseId).Select(g => new { CourseId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CourseId, x => x.Count);
        var attended = await _db.AttendanceRecords.Where(r => r.StudentId == uid)
            .GroupBy(r => r.Session!.CourseId).Select(g => new { CourseId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CourseId, x => x.Count);

        var courseViews = courses.Select(c =>
        {
            var h = held.TryGetValue(c.CourseId, out var hn) ? hn : 0;
            var a = attended.TryGetValue(c.CourseId, out var an) ? an : 0;
            return new { c.CourseId, c.Title, c.Code, sessionsHeld = h, attended = a, ratePercent = Pct(a, h) };
        }).ToList();

        var attempts = await _db.QuizAttempts.Where(a => a.StudentId == uid)
            .OrderByDescending(a => a.SubmittedAt)
            .Select(a => new { a.QuizId, QuizTitle = a.Quiz!.Title, a.Score, a.Total, a.SubmittedAt })
            .ToListAsync();
        var availableQuizzes = await _db.Quizzes.CountAsync(q => ids.Contains(q.CourseId));
        var totalScore = attempts.Sum(a => a.Score);
        var totalPossible = attempts.Sum(a => a.Total);

        return Ok(new
        {
            enrolledCourseCount = courses.Count,
            totalSessionsHeld = courseViews.Sum(c => c.sessionsHeld),
            totalAttended = courseViews.Sum(c => c.attended),
            overallAttendanceRatePercent = Pct(courseViews.Sum(c => c.attended), courseViews.Sum(c => c.sessionsHeld)),
            quizzes = new
            {
                available = availableQuizzes,
                attempted = attempts.Count,
                averageScorePercent = Pct(totalScore, totalPossible),
                attempts
            },
            courses = courseViews
        });
    }
}

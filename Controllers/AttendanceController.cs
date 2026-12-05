using System.Security.Cryptography;
using EduVerse.Api.Data;
using EduVerse.Api.DTOs;
using EduVerse.Api.Models;
using EduVerse.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.Controllers;

/// <summary>
/// QR attendance. The rotating-token scheme is explained in Services/AttendanceTokenService.cs
/// and in the README.
/// </summary>
[Route("api/attendance")]
[Authorize]
public class AttendanceController : ApiControllerBase
{
    private readonly AppDbContext _db;
    private readonly AttendanceTokenService _tokens;
    private readonly CourseAccess _access;

    public AttendanceController(AppDbContext db, AttendanceTokenService tokens, CourseAccess access)
    {
        _db = db;
        _tokens = tokens;
        _access = access;
    }

    /// <summary>Instructor starts a session for one of their own courses and gets the first token.</summary>
    [HttpPost("sessions")]
    [Authorize(Roles = AppRoles.Instructor)]
    public async Task<IActionResult> CreateSession([FromBody] CreateSessionRequest req)
    {
        var uid = CurrentUserId;
        if (!await _access.CanManage(req.CourseId, uid, CurrentRole)) return Fail(403, "You can only start sessions for your own courses.");

        var now = DateTimeOffset.UtcNow;
        var session = new AttendanceSession
        {
            CourseId = req.CourseId,
            InstructorId = uid,
            StartsAt = now.UtcDateTime,
            ExpiresAt = now.UtcDateTime.AddMinutes(req.DurationMinutes),
                        Secret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            Location = (req.Location ?? string.Empty).Trim()
        };
        _db.AttendanceSessions.Add(session);
        await _db.SaveChangesAsync();

        var (token, tokenExpires) = _tokens.Current(session.Id, session.Secret, now);
        return Ok(new SessionCreatedDto(session.Id, token, tokenExpires, session.ExpiresAt, AttendanceTokenService.WindowSeconds));
    }

    /// <summary>The instructor's screen calls this every ~1-2 seconds and redraws the QR code from the result.</summary>
    [HttpGet("sessions/{id:int}/token")]
    [Authorize(Roles = AppRoles.Instructor)]
    public async Task<IActionResult> CurrentToken(int id)
    {
        var session = await _db.AttendanceSessions.FirstOrDefaultAsync(s => s.Id == id && s.InstructorId == CurrentUserId);
        if (session == null) return Fail(404, "Session not found.");

        var now = DateTimeOffset.UtcNow;
        if (now.UtcDateTime > session.ExpiresAt) return Fail(410, "This session has ended.");

        var (token, expires) = _tokens.Current(session.Id, session.Secret, now);
        var remaining = Math.Max(0, (expires - now.UtcDateTime).TotalSeconds);
        return Ok(new TokenDto(session.Id, token, expires, Math.Round(remaining, 2)));
    }

    /// <summary>Instructor ends a session early.</summary>
    [HttpPost("sessions/{id:int}/close")]
    [Authorize(Roles = AppRoles.Instructor)]
    public async Task<IActionResult> Close(int id)
    {
        var session = await _db.AttendanceSessions.FirstOrDefaultAsync(s => s.Id == id && s.InstructorId == CurrentUserId);
        if (session == null) return Fail(404, "Session not found.");
        session.ExpiresAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return Ok(new { message = "Session closed." });
    }

    /// <summary>Student scans the QR and sends session id + token.</summary>
    [HttpPost("checkin")]
    [Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> CheckIn([FromBody] CheckInRequest req)
    {
        var uid = CurrentUserId;
        var session = await _db.AttendanceSessions.FirstOrDefaultAsync(s => s.Id == req.SessionId);
        if (session == null) return Fail(404, "Session not found.");

        var now = DateTimeOffset.UtcNow;
        if (now.UtcDateTime < session.StartsAt || now.UtcDateTime > session.ExpiresAt) return Fail(410, "This session is closed.");

        var enrolled = await _db.Enrollments.AnyAsync(e => e.CourseId == session.CourseId && e.StudentId == uid);
        if (!enrolled) return Fail(403, "You are not enrolled in this course.");

        if (await _db.AttendanceRecords.AnyAsync(r => r.SessionId == session.Id && r.StudentId == uid))
            return Fail(409, "You already checked in to this session.");

        // Only the current or the previous 5-second window is accepted.
        if (!_tokens.Validate(session.Id, session.Secret, req.Token, now))
            return Fail(400, "Invalid or expired code. Scan the screen again.");

        _db.AttendanceRecords.Add(new AttendanceRecord { SessionId = session.Id, StudentId = uid, MarkedAt = now.UtcDateTime });
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Two requests raced; the unique index (session, student) let only one through.
            return Fail(409, "You already checked in to this session.");
        }
                var where = string.IsNullOrWhiteSpace(session.Location) ? "" : " Today's lecture is at " + session.Location + ".";
        return Ok(new { message = "Attendance recorded." + where, markedAt = now.UtcDateTime });
    }

    /// <summary>Sessions for a course (owner or Admin).</summary>
    [HttpGet("sessions")]
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Instructor)]
    public async Task<IActionResult> Sessions([FromQuery] int courseId)
    {
        if (!await _access.CanManage(courseId, CurrentUserId, CurrentRole)) return Fail(403, "You can only view your own courses.");
        var now = DateTime.UtcNow;
        var list = await _db.AttendanceSessions.Where(s => s.CourseId == courseId)
            .OrderByDescending(s => s.StartsAt)
            .Select(s => new SessionDto(
                s.Id, s.CourseId, s.Course!.Title, s.StartsAt, s.ExpiresAt,
                s.ExpiresAt > now,
                _db.AttendanceRecords.Count(r => r.SessionId == s.Id),
                                _db.Enrollments.Count(e => e.CourseId == s.CourseId),
                s.Location))
            .ToListAsync();
        return Ok(list);
    }

    /// <summary>Who attended a session.</summary>
    [HttpGet("sessions/{id:int}/records")]
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Instructor)]
    public async Task<IActionResult> Records(int id)
    {
        var session = await _db.AttendanceSessions.FirstOrDefaultAsync(s => s.Id == id);
        if (session == null) return Fail(404, "Session not found.");
        if (!await _access.CanManage(session.CourseId, CurrentUserId, CurrentRole)) return Fail(403, "You can only view your own courses.");

        var list = await _db.AttendanceRecords.Where(r => r.SessionId == id)
            .OrderBy(r => r.MarkedAt)
            .Select(r => new AttendanceRecordDto(r.StudentId, r.Student!.FullName, r.MarkedAt))
            .ToListAsync();
        return Ok(list);
    }

    /// <summary>A student's own attendance history.</summary>
    [HttpGet("my")]
    [Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> My()
    {
        var uid = CurrentUserId;
        var list = await _db.AttendanceRecords.Where(r => r.StudentId == uid)
            .OrderByDescending(r => r.MarkedAt)
            .Select(r => new MyAttendanceDto(r.SessionId, r.Session!.CourseId, r.Session.Course!.Title, r.MarkedAt))
            .ToListAsync();
        return Ok(list);
    }
}

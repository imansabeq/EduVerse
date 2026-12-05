using EduVerse.Api.Data;
using EduVerse.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.Controllers;

public record OpenRoomDto(int SessionId, int CourseId, string CourseTitle, DateTime ExpiresAt, string Location);
public record RoomHistoryDto(int SessionId, int CourseId, string CourseTitle, DateTime MarkedAt, string Location);

/// <summary>Lets the student phone show where each lecture is held: open sessions now, and attendance history with the room.</summary>
[Route("api/rooms")]
[Authorize(Roles = AppRoles.Student)]
public class RoomsController : ApiControllerBase
{
    private readonly AppDbContext _db;
    public RoomsController(AppDbContext db) { _db = db; }

    [HttpGet("open")]
    public async Task<IActionResult> Open()
    {
        var uid = CurrentUserId;
        var now = DateTime.UtcNow;
        var list = await _db.AttendanceSessions
            .Where(s => s.ExpiresAt > now && _db.Enrollments.Any(e => e.CourseId == s.CourseId && e.StudentId == uid))
            .OrderBy(s => s.ExpiresAt)
            .Select(s => new OpenRoomDto(s.Id, s.CourseId, s.Course!.Title, s.ExpiresAt, s.Location))
            .ToListAsync();
        return Ok(list);
    }

    [HttpGet("history")]
    public async Task<IActionResult> History()
    {
        var uid = CurrentUserId;
        var list = await _db.AttendanceRecords.Where(r => r.StudentId == uid)
            .OrderByDescending(r => r.MarkedAt)
            .Select(r => new RoomHistoryDto(r.SessionId, r.Session!.CourseId, r.Session.Course!.Title, r.MarkedAt, r.Session.Location))
            .ToListAsync();
        return Ok(list);
    }
}

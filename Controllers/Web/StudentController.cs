using System.Security.Claims;
using EduVerse.Api.Data;
using EduVerse.Api.Models;
using EduVerse.Api.Services;
using EduVerse.Api.ViewModels;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.WebControllers;

/// <summary>
/// Student pages: browse and enroll, my courses, materials download, QR attendance
/// check-in, my attendance, and the AI assistant. Same DbContext and services as the API.
/// </summary>
[ApiExplorerSettings(IgnoreApi = true)]
[Route("Student")]
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = AppRoles.Student)]
public class StudentController : Controller
{
    private readonly AppDbContext _db;
    private readonly AttendanceTokenService _tokens;
    private readonly FileStorageService _storage;
    private readonly GeminiService _gemini;
    private readonly MaterialContentService _content;

    public StudentController(AppDbContext db, AttendanceTokenService tokens, FileStorageService storage,
        GeminiService gemini, MaterialContentService content)
    {
        _db = db;
        _tokens = tokens;
        _storage = storage;
        _gemini = gemini;
        _content = content;
    }

    private int Uid => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");

    private static double Pct(int part, int whole)
    {
        return whole == 0 ? 0 : Math.Round(100.0 * part / whole, 1);
    }

    // ---------- Browse and enroll ----------

    [HttpGet("Catalog")]
    public async Task<IActionResult> Catalog()
    {
        var uid = Uid;
        var courses = await _db.Courses.OrderBy(c => c.Title)
            .Select(c => new CourseRowVm
            {
                Id = c.Id,
                Title = c.Title,
                Code = c.Code,
                Description = c.Description,
                InstructorName = c.Instructor!.FullName,
                StudentCount = c.Enrollments.Count,
                Enrolled = c.Enrollments.Any(e => e.StudentId == uid)
            })
            .ToListAsync();
        return View(courses);
    }

    [HttpPost("Enroll")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Enroll(int id)
    {
        if (!await _db.Courses.AnyAsync(c => c.Id == id)) return NotFound();
        var uid = Uid;
        if (await _db.Enrollments.AnyAsync(e => e.CourseId == id && e.StudentId == uid))
        {
            TempData["err"] = "You are already enrolled in that course.";
            return RedirectToAction("Catalog");
        }
        _db.Enrollments.Add(new Enrollment { CourseId = id, StudentId = uid });
        await _db.SaveChangesAsync();
        TempData["ok"] = "Enrolled.";
        return RedirectToAction("MyCourses");
    }

    // ---------- My courses ----------

    [HttpGet("MyCourses")]
    public async Task<IActionResult> MyCourses()
    {
        var uid = Uid;
        var courses = await _db.Enrollments.Where(e => e.StudentId == uid)
            .Select(e => new { e.CourseId, e.Course!.Title, e.Course.Code, InstructorName = e.Course.Instructor!.FullName })
            .ToListAsync();
        var ids = courses.Select(c => c.CourseId).ToList();

        var held = await _db.AttendanceSessions.Where(s => ids.Contains(s.CourseId))
            .GroupBy(s => s.CourseId).Select(g => new { CourseId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CourseId, x => x.Count);
        var attended = await _db.AttendanceRecords.Where(r => r.StudentId == uid)
            .GroupBy(r => r.Session!.CourseId).Select(g => new { CourseId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CourseId, x => x.Count);

        var rows = courses.Select(c =>
        {
            var h = held.TryGetValue(c.CourseId, out var hn) ? hn : 0;
            var a = attended.TryGetValue(c.CourseId, out var an) ? an : 0;
            return new MyCourseRowVm
            {
                Id = c.CourseId,
                Title = c.Title,
                Code = c.Code,
                InstructorName = c.InstructorName,
                SessionsHeld = h,
                Attended = a,
                RatePercent = Pct(a, h)
            };
        }).OrderBy(c => c.Title).ToList();

        return View(rows);
    }

    // ---------- Materials ----------

    [HttpGet("Materials/{courseId:int}")]
    public async Task<IActionResult> Materials(int courseId)
    {
        var uid = Uid;
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == courseId && c.Enrollments.Any(e => e.StudentId == uid));
        if (course == null) return NotFound();
        var materials = await _db.Materials.Include(m => m.UploadedBy)
            .Where(m => m.CourseId == courseId)
            .OrderByDescending(m => m.UploadedAt)
            .ToListAsync();
        var vm = new MaterialsPageVm
        {
            CourseId = courseId,
            CourseTitle = course.Title,
            Materials = materials.Select(InstructorController.ToRow).ToList()
        };
        return View(vm);
    }

    [HttpGet("DownloadMaterial/{id:int}")]
    public async Task<IActionResult> DownloadMaterial(int id)
    {
        var uid = Uid;
        var material = await _db.Materials.FirstOrDefaultAsync(m => m.Id == id);
        if (material == null) return NotFound();
        var enrolled = await _db.Enrollments.AnyAsync(e => e.CourseId == material.CourseId && e.StudentId == uid);
        if (!enrolled) return NotFound();

        var path = _storage.FullPath(material.FilePath);
        if (!System.IO.File.Exists(path)) return NotFound();
        return PhysicalFile(path, material.ContentType, material.OriginalFileName);
    }

    // ---------- Attendance check-in ----------

    [HttpGet("CheckIn")]
    public async Task<IActionResult> CheckIn(int? sessionId)
    {
        return View(new CheckInVm { SessionId = sessionId, ActiveSessions = await ActiveSessions() });
    }

    /// <summary>Same rules as POST /api/attendance/checkin: current or previous 5-second window only.</summary>
    [HttpPost("CheckIn")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckIn(CheckInVm vm)
    {
        var uid = Uid;
        var session = await _db.AttendanceSessions.FirstOrDefaultAsync(s => s.Id == vm.SessionId);
        if (session == null)
        {
            TempData["err"] = "Session not found. Check the session id on the instructor's screen.";
            vm.ActiveSessions = await ActiveSessions();
            return View(vm);
        }

        var now = DateTimeOffset.UtcNow;
        if (now.UtcDateTime < session.StartsAt || now.UtcDateTime > session.ExpiresAt)
        {
            TempData["err"] = "This session is closed.";
            vm.ActiveSessions = await ActiveSessions();
            return View(vm);
        }

        var enrolled = await _db.Enrollments.AnyAsync(e => e.CourseId == session.CourseId && e.StudentId == uid);
        if (!enrolled)
        {
            TempData["err"] = "You are not enrolled in this course.";
            vm.ActiveSessions = await ActiveSessions();
            return View(vm);
        }

        if (await _db.AttendanceRecords.AnyAsync(r => r.SessionId == session.Id && r.StudentId == uid))
        {
            TempData["err"] = "You already checked in to this session.";
            vm.ActiveSessions = await ActiveSessions();
            return View(vm);
        }

        if (!_tokens.Validate(session.Id, session.Secret, vm.Token, now))
        {
            TempData["err"] = "Invalid or expired code. The code changes every 5 seconds, so type the newest one.";
            vm.ActiveSessions = await ActiveSessions();
            return View(vm);
        }

        _db.AttendanceRecords.Add(new AttendanceRecord { SessionId = session.Id, StudentId = uid, MarkedAt = now.UtcDateTime });
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            TempData["err"] = "You already checked in to this session.";
            vm.ActiveSessions = await ActiveSessions();
            return View(vm);
        }

                TempData["ok"] = string.IsNullOrWhiteSpace(session.Location)
            ? "Attendance recorded."
            : "Attendance recorded. Today's lecture is at " + session.Location + ".";
        return RedirectToAction("MyAttendance");
    }

    private async Task<List<ActiveSessionVm>> ActiveSessions()
    {
        var uid = Uid;
        var now = DateTime.UtcNow;
        return await _db.AttendanceSessions
            .Where(s => s.StartsAt <= now && s.ExpiresAt > now && s.Course!.Enrollments.Any(e => e.StudentId == uid))
            .OrderBy(s => s.ExpiresAt)
                        .Select(s => new ActiveSessionVm { Id = s.Id, CourseTitle = s.Course!.Title, ExpiresAt = s.ExpiresAt, Location = s.Location })
            .ToListAsync();
    }

    // ---------- My attendance ----------

    [HttpGet("MyAttendance")]
    public async Task<IActionResult> MyAttendance()
    {
        var uid = Uid;
        var rows = await _db.AttendanceRecords.Where(r => r.StudentId == uid)
            .OrderByDescending(r => r.MarkedAt)
                        .Select(r => new MyAttendanceRowVm { SessionId = r.SessionId, CourseTitle = r.Session!.Course!.Title, MarkedAt = r.MarkedAt, Location = r.Session!.Location })
            .ToListAsync();
        return View(rows);
    }

    // ---------- AI assistant ----------

    [HttpGet("Assistant")]
    public async Task<IActionResult> Assistant()
    {
        return View(new AssistantVm { Courses = await MyCourseOptions() });
    }

    /// <summary>Same flow as POST /api/ai/ask: answers using the course materials as context.</summary>
    [HttpPost("Assistant")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Assistant(int courseId, string question)
    {
        var vm = new AssistantVm { CourseId = courseId, Question = question ?? "", Courses = await MyCourseOptions() };

        if (string.IsNullOrWhiteSpace(question))
        {
            TempData["err"] = "Type a question first.";
            return View(vm);
        }

        var uid = Uid;
        var enrolled = await _db.Enrollments.AnyAsync(e => e.CourseId == courseId && e.StudentId == uid);
        if (!enrolled)
        {
            TempData["err"] = "You are not enrolled in that course.";
            return View(vm);
        }

        if (!_gemini.IsConfigured)
        {
            TempData["err"] = "AI features are turned off because no Gemini API key is configured. Set Gemini:ApiKey in appsettings.json and restart.";
            return View(vm);
        }

        var materials = await _db.Materials.Where(m => m.CourseId == courseId)
            .OrderByDescending(m => m.UploadedAt).Take(5).ToListAsync();
        var (parts, used, skipped) = await _content.BuildPartsAsync(materials);

        var instruction = parts.Count == 0
            ? "You are a study assistant. The course has no readable materials yet, so answer from general knowledge and say so. Question: " + question
            : "You are a study assistant for this course. Answer the student's question using the course materials above. " +
              "If the materials do not contain the answer, say that clearly and then give a short general answer. Question: " + question;
        parts.Add(new { text = instruction });

        try
        {
            vm.Answer = await _gemini.GenerateAsync(parts, false);
            vm.MaterialsUsed = used;
        }
        catch (AiNotConfiguredException ex)
        {
            TempData["err"] = ex.Message;
        }
        catch (AiUpstreamException ex)
        {
            TempData["err"] = ex.Message;
        }
        return View(vm);
    }

    private async Task<List<SelectListItem>> MyCourseOptions()
    {
        var uid = Uid;
        return await _db.Enrollments.Where(e => e.StudentId == uid)
            .OrderBy(e => e.Course!.Title)
            .Select(e => new SelectListItem { Value = e.CourseId.ToString(), Text = e.Course!.Title })
            .ToListAsync();
    }
}

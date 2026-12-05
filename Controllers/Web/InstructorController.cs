using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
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
/// Instructor pages: my courses, students, attendance sessions with the live rotating
/// QR code, materials and AI quiz generation. Everything uses the same DbContext and
/// services as the API, no HTTP calls.
/// </summary>
[ApiExplorerSettings(IgnoreApi = true)]
[Route("Instructor")]
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = AppRoles.Instructor)]
public class InstructorController : Controller
{
    private readonly AppDbContext _db;
    private readonly CourseAccess _access;
    private readonly AttendanceTokenService _tokens;
    private readonly FileStorageService _storage;
    private readonly GeminiService _gemini;
    private readonly MaterialContentService _content;

    public InstructorController(AppDbContext db, CourseAccess access, AttendanceTokenService tokens,
        FileStorageService storage, GeminiService gemini, MaterialContentService content)
    {
        _db = db;
        _access = access;
        _tokens = tokens;
        _storage = storage;
        _gemini = gemini;
        _content = content;
    }

    private int Uid => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");

    // ---------- My courses ----------

    [HttpGet("Courses")]
    public async Task<IActionResult> Courses()
    {
        var courses = await _db.Courses.Where(c => c.InstructorId == Uid).OrderBy(c => c.Title)
            .Select(c => new CourseRowVm
            {
                Id = c.Id,
                Title = c.Title,
                Code = c.Code,
                Description = c.Description,
                StudentCount = c.Enrollments.Count,
                MaterialCount = c.Materials.Count
            })
            .ToListAsync();
        return View(courses);
    }

    [HttpGet("Students/{id:int}")]
    public async Task<IActionResult> Students(int id)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == id && c.InstructorId == Uid);
        if (course == null) return NotFound();
        var students = await _db.Enrollments.Where(e => e.CourseId == id)
            .OrderBy(e => e.Student!.FullName)
            .Select(e => new UserRowVm { Id = e.Student!.Id, FullName = e.Student.FullName, Email = e.Student.Email, Role = e.Student.Role })
            .ToListAsync();
        var numbers = await UserNumbers.MapAsync(_db);
        foreach (var s in students) s.Number = numbers.TryGetValue(s.Id, out var n) ? n : 0;
        students = students.OrderBy(s => s.Number).ToList(); // sorted by No.
        return View(new StudentsPageVm { CourseId = id, CourseTitle = course.Title, Students = students });
    }

    // ---------- Attendance sessions and the rotating QR ----------

    [HttpGet("Sessions/{courseId:int}")]
    public async Task<IActionResult> Sessions(int courseId)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == courseId && c.InstructorId == Uid);
        if (course == null) return NotFound();

        var now = DateTime.UtcNow;
        var sessions = await _db.AttendanceSessions.Where(s => s.CourseId == courseId)
            .OrderByDescending(s => s.StartsAt)
            .ToListAsync();
        var enrolled = await _db.Enrollments.CountAsync(e => e.CourseId == courseId);
        var present = await _db.AttendanceRecords.Where(r => r.Session!.CourseId == courseId)
            .GroupBy(r => r.SessionId)
            .Select(g => new { SessionId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.SessionId, x => x.Count);

        var vm = new SessionsPageVm
        {
            CourseId = courseId,
            CourseTitle = course.Title,
            Sessions = sessions.Select(s => new SessionRowVm
            {
                Id = s.Id,
                StartsAt = s.StartsAt,
                ExpiresAt = s.ExpiresAt,
                IsActive = s.ExpiresAt > now,
                                Present = present.TryGetValue(s.Id, out var n) ? n : 0,
                Enrolled = enrolled,
                Location = s.Location

            }).ToList()
        };
        return View(vm);
    }

    /// <summary>Creates a session exactly like POST /api/attendance/sessions, then shows its QR page.</summary>
    [HttpPost("CreateSession")]
    [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateSession(int courseId, int durationMinutes, string? location)
    {
        if (!await _access.CanManage(courseId, Uid, AppRoles.Instructor)) return Forbid();
        if (durationMinutes < 1) durationMinutes = 1;
        if (durationMinutes > 600) durationMinutes = 600;
        location = (location ?? string.Empty).Trim();


        var now = DateTimeOffset.UtcNow;
        var session = new AttendanceSession
        {
            CourseId = courseId,
            InstructorId = Uid,
            StartsAt = now.UtcDateTime,
                        ExpiresAt = now.UtcDateTime.AddMinutes(durationMinutes),
            Secret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            Location = location
        };
        _db.AttendanceSessions.Add(session);
        await _db.SaveChangesAsync();
        return RedirectToAction("SessionQr", new { id = session.Id });
    }

    [HttpGet("SessionQr/{id:int}")]
    public async Task<IActionResult> SessionQr(int id)
    {
        var session = await _db.AttendanceSessions.Include(s => s.Course)
            .FirstOrDefaultAsync(s => s.Id == id && s.InstructorId == Uid);
        if (session == null) return NotFound();
                return View(new SessionQrVm { SessionId = id, CourseTitle = session.Course!.Title, ExpiresAt = session.ExpiresAt, Location = session.Location });
    }

    /// <summary>
    /// Small JSON endpoint the QR page polls every second. It is protected by the same
    /// cookie as the rest of the web UI, so only the signed-in owner of the session
    /// can read the current token. Same rotating-token scheme as the API.
    /// </summary>
    [HttpGet("SessionToken/{id:int}")]
    public async Task<IActionResult> SessionToken(int id)
    {
        var session = await _db.AttendanceSessions.FirstOrDefaultAsync(s => s.Id == id && s.InstructorId == Uid);
        if (session == null) return NotFound();

        var now = DateTimeOffset.UtcNow;
        if (now.UtcDateTime > session.ExpiresAt)
        {
            return Json(new { sessionId = id, sessionActive = false });
        }

        var (token, expires) = _tokens.Current(session.Id, session.Secret, now);
        var remaining = Math.Max(0, (expires - now.UtcDateTime).TotalSeconds);
        var present = await _db.AttendanceRecords.CountAsync(r => r.SessionId == id);
        var enrolled = await _db.Enrollments.CountAsync(e => e.CourseId == session.CourseId);

        return Json(new
        {
            sessionId = id,
            sessionActive = true,
            token,
            tokenExpiresAt = expires,
            secondsRemaining = Math.Round(remaining, 1),
            windowSeconds = AttendanceTokenService.WindowSeconds,
            sessionExpiresAt = session.ExpiresAt,
            present,
            enrolled
        });
    }

    [HttpPost("CloseSession")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CloseSession(int id, int courseId)
    {
        var session = await _db.AttendanceSessions.FirstOrDefaultAsync(s => s.Id == id && s.InstructorId == Uid);
        if (session == null) return NotFound();
        session.ExpiresAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        TempData["ok"] = "Session closed.";
        return RedirectToAction("Sessions", new { courseId });
    }

    // ---------- Materials ----------

    [HttpGet("Materials/{courseId:int}")]
    public async Task<IActionResult> Materials(int courseId)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == courseId && c.InstructorId == Uid);
        if (course == null) return NotFound();
        var materials = await _db.Materials.Include(m => m.UploadedBy)
            .Where(m => m.CourseId == courseId)
            .OrderByDescending(m => m.UploadedAt)
            .ToListAsync();
        var vm = new MaterialsPageVm
        {
            CourseId = courseId,
            CourseTitle = course.Title,
            Materials = materials.Select(ToRow).ToList()
        };
        return View(vm);
    }

    /// <summary>Multipart upload, same storage rules as POST /api/courses/{id}/materials.</summary>
    [HttpPost("UploadMaterial")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(60_000_000)]
    public async Task<IActionResult> UploadMaterial(int courseId, string title, IFormFile? file)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == courseId && c.InstructorId == Uid);
        if (course == null) return NotFound();

        if (string.IsNullOrWhiteSpace(title) || file == null)
        {
            TempData["err"] = "A title and a file are required.";
            return RedirectToAction("Materials", new { courseId });
        }

        var error = _storage.Validate(file);
        if (error != null)
        {
            TempData["err"] = error;
            return RedirectToAction("Materials", new { courseId });
        }

        var stored = await _storage.SaveAsync(file);
        _db.Materials.Add(new Material
        {
            CourseId = courseId,
            Title = title.Trim(),
            FilePath = stored,
            OriginalFileName = Path.GetFileName(file.FileName),
            ContentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType,
            SizeBytes = file.Length,
            UploadedById = Uid
        });
        await _db.SaveChangesAsync();
        TempData["ok"] = "Material uploaded.";
        return RedirectToAction("Materials", new { courseId });
    }

    // ---------- Quizzes and the AI generator ----------

    [HttpGet("Quizzes/{courseId:int}")]
    public async Task<IActionResult> Quizzes(int courseId)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == courseId && c.InstructorId == Uid);
        if (course == null) return NotFound();

        var quizzes = await _db.Quizzes.Where(q => q.CourseId == courseId)
            .OrderByDescending(q => q.CreatedAt)
            .Select(q => new QuizRowVm { Id = q.Id, Title = q.Title, QuestionCount = q.Questions.Count, CreatedAt = q.CreatedAt })
            .ToListAsync();
        var materials = await _db.Materials.Where(m => m.CourseId == courseId)
            .OrderByDescending(m => m.UploadedAt)
            .Select(m => new SelectListItem { Value = m.Id.ToString(), Text = m.Title })
            .ToListAsync();

        return View(new QuizzesPageVm { CourseId = courseId, CourseTitle = course.Title, Quizzes = quizzes, Materials = materials });
    }

    /// <summary>
    /// "Generate quiz" button. Sends the course materials to Gemini and saves the quiz,
    /// the same flow as POST /api/ai/quiz.
    /// </summary>
    [HttpPost("GenerateQuiz")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateQuiz(int courseId, int? materialId, int numQuestions)
    {
        if (!await _access.CanManage(courseId, Uid, AppRoles.Instructor)) return Forbid();

        if (numQuestions < 1) numQuestions = 1;
        if (numQuestions > 20) numQuestions = 20;

        if (!_gemini.IsConfigured)
        {
            TempData["err"] = "AI features are turned off because no Gemini API key is configured. Set Gemini:ApiKey in appsettings.json and restart.";
            return RedirectToAction("Quizzes", new { courseId });
        }

        var materialsQuery = _db.Materials.Where(m => m.CourseId == courseId);
        if (materialId != null) materialsQuery = materialsQuery.Where(m => m.Id == materialId.Value);
        var materials = await materialsQuery.OrderByDescending(m => m.UploadedAt).Take(5).ToListAsync();
        if (materials.Count == 0)
        {
            TempData["err"] = "No materials found. Upload a material to this course first.";
            return RedirectToAction("Quizzes", new { courseId });
        }

        var (parts, used, skipped) = await _content.BuildPartsAsync(materials);
        if (parts.Count == 0)
        {
            TempData["err"] = "None of the materials can be read by the AI. " + string.Join("; ", skipped);
            return RedirectToAction("Quizzes", new { courseId });
        }

        var prompt =
            $"Using ONLY the study material provided, write {numQuestions} multiple-choice questions for students. " +
            "Each question has exactly 4 options and exactly one correct option. " +
            "Reply with JSON only, in this exact shape: " +
            "{\"title\":\"short quiz title\",\"questions\":[{\"text\":\"question\",\"options\":[\"a\",\"b\",\"c\",\"d\"],\"correctIndex\":0}]} " +
            "where correctIndex is the 0-based position of the correct option.";
        parts.Add(new { text = prompt });

        string raw;
        try
        {
            raw = await _gemini.GenerateAsync(parts, true);
        }
        catch (AiNotConfiguredException ex)
        {
            TempData["err"] = ex.Message;
            return RedirectToAction("Quizzes", new { courseId });
        }
        catch (AiUpstreamException ex)
        {
            TempData["err"] = ex.Message;
            return RedirectToAction("Quizzes", new { courseId });
        }

        var quiz = ParseQuiz(raw, courseId, materialId);
        if (quiz == null)
        {
            TempData["err"] = "The AI answer could not be turned into a quiz. Try again.";
            return RedirectToAction("Quizzes", new { courseId });
        }

        _db.Quizzes.Add(quiz);
        await _db.SaveChangesAsync();
        TempData["ok"] = "Quiz generated: " + quiz.Title + " (" + quiz.Questions.Count + " questions, from " + string.Join(", ", used) + ").";
        return RedirectToAction("Quizzes", new { courseId });
    }

    private Quiz? ParseQuiz(string raw, int courseId, int? materialId)
    {
        var json = raw.Trim();
        if (json.StartsWith("```"))
        {
            var first = json.IndexOf('\n');
            var last = json.LastIndexOf("```");
            if (first >= 0 && last > first) json = json.Substring(first + 1, last - first - 1).Trim();
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var quiz = new Quiz
            {
                CourseId = courseId,
                MaterialId = materialId,
                CreatedById = Uid,
                Title = root.TryGetProperty("title", out var t) && !string.IsNullOrWhiteSpace(t.GetString()) ? t.GetString()! : "AI generated quiz"
            };

            foreach (var q in root.GetProperty("questions").EnumerateArray())
            {
                var text = q.GetProperty("text").GetString();
                var correct = q.GetProperty("correctIndex").GetInt32();
                var options = q.GetProperty("options").EnumerateArray().Select(o => o.GetString() ?? "").ToList();
                if (string.IsNullOrWhiteSpace(text) || options.Count < 2 || correct < 0 || correct >= options.Count) continue;

                var question = new Question { Text = text };
                for (var i = 0; i < options.Count; i++)
                {
                    question.Options.Add(new QuestionOption { Text = options[i], IsCorrect = i == correct });
                }
                quiz.Questions.Add(question);
            }

            return quiz.Questions.Count == 0 ? null : quiz;
        }
        catch (Exception ex) when (ex is JsonException || ex is KeyNotFoundException || ex is InvalidOperationException || ex is FormatException)
        {
            return null;
        }
    }

    internal static MaterialRowVm ToRow(Material m)
    {
        return new MaterialRowVm
        {
            Id = m.Id,
            Title = m.Title,
            FileName = m.OriginalFileName,
            SizeText = FormatSize(m.SizeBytes),
            UploadedAt = m.UploadedAt,
            UploadedBy = m.UploadedBy?.FullName ?? ""
        };
    }

    internal static string FormatSize(long bytes)
    {
        if (bytes < 1024) return bytes + " B";
        if (bytes < 1024L * 1024) return Math.Round(bytes / 1024.0, 1) + " KB";
        return Math.Round(bytes / (1024.0 * 1024.0), 1) + " MB";
    }
}

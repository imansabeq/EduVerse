using System.Globalization;
using System.Security.Claims;
using EduVerse.Api.Controllers;
using EduVerse.Api.Data;
using EduVerse.Api.Models;
using EduVerse.Api.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.ViewModels
{
    public class GradebookPageVm
    {
        public int CourseId { get; set; }
        public string CourseTitle { get; set; } = "";
        public string CourseCode { get; set; } = "";
        public bool IsManager { get; set; }
        public List<GradeItemDto> Items { get; set; } = new();
        public List<GradeRowDto> Rows { get; set; } = new();
        public double? ClassAverage { get; set; }
    }
}

namespace EduVerse.Api.WebControllers
{
    using EduVerse.Api.ViewModels;

    /// <summary>Gradebook pages: the instructor edits scores, a student sees their own grades.</summary>
    [ApiExplorerSettings(IgnoreApi = true)]
    [Route("Gradebook")]
    [Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme)]
    public class GradebookWebController : Controller
    {
        private readonly AppDbContext _db;
        private readonly CourseAccess _access;

        public GradebookWebController(AppDbContext db, CourseAccess access)
        {
            _db = db;
            _access = access;
        }

        private int Uid => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
        private string Role => User.FindFirstValue(ClaimTypes.Role) ?? "";

        [HttpGet("Course/{id:int}")]
        public async Task<IActionResult> Course(int id)
        {
            if (!await _access.CanView(id, Uid, Role)) return Forbid();
            var course = await _db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
            if (course == null) return NotFound();
            var manager = await _access.CanManage(id, Uid, Role);

            var items = await _db.Set<GradeItem>().AsNoTracking().Where(i => i.CourseId == id).OrderBy(i => i.Id).ToListAsync();
            var itemIds = items.Select(i => i.Id).ToList();
            var entries = await _db.Set<GradeEntry>().AsNoTracking().Where(e => itemIds.Contains(e.GradeItemId)).ToListAsync();
            var students = await _db.Enrollments.AsNoTracking().Where(e => e.CourseId == id)
                .Select(e => new { e.StudentId, e.Student!.FullName }).OrderBy(s => s.FullName).ToListAsync();
            if (!manager) students = students.Where(s => s.StudentId == Uid).ToList();

            var rows = new List<GradeRowDto>();
            foreach (var s in students)
            {
                var scores = entries.Where(e => e.StudentId == s.StudentId).ToDictionary(e => e.GradeItemId, e => e.Score);
                var pct = GradebookSetup.Percent(items, scores);
                rows.Add(new GradeRowDto(s.StudentId, s.FullName, scores, pct, pct == null ? "-" : GradebookSetup.Letter(pct.Value)));
            }
            var graded = rows.Where(r => r.Percent != null).Select(r => r.Percent!.Value).ToList();
            return View("~/Views/Gradebook/Course.cshtml", new GradebookPageVm
            {
                CourseId = id,
                CourseTitle = course.Title,
                CourseCode = course.Code,
                IsManager = manager,
                Items = items.Select(i => new GradeItemDto(i.Id, i.Title, i.MaxScore)).ToList(),
                Rows = rows,
                ClassAverage = manager && graded.Count > 0 ? Math.Round(graded.Average(), 1) : null
            });
        }

        [HttpPost("Course/{id:int}/AddItem")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddItem(int id, string? title, double maxScore)
        {
            if (!await _access.CanManage(id, Uid, Role)) return Forbid();
            title = (title ?? "").Trim();
            if (title.Length == 0 || title.Length > 80 || maxScore <= 0 || maxScore > 1000)
            {
                TempData["err"] = "Give the item a title and a maximum score between 1 and 1000.";
                return RedirectToAction("Course", new { id });
            }
            _db.Set<GradeItem>().Add(new GradeItem { CourseId = id, Title = title, MaxScore = maxScore });
            await _db.SaveChangesAsync();
            TempData["ok"] = "Grade item added.";
            return RedirectToAction("Course", new { id });
        }

        [HttpPost("Course/{id:int}/DeleteItem/{itemId:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteItem(int id, int itemId)
        {
            if (!await _access.CanManage(id, Uid, Role)) return Forbid();
            var item = await _db.Set<GradeItem>().FirstOrDefaultAsync(i => i.Id == itemId && i.CourseId == id);
            if (item != null)
            {
                _db.Set<GradeEntry>().RemoveRange(_db.Set<GradeEntry>().Where(e => e.GradeItemId == itemId));
                _db.Set<GradeItem>().Remove(item);
                await _db.SaveChangesAsync();
                TempData["ok"] = "Grade item removed.";
            }
            return RedirectToAction("Course", new { id });
        }

        [HttpPost("Course/{id:int}/Save")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save(int id)
        {
            if (!await _access.CanManage(id, Uid, Role)) return Forbid();
            var items = await _db.Set<GradeItem>().Where(i => i.CourseId == id).ToListAsync();
            var itemIds = items.Select(i => i.Id).ToList();
            var enrolled = await _db.Enrollments.Where(e => e.CourseId == id).Select(e => e.StudentId).ToListAsync();
            var existing = await _db.Set<GradeEntry>().Where(e => itemIds.Contains(e.GradeItemId)).ToListAsync();
            var bad = 0;
            foreach (var key in Request.Form.Keys.Where(k => k.StartsWith("score_")))
            {
                var parts = key.Split('_');
                if (parts.Length != 3 || !int.TryParse(parts[1], out var sid) || !int.TryParse(parts[2], out var iid)) continue;
                var item = items.FirstOrDefault(i => i.Id == iid);
                if (item == null || !enrolled.Contains(sid)) continue;
                var raw = (Request.Form[key].ToString() ?? "").Trim().Replace(',', '.');
                var entry = existing.FirstOrDefault(e => e.GradeItemId == iid && e.StudentId == sid);
                if (raw.Length == 0)
                {
                    if (entry != null) _db.Set<GradeEntry>().Remove(entry);
                    continue;
                }
                if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var score) || score < 0 || score > item.MaxScore)
                {
                    bad++;
                    continue;
                }
                if (entry == null)
                {
                    entry = new GradeEntry { GradeItemId = iid, StudentId = sid };
                    _db.Set<GradeEntry>().Add(entry);
                    existing.Add(entry);
                }
                if (Math.Abs(entry.Score - score) > 0.0001 || entry.Id == 0)
                {
                    entry.Score = score;
                    entry.UpdatedAt = DateTime.UtcNow;
                }
            }
            await _db.SaveChangesAsync();
            if (bad > 0) TempData["err"] = $"Saved. {bad} score(s) were ignored because they were not a number between 0 and the maximum.";
            else TempData["ok"] = "Grades saved.";
            return RedirectToAction("Course", new { id });
        }
    }

    /// <summary>The student progress tracker page.</summary>
    [ApiExplorerSettings(IgnoreApi = true)]
    [Route("Progress")]
    [Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = AppRoles.Student)]
    public class ProgressWebController : Controller
    {
        private readonly AppDbContext _db;

        public ProgressWebController(AppDbContext db)
        {
            _db = db;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            var uid = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
            return View("~/Views/Progress/Index.cshtml", await ProgressBuilder.ForStudentAsync(_db, uid));
        }
    }
}

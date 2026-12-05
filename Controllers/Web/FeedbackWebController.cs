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
    public class FeedbackPageVm
    {
        public int CourseId { get; set; }
        public string CourseTitle { get; set; } = "";
        public string CourseCode { get; set; } = "";
        public SurveyDto Survey { get; set; } = new(0, false, false, false, false, new(), new());
    }
}

namespace EduVerse.Api.WebControllers
{
    using EduVerse.Api.ViewModels;

    /// <summary>Course survey pages: students tick yes/no boxes, instructors and Admin read the percentages.</summary>
    [ApiExplorerSettings(IgnoreApi = true)]
    [Route("Feedback")]
    [Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme)]
    public class FeedbackWebController : Controller
    {
        private readonly AppDbContext _db;
        private readonly CourseAccess _access;

        public FeedbackWebController(AppDbContext db, CourseAccess access)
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
            return View("~/Views/Feedback/Course.cshtml", new FeedbackPageVm
            {
                CourseId = id, CourseTitle = course.Title, CourseCode = course.Code,
                Survey = await FeedbackController.Build(_db, id, Uid, Role, manager)
            });
        }

        [HttpPost("Course/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save(int id, bool anonymous)
        {
            if (Role != AppRoles.Student || !await _access.CanView(id, Uid, Role)) return Forbid();
            var answers = Enumerable.Range(0, FeedbackSetup.Questions.Length).Select(q => Request.Form.ContainsKey("q" + q)).ToList();
            var f = await _db.Set<CourseSurvey>().FirstOrDefaultAsync(x => x.CourseId == id && x.StudentId == Uid);
            if (f == null)
            {
                f = new CourseSurvey { CourseId = id, StudentId = Uid };
                _db.Set<CourseSurvey>().Add(f);
            }
            f.Answers = FeedbackSetup.Normalize(answers);
            f.Anonymous = anonymous;
            f.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            TempData["ok"] = "Thank you, your answers were saved.";
            return RedirectToAction("Course", new { id });
        }

        [HttpPost("Delete/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var f = await _db.Set<CourseSurvey>().FirstOrDefaultAsync(x => x.CourseId == id && x.StudentId == Uid);
            if (f != null && Role == AppRoles.Student)
            {
                _db.Set<CourseSurvey>().Remove(f);
                await _db.SaveChangesAsync();
                TempData["ok"] = "Your answers were removed.";
            }
            return RedirectToAction("Course", new { id });
        }
    }
}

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

/// <summary>
/// Quiz pages that both roles share: a course quiz list, the quiz itself (instructor sees the
/// correct answers, students answer it), submitting an attempt, and the instructor's results.
/// </summary>
[ApiExplorerSettings(IgnoreApi = true)]
[Route("Quiz")]
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme)]
public class QuizController : Controller
{
    private readonly AppDbContext _db;
    private readonly CourseAccess _access;

    public QuizController(AppDbContext db, CourseAccess access)
    {
        _db = db;
        _access = access;
    }

    private int Uid => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
    private string Role => User.FindFirstValue(ClaimTypes.Role) ?? "";

    [HttpGet("Course/{courseId:int}")]
    public async Task<IActionResult> Index(int courseId)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == courseId);
        if (course == null) return NotFound();
        if (!await _access.CanView(courseId, Uid, Role)) return Forbid();

        var quizzes = await _db.Quizzes.Where(q => q.CourseId == courseId)
            .OrderByDescending(q => q.CreatedAt)
            .Select(q => new QuizListRowVm
            {
                Id = q.Id,
                Title = q.Title,
                QuestionCount = q.Questions.Count,
                CreatedAt = q.CreatedAt
            })
            .ToListAsync();

        if (Role == AppRoles.Student)
        {
            var attempts = await _db.QuizAttempts
                .Where(a => a.StudentId == Uid && a.Quiz!.CourseId == courseId)
                .Select(a => new { a.QuizId, a.Score, a.Total })
                .ToListAsync();
            foreach (var row in quizzes)
            {
                var a = attempts.FirstOrDefault(x => x.QuizId == row.Id);
                if (a != null)
                {
                    row.Score = a.Score;
                    row.Total = a.Total;
                }
            }
        }

        var vm = new QuizIndexVm
        {
            CourseId = courseId,
            CourseTitle = course.Title,
            Quizzes = quizzes,
            BackUrl = (Role == AppRoles.Student
                ? Url.Action("MyCourses", "Student")
                : Url.Action("Quizzes", "Instructor", new { courseId })) ?? "/"
        };
        return View("~/Views/Quiz/Index.cshtml", vm);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Open(int id)
    {
        var quiz = await _db.Quizzes
            .Include(q => q.Course)
            .Include(q => q.Questions).ThenInclude(x => x.Options)
            .FirstOrDefaultAsync(q => q.Id == id);
        if (quiz == null) return NotFound();
        if (!await _access.CanView(quiz.CourseId, Uid, Role)) return Forbid();

        var vm = new QuizOpenVm
        {
            QuizId = quiz.Id,
            CourseId = quiz.CourseId,
            CourseTitle = quiz.Course?.Title ?? "",
            Title = quiz.Title,
            IsInstructorView = Role != AppRoles.Student,
            Questions = quiz.Questions.Select(q => new QuizQuestionVm
            {
                Id = q.Id,
                Text = q.Text,
                Options = q.Options.Select(o => new QuizOptionVm
                {
                    Id = o.Id,
                    Text = o.Text,
                    IsCorrect = o.IsCorrect
                }).ToList()
            }).ToList()
        };

        if (Role == AppRoles.Student)
        {
            var attempt = await _db.QuizAttempts.FirstOrDefaultAsync(a => a.QuizId == id && a.StudentId == Uid);
            if (attempt != null)
            {
                vm.AlreadyAttempted = true;
                vm.Score = attempt.Score;
                vm.Total = attempt.Total;
                vm.SubmittedAt = attempt.SubmittedAt;
            }
        }

        return View("~/Views/Quiz/Open.cshtml", vm);
    }

    [HttpPost("{id:int}/submit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(int id, IFormCollection form)
    {
        var quiz = await _db.Quizzes
            .Include(q => q.Questions).ThenInclude(x => x.Options)
            .FirstOrDefaultAsync(q => q.Id == id);
        if (quiz == null) return NotFound();
        if (Role != AppRoles.Student) return Forbid();
        if (!await _access.CanView(quiz.CourseId, Uid, Role)) return Forbid();

        if (await _db.QuizAttempts.AnyAsync(a => a.QuizId == id && a.StudentId == Uid))
        {
            TempData["err"] = "You already submitted this quiz.";
            return RedirectToAction("Open", new { id });
        }

        var score = 0;
        var total = 0;
        foreach (var question in quiz.Questions)
        {
            var correctId = question.Options.Where(o => o.IsCorrect).Select(o => (int?)o.Id).FirstOrDefault();
            if (correctId == null) continue;
            total++;
            var raw = form["q_" + question.Id].ToString();
            if (int.TryParse(raw, out var chosen) && chosen == correctId.Value) score++;
        }

        _db.QuizAttempts.Add(new QuizAttempt
        {
            QuizId = id,
            StudentId = Uid,
            Score = score,
            Total = total,
            SubmittedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        TempData["ok"] = "Quiz submitted: " + score + " / " + total + ".";
        return RedirectToAction("Open", new { id });
    }

    [HttpGet("{id:int}/results")]
    public async Task<IActionResult> Results(int id)
    {
        if (Role == AppRoles.Student) return Forbid();

        var quiz = await _db.Quizzes.Include(q => q.Course).FirstOrDefaultAsync(q => q.Id == id);
        if (quiz == null) return NotFound();
        if (!await _access.CanManage(quiz.CourseId, Uid, Role)) return Forbid();

        var attempts = await _db.QuizAttempts.Where(a => a.QuizId == id)
            .Include(a => a.Student)
            .OrderByDescending(a => a.Score).ThenBy(a => a.SubmittedAt)
            .ToListAsync();

        var vm = new QuizResultsVm
        {
            QuizId = quiz.Id,
            QuizTitle = quiz.Title,
            CourseId = quiz.CourseId,
            CourseTitle = quiz.Course?.Title ?? "",
            EnrolledCount = await _db.Enrollments.CountAsync(e => e.CourseId == quiz.CourseId),
            Rows = attempts.Select(a => new QuizResultRowVm
            {
                StudentName = a.Student?.FullName ?? "",
                Email = a.Student?.Email ?? "",
                Score = a.Score,
                Total = a.Total,
                Percent = a.Total == 0 ? 0 : Math.Round(a.Score * 100.0 / a.Total, 1),
                SubmittedAt = a.SubmittedAt
            }).ToList()
        };

        return View("~/Views/Quiz/Results.cshtml", vm);
    }

    [HttpGet("{id:int}/results.csv")]
    public async Task<IActionResult> ResultsCsv(int id)
    {
        if (Role == AppRoles.Student) return Forbid();

        var quiz = await _db.Quizzes.FirstOrDefaultAsync(q => q.Id == id);
        if (quiz == null) return NotFound();
        if (!await _access.CanManage(quiz.CourseId, Uid, Role)) return Forbid();

        var attempts = await _db.QuizAttempts.Where(a => a.QuizId == id)
            .Include(a => a.Student)
            .OrderByDescending(a => a.Score)
            .ToListAsync();

        var sb = new StringBuilder();
        sb.AppendLine("Student,Email,Score,Total,Percent,Submitted");
        foreach (var a in attempts)
        {
            var percent = a.Total == 0 ? 0 : Math.Round(a.Score * 100.0 / a.Total, 1);
            sb.AppendLine(string.Join(",",
                Csv(a.Student?.FullName ?? ""), Csv(a.Student?.Email ?? ""),
                a.Score.ToString(), a.Total.ToString(), percent.ToString("0.0"),
                a.SubmittedAt.ToString("yyyy-MM-dd HH:mm")));
        }

        var bytes = new UTF8Encoding(true).GetBytes(sb.ToString());
        return File(bytes, "text/csv", "quiz-" + id + "-results.csv");
    }

    private static string Csv(string value)
    {
        return "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
    }
}

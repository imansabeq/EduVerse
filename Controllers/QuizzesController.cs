using EduVerse.Api.Data;
using EduVerse.Api.DTOs;
using EduVerse.Api.Models;
using EduVerse.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.Controllers;

[Route("api/quizzes")]
[Authorize]
public class QuizzesController : ApiControllerBase
{
    private readonly AppDbContext _db;
    private readonly CourseAccess _access;

    public QuizzesController(AppDbContext db, CourseAccess access)
    {
        _db = db;
        _access = access;
    }

    /// <summary>Maps a quiz to JSON. Students never receive the correct answers.</summary>
    public static QuizDto ToDto(Quiz q, bool includeAnswers)
    {
        var questions = q.Questions.OrderBy(x => x.Id).Select(x => new QuestionDto(
            x.Id, x.Text,
            x.Options.OrderBy(o => o.Id).Select(o => new OptionDto(o.Id, o.Text, includeAnswers ? o.IsCorrect : (bool?)null)).ToList()
        )).ToList();
        return new QuizDto(q.Id, q.CourseId, q.MaterialId, q.Title, q.CreatedAt, questions);
    }

    /// <summary>Quizzes of a course the caller can see.</summary>
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int courseId)
    {
        if (!await _access.CanView(courseId, CurrentUserId, CurrentRole)) return Fail(404, "Course not found.");
        var list = await _db.Quizzes.Where(q => q.CourseId == courseId)
            .OrderByDescending(q => q.CreatedAt)
            .Select(q => new { q.Id, q.Title, q.CreatedAt, q.MaterialId, QuestionCount = q.Questions.Count })
            .ToListAsync();
        return Ok(list);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id)
    {
        var quiz = await _db.Quizzes.Include(q => q.Questions).ThenInclude(x => x.Options).FirstOrDefaultAsync(q => q.Id == id);
        if (quiz == null || !await _access.CanView(quiz.CourseId, CurrentUserId, CurrentRole)) return Fail(404, "Quiz not found.");
        var canSeeAnswers = await _access.CanManage(quiz.CourseId, CurrentUserId, CurrentRole);
        return Ok(ToDto(quiz, canSeeAnswers));
    }

    /// <summary>Student submits answers. One attempt per quiz.</summary>
    [HttpPost("{id:int}/submit")]
    [Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> Submit(int id, [FromBody] SubmitQuizRequest req)
    {
        var uid = CurrentUserId;
        var quiz = await _db.Quizzes.Include(q => q.Questions).ThenInclude(x => x.Options).FirstOrDefaultAsync(q => q.Id == id);
        if (quiz == null || !await _access.CanView(quiz.CourseId, uid, CurrentRole)) return Fail(404, "Quiz not found.");
        if (await _db.QuizAttempts.AnyAsync(a => a.QuizId == id && a.StudentId == uid)) return Fail(409, "You already submitted this quiz.");

        var score = 0;
        foreach (var question in quiz.Questions)
        {
            var answer = req.Answers.FirstOrDefault(a => a.QuestionId == question.Id);
            if (answer == null) continue;
            var chosen = question.Options.FirstOrDefault(o => o.Id == answer.OptionId);
            if (chosen != null && chosen.IsCorrect) score++;
        }

        var total = quiz.Questions.Count;
        _db.QuizAttempts.Add(new QuizAttempt { QuizId = id, StudentId = uid, Score = score, Total = total });
        await _db.SaveChangesAsync();
        var percent = total == 0 ? 0 : Math.Round(100.0 * score / total, 1);
        return Ok(new QuizResultDto(id, score, total, percent));
    }
}

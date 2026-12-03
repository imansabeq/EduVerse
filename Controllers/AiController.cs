using System.Text.Json;
using EduVerse.Api.Data;
using EduVerse.Api.DTOs;
using EduVerse.Api.Models;
using EduVerse.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.Controllers;

/// <summary>
/// Gemini-powered features. Without a configured API key every endpoint here answers
/// HTTP 503 with a clear message instead of crashing.
/// </summary>
[Route("api/ai")]
[Authorize]
public class AiController : ApiControllerBase
{
    private readonly AppDbContext _db;
    private readonly CourseAccess _access;
    private readonly GeminiService _gemini;
    private readonly MaterialContentService _content;

    public AiController(AppDbContext db, CourseAccess access, GeminiService gemini, MaterialContentService content)
    {
        _db = db;
        _access = access;
        _gemini = gemini;
        _content = content;
    }

    private const string NotConfiguredMessage =
        "AI features are turned off because no Gemini API key is configured. Set Gemini:ApiKey in appsettings.json and restart.";

    /// <summary>Instructor: generate and save a quiz from one material or the whole course.</summary>
    [HttpPost("quiz")]
    [Authorize(Roles = AppRoles.Instructor)]
    public async Task<IActionResult> GenerateQuiz([FromBody] GenerateQuizRequest req)
    {
        if (!_gemini.IsConfigured) return Fail(503, NotConfiguredMessage);
        if (!await _access.CanManage(req.CourseId, CurrentUserId, CurrentRole)) return Fail(403, "You can only create quizzes for your own courses.");

        var materialsQuery = _db.Materials.Where(m => m.CourseId == req.CourseId);
        if (req.MaterialId != null) materialsQuery = materialsQuery.Where(m => m.Id == req.MaterialId.Value);
        var materials = await materialsQuery.OrderByDescending(m => m.UploadedAt).Take(5).ToListAsync();
        if (materials.Count == 0) return Fail(400, "No materials found. Upload a material to this course first.");

        var (parts, used, skipped) = await _content.BuildPartsAsync(materials);
        if (parts.Count == 0) return Fail(400, "None of the materials can be read by the AI. " + string.Join("; ", skipped));

        var prompt =
            $"Using ONLY the study material provided, write {req.NumQuestions} multiple-choice questions for students. " +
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
        catch (AiNotConfiguredException ex) { return Fail(503, ex.Message); }
        catch (AiUpstreamException ex) { return Fail(502, ex.Message); }

        var quiz = ParseQuiz(raw, req);
        if (quiz == null) return Fail(502, "The AI answer could not be turned into a quiz. Try again.");

        _db.Quizzes.Add(quiz);
        await _db.SaveChangesAsync();
        return Ok(QuizzesController.ToDto(quiz, true));
    }

    private Quiz? ParseQuiz(string raw, GenerateQuizRequest req)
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
                CourseId = req.CourseId,
                MaterialId = req.MaterialId,
                CreatedById = CurrentUserId,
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

    /// <summary>Summarize one material. Instructor of the course, Admin, or an enrolled student.</summary>
    [HttpPost("summarize")]
    public async Task<IActionResult> Summarize([FromBody] SummarizeRequest req)
    {
        if (!_gemini.IsConfigured) return Fail(503, NotConfiguredMessage);

        var material = await _db.Materials.FirstOrDefaultAsync(m => m.Id == req.MaterialId);
        if (material == null || !await _access.CanView(material.CourseId, CurrentUserId, CurrentRole)) return Fail(404, "Material not found.");

        var (parts, used, skipped) = await _content.BuildPartsAsync(new[] { material });
        if (parts.Count == 0) return Fail(400, "This file type cannot be read by the AI. " + string.Join("; ", skipped));

        parts.Add(new { text = "Summarize the study material above for a student: a short overview paragraph, then 5 to 8 bullet points of key ideas. Use plain language." });

        try
        {
            var summary = await _gemini.GenerateAsync(parts, false);
            return Ok(new SummaryDto(material.Id, summary));
        }
        catch (AiNotConfiguredException ex) { return Fail(503, ex.Message); }
        catch (AiUpstreamException ex) { return Fail(502, ex.Message); }
    }

    /// <summary>Student assistant: answers a question using the course materials as context.</summary>
    [HttpPost("ask")]
    [Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> Ask([FromBody] AskRequest req)
    {
        if (!_gemini.IsConfigured) return Fail(503, NotConfiguredMessage);
        if (!await _access.CanView(req.CourseId, CurrentUserId, CurrentRole)) return Fail(403, "You are not enrolled in this course.");

        var materials = await _db.Materials.Where(m => m.CourseId == req.CourseId)
            .OrderByDescending(m => m.UploadedAt).Take(5).ToListAsync();
        var (parts, used, skipped) = await _content.BuildPartsAsync(materials);

        var instruction = parts.Count == 0
            ? "You are a study assistant. The course has no readable materials yet, so answer from general knowledge and say so. Question: " + req.Question
            : "You are a study assistant for this course. Answer the student's question using the course materials above. " +
              "If the materials do not contain the answer, say that clearly and then give a short general answer. Question: " + req.Question;
        parts.Add(new { text = instruction });

        try
        {
            var answer = await _gemini.GenerateAsync(parts, false);
            return Ok(new AnswerDto(req.CourseId, answer, used));
        }
        catch (AiNotConfiguredException ex) { return Fail(503, ex.Message); }
        catch (AiUpstreamException ex) { return Fail(502, ex.Message); }
    }
}

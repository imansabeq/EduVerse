using System.Security.Claims;
using EduVerse.Api.Data;
using EduVerse.Api.Models;
using EduVerse.Api.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.WebControllers;

/// <summary>Removes a student from a course (instructor who owns it, or Admin).</summary>
[ApiExplorerSettings(IgnoreApi = true)]
[Route("Enrollment")]
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme)]
public class EnrollmentController : Controller
{
    private readonly AppDbContext _db;
    private readonly CourseAccess _access;

    public EnrollmentController(AppDbContext db, CourseAccess access)
    {
        _db = db;
        _access = access;
    }

    private int Uid => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
    private string Role => User.FindFirstValue(ClaimTypes.Role) ?? "";

    [HttpPost("{courseId:int}/remove/{studentId:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(int courseId, int studentId)
    {
        if (!await _access.CanManage(courseId, Uid, Role)) return Forbid();

        var enrollment = await _db.Enrollments.FirstOrDefaultAsync(x => x.CourseId == courseId && x.StudentId == studentId);
        if (enrollment == null)
        {
            TempData["err"] = "That student is not enrolled in this course.";
            return RedirectToAction("Students", "Instructor", new { id = courseId });
        }

        _db.Enrollments.Remove(enrollment);
        await _db.SaveChangesAsync();

        TempData["ok"] = "Student removed from the course.";
        return RedirectToAction("Students", "Instructor", new { id = courseId });
    }
}

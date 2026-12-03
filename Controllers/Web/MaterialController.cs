using System.Security.Claims;
using EduVerse.Api.Data;
using EduVerse.Api.Models;
using EduVerse.Api.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.WebControllers;

/// <summary>
/// Opens a course material inside the browser and deletes one. Students and instructors share
/// the same view route; only the course owner (or Admin) can delete.
/// </summary>
[ApiExplorerSettings(IgnoreApi = true)]
[Route("Material")]
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme)]
public class MaterialController : Controller
{
    private readonly AppDbContext _db;
    private readonly CourseAccess _access;
    private readonly FileStorageService _storage;

    public MaterialController(AppDbContext db, CourseAccess access, FileStorageService storage)
    {
        _db = db;
        _access = access;
        _storage = storage;
    }

    private int Uid => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
    private string Role => User.FindFirstValue(ClaimTypes.Role) ?? "";

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Open(int id, bool download = false)
    {
        var material = await _db.Materials.FirstOrDefaultAsync(x => x.Id == id);
        if (material == null) return NotFound();
        if (!await _access.CanView(material.CourseId, Uid, Role)) return Forbid();

        if (!_storage.Exists(material.FilePath))
        {
            TempData["err"] = "The file is missing on the server.";
            return Redirect((Role == AppRoles.Student
                ? Url.Action("Materials", "Student", new { courseId = material.CourseId })
                : Url.Action("Materials", "Instructor", new { courseId = material.CourseId })) ?? "/");
        }

        var stream = new FileStream(_storage.FullPath(material.FilePath), FileMode.Open, FileAccess.Read, FileShare.Read);
        return download
            ? File(stream, material.ContentType, material.OriginalFileName)
            : File(stream, material.ContentType);
    }

    [HttpPost("{id:int}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var material = await _db.Materials.FirstOrDefaultAsync(x => x.Id == id);
        if (material == null) return NotFound();
        if (!await _access.CanManage(material.CourseId, Uid, Role)) return Forbid();

        if (await _db.Quizzes.AnyAsync(q => q.MaterialId == id))
        {
            TempData["err"] = "A quiz was generated from this material, so it cannot be deleted.";
            return RedirectToAction("Materials", "Instructor", new { courseId = material.CourseId });
        }

        _storage.Delete(material.FilePath);
        _db.Materials.Remove(material);
        await _db.SaveChangesAsync();

        TempData["ok"] = "Material deleted: " + material.Title + ".";
        return RedirectToAction("Materials", "Instructor", new { courseId = material.CourseId });
    }
}

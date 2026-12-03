using EduVerse.Api.Data;
using EduVerse.Api.DTOs;
using EduVerse.Api.Models;
using EduVerse.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.Controllers;

[Route("api")]
[Authorize]
public class MaterialsController : ApiControllerBase
{
    private readonly AppDbContext _db;
    private readonly CourseAccess _access;
    private readonly FileStorageService _storage;

    public MaterialsController(AppDbContext db, CourseAccess access, FileStorageService storage)
    {
        _db = db;
        _access = access;
        _storage = storage;
    }

    /// <summary>Upload a file (form-data: title + file). Only the instructor who owns the course.</summary>
    [HttpPost("courses/{courseId:int}/materials")]
    [Authorize(Roles = AppRoles.Instructor)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(60_000_000)]
    public async Task<IActionResult> Upload(int courseId, [FromForm] UploadMaterialRequest req)
    {
        if (!await _access.CanManage(courseId, CurrentUserId, CurrentRole)) return Fail(403, "You can only upload to your own courses.");

        var error = _storage.Validate(req.File);
        if (error != null) return Fail(400, error);

        var stored = await _storage.SaveAsync(req.File);
        var material = new Material
        {
            CourseId = courseId,
            Title = req.Title.Trim(),
            FilePath = stored,
            OriginalFileName = Path.GetFileName(req.File.FileName),
            ContentType = string.IsNullOrWhiteSpace(req.File.ContentType) ? "application/octet-stream" : req.File.ContentType,
            SizeBytes = req.File.Length,
            UploadedById = CurrentUserId
        };
        _db.Materials.Add(material);
        await _db.SaveChangesAsync();

        var uploader = await _db.Users.Where(u => u.Id == material.UploadedById).Select(u => u.FullName).FirstAsync();
        return Ok(new MaterialDto(material.Id, material.CourseId, material.Title, material.OriginalFileName, material.SizeBytes, material.UploadedAt, uploader));
    }

    /// <summary>List a course's materials (owner, Admin, or an enrolled student).</summary>
    [HttpGet("courses/{courseId:int}/materials")]
    public async Task<IActionResult> List(int courseId)
    {
        if (!await _access.CanView(courseId, CurrentUserId, CurrentRole)) return Fail(404, "Course not found.");
        var list = await _db.Materials.Where(m => m.CourseId == courseId)
            .OrderByDescending(m => m.UploadedAt)
            .Select(m => new MaterialDto(m.Id, m.CourseId, m.Title, m.OriginalFileName, m.SizeBytes, m.UploadedAt, m.UploadedBy!.FullName))
            .ToListAsync();
        return Ok(list);
    }

    [HttpGet("materials/{id:int}/download")]
    public async Task<IActionResult> Download(int id)
    {
        var m = await _db.Materials.FirstOrDefaultAsync(x => x.Id == id);
        if (m == null || !await _access.CanView(m.CourseId, CurrentUserId, CurrentRole)) return Fail(404, "Material not found.");
        if (!_storage.Exists(m.FilePath)) return Fail(404, "The file is missing on the server.");

        var stream = new FileStream(_storage.FullPath(m.FilePath), FileMode.Open, FileAccess.Read, FileShare.Read);
        return File(stream, m.ContentType, m.OriginalFileName);
    }

    [HttpDelete("materials/{id:int}")]
    [Authorize(Roles = AppRoles.Instructor)]
    public async Task<IActionResult> Delete(int id)
    {
        var m = await _db.Materials.FirstOrDefaultAsync(x => x.Id == id);
        if (m == null || !await _access.CanManage(m.CourseId, CurrentUserId, CurrentRole)) return Fail(404, "Material not found.");

        if (await _db.Quizzes.AnyAsync(q => q.MaterialId == id)) return Fail(409, "A quiz was generated from this material, so it cannot be deleted.");
        _storage.Delete(m.FilePath);
        _db.Materials.Remove(m);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}

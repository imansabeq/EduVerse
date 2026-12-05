using EduVerse.Api.Data;
using EduVerse.Api.DTOs;
using EduVerse.Api.Models;
using EduVerse.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.Controllers;

[Route("api/users")]
public class UsersController : ApiControllerBase
{
    private readonly AppDbContext _db;
    private readonly PasswordService _passwords;

    public UsersController(AppDbContext db, PasswordService passwords)
    {
        _db = db;
        _passwords = passwords;
    }

    /// <summary>List users. Admin sees everyone; an instructor may list students (to enroll them). Optional ?role=Student</summary>
    [HttpGet]
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Instructor)]
    public async Task<IActionResult> List([FromQuery] string? role)
    {
        var q = _db.Users.AsQueryable();
        if (!IsAdmin) q = q.Where(u => u.Role == AppRoles.Student);
        else if (!string.IsNullOrWhiteSpace(role)) q = q.Where(u => u.Role == role);

        var rows = await q.OrderBy(u => u.FullName)
            .Select(u => new { u.Id, u.FullName, u.Email, u.Role })
            .ToListAsync();
        var numbers = await UserNumbers.MapAsync(_db);
        var list = rows
            .Select(u => new UserDto(u.Id, u.FullName, u.Email, u.Role, numbers.TryGetValue(u.Id, out var n) ? n : 0))
            .ToList();
        return Ok(list);
    }

    /// <summary>Admin creates a user with any role.</summary>
    [HttpPost]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Create([FromBody] CreateUserRequest req)
    {
        if (!AppRoles.All.Contains(req.Role)) return Fail(400, "Role must be Admin, Instructor or Student.");
        var email = req.Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email == email)) return Fail(409, "That email is already registered.");

        var user = new User { FullName = req.FullName.Trim(), Email = email, PasswordHash = _passwords.Hash(req.Password), Role = req.Role };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        return Ok(new UserDto(user.Id, user.FullName, user.Email, user.Role, await UserNumbers.ForAsync(_db, user.Id)));
    }
}

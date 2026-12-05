using EduVerse.Api.Data;
using EduVerse.Api.DTOs;
using EduVerse.Api.Models;
using EduVerse.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.Controllers;

[Route("api/auth")]
public class AuthController : ApiControllerBase
{
    private readonly AppDbContext _db;
    private readonly PasswordService _passwords;
    private readonly TokenService _tokens;

    public AuthController(AppDbContext db, PasswordService passwords, TokenService tokens)
    {
        _db = db;
        _passwords = passwords;
        _tokens = tokens;
    }

    /// <summary>Public sign-up. Always creates a Student. Admins create instructors via POST /api/users.</summary>
    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register([FromBody] RegisterRequest req)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email == email)) return Fail(409, "That email is already registered.");

        var user = new User { FullName = req.FullName.Trim(), Email = email, PasswordHash = _passwords.Hash(req.Password), Role = AppRoles.Student };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        return Ok(await BuildAuth(user));
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginRequest req)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email);
        if (user == null || !_passwords.Verify(req.Password, user.PasswordHash))
        {
            return Fail(401, "Wrong email or password.");
        }
        return Ok(await BuildAuth(user));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me()
    {
        var user = await _db.Users.FindAsync(CurrentUserId);
        if (user == null) return Fail(401, "User no longer exists.");
        return Ok(new UserDto(user.Id, user.FullName, user.Email, user.Role, await UserNumbers.ForAsync(_db, user.Id)));
    }

    private async Task<AuthResponse> BuildAuth(User user)
    {
        var (token, expires) = _tokens.Create(user);
        return new AuthResponse(token, expires, new UserDto(user.Id, user.FullName, user.Email, user.Role, await UserNumbers.ForAsync(_db, user.Id)));
    }
}

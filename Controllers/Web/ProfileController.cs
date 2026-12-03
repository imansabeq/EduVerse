using System.Security.Claims;
using EduVerse.Api.Data;
using EduVerse.Api.Services;
using EduVerse.Api.ViewModels;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.WebControllers;

/// <summary>Any signed-in user: change their own name, email or password.</summary>
[ApiExplorerSettings(IgnoreApi = true)]
[Route("Profile")]
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme)]
public class ProfileController : Controller
{
    private readonly AppDbContext _db;
    private readonly PasswordService _passwords;

    public ProfileController(AppDbContext db, PasswordService passwords)
    {
        _db = db;
        _passwords = passwords;
    }

    private int Uid => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == Uid);
        if (user == null) return NotFound();

        return View("~/Views/Profile/Index.cshtml", new ProfileVm
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email,
            Role = user.Role
        });
    }

    [HttpPost("")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(ProfileVm vm)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == Uid);
        if (user == null) return NotFound();

        vm.Id = user.Id;
        vm.Role = user.Role;

        if (string.IsNullOrWhiteSpace(vm.FullName) || string.IsNullOrWhiteSpace(vm.Email))
        {
            TempData["err"] = "Name and email are required.";
            return View("~/Views/Profile/Index.cshtml", vm);
        }

        var email = vm.Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email == email && u.Id != user.Id))
        {
            TempData["err"] = "Another account already uses that email.";
            return View("~/Views/Profile/Index.cshtml", vm);
        }

        var changedPassword = false;
        if (!string.IsNullOrWhiteSpace(vm.NewPassword))
        {
            if (vm.NewPassword.Length < 6)
            {
                TempData["err"] = "The new password must be at least 6 characters.";
                return View("~/Views/Profile/Index.cshtml", vm);
            }
            if (string.IsNullOrWhiteSpace(vm.CurrentPassword) || !_passwords.Verify(vm.CurrentPassword, user.PasswordHash))
            {
                TempData["err"] = "Your current password is not correct.";
                return View("~/Views/Profile/Index.cshtml", vm);
            }
            user.PasswordHash = _passwords.Hash(vm.NewPassword);
            changedPassword = true;
        }

        user.FullName = vm.FullName.Trim();
        user.Email = email;
        await _db.SaveChangesAsync();

        TempData["ok"] = "Profile saved" + (changedPassword ? ". Your password was changed." : ".");
        return RedirectToAction("Index");
    }
}

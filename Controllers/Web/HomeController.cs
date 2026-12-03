using System.Security.Claims;
using EduVerse.Api.Models;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduVerse.Api.WebControllers;

/// <summary>The site root: sends each signed-in user to the dashboard of their role.</summary>
[ApiExplorerSettings(IgnoreApi = true)]
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme)]
public class HomeController : Controller
{
    [HttpGet("/")]
    public IActionResult Index()
    {
        var role = User.FindFirstValue(ClaimTypes.Role);
        return role switch
        {
            AppRoles.Admin => RedirectToAction("Dashboard", "Admin"),
            AppRoles.Instructor => RedirectToAction("Courses", "Instructor"),
            AppRoles.Student => RedirectToAction("MyCourses", "Student"),
            _ => RedirectToAction("Login", "Account")
        };
    }
}

using System.Security.Claims;
using EduVerse.Api.Models;
using Microsoft.AspNetCore.Mvc;

namespace EduVerse.Api.Controllers;

/// <summary>
/// Shared helpers. Every error in the API has the same JSON shape (RFC 7807 "problem details"):
/// { "status": 404, "title": "...", "detail": "..." }
/// so a Flutter or web client can handle all failures in one place.
/// </summary>
[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
    protected string CurrentRole => User.FindFirstValue(ClaimTypes.Role) ?? "";
    protected bool IsAdmin => CurrentRole == AppRoles.Admin;

    protected ObjectResult Fail(int status, string message)
    {
        return Problem(detail: message, statusCode: status, title: message);
    }
}

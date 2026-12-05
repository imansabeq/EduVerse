using EduVerse.Api.Data;
using EduVerse.Api.Models;
using EduVerse.Api.Services;
using EduVerse.Api.ViewModels;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.WebControllers;

/// <summary>Admin pages: dashboard numbers, users, courses. Uses the database and services directly.</summary>
[ApiExplorerSettings(IgnoreApi = true)]
[Route("Admin")]
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = AppRoles.Admin)]
public class AdminController : Controller
{
    private readonly AppDbContext _db;
    private readonly PasswordService _passwords;

    public AdminController(AppDbContext db, PasswordService passwords)
    {
        _db = db;
        _passwords = passwords;
    }

    private static double Pct(int part, int whole)
    {
        return whole == 0 ? 0 : Math.Round(100.0 * part / whole, 1);
    }

    [HttpGet("Dashboard")]
    public async Task<IActionResult> Dashboard()
    {
        var byRole = await _db.Users.GroupBy(u => u.Role).Select(g => new { Role = g.Key, Count = g.Count() }).ToListAsync();
        var sessions = await _db.AttendanceSessions.Select(s => new { s.Id, s.CourseId }).ToListAsync();
        var enrolled = await _db.Enrollments.GroupBy(e => e.CourseId)
            .Select(g => new { CourseId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CourseId, x => x.Count);

        var expected = sessions.Sum(s => enrolled.TryGetValue(s.CourseId, out var n) ? n : 0);
        var present = await _db.AttendanceRecords.CountAsync();

        var vm = new AdminDashboardVm
        {
            TotalUsers = await _db.Users.CountAsync(),
            Admins = byRole.Where(r => r.Role == AppRoles.Admin).Sum(r => r.Count),
            Instructors = byRole.Where(r => r.Role == AppRoles.Instructor).Sum(r => r.Count),
            Students = byRole.Where(r => r.Role == AppRoles.Student).Sum(r => r.Count),
            TotalCourses = await _db.Courses.CountAsync(),
            TotalEnrollments = await _db.Enrollments.CountAsync(),
            TotalMaterials = await _db.Materials.CountAsync(),
            TotalQuizzes = await _db.Quizzes.CountAsync(),
            AttendanceSessions = sessions.Count,
            CheckIns = present,
            AttendanceRatePercent = Pct(present, expected)
        };
        return View(vm);
    }

    [HttpGet("Users")]
    public async Task<IActionResult> Users(string? role, string? search)
    {
        var query = _db.Users.AsQueryable();
        if (!string.IsNullOrWhiteSpace(role)) query = query.Where(u => u.Role == role);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(u => u.FullName.ToLower().Contains(term) || u.Email.ToLower().Contains(term));
        }
        var users = await query.OrderBy(u => u.FullName)
            .Select(u => new UserRowVm { Id = u.Id, FullName = u.FullName, Email = u.Email, Role = u.Role })
            .ToListAsync();
        var numbers = await UserNumbers.MapAsync(_db);
        foreach (var u in users) u.Number = numbers.TryGetValue(u.Id, out var n) ? n : 0;
        users = users.OrderBy(u => u.Role).ThenBy(u => u.Number).ToList(); // sorted by No.
        ViewBag.Search = search;
        return View(new UsersPageVm { Users = users, RoleFilter = role });
    }

    [HttpGet("CreateUser")]
    public IActionResult CreateUser()
    {
        return View(new CreateUserVm());
    }

    [HttpPost("CreateUser")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateUser(CreateUserVm vm)
    {
        if (!AppRoles.All.Contains(vm.Role))
        {
            TempData["err"] = "Role must be Admin, Instructor or Student.";
            return View(vm);
        }
        if (string.IsNullOrWhiteSpace(vm.FullName) || string.IsNullOrWhiteSpace(vm.Email) || string.IsNullOrWhiteSpace(vm.Password) || vm.Password.Length < 6)
        {
            TempData["err"] = "Name and email are required, and the password must be at least 6 characters.";
            return View(vm);
        }

        var email = vm.Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email == email))
        {
            TempData["err"] = "That email is already registered.";
            return View(vm);
        }

        _db.Users.Add(new User { FullName = vm.FullName.Trim(), Email = email, PasswordHash = _passwords.Hash(vm.Password), Role = vm.Role });
        await _db.SaveChangesAsync();
        TempData["ok"] = "User created: " + email;
        return RedirectToAction("Users");
    }

    [HttpGet("Courses")]
    public async Task<IActionResult> Courses(string? search)
    {
        ViewBag.Search = search;
        var coursesQuery = _db.Courses.AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            coursesQuery = coursesQuery.Where(c => c.Title.ToLower().Contains(term) || c.Code.ToLower().Contains(term));
        }
        var courses = await coursesQuery.OrderBy(c => c.Title)
            .Select(c => new CourseRowVm
            {
                Id = c.Id,
                Title = c.Title,
                Code = c.Code,
                Description = c.Description,
                InstructorName = c.Instructor!.FullName,
                StudentCount = c.Enrollments.Count,
                MaterialCount = c.Materials.Count
            })
            .ToListAsync();
        return View(courses);
    }

    [HttpGet("CreateCourse")]
    public async Task<IActionResult> CreateCourse()
    {
        return View(new CreateCourseVm { Instructors = await InstructorOptions() });
    }

    [HttpPost("CreateCourse")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateCourse(CreateCourseVm vm)
    {
        if (string.IsNullOrWhiteSpace(vm.Title) || string.IsNullOrWhiteSpace(vm.Code))
        {
            TempData["err"] = "Title and code are required.";
            vm.Instructors = await InstructorOptions();
            return View(vm);
        }
        var instructorOk = await _db.Users.AnyAsync(u => u.Id == vm.InstructorId && u.Role == AppRoles.Instructor);
        if (!instructorOk)
        {
            TempData["err"] = "Please choose an instructor.";
            vm.Instructors = await InstructorOptions();
            return View(vm);
        }

        var code = vm.Code.Trim().ToUpperInvariant();
        if (await _db.Courses.AnyAsync(c => c.Code == code))
        {
            TempData["err"] = "A course with that code already exists.";
            vm.Instructors = await InstructorOptions();
            return View(vm);
        }

        _db.Courses.Add(new Course { Title = vm.Title.Trim(), Code = code, Description = vm.Description ?? "", InstructorId = vm.InstructorId });
        await _db.SaveChangesAsync();
        TempData["ok"] = "Course created: " + code;
        return RedirectToAction("Courses");
    }

    private async Task<List<SelectListItem>> InstructorOptions()
    {
        return await _db.Users.Where(u => u.Role == AppRoles.Instructor)
            .OrderBy(u => u.FullName)
            .Select(u => new SelectListItem { Value = u.Id.ToString(), Text = u.FullName + " (" + u.Email + ")" })
            .ToListAsync();
    }
}

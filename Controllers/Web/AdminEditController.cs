using System.Security.Claims;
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

/// <summary>Admin: edit or delete a course, and edit, re-role, re-password or delete a user.</summary>
[ApiExplorerSettings(IgnoreApi = true)]
[Route("AdminEdit")]
[Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme, Roles = AppRoles.Admin)]
public class AdminEditController : Controller
{
    private readonly AppDbContext _db;
    private readonly PasswordService _passwords;

    public AdminEditController(AppDbContext db, PasswordService passwords)
    {
        _db = db;
        _passwords = passwords;
    }

    private int Uid => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");

    // ---------- Courses ----------

    [HttpGet("Course/{id:int}")]
    public async Task<IActionResult> Course(int id)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == id);
        if (course == null) return NotFound();

        var vm = new AdminCourseEditVm
        {
            Id = course.Id,
            Title = course.Title,
            Code = course.Code,
            Description = course.Description,
            InstructorId = course.InstructorId,
            Enrolled = await _db.Enrollments.CountAsync(e => e.CourseId == id),
            Materials = await _db.Materials.CountAsync(m => m.CourseId == id),
            Instructors = await InstructorOptions()
        };
        return View("~/Views/AdminEdit/Course.cshtml", vm);
    }

    [HttpPost("Course/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Course(int id, AdminCourseEditVm vm)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == id);
        if (course == null) return NotFound();

        vm.Instructors = await InstructorOptions();
        vm.Enrolled = await _db.Enrollments.CountAsync(e => e.CourseId == id);
        vm.Materials = await _db.Materials.CountAsync(m => m.CourseId == id);

        if (string.IsNullOrWhiteSpace(vm.Title) || string.IsNullOrWhiteSpace(vm.Code))
        {
            TempData["err"] = "Title and code are required.";
            return View("~/Views/AdminEdit/Course.cshtml", vm);
        }

        var code = vm.Code.Trim().ToUpperInvariant();
        if (await _db.Courses.AnyAsync(c => c.Code == code && c.Id != id))
        {
            TempData["err"] = "Another course already uses that code.";
            return View("~/Views/AdminEdit/Course.cshtml", vm);
        }

        if (!await _db.Users.AnyAsync(u => u.Id == vm.InstructorId && u.Role == AppRoles.Instructor))
        {
            TempData["err"] = "Please choose an instructor.";
            return View("~/Views/AdminEdit/Course.cshtml", vm);
        }

        course.Title = vm.Title.Trim();
        course.Code = code;
        course.Description = vm.Description ?? "";
        course.InstructorId = vm.InstructorId;
        await _db.SaveChangesAsync();

        TempData["ok"] = "Course updated: " + course.Code;
        return RedirectToAction("Courses", "Admin");
    }

    [HttpPost("Course/{id:int}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCourse(int id)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == id);
        if (course == null) return NotFound();

        if (await _db.Enrollments.AnyAsync(e => e.CourseId == id)
            || await _db.Materials.AnyAsync(m => m.CourseId == id)
            || await _db.AttendanceSessions.AnyAsync(s => s.CourseId == id)
            || await _db.Quizzes.AnyAsync(q => q.CourseId == id))
        {
            TempData["err"] = "This course has students, materials, sessions or quizzes, so it cannot be deleted.";
            return RedirectToAction("Courses", "Admin");
        }

        _db.Courses.Remove(course);
        await _db.SaveChangesAsync();
        TempData["ok"] = "Course deleted: " + course.Code;
        return RedirectToAction("Courses", "Admin");
    }

    // ---------- Users ----------

    [HttpGet("User/{id:int}")]
    public async Task<IActionResult> EditUser(int id)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id);
        if (user == null) return NotFound();

        var vm = new AdminUserEditVm
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email,
            Role = user.Role,
            Roles = RoleOptions()
        };
        return View("~/Views/AdminEdit/User.cshtml", vm);
    }

    [HttpPost("User/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditUser(int id, AdminUserEditVm vm)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id);
        if (user == null) return NotFound();

        vm.Roles = RoleOptions();
        if (string.IsNullOrWhiteSpace(vm.FullName) || string.IsNullOrWhiteSpace(vm.Email))
        {
            TempData["err"] = "Name and email are required.";
            return View("~/Views/AdminEdit/User.cshtml", vm);
        }

        if (!AppRoles.All.Contains(vm.Role))
        {
            TempData["err"] = "Role must be Admin, Instructor or Student.";
            return View("~/Views/AdminEdit/User.cshtml", vm);
        }

        var email = vm.Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email == email && u.Id != id))
        {
            TempData["err"] = "Another user already has that email.";
            return View("~/Views/AdminEdit/User.cshtml", vm);
        }

        if (user.Role == AppRoles.Instructor && vm.Role != AppRoles.Instructor
            && await _db.Courses.AnyAsync(c => c.InstructorId == id))
        {
            TempData["err"] = "This instructor owns courses. Move those courses to another instructor first.";
            return View("~/Views/AdminEdit/User.cshtml", vm);
        }

        user.FullName = vm.FullName.Trim();
        user.Email = email;
        user.Role = vm.Role;

        var changedPassword = false;
        if (!string.IsNullOrWhiteSpace(vm.NewPassword))
        {
            if (vm.NewPassword.Length < 6)
            {
                TempData["err"] = "The new password must be at least 6 characters.";
                return View("~/Views/AdminEdit/User.cshtml", vm);
            }
            user.PasswordHash = _passwords.Hash(vm.NewPassword);
            changedPassword = true;
        }

        await _db.SaveChangesAsync();
        TempData["ok"] = "User updated: " + user.Email + (changedPassword ? " (password changed)" : "");
        return RedirectToAction("Users", "Admin");
    }

    [HttpPost("User/{id:int}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteUser(int id)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id);
        if (user == null) return NotFound();

        if (id == Uid)
        {
            TempData["err"] = "You cannot delete the account you are signed in with.";
            return RedirectToAction("Users", "Admin");
        }

        var hasData = await _db.Enrollments.AnyAsync(e => e.StudentId == id)
            || await _db.Materials.AnyAsync(m => m.UploadedById == id)
            || await _db.Courses.AnyAsync(c => c.InstructorId == id)
            || await _db.AttendanceRecords.AnyAsync(r => r.StudentId == id)
            || await _db.QuizAttempts.AnyAsync(a => a.StudentId == id);
        if (hasData)
        {
            TempData["err"] = "This user has courses, enrollments, attendance or quiz records, so they cannot be deleted.";
            return RedirectToAction("Users", "Admin");
        }

        _db.Users.Remove(user);
        await _db.SaveChangesAsync();
        TempData["ok"] = "User deleted: " + user.Email;
        return RedirectToAction("Users", "Admin");
    }

    // ---------- helpers ----------

    private async Task<List<SelectListItem>> InstructorOptions()
    {
        return await _db.Users.Where(u => u.Role == AppRoles.Instructor)
            .OrderBy(u => u.FullName)
            .Select(u => new SelectListItem { Value = u.Id.ToString(), Text = u.FullName + " (" + u.Email + ")" })
            .ToListAsync();
    }

    private static List<SelectListItem> RoleOptions()
    {
        return AppRoles.All.Select(r => new SelectListItem { Value = r, Text = r }).ToList();
    }
}

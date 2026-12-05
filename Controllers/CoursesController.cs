using EduVerse.Api.Data;
using EduVerse.Api.DTOs;
using EduVerse.Api.Models;
using EduVerse.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.Controllers;

[Route("api/courses")]
[Authorize]
public class CoursesController : ApiControllerBase
{
    private readonly AppDbContext _db;
    private readonly CourseAccess _access;

    public CoursesController(AppDbContext db, CourseAccess access)
    {
        _db = db;
        _access = access;
    }

    private IQueryable<CourseDto> Project(IQueryable<Course> q)
    {
        return q.OrderBy(c => c.Title).Select(c => new CourseDto(
            c.Id, c.Title, c.Code, c.Description, c.InstructorId, c.Instructor!.FullName, c.Enrollments.Count));
    }

    /// <summary>My courses: all for Admin, owned for Instructor, enrolled for Student.</summary>
    [HttpGet]
    public async Task<IActionResult> List()
    {
        var uid = CurrentUserId;
        var q = _db.Courses.AsQueryable();
        if (CurrentRole == AppRoles.Instructor) q = q.Where(c => c.InstructorId == uid);
        else if (CurrentRole == AppRoles.Student) q = q.Where(c => c.Enrollments.Any(e => e.StudentId == uid));
        return Ok(await Project(q).ToListAsync());
    }

    /// <summary>Every course, so a student can pick one to join.</summary>
    [HttpGet("catalog")]
    [Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> Catalog()
    {
        return Ok(await Project(_db.Courses).ToListAsync());
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id)
    {
        if (!await _access.CanView(id, CurrentUserId, CurrentRole)) return Fail(404, "Course not found.");
        var dto = await Project(_db.Courses.Where(c => c.Id == id)).FirstOrDefaultAsync();
        if (dto == null) return Fail(404, "Course not found.");
        return Ok(dto);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Instructor)]
    public async Task<IActionResult> Create([FromBody] CreateCourseRequest req)
    {
        int instructorId;
        if (CurrentRole == AppRoles.Instructor)
        {
            instructorId = CurrentUserId;
        }
        else
        {
            if (req.InstructorId == null) return Fail(400, "Admin must provide instructorId.");
            instructorId = req.InstructorId.Value;
            var ok = await _db.Users.AnyAsync(u => u.Id == instructorId && u.Role == AppRoles.Instructor);
            if (!ok) return Fail(400, "instructorId must belong to an Instructor.");
        }

        var code = req.Code.Trim().ToUpperInvariant();
        if (await _db.Courses.AnyAsync(c => c.Code == code)) return Fail(409, "A course with that code already exists.");

        var course = new Course { Title = req.Title.Trim(), Code = code, Description = req.Description ?? "", InstructorId = instructorId };
        _db.Courses.Add(course);
        await _db.SaveChangesAsync();
        var dto = await Project(_db.Courses.Where(c => c.Id == course.Id)).FirstAsync();
        return Ok(dto);
    }

    /// <summary>A student joins a course themselves.</summary>
    [HttpPost("{id:int}/enroll")]
    [Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> EnrollSelf(int id)
    {
        if (!await _db.Courses.AnyAsync(c => c.Id == id)) return Fail(404, "Course not found.");
        var uid = CurrentUserId;
        if (await _db.Enrollments.AnyAsync(e => e.CourseId == id && e.StudentId == uid)) return Fail(409, "Already enrolled.");
        _db.Enrollments.Add(new Enrollment { CourseId = id, StudentId = uid });
        await _db.SaveChangesAsync();
        return Ok(new { message = "Enrolled." });
    }

    /// <summary>Course owner (or Admin) enrolls a student.</summary>
    [HttpPost("{id:int}/students")]
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Instructor)]
    public async Task<IActionResult> EnrollStudent(int id, [FromBody] EnrollRequest req)
    {
        if (!await _access.CanManage(id, CurrentUserId, CurrentRole)) return Fail(403, "You can only manage your own courses.");
        if (!await _db.Users.AnyAsync(u => u.Id == req.StudentId && u.Role == AppRoles.Student)) return Fail(400, "studentId must belong to a Student.");
        if (await _db.Enrollments.AnyAsync(e => e.CourseId == id && e.StudentId == req.StudentId)) return Fail(409, "Already enrolled.");
        _db.Enrollments.Add(new Enrollment { CourseId = id, StudentId = req.StudentId });
        await _db.SaveChangesAsync();
        return Ok(new { message = "Student enrolled." });
    }

    [HttpDelete("{id:int}/students/{studentId:int}")]
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Instructor)]
    public async Task<IActionResult> RemoveStudent(int id, int studentId)
    {
        if (!await _access.CanManage(id, CurrentUserId, CurrentRole)) return Fail(403, "You can only manage your own courses.");
        var e = await _db.Enrollments.FirstOrDefaultAsync(x => x.CourseId == id && x.StudentId == studentId);
        if (e == null) return Fail(404, "Enrollment not found.");
        _db.Enrollments.Remove(e);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpGet("{id:int}/students")]
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Instructor)]
    public async Task<IActionResult> Students(int id)
    {
        if (!await _access.CanManage(id, CurrentUserId, CurrentRole)) return Fail(403, "You can only manage your own courses.");
        var rows = await _db.Enrollments.Where(e => e.CourseId == id)
            .OrderBy(e => e.Student!.FullName)
            .Select(e => new { e.Student!.Id, e.Student.FullName, e.Student.Email, e.Student.Role })
            .ToListAsync();
        var numbers = await UserNumbers.MapAsync(_db);
        var list = rows
            .Select(e => new UserDto(e.Id, e.FullName, e.Email, e.Role, numbers.TryGetValue(e.Id, out var n) ? n : 0))
            .ToList();
        return Ok(list);
    }
}

using EduVerse.Api.Data;
using EduVerse.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.Services;

/// <summary>Ownership rules in one place: who may manage or view a course.</summary>
public class CourseAccess
{
    private readonly AppDbContext _db;

    public CourseAccess(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>Admin, or the instructor who owns the course.</summary>
    public async Task<bool> CanManage(int courseId, int userId, string role)
    {
        if (role == AppRoles.Admin) return await _db.Courses.AnyAsync(c => c.Id == courseId);
        if (role == AppRoles.Instructor) return await _db.Courses.AnyAsync(c => c.Id == courseId && c.InstructorId == userId);
        return false;
    }

    /// <summary>Anyone who may manage it, plus students enrolled in it.</summary>
    public async Task<bool> CanView(int courseId, int userId, string role)
    {
        if (await CanManage(courseId, userId, role)) return true;
        if (role == AppRoles.Student) return await _db.Enrollments.AnyAsync(e => e.CourseId == courseId && e.StudentId == userId);
        return false;
    }
}

using System.Security.Cryptography;
using EduVerse.Api.Models;
using EduVerse.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace EduVerse.Api.Data;

/// <summary>Fills an empty database with demo users, courses, a live attendance session and sample materials.</summary>
public static class DbSeeder
{
    public const string AdminPassword = "Admin@123";
    public const string InstructorPassword = "Instructor@123";
    public const string StudentPassword = "Student@123";

    public static async Task SeedAsync(AppDbContext db, PasswordService hasher, FileStorageService storage)
    {
        if (await db.Users.AnyAsync()) return;

        var admin = new User { FullName = "EduVerse Admin", Email = "admin@eduverse.local", PasswordHash = hasher.Hash(AdminPassword), Role = AppRoles.Admin };
        var sara = new User { FullName = "Dr. Sara Hassan", Email = "sara@eduverse.local", PasswordHash = hasher.Hash(InstructorPassword), Role = AppRoles.Instructor };
        var omar = new User { FullName = "Dr. Omar Khalil", Email = "omar@eduverse.local", PasswordHash = hasher.Hash(InstructorPassword), Role = AppRoles.Instructor };
        var students = new List<User>
        {
            new User { FullName = "Mona Ahmed", Email = "mona@eduverse.local", PasswordHash = hasher.Hash(StudentPassword), Role = AppRoles.Student },
            new User { FullName = "Youssef Ali", Email = "youssef@eduverse.local", PasswordHash = hasher.Hash(StudentPassword), Role = AppRoles.Student },
            new User { FullName = "Nour Ibrahim", Email = "nour@eduverse.local", PasswordHash = hasher.Hash(StudentPassword), Role = AppRoles.Student },
            new User { FullName = "Karim Mostafa", Email = "karim@eduverse.local", PasswordHash = hasher.Hash(StudentPassword), Role = AppRoles.Student }
        };
        db.Users.Add(admin);
        db.Users.Add(sara);
        db.Users.Add(omar);
        db.Users.AddRange(students);
        await db.SaveChangesAsync();

        var prog = new Course { Title = "Introduction to Programming", Code = "CS101", Description = "Variables, loops, functions and basic problem solving.", InstructorId = sara.Id };
        var db1 = new Course { Title = "Database Systems", Code = "CS230", Description = "Relational model, SQL and normalization.", InstructorId = sara.Id };
        var net = new Course { Title = "Computer Networks", Code = "CS310", Description = "Layers, TCP/IP, routing and HTTP.", InstructorId = omar.Id };
        db.Courses.AddRange(prog, db1, net);
        await db.SaveChangesAsync();

        // Mona, Youssef, Nour in CS101; Mona, Karim in CS230; Youssef, Nour, Karim in CS310
        void Enroll(Course c, params User[] us)
        {
            foreach (var u in us) db.Enrollments.Add(new Enrollment { CourseId = c.Id, StudentId = u.Id });
        }
        Enroll(prog, students[0], students[1], students[2]);
        Enroll(db1, students[0], students[3]);
        Enroll(net, students[1], students[2], students[3]);
        await db.SaveChangesAsync();

        // A finished session from yesterday with some check-ins, so dashboards have numbers.
        var past = new AttendanceSession
        {
            CourseId = prog.Id, InstructorId = sara.Id,
            StartsAt = DateTime.UtcNow.AddDays(-1), ExpiresAt = DateTime.UtcNow.AddDays(-1).AddMinutes(90),
            Secret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
        };
        // A session that stays open for 7 days so you can demo check-in right away.
        var live = new AttendanceSession
        {
            CourseId = prog.Id, InstructorId = sara.Id,
            StartsAt = DateTime.UtcNow, ExpiresAt = DateTime.UtcNow.AddDays(7),
            Secret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
        };
        db.AttendanceSessions.AddRange(past, live);
        await db.SaveChangesAsync();

        db.AttendanceRecords.Add(new AttendanceRecord { SessionId = past.Id, StudentId = students[0].Id, MarkedAt = past.StartsAt.AddMinutes(3) });
        db.AttendanceRecords.Add(new AttendanceRecord { SessionId = past.Id, StudentId = students[1].Id, MarkedAt = past.StartsAt.AddMinutes(5) });
        await db.SaveChangesAsync();

        // Sample text materials so the AI features have something to read.
        await AddMaterial(db, storage, prog, sara, "Programming basics (notes)", "programming-basics.txt",
            "Programming basics\n\nA variable stores a value, for example age = 20. A loop repeats work: a for loop runs a fixed number of times, " +
            "a while loop runs until a condition becomes false. A function groups steps under a name so they can be reused; it can take parameters and return a result. " +
            "An array (or list) stores many values in order, and each item is reached by its index starting at 0. " +
            "Debugging means finding and fixing mistakes: read the error message, reproduce the problem, and test one change at a time.\n");
        await AddMaterial(db, storage, net, omar, "Networking layers (notes)", "networking-layers.txt",
            "Networking layers\n\nThe TCP/IP model has four layers: link, internet, transport and application. " +
            "IP addresses identify machines and routers forward packets between networks. TCP gives reliable, ordered delivery using acknowledgements and retransmission; " +
            "UDP is faster but does not guarantee delivery. HTTP is an application-layer protocol used by web browsers; DNS translates names such as example.com into IP addresses.\n");
    }

    private static async Task AddMaterial(AppDbContext db, FileStorageService storage, Course course, User uploader, string title, string fileName, string content)
    {
        var stored = Guid.NewGuid().ToString("N") + ".txt";
        await File.WriteAllTextAsync(Path.Combine(storage.Root, stored), content);
        db.Materials.Add(new Material
        {
            CourseId = course.Id, Title = title, FilePath = stored, OriginalFileName = fileName,
            ContentType = "text/plain", SizeBytes = content.Length, UploadedById = uploader.Id
        });
        await db.SaveChangesAsync();
    }
}

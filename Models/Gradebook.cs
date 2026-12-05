namespace EduVerse.Api.Models;

/// <summary>One graded piece of a course, for example "Midterm" out of 30.</summary>
public class GradeItem
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    public string Title { get; set; } = "";
    public double MaxScore { get; set; } = 100;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>A student's score on one grade item. A missing row means "not graded yet".</summary>
public class GradeEntry
{
    public int Id { get; set; }
    public int GradeItemId { get; set; }
    public GradeItem? GradeItem { get; set; }
    public int StudentId { get; set; }
    public User? Student { get; set; }
    public double Score { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

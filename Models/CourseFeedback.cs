namespace EduVerse.Api.Models;

/// <summary>Old star + comment feedback. Kept only so an existing database and earlier build still fit; no longer shown.</summary>
public class CourseFeedback
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    public int StudentId { get; set; }
    public User? Student { get; set; }
    public int Rating { get; set; }
    public string Comment { get; set; } = "";
    public bool Anonymous { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// One student's survey for one course: yes/no checkboxes only, no free text. Answers is one character per
/// question in the fixed order of FeedbackSetup.Questions ("1" = yes, "0" = no). One per student per course.
/// </summary>
public class CourseSurvey
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public int StudentId { get; set; }
    public string Answers { get; set; } = "";
    /// <summary>When true the instructor sees "Anonymous" instead of the student's name.</summary>
    public bool Anonymous { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

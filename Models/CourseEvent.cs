namespace EduVerse.Api.Models;

/// <summary>The three kinds of entry a course calendar holds.</summary>
public static class CourseEventTypes
{
    public const string Lecture = "lecture";
    public const string Exam = "exam";
    public const string Deadline = "deadline";
    public static readonly string[] All = { Lecture, Exam, Deadline };
}

/// <summary>One entry in a course calendar: a lecture, an exam or a deadline.</summary>
public class CourseEvent
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    public string Title { get; set; } = "";
    /// <summary>lecture, exam or deadline (see CourseEventTypes).</summary>
    public string Type { get; set; } = CourseEventTypes.Lecture;
    /// <summary>Stored in UTC; shown in the browser's local time.</summary>
    public DateTime StartsAt { get; set; }
    /// <summary>For a deadline this equals StartsAt.</summary>
    public DateTime EndsAt { get; set; }
    public string Location { get; set; } = "";
    public string Notes { get; set; } = "";
    public int CreatedById { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

namespace EduVerse.Api.ViewModels;

public class CalendarEventVm
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public string CourseTitle { get; set; } = "";
    public string CourseCode { get; set; } = "";
    public string Title { get; set; } = "";
    public string Type { get; set; } = "lecture";
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public string Location { get; set; } = "";
    public string Notes { get; set; } = "";
    public bool CanManage { get; set; }
    public bool IsPast => StartsAt < DateTime.UtcNow;
    public string TypeLabel => Type == "exam" ? "Exam" : Type == "deadline" ? "Deadline" : "Lecture";
}

public class CalendarCourseVm
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Code { get; set; } = "";
}

public class CalendarPageVm
{
    public string Heading { get; set; } = "Calendar";
    public string Subtitle { get; set; } = "";
    public string Role { get; set; } = "";
    public bool CanManage { get; set; }
    public int? CourseId { get; set; }
    /// <summary>Empty means every kind of entry.</summary>
    public string Type { get; set; } = "";
    public List<CalendarEventVm> Events { get; set; } = new();
    public List<CalendarCourseVm> Courses { get; set; } = new();
    public List<CalendarEventVm> Upcoming => Events.Where(e => !e.IsPast).OrderBy(e => e.StartsAt).ToList();
    public List<CalendarEventVm> Past => Events.Where(e => e.IsPast).OrderByDescending(e => e.StartsAt).ToList();
    public int LectureCount => Events.Count(e => e.Type == "lecture" && !e.IsPast);
    public int ExamCount => Events.Count(e => e.Type == "exam" && !e.IsPast);
    public int DeadlineCount => Events.Count(e => e.Type == "deadline" && !e.IsPast);
}

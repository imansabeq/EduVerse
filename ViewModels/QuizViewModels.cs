namespace EduVerse.Api.ViewModels;

// ---------- Quizzes (shared by instructor and student pages) ----------
public class QuizListRowVm
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public int QuestionCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public int? Score { get; set; }
    public int? Total { get; set; }
}

public class QuizIndexVm
{
    public int CourseId { get; set; }
    public string CourseTitle { get; set; } = "";
    public string BackUrl { get; set; } = "/";
    public List<QuizListRowVm> Quizzes { get; set; } = new();
}

public class QuizOptionVm
{
    public int Id { get; set; }
    public string Text { get; set; } = "";
    public bool IsCorrect { get; set; }
}

public class QuizQuestionVm
{
    public int Id { get; set; }
    public string Text { get; set; } = "";
    public List<QuizOptionVm> Options { get; set; } = new();
}

public class QuizOpenVm
{
    public int QuizId { get; set; }
    public int CourseId { get; set; }
    public string CourseTitle { get; set; } = "";
    public string Title { get; set; } = "";
    public bool IsInstructorView { get; set; }
    public bool AlreadyAttempted { get; set; }
    public int Score { get; set; }
    public int Total { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public List<QuizQuestionVm> Questions { get; set; } = new();
}

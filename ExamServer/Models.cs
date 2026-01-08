namespace ExamServer;

public record User(string Username, string Password, string FullName, string Role); // student|teacher|admin

public class Exam
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public int DurationSeconds { get; set; }

    public bool IsOpen { get; set; } = false;          // ✅ giáo viên mở/đóng
    public DateTime? OpenedAtUtc { get; set; } = null; // optional
    public List<Question> Questions { get; set; } = new();
}

public class Question
{
    public string Id { get; set; } = "";
    public string Content { get; set; } = "";
    public List<Option> Options { get; set; } = new();
    public int CorrectIndex { get; set; } // server chấm
}

public class Option
{
    public string Text { get; set; } = "";
}

public record Attempt(
    string Username,
    string ExamId,
    DateTime StartedAtUtc,
    DateTime SubmittedAtUtc,
    int Score,
    int Total
);

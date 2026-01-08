namespace ExamClient;

public class ExamListItem
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public int DurationSeconds { get; set; }
    public bool IsOpen
    {
        get; set;
    }
    }

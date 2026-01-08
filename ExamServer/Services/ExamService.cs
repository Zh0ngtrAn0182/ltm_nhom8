using System.Text.Json;
using ExamServer.Stores;

namespace ExamServer.Services;

public class ExamService
{
    private readonly ExamStore _examStore;
    private readonly AttemptStore _attemptStore;

    public ExamService(ExamStore examStore, AttemptStore attemptStore)
    {
        _examStore = examStore;
        _attemptStore = attemptStore;
    }

    // =========================
    // LẤY DANH SÁCH ĐỀ
    // =========================
    public List<object> GetExamList()
    {
        return _examStore.GetAll()
            .Select(e => new
            {
                e.Id,
                e.Title,
                e.DurationSeconds
            })
            .Cast<object>()
            .ToList();
    }

    // =========================
    // LẤY ĐỀ CHO CLIENT
    // (KHÔNG GỬI CorrectIndex)
    // =========================
    public object? GetExamForClient(string examId)
    {
        var exam = _examStore.LoadById(examId);
        if (exam == null) return null;

        return new
        {
            exam.Id,
            exam.Title,
            exam.DurationSeconds,
            Questions = exam.Questions.Select(q => new
            {
                q.Id,
                q.Content,
                Options = q.Options.Select(o => o.Text).ToList()
            }).ToList()
        };
    }

    // =========================
    // CHẤM BÀI + LƯU KẾT QUẢ
    // answersJson: { "Q1": 0, "Q2": 2 }
    // =========================
    public (int Score, int Total) Submit(
        string username,
        string examId,
        DateTime startedUtc,
        string answersJson
    )
    {
        var exam = _examStore.LoadById(examId);
        if (exam == null)
            throw new Exception("Không tìm thấy đề");

        var answers = JsonSerializer.Deserialize<Dictionary<string, int>>(answersJson)
                      ?? new Dictionary<string, int>();

        int score = 0;
        int total = exam.Questions.Count;

        foreach (var q in exam.Questions)
        {
            if (!answers.TryGetValue(q.Id, out int chosen)) continue;
            if (chosen < 0 || chosen >= q.Options.Count) continue;

            if (chosen == q.CorrectIndex)
                score++;
        }

        var now = DateTime.UtcNow;

        _attemptStore.Append(new Attempt(
            username,
            examId,
            startedUtc,
            now,
            score,
            total
        ));

        return (score, total);
    }
}

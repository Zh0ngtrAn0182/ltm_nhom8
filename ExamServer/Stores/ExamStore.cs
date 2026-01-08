using System.Text.Json;
using ExamServer;

namespace ExamServer.Stores;

public class ExamStore
{
    private readonly string _examDir;

    private static readonly JsonSerializerOptions Opt = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public ExamStore(string dataDir)
    {
        _examDir = Path.Combine(dataDir, "Exams");
        Directory.CreateDirectory(_examDir);
    }

    public List<Exam> GetAll()
    {
        Directory.CreateDirectory(_examDir);
        var list = new List<Exam>();

        foreach (var file in Directory.GetFiles(_examDir, "*.json"))
        {
            try
            {
                var json = File.ReadAllText(file);
                var exam = JsonSerializer.Deserialize<Exam>(json, Opt);
                if (exam != null) list.Add(exam);
            }
            catch { }
        }

        return list.OrderBy(e => e.Id).ToList();
    }

    public Exam? LoadById(string examId)
    {
        var path = Path.Combine(_examDir, $"{examId}.json");
        if (!File.Exists(path)) return null;

        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<Exam>(json, Opt);
    }

    public void Save(Exam exam)
    {
        Directory.CreateDirectory(_examDir);
        var path = Path.Combine(_examDir, $"{exam.Id}.json");
        var json = JsonSerializer.Serialize(exam, Opt);
        File.WriteAllText(path, json);
    }

    public string NextExamId()
    {
        var all = GetAll();
        int max = 1000;

        foreach (var e in all)
        {
            if (e.Id.StartsWith("E") && int.TryParse(e.Id.Substring(1), out var n))
                max = Math.Max(max, n);
        }

        return "E" + (max + 1);
    }
}

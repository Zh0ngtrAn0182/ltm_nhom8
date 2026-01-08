using System.Text.Json;
using ExamServer;

namespace ExamServer.Stores;

public class AttemptStore
{
    private readonly string _path;
    private static readonly object _lock = new();

    private static readonly JsonSerializerOptions Opt = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    public AttemptStore(string dataDir)
    {
        Directory.CreateDirectory(dataDir);
        _path = Path.Combine(dataDir, "attempts.jsonl");
        if (!File.Exists(_path)) File.WriteAllText(_path, "");
    }

    public void Append(Attempt a)
    {
        var line = JsonSerializer.Serialize(a, Opt) + Environment.NewLine;
        lock (_lock)
        {
            File.AppendAllText(_path, line);
        }
    }

    public List<Attempt> LoadAll()
    {
        if (!File.Exists(_path)) return new();
        var lines = File.ReadAllLines(_path);

        var list = new List<Attempt>();
        foreach (var ln in lines)
        {
            if (string.IsNullOrWhiteSpace(ln)) continue;
            try
            {
                var a = JsonSerializer.Deserialize<Attempt>(ln, Opt);
                if (a != null) list.Add(a);
            }
            catch { }
        }
        return list;
    }

    public IEnumerable<Attempt> ByUser(string username)
        => LoadAll().Where(x => x.Username == username)
                    .OrderByDescending(x => x.SubmittedAtUtc);
}

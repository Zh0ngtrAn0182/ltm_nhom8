using System.Text.Json;
using ExamServer;

namespace ExamServer.Stores;

public class UserStore
{
    private readonly string _path;

    private static readonly JsonSerializerOptions Opt = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public List<User> Users { get; private set; } = new();

    public UserStore(string dataDir)
    {
        Directory.CreateDirectory(dataDir);
        _path = Path.Combine(dataDir, "users.json");

        if (!File.Exists(_path))
        {
            Users = new()
            {
                new User("admin","admin","Quản trị","admin"),
                new User("teacher","123","Giáo viên","teacher"),
                new User("hs01","123","Học sinh 01","student"),
            };
            Save();
        }
        else Load();
    }

    public void Load()
    {
        var json = File.ReadAllText(_path);
        Users = JsonSerializer.Deserialize<List<User>>(json, Opt) ?? new();
    }

    public void Save()
    {
        var json = JsonSerializer.Serialize(Users, Opt);
        File.WriteAllText(_path, json);
    }

    public User? Auth(string username, string password)
    {
        return Users.FirstOrDefault(x => x.Username == username && x.Password == password);
    }
}

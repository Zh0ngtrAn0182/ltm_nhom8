using ExamServer.Stores;

namespace ExamServer.Services;

public class AuthService
{
    private readonly UserStore _userStore;

    public AuthService(UserStore userStore)
    {
        _userStore = userStore;
    }

    public User? Login(string username, string password)
    {
        return _userStore.Auth(username, password);
    }

    public void RequireRole(User user, params string[] roles)
    {
        if (!roles.Contains(user.Role))
            throw new Exception("Forbidden");
    }
}

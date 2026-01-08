namespace ExamServer;

public static class TokenUtil
{
    public static string NewToken()
    {
        return Guid.NewGuid().ToString("N");
    }
}

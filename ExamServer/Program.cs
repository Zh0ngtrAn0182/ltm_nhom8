using ExamServer.Services;
using ExamServer.Stores;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace ExamServer;

class Program
{
    static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "Data");

    static UserStore userStore = new(DataDir);
    static ExamStore examStore = new(DataDir);
    static AttemptStore attemptStore = new(DataDir);

    // token -> username
    static readonly Dictionary<string, string> sessions = new();
    static readonly object sessLock = new();

    // username -> stream (để chat/sys msg)
    static readonly Dictionary<string, NetworkStream> online = new();
    static readonly object onlineLock = new();

    // key = $"{username}:{examId}" -> StartedAt (VN time, Unspecified)
    static readonly Dictionary<string, DateTime> examStart = new();
    static readonly object startLock = new();

    // key = $"{username}:{examId}" -> answers gần nhất
    static readonly ConcurrentDictionary<string, Dictionary<string, int>> progressAnswers = new();

    // key = $"{username}:{examId}" -> attempt đã lưu (chống lưu 2 lần)
    static readonly ConcurrentDictionary<string, Attempt> submitted = new();

    // key = $"{username}:{examId}" -> timer auto-submit (server)
    static readonly ConcurrentDictionary<string, CancellationTokenSource> examTimers = new();

    // ================= LOG =================
    static readonly object logLock = new();
    static readonly string LogFile = Path.Combine(DataDir, "server.log");

    static void Log(string msg)
    {
        var line = $"[{NowVn():yyyy-MM-dd HH:mm:ss}] {msg}";
        lock (logLock)
        {
            Console.WriteLine(line);
            Directory.CreateDirectory(DataDir);
            File.AppendAllText(LogFile, line + Environment.NewLine, Encoding.UTF8);
        }
    }

    static async Task Main()
    {
        Console.WriteLine("ExamServer starting...");
        var listener = new TcpListener(IPAddress.Any, 9009);
        listener.Start();
        Console.WriteLine("Listening on port 9009");
        Console.WriteLine("DataDir = " + DataDir);

        Log("SERVER START");

        while (true)
        {
            var client = await listener.AcceptTcpClientAsync();
            _ = Task.Run(() => HandleClient(client));
        }
    }

    static string? GetUserByToken(string token)
    {
        lock (sessLock) return sessions.TryGetValue(token, out var u) ? u : null;
    }

    static void RequireAuth(string? username)
    {
        if (string.IsNullOrWhiteSpace(username)) throw new Exception("Not authenticated");
    }

    static User RequireRole(string username, params string[] roles)
    {
        var u = userStore.Users.First(x => x.Username == username);
        if (!roles.Contains(u.Role)) throw new Exception("Forbidden");
        return u;
    }

    static async Task BroadcastAsync(object packet)
    {
        List<NetworkStream> targets;
        lock (onlineLock) targets = online.Values.ToList();

        foreach (var s in targets)
        {
            try { await NetProtocol.SendAsync(s, packet); }
            catch { }
        }
    }

    static Dictionary<string, int> ParseAnswersObject(JsonElement answersEl)
    {
        var dict = new Dictionary<string, int>();
        if (answersEl.ValueKind != JsonValueKind.Object) return dict;

        foreach (var prop in answersEl.EnumerateObject())
        {
            if (prop.Value.ValueKind == JsonValueKind.Number && prop.Value.TryGetInt32(out var v))
                dict[prop.Name] = v;
        }
        return dict;
    }

    // ✅ giờ VN, nhưng Kind=Unspecified để JSON không thêm 'Z'
    static DateTime NowVn() => DateTime.SpecifyKind(DateTime.UtcNow.AddHours(7), DateTimeKind.Unspecified);

    static DateTime GetStartedVN(string key)
    {
        lock (startLock) return examStart.TryGetValue(key, out var s) ? s : NowVn();
    }

    static void CleanupExamState(string key)
    {
        lock (startLock) examStart.Remove(key);
        progressAnswers.TryRemove(key, out _);

        if (examTimers.TryRemove(key, out var cts))
        {
            try { cts.Cancel(); } catch { }
        }
    }

    static Attempt GradeAttempt(string username, string examId, Dictionary<string, int> answers, DateTime started, DateTime now)
    {
        var exam = examStore.LoadById(examId);
        if (exam == null) return new Attempt(username, examId, started, now, 0, 0);

        int score = 0;
        int total = exam.Questions.Count;

        foreach (var q in exam.Questions)
        {
            if (!answers.TryGetValue(q.Id, out int chosen)) continue;
            if (chosen == q.CorrectIndex) score++;
        }

        return new Attempt(username, examId, started, now, score, total);
    }

    static async Task AutoSubmitIfNeeded(string username, string examId)
    {
        var key = $"{username}:{examId}";
        if (submitted.ContainsKey(key)) return;

        var exam = examStore.LoadById(examId);
        if (exam == null) return;

        var started = GetStartedVN(key);
        var now = NowVn();

        progressAnswers.TryGetValue(key, out var saved);
        saved ??= new Dictionary<string, int>();

        var attempt = GradeAttempt(username, examId, saved, started, now);

        if (submitted.TryAdd(key, attempt))
        {
            attemptStore.Append(attempt);
            Log($"AUTO_SUBMIT user={username} exam={examId} score={attempt.Score}/{attempt.Total}");
        }

        CleanupExamState(key);

        NetworkStream? s = null;
        lock (onlineLock) online.TryGetValue(username, out s);

        if (s != null)
        {
            var elapsed = (now - started).TotalSeconds;
            bool inTime = elapsed <= exam.DurationSeconds + 2;

            try
            {
                await NetProtocol.SendAsync(s, new
                {
                    Type = "SUBMIT_RES",
                    Payload = new { Score = attempt.Score, Total = attempt.Total, InTime = inTime, Auto = true }
                });
            }
            catch { }
        }
    }

    static async Task HandleClient(TcpClient client)
    {
        string? currentUser = null;
        string? currentToken = null;

        try
        {
            using (client)
            using (var stream = client.GetStream())
            {
                while (true)
                {
                    var p = await NetProtocol.ReceiveAsync(stream);
                    if (p == null) break;

                    switch (p.Type)
                    {
                        case "AUTH":
                            {
                                var user = p.Payload.GetProperty("User").GetString() ?? "";
                                var pass = p.Payload.GetProperty("Pass").GetString() ?? "";
                                var found = userStore.Auth(user, pass);

                                if (found == null)
                                {
                                    Log($"LOGIN_FAIL user={user}");
                                    await NetProtocol.SendAsync(stream, new
                                    {
                                        Type = "AUTH_RES",
                                        Payload = new { Ok = false, Msg = "Sai tài khoản/mật khẩu" }
                                    });
                                    break;
                                }

                                var token = TokenUtil.NewToken();
                                lock (sessLock) sessions[token] = found.Username;

                                currentUser = found.Username;
                                currentToken = token;

                                lock (onlineLock) online[currentUser] = stream;

                                Log($"LOGIN_OK user={currentUser} role={found.Role}");

                                await NetProtocol.SendAsync(stream, new
                                {
                                    Type = "AUTH_RES",
                                    Payload = new { Ok = true, Token = token, Username = found.Username, FullName = found.FullName, Role = found.Role }
                                });

                                break;
                            }

                        case "GET_EXAMS":
                            {
                                var token = p.Payload.GetProperty("Token").GetString() ?? "";
                                var u = GetUserByToken(token);
                                RequireAuth(u);

                                var userObj = userStore.Users.First(x => x.Username == u);
                                bool isTeacher = userObj.Role == "teacher" || userObj.Role == "admin";

                                var exams = examStore.GetAll();
                                if (!isTeacher) exams = exams.Where(e => e.IsOpen).ToList();

                                var list = exams.Select(e => new { e.Id, e.Title, e.DurationSeconds, e.IsOpen }).ToList();

                                await NetProtocol.SendAsync(stream, new { Type = "GET_EXAMS_RES", Payload = new { Exams = list } });
                                break;
                            }

                        case "TEACHER_IMPORT_TXT":
                            {
                                var token = p.Payload.GetProperty("Token").GetString() ?? "";
                                var u = GetUserByToken(token);
                                RequireAuth(u);
                                RequireRole(u!, "teacher", "admin");

                                var fileName = p.Payload.GetProperty("FileName").GetString() ?? "exam.txt";
                                var b64 = p.Payload.GetProperty("ContentBase64").GetString() ?? "";
                                var bytes = Convert.FromBase64String(b64);
                                var text = Encoding.UTF8.GetString(bytes);

                                var examId = examStore.NextExamId();
                                var exam = TxtExamParser.Parse(text, examId);
                                exam.IsOpen = false;
                                exam.OpenedAtUtc = null;

                                examStore.Save(exam);

                                Log($"IMPORT_EXAM by={u} exam={exam.Id} title=\"{exam.Title}\" file={fileName}");

                                await NetProtocol.SendAsync(stream, new
                                {
                                    Type = "TEACHER_IMPORT_TXT_RES",
                                    Payload = new { Ok = true, ExamId = exam.Id, Title = exam.Title, FileName = fileName }
                                });
                                break;
                            }

                        case "SET_EXAM_OPEN":
                            {
                                var token = p.Payload.GetProperty("Token").GetString() ?? "";
                                var u = GetUserByToken(token);
                                RequireAuth(u);
                                RequireRole(u!, "teacher", "admin");

                                var examId = p.Payload.GetProperty("ExamId").GetString() ?? "";
                                bool open = p.Payload.GetProperty("Open").GetBoolean();

                                var exam = examStore.LoadById(examId);
                                if (exam == null)
                                {
                                    await NetProtocol.SendAsync(stream, new { Type = "ERR", Payload = new { Msg = "Không tìm thấy đề" } });
                                    break;
                                }

                                exam.IsOpen = open;
                                exam.OpenedAtUtc = open ? DateTime.UtcNow : null; // giữ UTC cho metadata nếu muốn
                                examStore.Save(exam);

                                Log($"EXAM_{(open ? "OPEN" : "CLOSE")} by={u} exam={exam.Id}");

                                await NetProtocol.SendAsync(stream, new { Type = "SET_EXAM_OPEN_RES", Payload = new { Ok = true, ExamId = examId, IsOpen = exam.IsOpen } });

                                await BroadcastAsync(new { Type = "EXAM_STATUS_CHANGED", Payload = new { ExamId = exam.Id, IsOpen = exam.IsOpen, OpenedAtUtc = exam.OpenedAtUtc?.ToString("o") } });
                                await BroadcastAsync(new { Type = "SYS_MSG", Payload = new { Msg = $"🔔 Đề {exam.Id} đã {(open ? "ĐƯỢC MỞ" : "ĐÃ ĐÓNG")}" } });

                                break;
                            }

                        case "START_EXAM":
                            {
                                var token = p.Payload.GetProperty("Token").GetString() ?? "";
                                var u = GetUserByToken(token);
                                RequireAuth(u);

                                var examId = p.Payload.GetProperty("ExamId").GetString() ?? "";
                                var exam = examStore.LoadById(examId);
                                if (exam == null)
                                {
                                    await NetProtocol.SendAsync(stream, new { Type = "ERR", Payload = new { Msg = "Không tìm thấy đề" } });
                                    break;
                                }

                                if (!exam.IsOpen)
                                {
                                    await NetProtocol.SendAsync(stream, new
                                    {
                                        Type = "ERR",
                                        Payload = new { Msg = "Đề thi chưa được giáo viên mở. Vui lòng chờ." }
                                    });
                                    break;
                                }

                                // ✅ NEW: nếu đã làm rồi -> trả điểm + chặn start
                                var lastAttempt = attemptStore.ByUser(u!)
                                    .Where(a => a.ExamId == examId)
                                    .OrderByDescending(a => a.SubmittedAtUtc)
                                    .FirstOrDefault();

                                if (lastAttempt != null)
                                {
                                    await NetProtocol.SendAsync(stream, new
                                    {
                                        Type = "START_DENIED",
                                        Payload = new
                                        {
                                            Reason = "ALREADY_DONE",
                                            ExamId = examId,
                                            Score = lastAttempt.Score,
                                            Total = lastAttempt.Total,
                                            SubmittedAt = lastAttempt.SubmittedAtUtc.ToString("yyyy-MM-dd HH:mm:ss"),
                                            Msg = $"Bạn đã làm đề {examId} rồi. Điểm của bạn: {lastAttempt.Score}/{lastAttempt.Total}."
                                        }
                                    });
                                    break;
                                }

                                // ==== phần start bình thường giữ nguyên của bạn ====
                                var key = $"{u}:{examId}";

                                bool alreadyStarted;
                                lock (startLock) alreadyStarted = examStart.ContainsKey(key);
                                if (alreadyStarted)
                                {
                                    await NetProtocol.SendAsync(stream, new { Type = "ERR", Payload = new { Msg = "Bạn đã bắt đầu đề này rồi. Không được Start lại." } });
                                    break;
                                }

                                var started = NowVn(); // hoặc NowVn() của bạn
                                lock (startLock) examStart[key] = started;

                                progressAnswers[key] = new Dictionary<string, int>();

                                // timer auto submit (giữ nguyên)
                                // ...

                                await NetProtocol.SendAsync(stream, new
                                {
                                    Type = "START_EXAM_RES",
                                    Payload = new { Ok = true, StartedAtUtc = started.ToString("o"), DurationSeconds = exam.DurationSeconds }
                                });

                                break;
                            }


                        case "EXAM_PROGRESS":
                            {
                                var token = p.Payload.GetProperty("Token").GetString() ?? "";
                                var u = GetUserByToken(token);
                                RequireAuth(u);

                                var examId = p.Payload.GetProperty("ExamId").GetString() ?? "";
                                var key = $"{u}:{examId}";

                                bool started;
                                lock (startLock) started = examStart.ContainsKey(key);
                                if (!started) break;

                                if (!p.Payload.TryGetProperty("Answers", out var answersEl)) break;

                                var dict = ParseAnswersObject(answersEl);
                                progressAnswers[key] = dict;

                                Log($"PROGRESS user={u} exam={examId} answered={dict.Count}");

                                break;
                            }

                        case "GET_EXAM":
                            {
                                var token = p.Payload.GetProperty("Token").GetString() ?? "";
                                var u = GetUserByToken(token);
                                RequireAuth(u);

                                var examId = p.Payload.GetProperty("ExamId").GetString() ?? "";
                                var exam = examStore.LoadById(examId);
                                if (exam == null)
                                {
                                    await NetProtocol.SendAsync(stream, new { Type = "ERR", Payload = new { Msg = "Không tìm thấy đề" } });
                                    break;
                                }

                                var dto = new
                                {
                                    exam.Id,
                                    exam.Title,
                                    exam.DurationSeconds,
                                    exam.IsOpen,
                                    Questions = exam.Questions.Select(q => new { q.Id, q.Content, Options = q.Options.Select(o => o.Text).ToList() }).ToList()
                                };

                                await NetProtocol.SendAsync(stream, new { Type = "GET_EXAM_RES", Payload = new { Exam = dto } });
                                break;
                            }

                        case "SUBMIT":
                            {
                                var token = p.Payload.GetProperty("Token").GetString() ?? "";
                                var u = GetUserByToken(token);
                                RequireAuth(u);

                                var examId = p.Payload.GetProperty("ExamId").GetString() ?? "";
                                if (string.IsNullOrWhiteSpace(examId))
                                {
                                    await NetProtocol.SendAsync(stream, new { Type = "ERR", Payload = new { Msg = "Thiếu ExamId" } });
                                    break;
                                }

                                var exam = examStore.LoadById(examId);
                                if (exam == null)
                                {
                                    await NetProtocol.SendAsync(stream, new { Type = "ERR", Payload = new { Msg = "Không tìm thấy đề" } });
                                    break;
                                }

                                var key = $"{u}:{examId}";

                                if (submitted.TryGetValue(key, out var oldAttempt))
                                {
                                    var elapsedOld = (oldAttempt.SubmittedAtUtc - oldAttempt.StartedAtUtc).TotalSeconds;
                                    bool inTimeOld = elapsedOld <= exam.DurationSeconds + 2;

                                    Log($"SUBMIT_DUP user={u} exam={examId} -> return old score={oldAttempt.Score}/{oldAttempt.Total}");

                                    await NetProtocol.SendAsync(stream, new
                                    {
                                        Type = "SUBMIT_RES",
                                        Payload = new { Score = oldAttempt.Score, Total = oldAttempt.Total, InTime = inTimeOld, AlreadySubmitted = true }
                                    });
                                    break;
                                }

                                // ✅ FIX: lấy started đúng từ examStart (VN)
                                var started = GetStartedVN(key);
                                var now = NowVn();

                                Dictionary<string, int> dict = new();
                                if (p.Payload.TryGetProperty("Answers", out var answersEl))
                                    dict = ParseAnswersObject(answersEl);

                                if (dict.Count == 0 && progressAnswers.TryGetValue(key, out var saved))
                                    dict = saved;

                                var attempt = GradeAttempt(u!, examId, dict, started, now);

                                if (submitted.TryAdd(key, attempt))
                                    attemptStore.Append(attempt);

                                CleanupExamState(key);

                                var elapsed = (now - started).TotalSeconds;
                                bool inTime = elapsed <= exam.DurationSeconds + 2;

                                Log($"SUBMIT user={u} exam={examId} score={attempt.Score}/{attempt.Total} inTime={inTime}");

                                await NetProtocol.SendAsync(stream, new
                                {
                                    Type = "SUBMIT_RES",
                                    Payload = new { Score = attempt.Score, Total = attempt.Total, InTime = inTime }
                                });

                                break;
                            }

                        case "GET_HISTORY":
                            {
                                var token = p.Payload.GetProperty("Token").GetString() ?? "";
                                var u = GetUserByToken(token);
                                RequireAuth(u);

                                var list = attemptStore.ByUser(u!).Select(a => new
                                {
                                    a.ExamId,
                                    a.Score,
                                    a.Total,
                                    StartedAt = a.StartedAtUtc.ToString("yyyy-MM-dd HH:mm:ss"),
                                    SubmittedAt = a.SubmittedAtUtc.ToString("yyyy-MM-dd HH:mm:ss")
                                }).ToList();

                                await NetProtocol.SendAsync(stream, new { Type = "GET_HISTORY_RES", Payload = new { History = list } });
                                break;
                            }

                        case "CHAT_SEND":
                            {
                                var token = p.Payload.GetProperty("Token").GetString() ?? "";
                                var u = GetUserByToken(token);
                                RequireAuth(u);

                                var to = p.Payload.GetProperty("To").GetString() ?? "teacher";
                                var msg = p.Payload.GetProperty("Msg").GetString() ?? "";

                                NetworkStream? target = null;
                                lock (onlineLock) online.TryGetValue(to, out target);

                                if (target != null)
                                {
                                    await NetProtocol.SendAsync(target, new
                                    {
                                        Type = "CHAT_RECV",
                                        Payload = new { From = u, Msg = msg, At = DateTime.Now.ToString("HH:mm:ss") }
                                    });
                                }

                                await NetProtocol.SendAsync(stream, new { Type = "CHAT_SEND_RES", Payload = new { Ok = true } });
                                break;
                            }

                        default:
                            await NetProtocol.SendAsync(stream, new { Type = "ERR", Payload = new { Msg = "Unknown packet type" } });
                            break;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("Client error: " + ex.Message);
            Log($"CLIENT_ERR user={currentUser ?? "?"} msg={ex.Message}");
        }
        finally
        {
            if (currentUser != null)
            {
                lock (onlineLock) online.Remove(currentUser);
                Log($"DISCONNECT user={currentUser}");

                // ✅ OPTIONAL: nếu muốn "reset RAM" của user luôn khi disconnect
                // (không ảnh hưởng attempts.jsonl)
                foreach (var k in submitted.Keys.Where(k => k.StartsWith(currentUser + ":")).ToList())
                    submitted.TryRemove(k, out _);
            }
            if (currentToken != null)
            {
                lock (sessLock) sessions.Remove(currentToken);
            }
        }
    }
}

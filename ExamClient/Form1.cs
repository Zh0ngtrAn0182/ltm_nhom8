using System.Text.Json;

namespace ExamClient;

public partial class Form1 : Form
{
    private readonly SocketClient _sock = new();

    private string _token = "";
    private string _role = ""; // student | teacher | admin
    private string _currentExamId = "";

    private readonly Dictionary<string, int> _answers = new();

    private int _remainSeconds;
    private bool _submitted = false;

    private readonly System.Windows.Forms.Timer _timer = new();
    private readonly System.Windows.Forms.Timer _autosave = new();

    private bool _connected = false;   // ✅ trạng thái đã login/connected

    public Form1()
    {
        InitializeComponent();

        _sock.OnMessage += OnMsg;
        _sock.OnDisconnected += _ =>
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() =>
                {
                    MessageBox.Show("Mất kết nối server.");
                    LockAll();
                    SetLoggedInUI(false);
                }));
                return;
            }

            MessageBox.Show("Mất kết nối server.");
            LockAll();
            SetLoggedInUI(false);
        };

        // ✅ trạng thái ban đầu: chưa login
        SetLoggedInUI(false);
        ApplyRoleUI("");

        btnLogin.Click += btnLogin_Click;

        btnLoadExams.Click += async (_, __) =>
        {
            if (string.IsNullOrEmpty(_token)) return;
            await _sock.SendAsync(new { Type = "GET_EXAMS", Payload = new { Token = _token } });
        };

        btnStart.Click += btnStart_Click;
        btnSubmit.Click += async (_, __) => await Submit();

        btnSend.Click += async (_, __) =>
        {
            if (string.IsNullOrEmpty(_token))
            {
                MessageBox.Show("Bạn chưa đăng nhập.");
                return;
            }

            var msg = txtChat.Text.Trim();
            if (msg.Length == 0) return;

            await _sock.SendAsync(new
            {
                Type = "CHAT_SEND",
                Payload = new { Token = _token, To = "teacher", Msg = msg }
            });

            txtChat.Clear();
        };

        // ✅ giáo viên upload đề txt
        btnUploadTxt.Click += btnUploadTxt_Click;

        // ✅ Mở/Đóng đề (teacher/admin)
        btnOpenCloseExam.Click += btnOpenCloseExam_Click;

        // ✅ đổi dòng trong grid, cập nhật trạng thái nút mở/đóng
        gridExams.SelectionChanged += (_, __) => UpdateOpenCloseButtonText();

        // autosave (nếu server có EXAM_PROGRESS)
        _autosave.Interval = 200;
        _autosave.Tick += async (_, __) =>
        {
            if (string.IsNullOrEmpty(_token)) return;
            if (string.IsNullOrEmpty(_currentExamId)) return;
            if (_submitted) return;

            try
            {
                await _sock.SendAsync(new
                {
                    Type = "EXAM_PROGRESS",
                    Payload = new { Token = _token, ExamId = _currentExamId, Answers = _answers }
                });
            }
            catch { }
        };

        // ✅ đóng form thì auto submit nếu đang làm
        this.FormClosing += async (_, __) =>
        {
            if (!string.IsNullOrEmpty(_currentExamId) && !_submitted && !string.IsNullOrEmpty(_token))
            {
                try { await Submit(); } catch { }
            }
        };

        // Timer thi
        _timer.Interval = 1000;
        _timer.Tick += async (_, __) =>
        {
            if (_submitted) return;

            _remainSeconds--;
            if (_remainSeconds < 0) _remainSeconds = 0;

            lblTimer.Text = $"{_remainSeconds / 60:00}:{_remainSeconds % 60:00}";

            if (_remainSeconds == 0)
            {
                _timer.Stop();

                if (!_submitted)
                {
                    await Submit(); // ✅ nộp trước
                }

                LockExamUI();
                MessageBox.Show("Hết giờ! Bài đã được tự động nộp.");
            }
        };
    }

    // ================= UI HELPERS =================
    private void SetLoggedInUI(bool loggedIn)
    {
        _connected = loggedIn;

        // Login section
        btnLogin.Enabled = !loggedIn;
        txtHost.Enabled = !loggedIn;
        txtUser.Enabled = !loggedIn;
        txtPass.Enabled = !loggedIn;

        // Features
        btnLoadExams.Enabled = loggedIn;
        btnStart.Enabled = loggedIn;   // sẽ disable tạm khi đang thi
        btnSubmit.Enabled = false;
        btnSend.Enabled = loggedIn;

        if (!loggedIn)
        {
            _token = "";
            _role = "";
            ClearExamUI("");
            ApplyRoleUI("");
        }
    }

    private void ApplyRoleUI(string role)
    {
        bool isTeacher = role == "teacher" || role == "admin";

        // ✅ ẩn/hiện hợp lý
        btnUploadTxt.Visible = isTeacher;
        btnOpenCloseExam.Visible = isTeacher;

        btnUploadTxt.Enabled = isTeacher && _connected;
        btnOpenCloseExam.Enabled = isTeacher && _connected;

        if (!isTeacher)
        {
            btnOpenCloseExam.Text = "Mở/Đóng đề";
        }
    }

    private void AppendChat(string msg)
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action<string>(AppendChat), msg);
            return;
        }

        rtbChat.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}\n");
        rtbChat.ScrollToCaret();
    }

    // ================= LOGIN =================
    private async void btnLogin_Click(object? sender, EventArgs e)
    {
        if (_connected) return; // ✅ chặn login lần 2

        try
        {
            // ✅ disable ngay để tránh double click
            btnLogin.Enabled = false;

            await _sock.ConnectAsync(txtHost.Text.Trim(), 9009);
            await _sock.SendAsync(new
            {
                Type = "AUTH",
                Payload = new { User = txtUser.Text.Trim(), Pass = txtPass.Text }
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show("Lỗi kết nối: " + ex.Message);
            btnLogin.Enabled = true; // ✅ lỗi thì cho login lại
        }
    }

    // ================= START EXAM =================
    private async void btnStart_Click(object? sender, EventArgs e)
    {
        if (gridExams.CurrentRow?.DataBoundItem is not ExamListItem item) return;

        // Student: đề đóng thì không cho vào
        if (_role == "student" && !item.IsOpen)
        {
            ClearExamUI("Đề đang đóng (chờ giáo viên mở)");
            MessageBox.Show("Đề thi đang đóng. Vui lòng chờ giáo viên mở.");
            return;
        }

        _currentExamId = item.Id;
        _answers.Clear();
        _submitted = false;

        UnlockExamUI();
        flpQuestions.Controls.Clear();

        

        await _sock.SendAsync(new { Type = "START_EXAM", Payload = new { Token = _token, ExamId = _currentExamId } });
        await _sock.SendAsync(new { Type = "GET_EXAM", Payload = new { Token = _token, ExamId = _currentExamId } });

        // nếu bạn có server hỗ trợ autosave thì bật
        // _autosave.Start();
    }

    // ================= UPLOAD TXT (TEACHER) =================
    private async void btnUploadTxt_Click(object? sender, EventArgs e)
    {
        if (_role != "teacher" && _role != "admin")
        {
            MessageBox.Show("Chỉ giáo viên/admin được upload đề");
            return;
        }

        using var ofd = new OpenFileDialog();
        ofd.Filter = "Exam txt (*.txt)|*.txt";
        ofd.Title = "Chọn file đề thi (.txt)";

        if (ofd.ShowDialog() != DialogResult.OK) return;

        var bytes = File.ReadAllBytes(ofd.FileName);
        var b64 = Convert.ToBase64String(bytes);

        await _sock.SendAsync(new
        {
            Type = "TEACHER_IMPORT_TXT",
            Payload = new
            {
                Token = _token,
                FileName = Path.GetFileName(ofd.FileName),
                ContentBase64 = b64
            }
        });
    }

    // ================= MỞ/ĐÓNG ĐỀ (TEACHER) =================
    private async void btnOpenCloseExam_Click(object? sender, EventArgs e)
    {
        if (_role != "teacher" && _role != "admin")
        {
            MessageBox.Show("Chỉ giáo viên/admin được mở/đóng đề");
            return;
        }

        if (gridExams.CurrentRow?.DataBoundItem is not ExamListItem item) return;

        bool newOpen = !item.IsOpen;

        await _sock.SendAsync(new
        {
            Type = "SET_EXAM_OPEN",
            Payload = new { Token = _token, ExamId = item.Id, Open = newOpen }
        });
    }

    private void UpdateOpenCloseButtonText()
    {
        if (_role != "teacher" && _role != "admin") return;
        if (gridExams.CurrentRow?.DataBoundItem is not ExamListItem item) return;

        btnOpenCloseExam.Text = item.IsOpen ? "Đóng đề" : "Mở đề";
    }

    // ================= SOCKET MESSAGE =================
    private void OnMsg(string type, JsonElement payload)
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => OnMsg(type, payload)));
            return;
        }

        switch (type)
        {
            case "AUTH_RES":
                {
                    if (!payload.GetProperty("Ok").GetBoolean())
                    {
                        MessageBox.Show(payload.GetProperty("Msg").GetString());
                        // ✅ login fail => cho login lại
                        SetLoggedInUI(false);
                        return;
                    }

                    _token = payload.GetProperty("Token").GetString()!;
                    _role = payload.GetProperty("Role").GetString()!;

                    SetLoggedInUI(true);    // ✅ khóa login + bật các nút cơ bản
                    ApplyRoleUI(_role);     // ✅ ẩn/hiện nút theo role

                    MessageBox.Show("Đăng nhập thành công");

                    _ = _sock.SendAsync(new { Type = "GET_EXAMS", Payload = new { Token = _token } });
                    break;
                }

            case "GET_EXAMS_RES":
                {
                    var list = payload.GetProperty("Exams").EnumerateArray()
                        .Select(x => new ExamListItem
                        {
                            Id = x.GetProperty("Id").GetString()!,
                            Title = x.GetProperty("Title").GetString()!,
                            DurationSeconds = x.GetProperty("DurationSeconds").GetInt32(),
                            IsOpen = x.TryGetProperty("IsOpen", out var o) && o.GetBoolean()
                        }).ToList();

                    gridExams.DataSource = list;
                    UpdateOpenCloseButtonText();
                    break;
                }

            case "SET_EXAM_OPEN_RES":
                {
                    _ = _sock.SendAsync(new { Type = "GET_EXAMS", Payload = new { Token = _token } });
                    break;
                }

            case "START_EXAM_RES":
                {
                    // ✅ đang thi thì không cho Start nữa
                    btnStart.Enabled = false;
                    btnSubmit.Enabled = true;

                    _remainSeconds = payload.GetProperty("DurationSeconds").GetInt32();
                    lblTimer.Text = $"{_remainSeconds / 60:00}:{_remainSeconds % 60:00}";
                    _timer.Start();
                    btnSubmit.Enabled = true;
                    break;
                }

            case "GET_EXAM_RES":
                RenderExam(payload.GetProperty("Exam"));
                break;

            case "SUBMIT_RES":
                {
                    _submitted = true;
                    _timer.Stop();
                    // _autosave.Stop();

                    LockExamUI();

                    int score = payload.GetProperty("Score").GetInt32();
                    int total = payload.GetProperty("Total").GetInt32();
                    bool inTime = payload.GetProperty("InTime").GetBoolean();

                    MessageBox.Show($"Điểm: {score}/{total} - {(inTime ? "Đúng giờ" : "Quá giờ")}");

                    // ✅ submit xong cho Start lại
                    btnStart.Enabled = true;
                    btnSubmit.Enabled = false;

                    ClearExamUI("Đã nộp bài");
                    break;
                }

            case "TEACHER_IMPORT_TXT_RES":
                {
                    MessageBox.Show("Upload đề thành công!");
                    _ = _sock.SendAsync(new { Type = "GET_EXAMS", Payload = new { Token = _token } });
                    break;
                }

            case "CHAT_RECV":
                {
                    rtbChat.AppendText(
                        $"[{payload.GetProperty("At").GetString()}] " +
                        $"{payload.GetProperty("From").GetString()}: " +
                        $"{payload.GetProperty("Msg").GetString()}\n");
                    break;
                }
                
            case "START_DENIED":
                {
                    var msg = payload.GetProperty("Msg").GetString() ?? "Bạn không được start đề này.";
                    // (có thể lấy thêm Score/Total nếu muốn)
                    // int score = payload.GetProperty("Score").GetInt32();
                    // int total = payload.GetProperty("Total").GetInt32();

                    MessageBox.Show(msg);

                    // ✅ reset UI để vẫn chọn đề khác bình thường
                    ClearExamUI("");
                    btnStart.Enabled = true;
                    btnSubmit.Enabled = false;

                    break;
                }
                
            case "ERR":
                {
                    var msg = payload.GetProperty("Msg").GetString() ?? "";
                    MessageBox.Show(msg);

                    // ✅ luôn mở lại các nút cơ bản để không bị kẹt UI
                    btnStart.Enabled = true;
                    btnSubmit.Enabled = false;

                    // ✅ Nếu lỗi "đã làm đề này rồi" => reset UI luôn, không hiện đề nữa
                    if (msg.Contains("đã làm đề này rồi", StringComparison.OrdinalIgnoreCase) ||
                        msg.Contains("đã làm", StringComparison.OrdinalIgnoreCase) ||
                        msg.Contains("đã nộp", StringComparison.OrdinalIgnoreCase))
                    {
                        ClearExamUI("Bạn đã làm đề này rồi");
                        // vẫn cho start đề khác
                        btnStart.Enabled = true;
                        btnSubmit.Enabled = false;
                        break;
                    }

                    // Các lỗi khác cũng nên reset UI nếu liên quan đề thi
                    if (msg.Contains("chưa được giáo viên mở", StringComparison.OrdinalIgnoreCase) ||
                        msg.Contains("đề đang đóng", StringComparison.OrdinalIgnoreCase) ||
                        msg.Contains("không tìm thấy đề", StringComparison.OrdinalIgnoreCase) ||
                        msg.Contains("không thể start", StringComparison.OrdinalIgnoreCase))
                    {
                        ClearExamUI(msg);
                        btnStart.Enabled = true;
                        btnSubmit.Enabled = false;
                        break;
                    }

                    // Nếu lỗi chung khác, không cần clear đề, nhưng vẫn mở lại nút
                    break;
                }



            case "EXAM_STATUS_CHANGED":
                {
                    var examId = payload.GetProperty("ExamId").GetString() ?? "";
                    bool isOpen = payload.GetProperty("IsOpen").GetBoolean();

                    MessageBox.Show(
                        isOpen ? $"✅ Giáo viên đã MỞ đề {examId}!" : $"⛔ Giáo viên đã ĐÓNG đề {examId}!",
                        "Thông báo");

                    _ = _sock.SendAsync(new { Type = "GET_EXAMS", Payload = new { Token = _token } });

                    if (!isOpen && _currentExamId == examId && !_submitted)
                    {
                        ClearExamUI("Giáo viên đã đóng đề");
                        btnStart.Enabled = true;
                        btnSubmit.Enabled = false;
                    }
                    break;
                }

            case "SYS_MSG":
                {
                    var msg = payload.GetProperty("Msg").GetString();
                    AppendChat(msg ?? "");
                    break;
                }
        }
    }

    // ================= RENDER =================
    private void RenderExam(JsonElement exam)
    {
        lblTitle.Text = $"{exam.GetProperty("Title").GetString()} ({exam.GetProperty("Id").GetString()})";

        flpQuestions.SuspendLayout();
        flpQuestions.Controls.Clear();

        flpQuestions.AutoScroll = true;
        flpQuestions.WrapContents = false;
        flpQuestions.FlowDirection = FlowDirection.TopDown;

        int w = flpQuestions.ClientSize.Width - 30;
        if (w < 200) w = 200;

        foreach (var q in exam.GetProperty("Questions").EnumerateArray())
        {
            string qId = q.GetProperty("Id").GetString()!;
            string qText = q.GetProperty("Content").GetString()!;

            var options = q.GetProperty("Options").EnumerateArray()
                           .Select(o => o.GetString() ?? "")
                           .ToList();

            var gb = new GroupBox
            {
                Text = qText,
                AutoSize = false,
                Width = w,
                Margin = new Padding(8),
                Padding = new Padding(10),
            };

            gb.Height = 35 + options.Count * 28;

            var panel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = false
            };

            for (int idx = 0; idx < options.Count; idx++)
            {
                int choice = idx;

                var rb = new RadioButton
                {
                    AutoSize = false,
                    Width = gb.Width - 40,
                    Height = 24,
                    Text = $"{(char)('A' + idx)}. {options[idx]}"
                };

                rb.CheckedChanged += (_, __) =>
                {
                    if (!_submitted && rb.Checked)
                        _answers[qId] = choice;
                };

                panel.Controls.Add(rb);
            }

            gb.Controls.Add(panel);
            flpQuestions.Controls.Add(gb);
        }

        flpQuestions.ResumeLayout(true);
    }

    // ================= SUBMIT =================
    private async Task Submit()
    {
        if (_submitted || _currentExamId == "") return;

        _submitted = true;
        btnSubmit.Enabled = false;

        await _sock.SendAsync(new
        {
            Type = "SUBMIT",
            Payload = new { Token = _token, ExamId = _currentExamId, Answers = _answers }
        });
    }

    // ================= UI LOCK =================
    private void LockExamUI()
    {
        btnSubmit.Enabled = false;
        foreach (Control c in flpQuestions.Controls) c.Enabled = false;
    }

    private void UnlockExamUI()
    {
        btnSubmit.Enabled = true;
        foreach (Control c in flpQuestions.Controls) c.Enabled = true;
    }

    private void LockAll()
    {
        btnSubmit.Enabled = false;
        btnStart.Enabled = false;
        btnUploadTxt.Enabled = false;
        btnOpenCloseExam.Enabled = false;
        btnLoadExams.Enabled = false;
        btnSend.Enabled = false;
        _timer.Stop();
        // _autosave.Stop();
    }

    private void ClearExamUI(string? title = null)
    {
        _currentExamId = "";
        _answers.Clear();

        lblTitle.Text = title ?? "";
        lblTimer.Text = "00:00";

        _timer.Stop();
        _remainSeconds = 0;

        flpQuestions.SuspendLayout();
        flpQuestions.Controls.Clear();
        flpQuestions.ResumeLayout(true);

        btnSubmit.Enabled = false;
    }
}

using ExamServer;

namespace ExamServer.Services;

public static class TxtExamParser
{
    public static Exam Parse(string text, string examId)
    {
        var lines = text.Replace("\r", "")
                        .Split('\n')
                        .Select(l => l.Trim())
                        .Where(l => l.Length > 0)
                        .ToList();

        if (lines.Count < 3) throw new Exception("File đề quá ngắn");

        var exam = new Exam
        {
            Id = examId,
            Title = lines[0],
            DurationSeconds = int.Parse(lines[1]),
        };

        int i = 2;

        while (i < lines.Count)
        {
            // nhận Q1. ... hoặc Q: ... hoặc Câu 1.
            if (!(lines[i].StartsWith("Q") || lines[i].StartsWith("Câu")))
            {
                i++;
                continue;
            }

            var lineQ = lines[i];
            int dot = lineQ.IndexOf('.');
            int colon = lineQ.IndexOf(':');
            int cut = (dot >= 0) ? dot : colon;

            string qText = (cut >= 0) ? lineQ[(cut + 1)..].Trim() : lineQ.Trim();

            var q = new Question
            {
                Id = $"Q{exam.Questions.Count + 1}",
                Content = qText
            };

            i++;

            int correctIndex = -1;

            // đọc A/B/C/D
            while (i < lines.Count)
            {
                var optLine = lines[i];

                // gặp câu mới thì dừng
                if (optLine.StartsWith("Q") || optLine.StartsWith("Câu"))
                    break;

                // gặp ANSWER: thì dừng để xử lý
                if (optLine.StartsWith("ANSWER", StringComparison.OrdinalIgnoreCase))
                    break;

                // option dạng: "A. text", "B) text", có thể có "*"
                if (optLine.Length >= 2 && char.IsLetter(optLine[0]) && (optLine[1] == '.' || optLine[1] == ')'))
                {
                    bool star = optLine.Contains('*');
                    var txt = optLine.Replace("*", "").Substring(2).Trim();

                    if (star) correctIndex = q.Options.Count;

                    q.Options.Add(new Option { Text = txt });
                    i++;
                    continue;
                }

                // dòng lạ: bỏ qua
                i++;
            }

            // nếu không có * thì đọc ANSWER:
            if (i < lines.Count && lines[i].StartsWith("ANSWER", StringComparison.OrdinalIgnoreCase))
            {
                var parts = lines[i].Split(':', 2);
                if (parts.Length == 2)
                {
                    var letter = parts[1].Trim().ToUpperInvariant();
                    if (letter.Length > 0) correctIndex = letter[0] - 'A';
                }
                i++;
            }

            if (q.Options.Count < 2)
                throw new Exception($"Câu {q.Id} thiếu đáp án");

            if (correctIndex < 0 || correctIndex >= q.Options.Count)
                throw new Exception($"Câu {q.Id} không có đáp án đúng (* hoặc ANSWER:)");

            q.CorrectIndex = correctIndex;
            exam.Questions.Add(q);
        }

        return exam;
    }
}

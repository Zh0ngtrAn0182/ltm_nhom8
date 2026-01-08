using System.Text.Json;

namespace ExamClient;

public class Packet
{
    public string Type { get; set; } = "";
    public JsonElement Payload { get; set; }
    
}

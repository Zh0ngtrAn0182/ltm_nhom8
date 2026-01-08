using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace ExamServer;

public static class NetProtocol
{
    public static async Task SendAsync(NetworkStream stream, object obj)
    {
        var json = JsonSerializer.Serialize(obj);
        var data = Encoding.UTF8.GetBytes(json);

        var len = BitConverter.GetBytes(data.Length);
        await stream.WriteAsync(len, 0, 4);
        await stream.WriteAsync(data, 0, data.Length);
        await stream.FlushAsync();
    }

    public static async Task<Packet?> ReceiveAsync(NetworkStream stream)
    {
        var lenBuf = await ReadExactAsync(stream, 4);
        if (lenBuf == null) return null;

        int len = BitConverter.ToInt32(lenBuf, 0);
        if (len <= 0 || len > 10_000_000) return null;

        var dataBuf = await ReadExactAsync(stream, len);
        if (dataBuf == null) return null;

        var json = Encoding.UTF8.GetString(dataBuf);
        return JsonSerializer.Deserialize<Packet>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });
    }

    private static async Task<byte[]?> ReadExactAsync(NetworkStream stream, int size)
    {
        byte[] buf = new byte[size];
        int read = 0;

        while (read < size)
        {
            int r = await stream.ReadAsync(buf, read, size - read);
            if (r <= 0) return null;
            read += r;
        }

        return buf;
    }
}

public class Packet
{
    public string Type { get; set; } = "";
    public JsonElement Payload { get; set; }
}

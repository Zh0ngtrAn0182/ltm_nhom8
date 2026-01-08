using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace ExamClient;

public class SocketClient : IDisposable
{
    private TcpClient? _client;
    private NetworkStream? _stream;
    private CancellationTokenSource? _cts;

    public event Action<string, JsonElement>? OnMessage;
    public event Action<string>? OnDisconnected; // lý do

    private static readonly JsonSerializerOptions JsonOpt = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public bool IsConnected => _client?.Connected == true && _stream != null;

    public async Task ConnectAsync(string host, int port)
    {
        Disconnect(); // nếu đang connect thì ngắt trước

        _client = new TcpClient();
        await _client.ConnectAsync(host, port);
        _stream = _client.GetStream();

        _cts = new CancellationTokenSource();
        _ = Task.Run(() => ReceiveLoop(_cts.Token));
    }

    public async Task SendAsync(object obj)
    {
        if (_stream == null) throw new InvalidOperationException("Not connected");

        var json = JsonSerializer.Serialize(obj, JsonOpt);
        var data = Encoding.UTF8.GetBytes(json);

        // an toàn: chặn packet quá lớn
        if (data.Length > 10_000_000) throw new InvalidOperationException("Packet too large");

        var len = BitConverter.GetBytes(data.Length);

        try
        {
            await _stream.WriteAsync(len, 0, 4);
            await _stream.WriteAsync(data, 0, data.Length);
            await _stream.FlushAsync();
        }
        catch (Exception ex)
        {
            // nếu gửi lỗi => coi như mất kết nối
            Disconnect();
            OnDisconnected?.Invoke("Send failed: " + ex.Message);
        }
    }

    private async Task ReceiveLoop(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested && _stream != null)
            {
                var p = await ReceiveAsync(_stream, ct);
                if (p == null) break;

                // bắn event
                OnMessage?.Invoke(p.Type, p.Payload);
            }
        }
        catch (OperationCanceledException)
        {
            // bình thường khi Disconnect
        }
        catch (Exception ex)
        {
            OnDisconnected?.Invoke("Receive failed: " + ex.Message);
        }
        finally
        {
            Disconnect();
            OnDisconnected?.Invoke("Disconnected");
        }
    }

    private static async Task<Packet?> ReceiveAsync(NetworkStream stream, CancellationToken ct)
    {
        var lenBuf = await ReadExactAsync(stream, 4, ct);
        if (lenBuf == null) return null;

        int len = BitConverter.ToInt32(lenBuf, 0);

        // an toàn: chặn độ dài bất thường
        if (len <= 0 || len > 10_000_000) return null;

        var dataBuf = await ReadExactAsync(stream, len, ct);
        if (dataBuf == null) return null;

        var json = Encoding.UTF8.GetString(dataBuf);

        try
        {
            return JsonSerializer.Deserialize<Packet>(json, JsonOpt);
        }
        catch
        {
            // JSON lỗi -> bỏ packet, không crash
            return null;
        }
    }

    private static async Task<byte[]?> ReadExactAsync(NetworkStream stream, int size, CancellationToken ct)
    {
        byte[] buf = new byte[size];
        int read = 0;

        while (read < size)
        {
            int r = await stream.ReadAsync(buf, read, size - read, ct);
            if (r <= 0) return null;
            read += r;
        }

        return buf;
    }

    public void Disconnect()
    {
        try { _cts?.Cancel(); } catch { }
        _cts = null;

        try { _stream?.Close(); } catch { }
        try { _client?.Close(); } catch { }

        _stream = null;
        _client = null;
    }

    public void Dispose()
    {
        Disconnect();
    }
}

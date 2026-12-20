using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace PupParkHost;

/// <summary>
/// Room-Code + Custom Name LAN Server (TCP 8765 + UDP Auto-Discovery Beacon 8766).
/// First player to join (slot 0) is automatically Party Host with Start/Pause/Restart/Enter controls.
/// </summary>
public class LanServer : IDisposable
{
    public const int TcpPort = 8765;
    public const int UdpPort = 8766;
    public string RoomCode { get; }

    private readonly Action<int, float, bool, bool> _onInput;
    private readonly Action<int, string> _onAction;
    private readonly Action<int, bool, string> _onStatus;
    private readonly Func<string> _ipProvider;

    private readonly ConcurrentDictionary<int, (StreamWriter Writer, SemaphoreSlim Lock)> _slots = new();
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;

    public LanServer(
        Func<string> ipProvider,
        Action<int, float, bool, bool> onInput,
        Action<int, string> onAction,
        Action<int, bool, string> onStatus)
    {
        _ipProvider = ipProvider;
        _onInput = onInput;
        _onAction = onAction;
        _onStatus = onStatus;
        RoomCode = GenerateRoomCode();
    }

    private static string GenerateRoomCode()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var rng = new Random();
        return new string(Enumerable.Range(0, 4).Select(_ => chars[rng.Next(chars.Length)]).ToArray());
    }

    public void Start()
    {
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _listener = new TcpListener(IPAddress.Any, TcpPort);
        _listener.Start();
        _ = Task.Run(() => AcceptLoopAsync(token), token);
        _ = Task.Run(() => BroadcastBeaconLoopAsync(token), token);
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _listener != null)
        {
            try
            {
                var client = await _listener.AcceptTcpClientAsync(ct);
                client.NoDelay = true;
                _ = Task.Run(() => HandleClientAsync(client, ct), ct);
            }
            catch { }
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        int slot = -1;
        var writeLock = new SemaphoreSlim(1, 1);

        using (client)
        {
            using var stream = client.GetStream();
            using var reader = new StreamReader(stream, Encoding.UTF8);
            using var writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };

            // First packet MUST be {"type":"join","code":"XXXX","name":"PlayerName"}
            string playerName = "Player";
            try
            {
                var joinLine = await reader.ReadLineAsync(ct);
                if (joinLine == null) return;
                using var jdoc = JsonDocument.Parse(joinLine);
                var jr = jdoc.RootElement;
                string code = jr.TryGetProperty("code", out var c) ? (c.GetString() ?? "").Trim().ToUpperInvariant() : "";
                if (!string.Equals(code, RoomCode, StringComparison.OrdinalIgnoreCase))
                {
                    await writer.WriteLineAsync("{\"type\":\"error\",\"msg\":\"Wrong Room Code! Check TV screen.\"}");
                    return;
                }
                string rawName = jr.TryGetProperty("name", out var n) ? (n.GetString() ?? "").Trim() : "";
                if (!string.IsNullOrWhiteSpace(rawName)) playerName = rawName.Length > 12 ? rawName[..12] : rawName;
            }
            catch { return; }

            for (int i = 0; i < 4; i++)
                if (_slots.TryAdd(i, (writer, writeLock))) { slot = i; break; }

            if (slot == -1)
            {
                try { await writer.WriteLineAsync("{\"type\":\"error\",\"msg\":\"Game is full (4/4 players)\"}"); } catch { }
                return;
            }

            if (playerName == "Player") playerName = $"P{slot + 1}";
            bool isHost = slot == 0;
            string safeName = playerName.Replace("\"", "");
            await SafeWriteAsync(slot, $"{{\"type\":\"assigned\",\"playerId\":{slot},\"isHost\":{(isHost ? "true" : "false")},\"name\":\"{safeName}\"}}");
            _onStatus(slot, true, safeName);

            try
            {
                while (!ct.IsCancellationRequested)
                {
                    var line = await reader.ReadLineAsync(ct);
                    if (line == null) break;
                    using var doc = JsonDocument.Parse(line);
                    var root = doc.RootElement;
                    string? type = root.TryGetProperty("type", out var t) ? t.GetString() : null;
                    if (type == "input")
                    {
                        float dx = root.TryGetProperty("dx", out var d) ? d.GetSingle() : 0f;
                        bool jump = root.TryGetProperty("jump", out var j) && j.GetBoolean();
                        bool grab = root.TryGetProperty("grab", out var g) && g.GetBoolean();
                        _onInput(slot, dx, jump, grab);
                    }
                    else if (type == "action" && root.TryGetProperty("cmd", out var cmdEl))
                    {
                        // Only First Player (Host, slot 0) can control Start, Pause, Restart, and Dimension prompts!
                        if (slot == 0) _onAction(slot, cmdEl.GetString() ?? "");
                    }
                }
            }
            catch { }
            finally
            {
                _slots.TryRemove(slot, out _);
                _onStatus(slot, false, "");
                writeLock.Dispose();
            }
        }
    }

    private async Task SafeWriteAsync(int slot, string msg)
    {
        if (!_slots.TryGetValue(slot, out var entry)) return;
        try { await entry.Lock.WaitAsync(); await entry.Writer.WriteLineAsync(msg); }
        catch { }
        finally { try { entry.Lock.Release(); } catch { } }
    }

    private async Task BroadcastBeaconLoopAsync(CancellationToken ct)
    {
        using var udp = new UdpClient { EnableBroadcast = true };
        var ep = new IPEndPoint(IPAddress.Broadcast, UdpPort);
        while (!ct.IsCancellationRequested)
        {
            try
            {
                string msg = $"PUP_PARK_HOST|{RoomCode}|{_ipProvider()}|{TcpPort}";
                byte[] bytes = Encoding.UTF8.GetBytes(msg);
                await udp.SendAsync(bytes, bytes.Length, ep);
            }
            catch { }
            await Task.Delay(1200, ct);
        }
    }

    public void SendHaptic(int playerId, string style)
    {
        string msg = $"{{\"type\":\"haptic\",\"style\":\"{style}\"}}";
        if (playerId == -1) foreach (int slot in _slots.Keys) _ = SafeWriteAsync(slot, msg);
        else _ = SafeWriteAsync(playerId, msg);
    }

    public void Dispose()
    {
        _cts?.Cancel();
        try { _listener?.Stop(); } catch { }
    }
}

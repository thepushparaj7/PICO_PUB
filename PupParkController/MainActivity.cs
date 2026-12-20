using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Text;
using Android.Views;
using Android.Widget;

namespace PupParkController;

[Activity(
    Label = "Pup Park Controller",
    MainLauncher = true,
    Exported = true,
    ScreenOrientation = ScreenOrientation.SensorLandscape)]
public class MainActivity : Activity
{
    private const string PrefsName = "pup_park_ctrl_prefs";
    private const string KeyLastIp = "last_host_ip";
    private const string KeyPlayerName = "player_name";

    private LinearLayout _connectPanel = null!;
    private GamepadView _gamepad = null!;
    private EditText _nameInput = null!, _codeInput = null!, _ipInput = null!;
    private TextView _status = null!;

    private TcpClient? _client;
    private StreamWriter? _writer;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private volatile bool _scanning = true;
    private volatile bool _connecting = false;

    // Discovered hosts on local Wi-Fi: ROOM_CODE -> "IP:PORT"
    private readonly Dictionary<string, string> _discovered = new(StringComparer.OrdinalIgnoreCase);

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        Window?.AddFlags(WindowManagerFlags.KeepScreenOn);

        var prefs = GetSharedPreferences(PrefsName, FileCreationMode.Private);
        string savedName = prefs?.GetString(KeyPlayerName, "") ?? "";
        string savedIp = prefs?.GetString(KeyLastIp, "") ?? "";

        var root = new FrameLayout(this);
        _connectPanel = new LinearLayout(this) { Orientation = Orientation.Vertical };
        _connectPanel.SetGravity(GravityFlags.Center);
        _connectPanel.SetBackgroundColor(Color.ParseColor("#0F172A"));
        _connectPanel.SetPadding(48, 18, 48, 18);

        var title = new TextView(this) { Text = "PUP PARK — PHONE CONTROLLER", TextSize = 24f };
        title.SetTextColor(Color.ParseColor("#FFD166"));
        title.Gravity = GravityFlags.Center;

        _status = new TextView(this) { Text = "Enter your Name & the 4-letter Room Code shown on TV", TextSize = 14f };
        _status.SetTextColor(Color.ParseColor("#CBD5E1"));
        _status.Gravity = GravityFlags.Center;

        var inputRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        inputRow.SetGravity(GravityFlags.Center);

        _nameInput = new EditText(this) { Hint = "Your Name (e.g. Aarav)", Text = savedName };
        _nameInput.SetTextColor(Color.White);
        _nameInput.SetHintTextColor(Color.ParseColor("#94A3B8"));
        _nameInput.SetFilters(new IInputFilter[] { new InputFilterLengthFilter(12) });

        _codeInput = new EditText(this) { Hint = "ROOM CODE (e.g. K7M4)" };
        _codeInput.SetTextColor(Color.ParseColor("#FFD166"));
        _codeInput.SetHintTextColor(Color.ParseColor("#94A3B8"));
        _codeInput.SetFilters(new IInputFilter[] { new InputFilterAllCaps(), new InputFilterLengthFilter(4) });
        _codeInput.TextChanged += (_, _) => TryAutoConnectByCode();

        inputRow.AddView(_nameInput);
        inputRow.AddView(_codeInput);

        _ipInput = new EditText(this) { Hint = "Optional Manual TV IP:8765 (auto-filled on Wi-Fi)", Text = savedIp, TextSize = 12f };
        _ipInput.SetTextColor(Color.ParseColor("#94A3B8"));
        _ipInput.SetHintTextColor(Color.ParseColor("#64748B"));

        var btnJoin = MakeBtn("JOIN GAME WITH CODE", "#059669");
        btnJoin.Click += (_, _) =>
        {
            string code = (_codeInput.Text ?? "").Trim().ToUpperInvariant();
            string target = _discovered.TryGetValue(code, out var found) ? found : (_ipInput.Text ?? "").Trim();
            if (string.IsNullOrWhiteSpace(target)) { _status.Text = "Searching Wi-Fi for that Room Code... Make sure TV & Phone share Wi-Fi!"; return; }
            _ = ConnectAsync(target, code);
        };

        _connectPanel.AddView(title);
        _connectPanel.AddView(_status);
        _connectPanel.AddView(inputRow);
        _connectPanel.AddView(_ipInput);
        _connectPanel.AddView(btnJoin);

        _gamepad = new GamepadView(this) { Visibility = ViewStates.Gone };
        _gamepad.OnStateChanged = (dx, jump, grab) =>
        {
            string dxStr = dx.ToString("0.##", CultureInfo.InvariantCulture);
            SendLine($"{{\"type\":\"input\",\"dx\":{dxStr},\"jump\":{(jump ? "true" : "false")},\"grab\":{(grab ? "true" : "false")}}}");
        };
        _gamepad.OnActionPressed = cmd => SendLine($"{{\"type\":\"action\",\"cmd\":\"{cmd}\"}}");

        root.AddView(_connectPanel);
        root.AddView(_gamepad);
        SetContentView(root);

        StartUdpScanner();
    }

    private void TryAutoConnectByCode()
    {
        if (_connecting) return;
        string code = (_codeInput.Text ?? "").Trim().ToUpperInvariant();
        if (code.Length == 4 && _discovered.TryGetValue(code, out var target))
        {
            _status.Text = $"Code {code} matched! Connecting automatically...";
            _ = ConnectAsync(target, code);
        }
    }

    private Button MakeBtn(string text, string bgHex)
    {
        var b = new Button(this) { Text = text, AllCaps = false, TextSize = 16f };
        b.SetTextColor(Color.White);
        var bg = new GradientDrawable();
        bg.SetColor(Color.ParseColor(bgHex));
        bg.SetCornerRadius(24f);
        b.Background = bg;
        b.SetPadding(34, 16, 34, 16);
        var lp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent);
        lp.SetMargins(10, 10, 10, 10);
        b.LayoutParameters = lp;
        return b;
    }

    private void StartUdpScanner()
    {
        _scanning = true;
        _ = Task.Run(ListenUdpAsync);
    }

    private async Task ListenUdpAsync()
    {
        try
        {
            using var udp = new UdpClient(8766) { EnableBroadcast = true };
            while (_scanning)
            {
                var res = await udp.ReceiveAsync();
                string msg = Encoding.UTF8.GetString(res.Buffer);
                // Format: PUP_PARK_HOST|<ROOM_CODE>|<IP>|<PORT>
                if (msg.StartsWith("PUP_PARK_HOST|"))
                {
                    var parts = msg.Split('|');
                    if (parts.Length >= 4)
                    {
                        string code = parts[1].Trim().ToUpperInvariant();
                        string addr = $"{parts[2]}:{parts[3]}";
                        _discovered[code] = addr;
                        RunOnUiThread(() =>
                        {
                            if (string.IsNullOrWhiteSpace(_ipInput.Text)) _ipInput.Text = addr;
                            _status.Text = $"TV Found on Wi-Fi! Enter Room Code to auto-connect.";
                            TryAutoConnectByCode();
                        });
                    }
                }
            }
        }
        catch { }
    }

    private async Task ConnectAsync(string target, string code)
    {
        if (_connecting || string.IsNullOrWhiteSpace(target)) return;
        _connecting = true;
        var parts = target.Split(':');
        string host = parts[0];
        int port = parts.Length > 1 && int.TryParse(parts[1], out int p) ? p : 8765;
        string playerName = (_nameInput.Text ?? "").Trim();
        if (string.IsNullOrWhiteSpace(playerName)) playerName = "Player";

        try
        {
            _client?.Close();
            _client = new TcpClient { NoDelay = true };
            await _client.ConnectAsync(host, port);
            var stream = _client.GetStream();
            _writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };
            var reader = new StreamReader(stream, Encoding.UTF8);

            // Send Join handshake with Room Code & Custom Player Name
            string safeName = playerName.Replace("\"", "").Replace("\\", "");
            await _writer.WriteLineAsync($"{{\"type\":\"join\",\"code\":\"{code}\",\"name\":\"{safeName}\"}}");

            var prefs = GetSharedPreferences(PrefsName, FileCreationMode.Private)?.Edit();
            prefs?.PutString(KeyLastIp, target)?.PutString(KeyPlayerName, safeName)?.Apply();

            while (_client.Connected)
            {
                var line = await reader.ReadLineAsync();
                if (line == null) break;
                using var doc = JsonDocument.Parse(line);
                var root = doc.RootElement;
                string? type = root.TryGetProperty("type", out var t) ? t.GetString() : null;
                if (type == "error")
                {
                    string err = root.TryGetProperty("msg", out var m) ? (m.GetString() ?? "Invalid code") : "Invalid code";
                    throw new IOException(err);
                }
                if (type == "assigned")
                {
                    int pid = Math.Clamp(root.GetProperty("playerId").GetInt32(), 0, 3);
                    bool isHost = root.TryGetProperty("isHost", out var h) && h.GetBoolean();
                    string assignedName = root.TryGetProperty("name", out var n) ? (n.GetString() ?? safeName) : safeName;
                    _scanning = false;
                    RunOnUiThread(() =>
                    {
                        _gamepad.ApplyPlayerTheme(pid, assignedName, isHost);
                        _connectPanel.Visibility = ViewStates.Gone;
                        _gamepad.Visibility = ViewStates.Visible;
                    });
                }
                else if (type == "haptic")
                {
                    Vibrate(root.TryGetProperty("style", out var s) ? (s.GetString() ?? "bump") : "bump");
                }
            }
            throw new IOException("Host closed connection");
        }
        catch (Exception ex)
        {
            RunOnUiThread(() =>
            {
                _gamepad.Visibility = ViewStates.Gone;
                _connectPanel.Visibility = ViewStates.Visible;
                _status.Text = $"Not connected: {ex.Message}";
            });
            StartUdpScanner();
        }
        finally
        {
            _connecting = false;
        }
    }

    private void SendLine(string json)
    {
        var w = _writer;
        if (w == null) return;
        _ = Task.Run(async () =>
        {
            try { await _writeLock.WaitAsync(); await w.WriteLineAsync(json); }
            catch { }
            finally { _writeLock.Release(); }
        });
    }

    private void Vibrate(string style)
    {
        long ms = style switch { "lava" => 180, "win" => 300, _ => 40 };
        #pragma warning disable CA1422
        var vib = GetSystemService(VibratorService) as Vibrator;
        if (vib == null) return;
        if (Build.VERSION.SdkInt >= BuildVersionCodes.O)
            vib.Vibrate(VibrationEffect.CreateOneShot(ms, VibrationEffect.DefaultAmplitude));
        else
            vib.Vibrate(ms);
        #pragma warning restore CA1422
    }

    protected override void OnDestroy()
    {
        _scanning = false;
        _client?.Close();
        _writeLock.Dispose();
        base.OnDestroy();
    }
}

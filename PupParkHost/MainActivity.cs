using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Android.App;
using Android.Content.PM;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Views;
using Android.Widget;

namespace PupParkHost;

[Activity(
    Label = "Pup Park (TV / Host)",
    MainLauncher = true,
    Exported = true,
    ScreenOrientation = ScreenOrientation.SensorLandscape,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden)]
[IntentFilter(new[] { "android.intent.action.MAIN" }, Categories = new[] { "android.intent.category.LEANBACK_LAUNCHER" })]
public class MainActivity : Activity
{
    private GameEngineView _engine = null!;
    private LanServer? _server;
    private LinearLayout _menuOverlay = null!, _stepMode = null!, _stepSolo = null!, _stepMulti = null!;
    private Button _btnStartMulti = null!;
    private TextView _roomCodeLabel = null!, _ipLabel = null!, _slotsBanner = null!;
    private AlertDialog? _activeDimDialog, _activePauseDialog;
    private DimensionGate? _pendingGate;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        Window?.AddFlags(WindowManagerFlags.KeepScreenOn);

        var root = new FrameLayout(this);
        _engine = new GameEngineView(this);
        root.AddView(_engine);
        _menuOverlay = BuildLobbyOverlay();
        root.AddView(_menuOverlay);
        SetContentView(root);

        _engine.OnHaptic = (pid, style) => _server?.SendHaptic(pid, style);
        _engine.OnOpenPause = () => RunOnUiThread(ShowPauseDialog);
        _engine.OnStageCleared = () => RunOnUiThread(() => { ShowStep(0); _menuOverlay.Visibility = ViewStates.Visible; });
        _engine.OnDimensionGateReached = (gate, fragCount) => RunOnUiThread(() =>
        {
            _pendingGate = gate;
            _activeDimDialog = new AlertDialog.Builder(this)
                .SetTitle($"Enter {gate.Title}?")!
                .SetMessage($"Enter this Alternate Dimension to collect {fragCount} Key Fragment(s) (1 per pup!), dodge monsters, and fall into 'JUMP HERE' to return!\n(Host P1 can press ✓ ENTER on their phone!)")!
                .SetCancelable(false)!
                .SetPositiveButton("Enter Dimension", (_, _) => { _pendingGate = null; _activeDimDialog = null; _engine.EnterDimension(gate); })!
                .SetNegativeButton("Stay Here", (_, _) => { _pendingGate = null; _activeDimDialog = null; _engine.DeclineDimension(); })!
                .Show();
        });

        _server = new LanServer(
            GetLocalIp,
            (pid, dx, jump, grab) => { _engine.Inputs[pid].Dx = dx; _engine.Inputs[pid].Jump = jump; _engine.Inputs[pid].Grab = grab; },
            (pid, cmd) => RunOnUiThread(() =>
            {
                if (cmd == "start")
                {
                    if (_activePauseDialog != null) { _activePauseDialog.Dismiss(); _activePauseDialog = null; _engine.PausedForPrompt = false; }
                    else if (_menuOverlay.Visibility == ViewStates.Visible && (_engine.SoloMode || _engine.ConnectedCount() >= _engine.ActivePlayerCount))
                    {
                        _menuOverlay.Visibility = ViewStates.Gone;
                        _engine.ResetMatch(true);
                    }
                }
                else if (cmd == "pause" && _engine.GameRunning)
                {
                    if (_activePauseDialog != null) { _activePauseDialog.Dismiss(); _activePauseDialog = null; _engine.PausedForPrompt = false; }
                    else { _engine.PausedForPrompt = true; ShowPauseDialog(); }
                }
                else if (cmd == "restart" && _engine.GameRunning)
                {
                    _activePauseDialog?.Dismiss(); _activePauseDialog = null;
                    _engine.ResetMatch(true);
                }
                else if (cmd == "enter_dim" && _pendingGate != null)
                {
                    var g = _pendingGate; _pendingGate = null;
                    _activeDimDialog?.Dismiss(); _activeDimDialog = null;
                    _engine.EnterDimension(g);
                }
                else if (cmd == "respawn") _engine.RespawnAll();
            }),
            (pid, connected, name) => RunOnUiThread(() =>
            {
                _engine.Inputs[pid].Connected = connected;
                _engine.Inputs[pid].PlayerName = connected ? name : "";
                RefreshMultiStartButton();
            })
        );
        _server.Start();
        _roomCodeLabel.Text = $"ROOM CODE: {_server.RoomCode}";
        _ipLabel.Text = $"Wi-Fi Auto-Connect Active  •  Manual Fallback: {GetLocalIp()}:{LanServer.TcpPort}";
    }

    // Fix #15: Pause Menu with Resume, Restart, Exit Dimension Early, Lobby
    private void ShowPauseDialog()
    {
        var items = new List<string> { "Resume Game", "Restart Stage 1" };
        if (_engine.IsInDimension) items.Add("Exit Dimension Early");
        items.Add("Back to Lobby");

        _activePauseDialog = new AlertDialog.Builder(this)
            .SetTitle("PAUSED")!
            .SetCancelable(false)!
            .SetItems(items.ToArray(), (_, args) =>
            {
                string choice = items[args.Which];
                if (choice == "Resume Game") _engine.PausedForPrompt = false;
                else if (choice == "Restart Stage 1") _engine.ResetMatch(true);
                else if (choice == "Exit Dimension Early") { _engine.ExitDimensionEarly(); _engine.PausedForPrompt = false; }
                else { _engine.GameRunning = false; _engine.PausedForPrompt = false; ShowStep(0); _menuOverlay.Visibility = ViewStates.Visible; }
            })!
            .Show();
    }

    // Fix #14: Android TV D-Pad Focus Ring (StateListDrawable)
    private Button StyledBtn(string text, string bgHex)
    {
        var b = new Button(this) { Text = text, AllCaps = false, TextSize = 16f, Focusable = true };
        b.SetTextColor(Color.White);

        var focused = new GradientDrawable();
        focused.SetColor(Color.ParseColor(bgHex));
        focused.SetCornerRadius(24f);
        focused.SetStroke(6, Color.ParseColor("#FFD166"));

        var normal = new GradientDrawable();
        normal.SetColor(Color.ParseColor(bgHex));
        normal.SetCornerRadius(24f);

        var states = new StateListDrawable();
        states.AddState(new[] { Android.Resource.Attribute.StateFocused }, focused);
        states.AddState(new[] { Android.Resource.Attribute.StatePressed }, focused);
        states.AddState(Array.Empty<int>(), normal);

        b.Background = states;
        b.SetPadding(30, 18, 30, 18);
        var lp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent);
        lp.SetMargins(10, 8, 10, 8); b.LayoutParameters = lp;
        return b;
    }

    private LinearLayout BuildLobbyOverlay()
    {
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetGravity(GravityFlags.Center);
        box.SetBackgroundColor(Color.Argb(238, 12, 18, 36));
        box.SetPadding(36, 20, 36, 20);

        var title = new TextView(this) { Text = "PUP PARK — STAGE 1 GAUNTLET", TextSize = 28f };
        title.SetTextColor(Color.ParseColor("#FFD166")); title.Gravity = GravityFlags.Center;
        box.AddView(title);

        var sub = new TextView(this) { Text = "14 Hard Mechanics • 3 Alternate Dimensions • Looping Soothing & Dimension Music", TextSize = 14f };
        sub.SetTextColor(Color.ParseColor("#94A3B8")); sub.Gravity = GravityFlags.Center;
        box.AddView(sub);

        _stepMode = new LinearLayout(this) { Orientation = Orientation.Horizontal }; _stepMode.SetGravity(GravityFlags.Center);
        var btnSolo = StyledBtn("SINGLE PLAYER", "#059669"); btnSolo.Click += (_, _) => ShowStep(1);
        var btnMulti = StyledBtn("MULTIPLAYER (PHONES)", "#2563EB"); btnMulti.Click += (_, _) => { _engine.SoloMode = false; _engine.SetPlayerCount(2); RefreshMultiStartButton(); ShowStep(2); };
        _stepMode.AddView(btnSolo); _stepMode.AddView(btnMulti); box.AddView(_stepMode);

        _stepSolo = new LinearLayout(this) { Orientation = Orientation.Vertical, Visibility = ViewStates.Gone }; _stepSolo.SetGravity(GravityFlags.Center);
        var sr = new LinearLayout(this) { Orientation = Orientation.Horizontal }; sr.SetGravity(GravityFlags.Center);
        var b1 = StyledBtn("1 Player", "#10B981"); b1.Click += (_, _) => { _engine.SoloMode = true; _engine.SetPlayerCount(1); _menuOverlay.Visibility = ViewStates.Gone; _engine.ResetMatch(true); };
        var b2 = StyledBtn("2 Players", "#8B5CF6"); b2.Click += (_, _) => { _engine.SoloMode = true; _engine.SetPlayerCount(2); _menuOverlay.Visibility = ViewStates.Gone; _engine.ResetMatch(true); };
        var bk1 = StyledBtn("← Back", "#334155"); bk1.Click += (_, _) => ShowStep(0);
        sr.AddView(b1); sr.AddView(b2); _stepSolo.AddView(sr); _stepSolo.AddView(bk1); box.AddView(_stepSolo);

        _stepMulti = new LinearLayout(this) { Orientation = Orientation.Vertical, Visibility = ViewStates.Gone }; _stepMulti.SetGravity(GravityFlags.Center);
        _roomCodeLabel = new TextView(this) { Text = "ROOM CODE: ----", TextSize = 30f };
        _roomCodeLabel.SetTextColor(Color.ParseColor("#FFD166")); _roomCodeLabel.Gravity = GravityFlags.Center;
        _ipLabel = new TextView(this) { Text = "Wi-Fi Auto-Connect Active", TextSize = 13f };
        _ipLabel.SetTextColor(Color.ParseColor("#38BDF8")); _ipLabel.Gravity = GravityFlags.Center;
        _slotsBanner = new TextView(this) { Text = "👑 P1 (Host): ○   P2: ○", TextSize = 15f };
        _slotsBanner.SetTextColor(Color.White); _slotsBanner.Gravity = GravityFlags.Center;
        _stepMulti.AddView(_roomCodeLabel); _stepMulti.AddView(_ipLabel); _stepMulti.AddView(_slotsBanner);
        var mr = new LinearLayout(this) { Orientation = Orientation.Horizontal }; mr.SetGravity(GravityFlags.Center);
        foreach (int n in new[] { 2, 3, 4 }) { int cnt = n; var mb = StyledBtn($"{n} Players", "#1D4ED8"); mb.Click += (_, _) => { _engine.SoloMode = false; _engine.SetPlayerCount(cnt); RefreshMultiStartButton(); }; mr.AddView(mb); }
        _stepMulti.AddView(mr);
        var ar = new LinearLayout(this) { Orientation = Orientation.Horizontal }; ar.SetGravity(GravityFlags.Center);
        _btnStartMulti = StyledBtn("Waiting for Players (0 / 2)", "#475569"); _btnStartMulti.Enabled = false;
        _btnStartMulti.Click += (_, _) => { if (_engine.ConnectedCount() >= _engine.ActivePlayerCount) { _engine.SoloMode = false; _menuOverlay.Visibility = ViewStates.Gone; _engine.ResetMatch(true); } };
        var bk2 = StyledBtn("← Back", "#334155"); bk2.Click += (_, _) => ShowStep(0);
        ar.AddView(_btnStartMulti); ar.AddView(bk2); _stepMulti.AddView(ar); box.AddView(_stepMulti);
        return box;
    }

    private void ShowStep(int step)
    {
        _stepMode.Visibility = step == 0 ? ViewStates.Visible : ViewStates.Gone;
        _stepSolo.Visibility = step == 1 ? ViewStates.Visible : ViewStates.Gone;
        _stepMulti.Visibility = step == 2 ? ViewStates.Visible : ViewStates.Gone;
        var active = step == 0 ? _stepMode : (step == 1 ? _stepSolo : _stepMulti);
        active.Post(() => active.RequestFocus());
    }

    public override bool OnKeyDown(Keycode keyCode, KeyEvent? e)
    {
        if (keyCode == Keycode.Back && _engine.GameRunning && _menuOverlay.Visibility != ViewStates.Visible)
        {
            if (_activePauseDialog == null) { _engine.PausedForPrompt = true; ShowPauseDialog(); }
            return true;
        }
        return base.OnKeyDown(keyCode, e);
    }

    private void RefreshMultiStartButton()
    {
        int c = _engine.ConnectedCount(), n = Math.Max(2, _engine.ActivePlayerCount);
        bool ready = c >= n;
        _btnStartMulti.Enabled = ready;
        _btnStartMulti.Text = ready ? $"All {n} Connected — START!" : $"Waiting for Players ({c} / {n})";
        string[] defaults = { "P1 Ruby", "P2 Sky", "P3 Sunny", "P4 Sprout" };
        _slotsBanner.Text = string.Join("   ", Enumerable.Range(0, n).Select(i =>
        {
            string nm = string.IsNullOrWhiteSpace(_engine.Inputs[i].PlayerName) ? defaults[i] : _engine.Inputs[i].PlayerName;
            string prefix = i == 0 ? "👑 " : "";
            return $"{prefix}{nm}: {(_engine.Inputs[i].Connected ? "●" : "○")}";
        }));
    }

    private static string GetLocalIp()
    {
        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            if (ni.OperationalStatus == OperationalStatus.Up)
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    if (ua.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ua.Address)) return ua.Address.ToString();
        return "127.0.0.1";
    }

    protected override void OnPause() { base.OnPause(); MusicPlayer.Pause(); }
    protected override void OnResume() { base.OnResume(); MusicPlayer.Resume(); }
    protected override void OnDestroy() { MusicPlayer.Dispose(); _server?.Dispose(); base.OnDestroy(); }
}

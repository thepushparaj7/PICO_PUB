using System.Diagnostics;
using Android.Content;
using Android.Graphics;
using Android.Views;

namespace PupParkHost;

public class GameEngineView : View
{
    private const float Gravity = 1580f, MaxMoveSpeed = 290f, JumpVel = -635f, FixedDt = 1f / 60f;
    private const float CoyoteTime = 0.10f, JumpBufferTime = 0.12f;

    public int ActivePlayerCount { get; private set; } = 1;
    public bool SoloMode { get; set; } = true;
    public int ActiveSoloDog { get; set; } = 0;
    public bool GameRunning { get; set; } = false;
    public bool PausedForPrompt { get; set; } = false;
    public bool IsInDimension => _world.Id != "main";

    public readonly PlayerInput[] Inputs = Enumerable.Range(0, 4).Select(_ => new PlayerInput()).ToArray();
    public Action<int, string>? OnHaptic;
    public Action? OnStageCleared;
    public Action? OnOpenPause;
    public Action<DimensionGate, int>? OnDimensionGateReached;

    private WorldData _mainWorld = WorldsData.CreateMainStage1();
    private WorldData _world;
    private readonly Dictionary<string, bool> _dimKeys = new() { ["red"] = false, ["blue"] = false, ["violet"] = false };
    private readonly Dog[] _dogs;
    private readonly List<Particle> _particles = new(180);
    private readonly Random _rng = new(42);
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private double _lastSec;
    private float _accum, _time, _goalHold, _shakeTime, _shakeMag, _gateCooldown;
    private float _hitstopTimer, _flashAlpha;
    private Color _flashColor = Color.White;
    private int _lastBeatHalf = -1;
    private float _cameraX, _cameraY, _viewScale = 1f;

    private readonly RectF _btnLeft = new(), _btnRight = new(), _btnGrab = new(), _btnJump = new();
    private readonly RectF _btnSwitch = new(), _btnPause = new(), _btnRespawn = new(), _btnSfx = new(), _btnBgm = new();
    private bool _tLeft, _tRight, _tGrab, _tJump;

    private readonly Paint _fill = new(PaintFlags.AntiAlias);
    private readonly Paint _stroke = new(PaintFlags.AntiAlias) { StrokeWidth = 2.5f };
    private readonly Paint _text = new(PaintFlags.AntiAlias) { TextAlign = Paint.Align.Center, FakeBoldText = true };

    public GameEngineView(Context ctx) : base(ctx)
    {
        _stroke.SetStyle(Paint.Style.Stroke);
        _world = _mainWorld;
        _dogs = Enumerable.Range(0, 4).Select(i => new Dog { Id = i, W = 36, H = 38 }).ToArray();
        ResetMatch(false);
        _lastSec = _clock.Elapsed.TotalSeconds;
        Post(Tick);
    }

    protected override void OnSizeChanged(int w, int h, int oldw, int oldh)
    {
        base.OnSizeChanged(w, h, oldw, oldh);
        float pad = MathF.Max(14f, w * 0.02f);
        float bw = Math.Clamp(w * 0.115f, 72f, 130f), bh = Math.Clamp(h * 0.16f, 64f, 105f);
        float y = h - bh - pad;
        _btnLeft.Set(pad, y, pad + bw, y + bh);
        _btnRight.Set(pad + bw + 12f, y, pad + bw * 2f + 12f, y + bh);
        _btnJump.Set(w - pad - bw, y, w - pad, y + bh);
        _btnGrab.Set(w - pad - bw * 2f - 12f, y, w - pad - bw - 12f, y + bh);
        float topH = Math.Clamp(h * 0.085f, 40f, 54f);
        _btnPause.Set(pad, pad, pad + 92f, pad + topH);
        _btnRespawn.Set(pad + 100f, pad, pad + 206f, pad + topH);
        _btnSfx.Set(w - pad - 88f, pad, w - pad, pad + topH);
        _btnBgm.Set(w - pad - 188f, pad, w - pad - 96f, pad + topH);
        _btnSwitch.Set(w * 0.5f - 85f, y + (bh - 50f) * 0.5f, w * 0.5f + 85f, y + (bh + 50f) * 0.5f);
    }

    public void SetPlayerCount(int count) { ActivePlayerCount = Math.Clamp(count, 1, 4); if (ActiveSoloDog >= ActivePlayerCount) ActiveSoloDog = 0; RespawnAll(); }
    public int ConnectedCount() => Inputs.Take(ActivePlayerCount).Count(p => p.Connected);

    public void ResetMatch(bool start)
    {
        _mainWorld = WorldsData.CreateMainStage1();
        _world = _mainWorld;
        _dimKeys["red"] = _dimKeys["blue"] = _dimKeys["violet"] = false;
        _goalHold = 0; _gateCooldown = 0; _hitstopTimer = 0; _flashAlpha = 0; _particles.Clear();
        foreach (var d in _dogs) { d.MainCheckpoint = _mainWorld.Checkpoints[0]; d.DimCheckpoint = null; d.LanternR = 210f; d.SparkleTimer = 0; }
        RespawnAll();
        GameRunning = start;
        PausedForPrompt = false;
        MusicPlayer.SetWorld("main");
        Invalidate();
    }

    public void EnterDimension(DimensionGate gate)
    {
        SoundFx.PlayKey();
        TriggerFlash(gate.GlowColor, 0.35f);
        _world = WorldsData.CreateDimension(gate.Id, ActivePlayerCount);
        _particles.Clear();
        // Fix #1: Store dimension checkpoint separately without overwriting MainCheckpoint!
        foreach (var d in _dogs) { d.DimCheckpoint = _world.Checkpoints[0]; d.LanternR = 215f; d.HasFragment = false; d.FragDenyTimer = 0f; RespawnSingle(d, false); }
        SnapCamera();
        PausedForPrompt = false;
        MusicPlayer.SetWorld(gate.Id);
    }

    public void DeclineDimension() { PausedForPrompt = false; _gateCooldown = 2.0f; }

    public void ExitDimensionEarly()
    {
        if (_world.Id == "main") return;
        ReturnToMainWorld(grantKeyIfComplete: false);
    }

    private void ReturnToMainWorld(bool grantKeyIfComplete)
    {
        string dimId = _world.Id;
        if (grantKeyIfComplete && _world.Fragments.All(f => f.Collected))
        {
            _dimKeys[dimId] = true;
            SoundFx.PlayWin();
            TriggerFlash(Color.ParseColor("#FFD166"), 0.45f);
            _hitstopTimer = 0.08f;
            OnHaptic?.Invoke(-1, "win");
        }
        else SoundFx.PlayButton();

        var gate = _mainWorld.DimGates.FirstOrDefault(g => g.Id == dimId);
        _world = _mainWorld;
        _gateCooldown = 2.0f;
        _particles.Clear();
        foreach (var d in _dogs.Take(ActivePlayerCount))
        {
            d.X = (gate != null ? gate.ReturnX : 100f) + d.Id * 22f;
            d.Y = (gate != null ? gate.ReturnY : 520f) - d.H;
            d.Vx = 0; d.Vy = 0;
        }
        SnapCamera();
        MusicPlayer.SetWorld("main");
    }

    public void RespawnAll()
    {
        foreach (var d in _dogs) RespawnSingle(d, false);
        foreach (var c in _world.Crates) { c.X = c.StartX; c.Y = c.StartY; c.Vx = 0; c.Vy = 0; }

        if (_world.RisingLava != null) { _world.RisingLava.Active = false; _world.RisingLava.GraceTimer = 0; _world.RisingLava.Y = _world.RisingLava.BaseY; }
        SnapCamera();
    }

    private void TriggerFlash(Color col, float alpha) { _flashColor = col; _flashAlpha = alpha; }

    private void RespawnSingle(Dog d, bool fx)
    {
        if (fx)
        {
            SpawnBurst(d.X + d.W * 0.5f, d.Y + d.H * 0.5f, Color.ParseColor("#FF595E"), 14, true);
            _shakeTime = 0.16f; _shakeMag = 6f;
            _hitstopTimer = 0.055f;
            TriggerFlash(Color.ParseColor("#FF595E"), 0.28f);
            SoundFx.PlayRespawn();
            OnHaptic?.Invoke(d.Id, "lava");
        }
        var act = _dogs.Take(ActivePlayerCount).ToArray();
        var safeMate = fx ? act.FirstOrDefault(p => p.Id != d.Id && p.OnGround && p.Y < 640f) : null;
        if (safeMate != null)
        {
            d.X = safeMate.X; d.Y = safeMate.Y - d.H - 8f;
        }
        else
        {
            var cp = (_world.Id == "main" ? d.MainCheckpoint : d.DimCheckpoint) ?? _world.Checkpoints[0];
            d.X = MathF.Max(16f, cp.X - 24 + d.Id * 38); d.Y = cp.Y - d.H - 14;
            SnapCamera();
        }
        d.Vx = 0; d.Vy = 0; d.CoyoteTimer = 0; d.JumpBufferTimer = 0; d.GrabbedCrate = null; d.LanternR = 210f;
        // Fix #5: Team-safe lava reset (only resets when no active pup is inside the lava tower zone)
        if (_world.RisingLava != null)
        {
            var rl = _world.RisingLava;
            bool anyInTower = _dogs.Take(ActivePlayerCount).Any(p => p.X >= rl.TriggerX && p.X <= rl.EndX);
            if (!anyInTower) { rl.Active = false; rl.GraceTimer = 0; rl.Y = rl.BaseY; }
        }
    }

    private void SpawnBurst(float x, float y, Color color, int count, bool grav)
    {
        for (int i = 0; i < count; i++)
        {
            float a = (float)(_rng.NextDouble() * Math.PI * 2.0), s = 55f + (float)_rng.NextDouble() * 185f, life = 0.25f + (float)_rng.NextDouble() * 0.35f;
            _particles.Add(new Particle { X = x, Y = y, Vx = MathF.Cos(a) * s, Vy = MathF.Sin(a) * s - (grav ? 90f : 15f), Size = 3f + (float)_rng.NextDouble() * 4f, Life = life, MaxLife = life, Color = color, Gravity = grav });
        }
    }

    private (float viewW, float viewH) GetViewMetrics()
    {
        float w = Math.Max(1, Width), h = Math.Max(1, Height);
        float sy = h / 680f, sx = w / 820f;
        _viewScale = Math.Clamp(MathF.Min(sy, MathF.Max(sx, sy * 0.72f)), 0.42f, 1.5f);
        return (w / _viewScale, h / _viewScale);
    }

    private (float tx, float ty) ComputeCameraTarget()
    {
        var (viewW, viewH) = GetViewMetrics();
        var act = _dogs.Take(ActivePlayerCount).ToArray();
        float minX = act.Min(d => d.X), maxX = act.Max(d => d.X + d.W), avgY = act.Average(d => d.Y);
        float tx = MathF.Min(MathF.Max(0, (minX + maxX) / 2f - viewW * 0.5f), MathF.Max(0, minX - 36));
        float ty = MathF.Min(820 - viewH, MathF.Max(-340, avgY - viewH * 0.40f));
        return (tx, ty);
    }

    private void SnapCamera() { var (tx, ty) = ComputeCameraTarget(); _cameraX = tx; _cameraY = ty; }

    private void Tick()
    {
        double now = _clock.Elapsed.TotalSeconds;
        float dt = (float)Math.Clamp(now - _lastSec, 0.0, 0.05);
        _lastSec = now; _accum += dt;
        while (_accum >= FixedDt)
        {
            _time += FixedDt;
            if (_shakeTime > 0) _shakeTime = MathF.Max(0, _shakeTime - FixedDt);
            if (_flashAlpha > 0) _flashAlpha = MathF.Max(0, _flashAlpha - FixedDt * 1.8f);
            if (_hitstopTimer > 0)
            {
                _hitstopTimer = MathF.Max(0, _hitstopTimer - FixedDt);
            }
            else if (GameRunning && !PausedForPrompt)
            {
                StepPhysics();
            }
            for (int i = _particles.Count - 1; i >= 0; i--)
            {
                var p = _particles[i]; p.Life -= FixedDt;
                if (p.Life <= 0) { _particles.RemoveAt(i); continue; }
                p.X += p.Vx * FixedDt; p.Y += p.Vy * FixedDt;
                if (p.Gravity) p.Vy += 600f * FixedDt;
                _particles[i] = p;
            }
            _accum -= FixedDt;
        }
        Invalidate();
        PostOnAnimation(new Java.Lang.Runnable(Tick));
    }

    private static float MoveToward(float cur, float tgt, float maxD) => MathF.Abs(tgt - cur) <= maxD ? tgt : cur + MathF.Sign(tgt - cur) * maxD;

    private void StepPhysics()
    {
        var act = _dogs.Take(ActivePlayerCount).ToArray();
        if (_gateCooldown > 0) _gateCooldown = MathF.Max(0, _gateCooldown - FixedDt);

        foreach (var cr in _world.Crumbles)
        {
            if (cr.State == "shaking") { cr.Timer -= FixedDt; if (cr.Timer <= 0) { cr.State = "fallen"; cr.Timer = 3f; SoundFx.PlayCrumble(); SpawnBurst(cr.X + cr.W * 0.5f, cr.Y + 8, Color.ParseColor("#94A3B8"), 8, true); } }
            else if (cr.State == "fallen") { cr.Timer -= FixedDt; if (cr.Timer <= 0) { cr.State = "idle"; cr.Y = cr.OrigY; } }
        }

        // Fix #3: Rhythm toggle block tick SFX before switching
        int beatPhase = ((int)(_time / 2f)) % 2;
        int beatHalf = (int)(_time / 0.5f);
        if (beatHalf != _lastBeatHalf)
        {
            _lastBeatHalf = beatHalf;
            if (_world.Toggles.Count > 0 && ((_time % 2f) >= 1.5f)) SoundFx.PlayTick();
        }

        foreach (var b in _world.Buttons)
        {
            var zone = new Box { X = b.X, Y = b.Y - 6, W = b.W, H = b.H + 8 };
            int weight = act.Count(d => d.Overlaps(zone)) + _world.Crates.Where(c => c.Overlaps(zone)).Sum(c => c.Heavy ? 2 : 1);
            bool phys = weight >= b.MinWeight;
            if (b.HoldDuration > 0) { if (phys) b.Timer = b.HoldDuration; else b.Timer = MathF.Max(0, b.Timer - FixedDt); b.Pressed = b.Timer > 0; }
            else b.Pressed = phys;
            if (b.Pressed && !b.WasPressed) SoundFx.PlayButton();
            b.WasPressed = b.Pressed;
        }

        foreach (var dr in _world.Doors)
        {
            bool open = _world.Buttons.Any(b => b.DoorId == dr.Id && b.Pressed);
            float doorTargetY = open ? dr.OpenY : dr.ClosedY;
            dr.Y += MathF.Sign(doorTargetY - dr.Y) * MathF.Min(MathF.Abs(doorTargetY - dr.Y), 195f * FixedDt);
        }

        var solids = new List<Box>(_world.Solids.Count + _world.Doors.Count + _world.Crumbles.Count + _world.Toggles.Count + 1);
        solids.AddRange(_world.Solids);
        solids.AddRange(_world.Doors);
        foreach (var sg in _world.SkyGates)
        {
            if (_dimKeys.TryGetValue(sg.KeyId, out bool unlocked) && unlocked)
                sg.OpenOffset = MathF.Min(340f, sg.OpenOffset + 220f * FixedDt);
            else { sg.OpenOffset = 0f; solids.Add(sg); }
        }
        foreach (var cr in _world.Crumbles) if (cr.State != "fallen") solids.Add(new Box { X = cr.X, Y = cr.Y, W = cr.W, H = cr.H, CrumbleRef = cr });
        foreach (var tg in _world.Toggles) if (tg.Phase == beatPhase) solids.Add(tg);

        foreach (var d in act)
        {
            if (d.SparkleTimer > 0) d.SparkleTimer = MathF.Max(0, d.SparkleTimer - FixedDt * 1.4f);
            if (d.FragDenyTimer > 0) d.FragDenyTimer = MathF.Max(0, d.FragDenyTimer - FixedDt);
            var inp = Inputs[d.Id];
            bool allow = !SoloMode || d.Id == ActiveSoloDog || inp.Connected;
            float dx = allow ? inp.Dx : 0f;
            bool jumpHeld = allow && inp.Jump, grab = allow && inp.Grab;
            if (SoloMode && d.Id == ActiveSoloDog)
            {
                float tdx = (_tRight ? 1f : 0f) - (_tLeft ? 1f : 0f);
                if (MathF.Abs(tdx) > 0.01f) dx = tdx;
                if (_tJump) jumpHeld = true;
                if (_tGrab) grab = true;
            }
            d.IsReversed = _world.ReverseZones.Any(z => d.Overlaps(z));
            if (d.IsReversed) dx = -dx;

            var foot = new Box { X = d.X + 2, Y = d.Y + d.H, W = d.W - 4, H = 6 };
            bool onIce = d.OnGround && _world.Solids.Any(s => s.IsIce && foot.Overlaps(s));
            float rate = d.OnGround ? (MathF.Abs(dx) > 0.05f ? (onIce ? 520f : 2200f) : (onIce ? 220f : 2600f)) : (MathF.Abs(dx) > 0.05f ? 1450f : 420f);
            d.Vx = MoveToward(d.Vx, dx * MaxMoveSpeed, rate * FixedDt);

            foreach (var wz in _world.WindZones) if (d.Overlaps(wz) && MathF.Sin(_time * (MathF.PI * 2f / wz.Period)) > 0.15f) d.Vx += wz.ForceX * FixedDt;
            if (MathF.Abs(dx) > 0.1f) d.Facing = MathF.Sign(dx);
            if (d.OnGround && MathF.Abs(d.Vx) > 35f) d.RunPhase += FixedDt * (MathF.Abs(d.Vx) / MaxMoveSpeed);

            d.CoyoteTimer = d.OnGround ? CoyoteTime : MathF.Max(0, d.CoyoteTimer - FixedDt);
            if (jumpHeld && !d.JumpHeldPrev) d.JumpBufferTimer = JumpBufferTime;
            else d.JumpBufferTimer = MathF.Max(0, d.JumpBufferTimer - FixedDt);

            if (d.JumpBufferTimer > 0 && d.CoyoteTimer > 0)
            {
                d.Vy = JumpVel; d.OnGround = false; d.CoyoteTimer = 0; d.JumpBufferTimer = 0;
                d.ScaleX = 0.76f; d.ScaleY = 1.30f; SoundFx.PlayJump();
            }
            if (!jumpHeld && d.JumpHeldPrev && d.Vy < -240f) d.Vy *= 0.58f;
            d.JumpHeldPrev = jumpHeld;
            d.Vy = MathF.Min(980f, d.Vy + Gravity * FixedDt);

            var dogSolids = new List<Box>(solids);
            foreach (var lg in _world.LaserGates) if (!_world.Buttons.Any(b => b.Id == lg.DisabledBy && b.Pressed) && d.Id != lg.AllowedId) dogSolids.Add(lg);

            float prevVy = d.Vy;
            d.OnGround = false;
            d.X += d.Vx * FixedDt;
            foreach (var s in dogSolids) if (d.Overlaps(s)) { d.X = d.Vx > 0 ? s.X - d.W : s.X + s.W; d.Vx = 0; }
            d.Y += d.Vy * FixedDt;
            foreach (var s in dogSolids)
            {
                if (!d.Overlaps(s)) continue;
                if (d.Vy > 0)
                {
                    d.Y = s.Y - d.H; d.Vy = 0; d.OnGround = true;
                    if (s.CrumbleRef != null && s.CrumbleRef.State == "idle") { s.CrumbleRef.State = "shaking"; s.CrumbleRef.Timer = 0.72f; SoundFx.PlayCrumble(); }
                }
                else if (d.Vy < 0) { d.Y = s.Y + s.H; d.Vy = 0; if (s.CeilingSpikes) RespawnSingle(d, true); }
            }

            // Fix #6: See-Saw gentle slope sliding
            foreach (var sw in _world.SeeSaws)
            {
                float relX = (d.X + d.W * 0.5f) - sw.Cx;
                if (MathF.Abs(relX) <= sw.W * 0.5f)
                {
                    float py = sw.Cy + MathF.Tan(sw.Angle) * relX;
                    if (d.Vy >= 0 && d.Y + d.H >= py - 8 && d.Y + d.H <= py + 18)
                    {
                        d.Y = py - d.H; d.Vy = 0; d.OnGround = true;
                        sw.AngVel += (relX / (sw.W * 0.5f)) * 1.9f * FixedDt;
                        d.X += MathF.Sin(sw.Angle) * 85f * FixedDt;
                    }
                }
            }

            if (d.OnGround && !d.WasOnGround && prevVy > 180f) { d.ScaleX = 1.28f; d.ScaleY = 0.74f; SoundFx.PlayLand(); }
            d.WasOnGround = d.OnGround;
            d.ScaleX += (1f - d.ScaleX) * 0.22f; d.ScaleY += (1f - d.ScaleY) * 0.22f;

            if (_world.DarkMode)
            {
                d.LanternR = MathF.Max(78f, d.LanternR - 11f * FixedDt);
                foreach (var t in _world.Torches)
                {
                    float tdx = (d.X + d.W * 0.5f) - t.X, tdy = (d.Y + d.H * 0.5f) - t.Y;
                    if (MathF.Sqrt(tdx * tdx + tdy * tdy) < 42f) d.LanternR = MathF.Min(230f, d.LanternR + 220f * FixedDt);
                }
            }
        }

        // Fix #6: Crates also tilt See-Saws
        foreach (var c in _world.Crates)
            foreach (var sw in _world.SeeSaws)
            {
                float relX = (c.X + c.W * 0.5f) - sw.Cx;
                if (MathF.Abs(relX) <= sw.W * 0.5f)
                {
                    float py = sw.Cy + MathF.Tan(sw.Angle) * relX;
                    if (c.Y + c.H >= py - 8 && c.Y + c.H <= py + 18)
                    {
                        c.Y = py - c.H; c.Vy = 0;
                        sw.AngVel += (relX / (sw.W * 0.5f)) * (c.Heavy ? 3.4f : 2.0f) * FixedDt;
                    }
                }
            }

        foreach (var sw in _world.SeeSaws) { sw.AngVel = (sw.AngVel - sw.Angle * 2.8f * FixedDt) * 0.94f; sw.Angle = Math.Clamp(sw.Angle + sw.AngVel * FixedDt, -0.48f, 0.48f); }

        // Solid Dog-to-Dog collision + 1-on-1 stacking
        for (int pass = 0; pass < 3; pass++)
            for (int i = 0; i < act.Length; i++)
                for (int j = i + 1; j < act.Length; j++)
                {
                    var a = act[i]; var b = act[j]; if (!a.Overlaps(b)) continue;
                    float ox = MathF.Min(a.X + a.W, b.X + b.W) - MathF.Max(a.X, b.X);
                    float oy = MathF.Min(a.Y + a.H, b.Y + b.H) - MathF.Max(a.Y, b.Y);
                    if (oy <= ox + 4f)
                    {
                        if (a.Y + a.H / 2 < b.Y + b.H / 2) { a.Y = b.Y - a.H; if (a.Vy > 0) a.Vy = 0; a.OnGround = true; a.CoyoteTimer = CoyoteTime; if (pass == 0) a.X += b.Vx * FixedDt * 0.94f; }
                        else { b.Y = a.Y - b.H; if (b.Vy > 0) b.Vy = 0; b.OnGround = true; b.CoyoteTimer = CoyoteTime; if (pass == 0) b.X += a.Vx * FixedDt * 0.94f; }
                    }
                    else { float push = ox / 2f + 0.2f; if (a.X < b.X) { a.X -= push; b.X += push; } else { a.X += push; b.X -= push; } }
                }

        foreach (var c in _world.Crates)
        {
            c.Vy = MathF.Min(900f, c.Vy + Gravity * FixedDt);
            int pr = 0, pl = 0;
            foreach (var d in act)
            {
                if (!d.Overlaps(c)) continue;
                if (d.Vy >= 0 && d.Y + d.H - d.Vy * FixedDt <= c.Y + 14) { d.Y = c.Y - d.H; d.Vy = 0; d.OnGround = true; d.CoyoteTimer = CoyoteTime; }
                else if (d.X < c.X) { pr++; d.X = c.X - d.W; } else { pl++; d.X = c.X + c.W; }
            }
            int need = (c.Heavy && ActivePlayerCount >= 2) ? 2 : 1;
            if (pr >= need) c.Vx = MathF.Max(c.Vx, 125f);
            if (pl >= need) c.Vx = MathF.Min(c.Vx, -125f);
            c.X += c.Vx * FixedDt; foreach (var s in solids) if (c.Overlaps(s)) { c.X = c.Vx > 0 ? s.X - c.W : s.X + s.W; c.Vx = 0; }
            c.Y += c.Vy * FixedDt; foreach (var s in solids) if (c.Overlaps(s)) { c.Y = c.Vy > 0 ? s.Y - c.H : s.Y + s.H; c.Vy = 0; }
            c.Vx *= 0.82f; if (c.Y > 700) { c.X = c.StartX; c.Y = c.StartY; c.Vx = 0; c.Vy = 0; }
        }

        foreach (var cv in _world.Conveyors) { var z = new Box { X = cv.X, Y = cv.Y - 6, W = cv.W, H = cv.H + 6 }; foreach (var d in act) if (d.OnGround && d.Overlaps(z)) d.X += cv.BeltSpeed * FixedDt; foreach (var c in _world.Crates) if (c.Overlaps(z)) c.X += cv.BeltSpeed * FixedDt; }
        foreach (var sp in _world.Springs) { sp.BounceAnim = MathF.Max(0, sp.BounceAnim - FixedDt * 4f); foreach (var d in act) if (d.Overlaps(sp) && d.Vy >= -50) { d.Vy = sp.Power; d.OnGround = false; sp.BounceAnim = 1f; SoundFx.PlaySpring(); OnHaptic?.Invoke(d.Id, "bump"); } }

        foreach (var t in _world.Turrets) { t.Cooldown -= FixedDt; if (t.Cooldown <= 0) { t.Cooldown = t.Interval; SoundFx.PlayShoot(); _world.Orbs.Add(new EnergyOrb { X = t.X, Y = t.Y, Vx = t.Dir * 265f, R = 9f, Color = Color.ParseColor("#FF006E"), Life = 4.5f }); } }

        // Fix #4: Rift Creature 0.35s wind-up telegraph + body contact hazard (with safe head bounce)
        foreach (var cr in _world.Creatures)
        {
            cr.X += cr.Dir * cr.Speed * FixedDt; if (cr.X <= cr.MinX) { cr.X = cr.MinX; cr.Dir = 1; } if (cr.X >= cr.MaxX) { cr.X = cr.MaxX; cr.Dir = -1; }
            cr.Cooldown -= FixedDt;
            if (cr.Cooldown <= 0.35f && cr.Cooldown > 0) cr.Windup = (0.35f - cr.Cooldown) / 0.35f;
            else cr.Windup = 0f;
            if (cr.Cooldown <= 0)
            {
                cr.Cooldown = 2.0f; cr.Windup = 0f;
                SoundFx.PlayShoot();
                var target = act.OrderBy(p => MathF.Abs(p.X - cr.X)).First();
                float dir = target.X < cr.X ? -1f : 1f;
                _world.Orbs.Add(new EnergyOrb { X = cr.X, Y = cr.Y - 8, Vx = dir * 210f, Vy = -290f, R = 10f, Color = cr.OrbColor, CoreColor = cr.OrbCoreColor, Kind = cr.Kind, Gravity = true, Life = 3.6f });
            }
            var cb = new Box { X = cr.X - 18, Y = cr.Y - 18, W = 36, H = 36 };
            foreach (var d in act)
            {
                if (!d.Overlaps(cb)) continue;
                if (d.Vy > 0 && d.Y + d.H - d.Vy * FixedDt <= cr.Y - 4)
                {
                    d.Vy = -500f; d.OnGround = false; SoundFx.PlaySpring(); OnHaptic?.Invoke(d.Id, "bump");
                }
                else RespawnSingle(d, true);
            }
        }

        for (int i = _world.Orbs.Count - 1; i >= 0; i--)
        {
            var o = _world.Orbs[i]; o.Life -= FixedDt; o.X += o.Vx * FixedDt; o.Y += o.Vy * FixedDt; if (o.Gravity) o.Vy += 680f * FixedDt;
            if (o.Life <= 0 || o.Y > 760) { _world.Orbs.RemoveAt(i); continue; }
            var ob = new Box { X = o.X - o.R, Y = o.Y - o.R, W = o.R * 2, H = o.R * 2 };
            foreach (var d in act) if (d.Overlaps(ob)) RespawnSingle(d, true);
        }

        // Fix #5: Rising Lava 1.5s grace delay
        if (_world.RisingLava != null)
        {
            var rl = _world.RisingLava;
            if (!rl.Active && act.Any(d => d.X >= rl.TriggerX && d.X <= rl.EndX)) { rl.Active = true; rl.GraceTimer = 1.5f; }
            if (rl.Active)
            {
                if (rl.GraceTimer > 0) rl.GraceTimer = MathF.Max(0, rl.GraceTimer - FixedDt);
                else rl.Y = MathF.Max(rl.MinY, rl.Y - rl.Speed * FixedDt);
            }
            foreach (var d in act) if (d.Overlaps(rl)) RespawnSingle(d, true);
        }

        foreach (var sp in _world.Sparks) { sp.X += sp.Dir * sp.Speed * FixedDt; if (sp.X <= sp.MinX) { sp.X = sp.MinX; sp.Dir = 1; } if (sp.X >= sp.MaxX) { sp.X = sp.MaxX; sp.Dir = -1; } var sb = sp.AsBox(); foreach (var d in act) if (d.Overlaps(sb)) RespawnSingle(d, true); }

        foreach (var f in _world.Fragments)
        {
            if (f.Collected) continue;
            var fb = new Box { X = f.X - 16, Y = f.Y - 16, W = 32, H = 32 };
            foreach (var d in act)
            {
                if (!d.Overlaps(fb)) continue;
                if (d.HasFragment)
                {
                    if (d.FragDenyTimer <= 0.1f) { d.FragDenyTimer = 1.1f; SoundFx.PlayTick(); }
                    continue;
                }
                f.Collected = true;
                d.HasFragment = true;
                d.SparkleTimer = 1.0f;
                _hitstopTimer = 0.06f;
                TriggerFlash(Color.ParseColor("#FFD166"), 0.25f);
                SpawnBurst(f.X, f.Y, Color.ParseColor("#FFD166"), 14, false);
                SoundFx.PlayKey();
                OnHaptic?.Invoke(d.Id, "bump");
                break;
            }
        }

        // Fix #2: Lock Return Void until all N fragments are collected!
        if (_world.ReturnVoid != null)
        {
            bool allFrags = _world.Fragments.All(f => f.Collected);
            foreach (var d in act)
            {
                if (d.Overlaps(_world.ReturnVoid) && d.Y > _world.ReturnVoid.Y + 30)
                {
                    if (allFrags) { ReturnToMainWorld(grantKeyIfComplete: true); return; }
                    else RespawnSingle(d, true);
                }
            }
        }

        foreach (var d in act) if (d.Y > 760) RespawnSingle(d, true);
        var (curW, _) = GetViewMetrics();
        if (act.Length > 1)
            foreach (var d in act) d.X = Math.Clamp(d.X, _cameraX + 8, _cameraX + curW - d.W - 8);
        else if (act.Length == 1)
            act[0].X = MathF.Max(4f, act[0].X);
        foreach (var d in act)
        {
            var curCp = _world.Id == "main" ? d.MainCheckpoint : d.DimCheckpoint;
            foreach (var cp in _world.Checkpoints)
            {
                if (d.X >= cp.X && (curCp == null || cp.Zone > curCp.Zone))
                {
                    if (_world.Id == "main") d.MainCheckpoint = cp; else d.DimCheckpoint = cp;
                    curCp = cp;
                    SoundFx.PlayCheckpoint();
                }
            }
        }

        if (_world.Id == "main" && _gateCooldown <= 0)
        {
            foreach (var g in _world.DimGates)
            {
                if (_dimKeys[g.Id]) continue;
                if (act.Any(d => d.Overlaps(g))) { PausedForPrompt = true; OnDimensionGateReached?.Invoke(g, ActivePlayerCount); break; }
            }
        }

        if (_world.GoalArea != null && _dimKeys["red"] && _dimKeys["blue"] && _dimKeys["violet"] && act.All(d => d.Overlaps(_world.GoalArea)))
        {
            _goalHold += FixedDt;
            if (_goalHold >= 1.25f) { GameRunning = false; SoundFx.PlayWin(); OnHaptic?.Invoke(-1, "win"); OnStageCleared?.Invoke(); }
        }
        else _goalHold = MathF.Max(0, _goalHold - FixedDt * 2f);

        var (tx, ty) = ComputeCameraTarget();
        _cameraX += (tx - _cameraX) * 0.14f; _cameraY += (ty - _cameraY) * 0.12f;
    }

    public override bool OnTouchEvent(MotionEvent? e)
    {
        if (e == null || !GameRunning || PausedForPrompt) return false;
        var act = e.ActionMasked;
        if (act == MotionEventActions.Down || act == MotionEventActions.PointerDown)
        {
            float tx = e.GetX(e.ActionIndex), ty = e.GetY(e.ActionIndex);
            if (_btnPause.Contains(tx, ty)) { PausedForPrompt = true; OnOpenPause?.Invoke(); return true; }
            if (_btnRespawn.Contains(tx, ty)) { RespawnAll(); return true; }
            if (_btnSfx.Contains(tx, ty)) { SoundFx.Muted = !SoundFx.Muted; Invalidate(); return true; }
            if (_btnBgm.Contains(tx, ty)) { MusicPlayer.Toggle(); Invalidate(); return true; }
            if (SoloMode && ActivePlayerCount == 2 && _btnSwitch.Contains(tx, ty)) { ActiveSoloDog = (ActiveSoloDog + 1) % 2; SoundFx.PlayButton(); Invalidate(); return true; }
        }
        if (!SoloMode) return true;
        int upIdx = (act == MotionEventActions.Up || act == MotionEventActions.PointerUp || act == MotionEventActions.Cancel) ? e.ActionIndex : -1;
        bool l = false, r = false, j = false, g = false;
        for (int i = 0; i < e.PointerCount; i++) { if (i == upIdx) continue; float x = e.GetX(i), y = e.GetY(i); if (_btnLeft.Contains(x, y)) l = true; if (_btnRight.Contains(x, y)) r = true; if (_btnJump.Contains(x, y)) j = true; if (_btnGrab.Contains(x, y)) g = true; }
        _tLeft = l; _tRight = r; _tJump = j; _tGrab = g;
        return true;
    }

    protected override void OnDraw(Canvas canvas)
    {
        base.OnDraw(canvas);
        GetViewMetrics();

        using var sky = new LinearGradient(0, 0, 0, Height, new[] { _world.SkyTop.ToArgb(), _world.SkyMid.ToArgb(), _world.SkyBot.ToArgb() }, null, Shader.TileMode.Clamp!);
        _fill.SetShader(sky); canvas.DrawRect(0, 0, Width, Height, _fill); _fill.SetShader(null);

        // Fix #8 & #11: Parallax scenery & Dimension Atmospheres
        DrawBackgroundAtmosphere(canvas);

        canvas.Save();
        if (_shakeTime > 0) canvas.Translate(((float)_rng.NextDouble() * 2 - 1) * _shakeMag, ((float)_rng.NextDouble() * 2 - 1) * _shakeMag);
        canvas.Scale(_viewScale, _viewScale);
        canvas.Translate(-_cameraX, -_cameraY);

        foreach (var rz in _world.ReverseZones)
        {
            _fill.Color = Color.Argb(55, 168, 85, 247); canvas.DrawRect(rz.X, rz.Y, rz.X + rz.W, rz.Y + rz.H, _fill);
            _text.Color = Color.ParseColor("#F0ABFC"); _text.TextSize = 14f;
            canvas.DrawText("◀ REVERSE ▶", rz.X + rz.W * 0.5f, rz.Y + 24f, _text);
        }

        // Fix #8: Wind Zone animated streaks
        foreach (var wz in _world.WindZones)
        {
            bool gust = MathF.Sin(_time * (MathF.PI * 2f / wz.Period)) > 0.15f;
            _fill.Color = Color.Argb(gust ? 50 : 18, 224, 242, 254);
            canvas.DrawRect(wz.X, wz.Y, wz.X + wz.W, wz.Y + wz.H, _fill);
            if (gust)
            {
                _stroke.Color = Color.Argb(150, 224, 242, 254);
                for (int i = 0; i < 6; i++)
                {
                    float sy = wz.Y + 30 + i * 52;
                    float sx = wz.X + wz.W - ((_time * 340f + i * 45f) % wz.W);
                    canvas.DrawLine(sx, sy, sx - 36f, sy, _stroke);
                }
            }
        }

        foreach (var s in _world.Solids)
        {
            _fill.Color = s.FillColor; canvas.DrawRoundRect(s.X, s.Y, s.X + s.W, s.Y + s.H, 7, 7, _fill);
            if (_world.BlockGlow.HasValue)
            {
                var gl = _world.BlockGlow.Value;
                _stroke.Color = gl; canvas.DrawRoundRect(s.X, s.Y, s.X + s.W, s.Y + s.H, 7, 7, _stroke);
                _fill.Color = Color.Argb(75, gl.R, gl.G, gl.B);
                for (float bx = s.X + 14; bx < s.X + s.W - 14; bx += 34) canvas.DrawRect(bx, s.Y + 14, bx + 16, s.Y + 18, _fill);
            }
            if (s.BarcodeColor.HasValue)
            {
                for (float bx = s.X + 6; bx < s.X + s.W - 8; bx += 12)
                {
                    _fill.Color = (((int)(bx / 12)) % 2 == 0) ? s.BarcodeColor.Value : Color.White;
                    canvas.DrawRect(bx, s.Y + 2, bx + 7, s.Y + 10, _fill);
                }
            }
            else
            {
                _fill.Color = s.IsIce ? Color.ParseColor("#E0F2FE") : (_world.BlockGlow ?? Color.ParseColor("#80ED99"));
                canvas.DrawRect(s.X + 2, s.Y + 2, s.X + s.W - 2, s.Y + 9, _fill);
            }
            // Fix #8: Ceiling spike triangles
            if (s.CeilingSpikes)
            {
                _fill.Color = Color.ParseColor("#FF2A54");
                for (float sx = s.X + 6; sx < s.X + s.W - 10; sx += 16)
                {
                    using var tri = new Android.Graphics.Path();
                    tri.MoveTo(sx, s.Y + s.H); tri.LineTo(sx + 14, s.Y + s.H); tri.LineTo(sx + 7, s.Y + s.H + 14); tri.Close();
                    canvas.DrawPath(tri, _fill);
                }
            }
        }

        // Fix #8: Torches with flickering flames
        foreach (var t in _world.Torches)
        {
            _fill.Color = Color.ParseColor("#78350F"); canvas.DrawRect(t.X - 4, t.Y, t.X + 4, t.Y + 34, _fill);
            float fl = 9f + MathF.Sin(_time * 18f + t.X) * 2.5f;
            _fill.Color = Color.ParseColor("#FB923C"); canvas.DrawCircle(t.X, t.Y - 4, fl, _fill);
            _fill.Color = Color.ParseColor("#FEF08A"); canvas.DrawCircle(t.X, t.Y - 6, fl * 0.55f, _fill);
        }

        foreach (var cr in _world.Crumbles)
        {
            if (cr.State == "fallen") continue;
            float jx = cr.State == "shaking" ? MathF.Sin(_time * 60f) * 3f : 0f;
            _fill.Color = cr.State == "shaking" ? Color.ParseColor("#EF4444") : Color.ParseColor("#94A3B8");
            canvas.DrawRoundRect(cr.X + jx, cr.Y, cr.X + cr.W + jx, cr.Y + cr.H, 5, 5, _fill);
        }

        // Fix #3: Rhythm Toggle Blocks 0.4s rapid blink telegraph
        int bp = ((int)(_time / 2f)) % 2;
        float remBeat = 2f - (_time % 2f);
        bool blinkWarn = remBeat < 0.4f && ((int)(_time * 22f) % 2 == 0);
        foreach (var tg in _world.Toggles)
        {
            bool activeB = tg.Phase == bp;
            var col = tg.Phase == 0 ? Color.ParseColor("#FF2A54") : Color.ParseColor("#38BDF8");
            int alpha = activeB ? (blinkWarn ? 140 : 255) : 65;
            _fill.Color = Color.Argb(alpha, col.R, col.G, col.B);
            canvas.DrawRoundRect(tg.X, tg.Y, tg.X + tg.W, tg.Y + tg.H, 6, 6, _fill);
        }

        // Fix #7: Laser Gates with blinking warning during final 1.2s of timed button
        foreach (var lg in _world.LaserGates)
        {
            var btn = _world.Buttons.FirstOrDefault(b => b.Id == lg.DisabledBy);
            bool disabled = btn != null && btn.Pressed;
            bool warnBlink = disabled && btn != null && btn.Timer < 1.2f && ((int)(_time * 16f) % 2 == 0);
            if (!disabled || warnBlink)
            {
                _fill.Color = warnBlink ? Color.Argb(130, 255, 209, 102) : Color.Argb(220, 255, 77, 90);
                canvas.DrawRect(lg.X, lg.Y, lg.X + lg.W, lg.Y + lg.H, _fill);
            }
        }

        foreach (var sw in _world.SeeSaws) { canvas.Save(); canvas.Translate(sw.Cx, sw.Cy); canvas.Rotate(sw.Angle * 57.3f); _fill.Color = Color.ParseColor("#F97316"); canvas.DrawRoundRect(-sw.W / 2, -9, sw.W / 2, 9, 6, 6, _fill); canvas.Restore(); }
        foreach (var sp in _world.Springs) { _fill.Color = Color.ParseColor("#06D6A0"); canvas.DrawRoundRect(sp.X, sp.Y - sp.BounceAnim * 8, sp.X + sp.W, sp.Y + 10, 5, 5, _fill); }
        foreach (var b in _world.Buttons)
        {
            _fill.Color = b.Pressed ? Color.ParseColor("#06D6A0") : b.FillColor;
            canvas.DrawRect(b.X, b.Y + (b.Pressed ? 7 : 0), b.X + b.W, b.Y + b.H, _fill);
            // Fix #7: Timed button live countdown
            if (b.HoldDuration > 0 && b.Timer > 0)
            {
                _text.Color = Color.ParseColor("#FEF08A"); _text.TextSize = 13f;
                canvas.DrawText($"{b.Timer:0.0}s", b.X + b.W * 0.5f, b.Y - 8f, _text);
            }
        }
        foreach (var dr in _world.Doors) { _fill.Color = dr.FillColor; canvas.DrawRoundRect(dr.X, dr.Y, dr.X + dr.W, dr.Y + dr.H, 6, 6, _fill); }
        foreach (var sg in _world.SkyGates)
        {
            bool unlocked = _dimKeys.TryGetValue(sg.KeyId, out bool u) && u;
            float gateBottom = 580f - sg.OpenOffset;
            _fill.Color = unlocked ? Color.Argb(65, 6, 214, 160) : Color.Argb(60, sg.GateColor.R, sg.GateColor.G, sg.GateColor.B);
            canvas.DrawRect(sg.X - 10, -2400, sg.X + sg.W + 10, 580f, _fill);
            _fill.Color = Color.ParseColor("#1E1B4B");
            canvas.DrawRect(sg.X, -2400, sg.X + sg.W, gateBottom, _fill);
            _stroke.Color = unlocked ? Color.ParseColor("#06D6A0") : sg.GateColor;
            canvas.DrawRect(sg.X, -2400, sg.X + sg.W, gateBottom, _stroke);
            _fill.Color = unlocked ? Color.ParseColor("#06D6A0") : sg.GateColor;
            canvas.DrawRect(sg.X + 8, -2400, sg.X + 14, gateBottom, _fill);
            canvas.DrawRect(sg.X + sg.W - 14, -2400, sg.X + sg.W - 8, gateBottom, _fill);
            for (float ry = gateBottom - 50f; ry > -1400f; ry -= 95f)
                canvas.DrawRect(sg.X + 18, ry, sg.X + sg.W - 18, ry + 7, _fill);
            _fill.Color = unlocked ? Color.ParseColor("#06D6A0") : Color.ParseColor("#334155");
            canvas.DrawCircle(sg.X + sg.W * 0.5f, gateBottom - 140f, 16f, _fill);
            _fill.Color = Color.Argb(225, 15, 23, 42);
            canvas.DrawRoundRect(sg.X - 76, gateBottom - 220, sg.X + sg.W + 76, gateBottom - 178, 10, 10, _fill);
            _text.Color = unlocked ? Color.ParseColor("#06D6A0") : Color.ParseColor("#FFD166"); _text.TextSize = 11f;
            canvas.DrawText(unlocked ? $"{sg.Title} UNLOCKED!" : $"{sg.Title} — LOCKED", sg.X + sg.W * 0.5f, gateBottom - 202, _text);
            _text.Color = Color.White; _text.TextSize = 9.5f;
            canvas.DrawText(unlocked ? "PROCEED FORWARD →" : $"COLLECT {sg.KeyId.ToUpper()} DIMENSION KEY", sg.X + sg.W * 0.5f, gateBottom - 187, _text);
        }

        foreach (var c in _world.Crates) { _fill.Color = c.Heavy ? Color.ParseColor("#475569") : Color.ParseColor("#BC6C25"); canvas.DrawRoundRect(c.X, c.Y, c.X + c.W, c.Y + c.H, 6, 6, _fill); }

        foreach (var sb in _world.SignBoards)
        {
            _fill.Color = Color.ParseColor("#78350F");
            canvas.DrawRect(sb.X + 28, sb.Y + sb.H, sb.X + 40, sb.Y + sb.H + 42, _fill);
            canvas.DrawRect(sb.X + sb.W - 40, sb.Y + sb.H, sb.X + sb.W - 28, sb.Y + sb.H + 42, _fill);
            _fill.Color = Color.ParseColor("#1E1B4B");
            canvas.DrawRoundRect(sb.X, sb.Y, sb.X + sb.W, sb.Y + sb.H, 10, 10, _fill);
            _stroke.Color = Color.ParseColor("#FFD166");
            canvas.DrawRoundRect(sb.X, sb.Y, sb.X + sb.W, sb.Y + sb.H, 10, 10, _stroke);
            _text.Color = Color.ParseColor("#FFD166"); _text.TextSize = 12f;
            canvas.DrawText(sb.Title, sb.X + sb.W * 0.5f, sb.Y + 20f, _text);
            _text.Color = Color.White; _text.TextSize = 10f;
            canvas.DrawText(sb.Line1, sb.X + sb.W * 0.5f, sb.Y + 39f, _text);
            canvas.DrawText(sb.Line2, sb.X + sb.W * 0.5f, sb.Y + 55f, _text);
            _text.Color = Color.ParseColor("#38BDF8");
            canvas.DrawText(sb.Line3, sb.X + sb.W * 0.5f, sb.Y + 73f, _text);
        }

        // Fix #8: Massive Ornate Decorated Dimension Gates with Crowned Pillars
        foreach (var g in _world.DimGates)
        {
            _fill.Color = g.DarkColor;
            canvas.DrawRect(g.X - 10, g.Y + 20, g.X + 8, g.Y + g.H, _fill);
            canvas.DrawRect(g.X + g.W - 8, g.Y + 20, g.X + g.W + 10, g.Y + g.H, _fill);
            canvas.DrawRoundRect(g.X, g.Y, g.X + g.W, g.Y + g.H, 55, 55, _fill);
            _stroke.Color = g.GlowColor;
            canvas.DrawRoundRect(g.X, g.Y, g.X + g.W, g.Y + g.H, 55, 55, _stroke);
            _fill.Color = Color.ParseColor("#FFD166");
            canvas.DrawCircle(g.X + g.W * 0.5f, g.Y + 6, 8f, _fill);
            _fill.Color = _dimKeys[g.Id] ? Color.ParseColor("#06D6A0") : g.GlowColor;
            canvas.DrawOval(g.X + 20, g.Y + 26, g.X + g.W - 20, g.Y + g.H - 12, _fill);
            _text.Color = Color.White; _text.TextSize = 13f;
            canvas.DrawText(_dimKeys[g.Id] ? $"{g.Title} ✓" : g.Title, g.X + g.W / 2, g.Y - 12, _text);
        }

        if (_world.RisingLava != null)
        {
            var rl = _world.RisingLava;
            _fill.Color = Color.ParseColor("#FF4D00");
            canvas.DrawRect(rl.X, rl.Y, rl.X + rl.W, rl.Y + rl.H, _fill);
            if (rl.Active && rl.GraceTimer > 0)
            {
                _text.Color = Color.ParseColor("#FEF08A"); _text.TextSize = 16f;
                canvas.DrawText($"LAVA RISING IN {rl.GraceTimer:0.0}s!", rl.X + rl.W * 0.5f, rl.Y - 14f, _text);
            }
        }

        // 3 Distinct Detailed Dimension Monsters (Magma Demon, Frost Golem, Shadow Wraith)
        foreach (var cr in _world.Creatures)
        {
            float bob = MathF.Sin(_time * 7f + cr.X * 0.05f) * 4f;
            float sc = 1f + cr.Windup * 0.25f;
            float wing = MathF.Sin(_time * 16f + cr.X) * 6f;
            canvas.Save();
            canvas.Translate(cr.X, cr.Y + bob);
            canvas.Scale(cr.Dir * sc, sc);
            if (cr.Kind == "frost_golem")
            {
                _fill.Color = cr.Windup > 0.55f ? Color.ParseColor("#E0F2FE") : Color.ParseColor("#0C4A6E");
                using var body = new Android.Graphics.Path();
                body.MoveTo(-18, -14); body.LineTo(-24, 4); body.LineTo(-14, 20); body.LineTo(14, 20); body.LineTo(24, 4); body.LineTo(18, -14); body.LineTo(0, -24); body.Close();
                canvas.DrawPath(body, _fill);
                _stroke.Color = Color.ParseColor("#7DD3FC"); canvas.DrawPath(body, _stroke);
                _fill.Color = Color.ParseColor("#BAE6FD");
                using var crown = new Android.Graphics.Path();
                crown.MoveTo(-12, -17); crown.LineTo(0, -33); crown.LineTo(12, -17); crown.Close();
                canvas.DrawPath(crown, _fill);
                _fill.Color = Color.ParseColor("#38BDF8"); canvas.DrawCircle(0, 8, 6.5f, _fill);
                _fill.Color = Color.ParseColor("#E0F2FE"); canvas.DrawRect(-10, -10, -3, -6, _fill); canvas.DrawRect(3, -10, 10, -6, _fill);
            }
            else if (cr.Kind == "void_wraith")
            {
                _fill.Color = cr.Windup > 0.55f ? Color.ParseColor("#581C87") : Color.ParseColor("#1E093A");
                using var cloak = new Android.Graphics.Path();
                cloak.MoveTo(0, -28); cloak.LineTo(20, -4); cloak.LineTo(16, 20 + wing * 0.4f);
                cloak.LineTo(0, 13); cloak.LineTo(-16, 20 - wing * 0.4f); cloak.LineTo(-20, -4); cloak.Close();
                canvas.DrawPath(cloak, _fill);
                _stroke.Color = Color.ParseColor("#E879F9"); canvas.DrawPath(cloak, _stroke);
                _fill.Color = Color.ParseColor("#090114"); canvas.DrawOval(-11, -15, 11, 3, _fill);
                _fill.Color = Color.ParseColor("#F0ABFC"); canvas.DrawOval(-6, -11, 8, -1, _fill);
                _fill.Color = Color.ParseColor("#090114"); canvas.DrawOval(0, -10, 5, -2, _fill);
            }
            else
            {
                _fill.Color = Color.ParseColor("#991B1B");
                using var lw = new Android.Graphics.Path(); lw.MoveTo(-14, -4); lw.LineTo(-32, -16 + wing); lw.LineTo(-24, 6); lw.Close(); canvas.DrawPath(lw, _fill);
                using var rw = new Android.Graphics.Path(); rw.MoveTo(14, -4); rw.LineTo(32, -16 + wing); rw.LineTo(24, 6); rw.Close(); canvas.DrawPath(rw, _fill);
                _fill.Color = cr.Windup > 0.55f ? Color.ParseColor("#FB923C") : Color.ParseColor("#450A0A");
                canvas.DrawCircle(0, 0, 20f, _fill);
                _stroke.Color = Color.ParseColor("#FF2A54"); canvas.DrawCircle(0, 0, 20f, _stroke);
                _fill.Color = Color.ParseColor("#FF2A54");
                using var lh = new Android.Graphics.Path(); lh.MoveTo(-12, -14); lh.LineTo(-22, -30); lh.LineTo(-4, -18); lh.Close(); canvas.DrawPath(lh, _fill);
                using var rh = new Android.Graphics.Path(); rh.MoveTo(12, -14); rh.LineTo(22, -30); rh.LineTo(4, -18); rh.Close(); canvas.DrawPath(rh, _fill);
                _fill.Color = Color.ParseColor("#FEF08A"); canvas.DrawRect(-10, -7, -3, -2, _fill); canvas.DrawRect(3, -7, 10, -2, _fill);
                _fill.Color = Color.White; canvas.DrawRect(-6, 5, -3, 9, _fill); canvas.DrawRect(3, 5, 6, 9, _fill);
            }
            canvas.Restore();
        }
        foreach (var o in _world.Orbs)
        {
            _fill.Color = o.Color; canvas.DrawCircle(o.X, o.Y, o.R, _fill);
            _fill.Color = o.CoreColor; canvas.DrawCircle(o.X, o.Y, o.R * 0.48f, _fill);
        }
        foreach (var sp in _world.Sparks) { _fill.Color = Color.ParseColor("#FF006E"); canvas.DrawCircle(sp.X, sp.Y, sp.R, _fill); }
        foreach (var f in _world.Fragments) if (!f.Collected) { _fill.Color = Color.ParseColor("#FFD166"); canvas.DrawCircle(f.X, f.Y + MathF.Sin(_time * 5 + f.Id) * 5f, 11f, _fill); }

        // Fix #2: Return Void shows LOCKED (X/N) until all fragments collected
        if (_world.ReturnVoid != null)
        {
            var rv = _world.ReturnVoid;
            int got = _world.Fragments.Count(f => f.Collected), need = _world.Fragments.Count;
            bool unlocked = got >= need;
            _fill.Color = unlocked
                ? Color.Argb(135, _world.ReturnVoidColor.R, _world.ReturnVoidColor.G, _world.ReturnVoidColor.B)
                : Color.Argb(90, 71, 85, 105);
            canvas.DrawRect(rv.X, rv.Y, rv.X + rv.W, rv.Y + rv.H, _fill);
            _text.Color = unlocked ? Color.White : Color.ParseColor("#CBD5E1");
            _text.TextSize = 16f;
            canvas.DrawText(unlocked ? "▼ JUMP HERE ▼" : $"LOCKED ({got}/{need})", rv.X + rv.W / 2, rv.Y + 36, _text);
        }

        if (_world.GoalArea != null)
        {
            var g = _world.GoalArea; bool ok = _dimKeys["red"] && _dimKeys["blue"] && _dimKeys["violet"];
            _fill.Color = ok ? Color.Argb(95, 6, 214, 160) : Color.Argb(75, 255, 209, 102);
            canvas.DrawRoundRect(g.X, g.Y, g.X + g.W, g.Y + g.H, 14, 14, _fill);
            _text.Color = Color.White; _text.TextSize = 15f;
            canvas.DrawText(ok ? "GRAND GOAL UNLOCKED!" : "3 DIMENSION KEYS NEEDED", g.X + g.W / 2, g.Y + 34, _text);
        }

        foreach (var p in _particles)
        {
            int a = (int)(Math.Clamp(p.Life / p.MaxLife, 0, 1) * 255);
            _fill.Color = Color.Argb(a, p.Color.R, p.Color.G, p.Color.B);
            canvas.DrawCircle(p.X, p.Y, p.Size, _fill);
        }

        var active = _dogs.Take(ActivePlayerCount).ToArray();
        foreach (var d in active)
        {
            string nm = Inputs[d.Id].PlayerName;
            d.DisplayName = string.IsNullOrWhiteSpace(nm) ? $"P{d.Id + 1}" : (d.Id == 0 && !SoloMode ? $"👑 {nm}" : nm);
            PixelDogRenderer.DrawDog(canvas, d, _time, SoloMode && d.Id == ActiveSoloDog, _world.Id);
        }

        if (_world.DarkMode)
        {
            int layer = canvas.SaveLayer(_cameraX - 40, _cameraY - 40, _cameraX + Width / _viewScale + 40, _cameraY + Height / _viewScale + 40, null);
            _fill.Color = Color.Argb(228, 8, 2, 22);
            canvas.DrawRect(_cameraX - 40, _cameraY - 40, _cameraX + Width / _viewScale + 40, _cameraY + Height / _viewScale + 40, _fill);
            using var cp = new Paint(PaintFlags.AntiAlias);
            cp.SetXfermode(new PorterDuffXfermode(PorterDuff.Mode.DstOut!));
            foreach (var d in active)
            {
                float lx = d.X + d.W * 0.5f, ly = d.Y + d.H * 0.5f;
                using var gr = new RadialGradient(lx, ly, d.LanternR, new[] { Color.Argb(255, 0, 0, 0).ToArgb(), Color.Argb(0, 0, 0, 0).ToArgb() }, null, Shader.TileMode.Clamp!);
                cp.SetShader(gr); canvas.DrawCircle(lx, ly, d.LanternR, cp);
            }
            canvas.RestoreToCount(layer);
        }

        canvas.Restore();

        // Fix #10: Screen Flash overlay
        if (_flashAlpha > 0.01f)
        {
            _fill.Color = Color.Argb((int)(_flashAlpha * 255), _flashColor.R, _flashColor.G, _flashColor.B);
            canvas.DrawRect(0, 0, Width, Height, _fill);
        }

        if (GameRunning)
        {
            DrawPill(canvas, _btnPause, "PAUSE", false, "#1E293B", "#334155");
            DrawPill(canvas, _btnRespawn, "RESPAWN", false, "#991B1B", "#DC2626");
            DrawPill(canvas, _btnBgm, MusicPlayer.Enabled ? "BGM ON" : "BGM OFF", false, "#4C1D95", "#6D28D9");
            DrawPill(canvas, _btnSfx, SoundFx.Muted ? "SFX OFF" : "SFX ON", false, "#1E293B", "#334155");
            DrawProgressMiniBar(canvas, active);
            if (SoloMode)
            {
                DrawPill(canvas, _btnLeft, "◀", _tLeft, "#1E293B", "#3B82F6");
                DrawPill(canvas, _btnRight, "▶", _tRight, "#1E293B", "#3B82F6");
                DrawPill(canvas, _btnGrab, "GRAB", _tGrab, "#B45309", "#F59E0B");
                DrawPill(canvas, _btnJump, "JUMP", _tJump, "#047857", "#10B981");
                if (ActivePlayerCount == 2) DrawPill(canvas, _btnSwitch, $"DOG: P{ActiveSoloDog + 1}", false, "#6D28D9", "#8B5CF6");
            }
        }
    }

    private void DrawBackgroundAtmosphere(Canvas canvas)
    {
        if (_world.Id == "main")
        {
            // Parallax clouds & soft hills
            _fill.Color = Color.Argb(115, 255, 255, 255);
            for (int i = 0; i < 6; i++)
            {
                float cx = ((i * 290f - _cameraX * 0.12f) % (Width + 240f) + Width + 240f) % (Width + 240f) - 120f;
                float cy = 70f + (i % 3) * 44f;
                canvas.DrawOval(cx, cy, cx + 110f, cy + 36f, _fill);
            }
            _fill.Color = Color.Argb(90, 16, 185, 129);
            for (int i = 0; i < 5; i++)
            {
                float hx = ((i * 380f - _cameraX * 0.2f) % (Width + 420f) + Width + 420f) % (Width + 420f) - 210f;
                canvas.DrawOval(hx, Height * 0.65f, hx + 440f, Height * 1.15f, _fill);
            }
        }
        else if (_world.Id == "red")
        {
            // Rising crimson ember shards
            _fill.Color = Color.Argb(135, 255, 80, 60);
            for (int i = 0; i < 22; i++)
            {
                float ex = ((i * 97f + MathF.Sin(_time + i) * 20f) % Width + Width) % Width;
                float ey = Height - ((_time * (55f + (i % 5) * 14f) + i * 73f) % Height);
                canvas.DrawRect(ex, ey, ex + 5f, ey + 9f, _fill);
            }
        }
        else if (_world.Id == "blue")
        {
            // Falling frost crystals
            _fill.Color = Color.Argb(150, 186, 230, 253);
            for (int i = 0; i < 24; i++)
            {
                float fx = ((i * 89f + MathF.Sin(_time * 1.4f + i) * 18f) % Width + Width) % Width;
                float fy = ((_time * (40f + (i % 4) * 12f) + i * 61f) % Height);
                canvas.DrawCircle(fx, fy, 3.2f, _fill);
            }
        }
        else
        {
            // Swirling violet mist rings
            _stroke.Color = Color.Argb(75, 192, 132, 252);
            for (int i = 0; i < 6; i++)
            {
                float vx = ((i * 230f + MathF.Cos(_time * 0.6f + i) * 35f) % Width + Width) % Width;
                float vy = 110f + (i % 3) * 130f + MathF.Sin(_time * 0.8f + i) * 20f;
                canvas.DrawCircle(vx, vy, 34f + (i % 3) * 14f, _stroke);
            }
        }
    }

    // Fix #15: Stage Progress Mini-Bar at top center
    private void DrawProgressMiniBar(Canvas canvas, Dog[] active)
    {
        float barW = Math.Clamp(Width * 0.30f, 180f, 340f);
        float bx = (Width - barW) * 0.5f, by = 22f;
        _fill.Color = Color.Argb(175, 15, 23, 42);
        canvas.DrawRoundRect(bx - 8, by - 10, bx + barW + 8, by + 22, 12, 12, _fill);
        _fill.Color = Color.Argb(130, 148, 163, 184);
        canvas.DrawRect(bx, by + 4, bx + barW, by + 8, _fill);

        float maxLen = _world.Id == "main" ? 10400f : 3450f;
        if (_world.Id == "main")
        {
            foreach (var g in _world.DimGates)
            {
                float gx = bx + Math.Clamp(g.X / maxLen, 0f, 1f) * barW;
                _fill.Color = _dimKeys[g.Id] ? Color.ParseColor("#06D6A0") : g.GlowColor;
                canvas.DrawRect(gx - 3, by - 2, gx + 3, by + 14, _fill);
            }
        }
        foreach (var d in active)
        {
            float px = bx + Math.Clamp(d.X / maxLen, 0f, 1f) * barW;
            _fill.Color = PixelDogRenderer.Palette[d.Id].Main;
            canvas.DrawCircle(px, by + 6, 5.5f, _fill);
        }
    }

    private void DrawPill(Canvas c, RectF r, string text, bool pressed, string idleHex, string activeHex)
    {
        var col = Color.ParseColor(pressed ? activeHex : idleHex);
        _fill.Color = Color.Argb(pressed ? 230 : 175, col.R, col.G, col.B);
        c.DrawRoundRect(r, 18f, 18f, _fill);
        _text.Color = Color.White; _text.TextSize = text.Length <= 2 ? r.Height() * 0.4f : Math.Clamp(r.Height() * 0.26f, 11f, 18f);
        c.DrawText(text, r.CenterX(), r.CenterY() + _text.TextSize * 0.35f, _text);
    }
}

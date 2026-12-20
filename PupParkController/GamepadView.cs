using Android.Content;
using Android.Graphics;
using Android.Views;

namespace PupParkController;

/// <summary>
/// 4 Unique Full-Screen Color Themes (Ruby Red, Electric Blue, Golden Amber, Emerald Green)
/// + Custom Player Name Banner + Exclusive Party Host Controls (START, PAUSE, RESTART, ENTER) for Player 1.
/// </summary>
public class GamepadView : View
{
    public Action<float, bool, bool>? OnStateChanged;
    public Action<string>? OnActionPressed;

    private int _playerId = 0;
    private bool _isHost = false;
    private string _playerLabel = "Connecting...";
    private Color _bgTop = Color.ParseColor("#2B0912");
    private Color _bgBot = Color.ParseColor("#4C0519");
    private Color _accent = Color.ParseColor("#FF4D5A");
    private string _padIdle = "#7F1D1D", _padActive = "#FF4D5A";

    private readonly RectF _rLeft = new(), _rRight = new(), _rJump = new(), _rGrab = new();
    private readonly RectF _rStart = new(), _rPause = new(), _rRestart = new(), _rEnter = new();
    private bool _l, _r, _j, _g;

    private readonly Paint _fill = new(PaintFlags.AntiAlias);
    private readonly Paint _stroke = new(PaintFlags.AntiAlias) { Color = Color.Argb(200, 255, 255, 255), StrokeWidth = 4.5f };
    private readonly Paint _border = new(PaintFlags.AntiAlias) { StrokeWidth = 10f };
    private readonly Paint _text = new(PaintFlags.AntiAlias) { Color = Color.White, TextAlign = Paint.Align.Center, FakeBoldText = true };

    public GamepadView(Context ctx) : base(ctx)
    {
        _stroke.SetStyle(Paint.Style.Stroke);
        _border.SetStyle(Paint.Style.Stroke);
    }

    public void ApplyPlayerTheme(int playerId, string name, bool isHost)
    {
        _playerId = Math.Clamp(playerId, 0, 3);
        _isHost = isHost;
        _playerLabel = isHost ? $"👑 HOST • P{_playerId + 1} {name.ToUpperInvariant()}" : $"P{_playerId + 1} • {name.ToUpperInvariant()}";

        // 4 Distinct Unmistakable Controller Color Themes
        (_bgTop, _bgBot, _accent, _padIdle, _padActive) = _playerId switch
        {
            0 => (Color.ParseColor("#2B0912"), Color.ParseColor("#4C0519"), Color.ParseColor("#FF4D5A"), "#881337", "#FF4D5A"), // P1 Ruby Red
            1 => (Color.ParseColor("#071A38"), Color.ParseColor("#0F2D5C"), Color.ParseColor("#3A86FF"), "#1E3A8A", "#3A86FF"), // P2 Electric Blue
            2 => (Color.ParseColor("#2D1D04"), Color.ParseColor("#4D3107"), Color.ParseColor("#FFBE0B"), "#92400E", "#FFBE0B"), // P3 Golden Amber
            _ => (Color.ParseColor("#062916"), Color.ParseColor("#0C4A28"), Color.ParseColor("#4AD66D"), "#14532D", "#4AD66D")  // P4 Emerald Green
        };
        Invalidate();
    }

    protected override void OnSizeChanged(int w, int h, int oldw, int oldh)
    {
        base.OnSizeChanged(w, h, oldw, oldh);
        float pad = w * 0.03f, dw = w * 0.175f, dh = h * 0.44f, dt = h * 0.43f;
        _rLeft.Set(pad, dt, pad + dw, dt + dh);
        _rRight.Set(pad + dw + pad * 0.6f, dt, pad + dw * 2 + pad * 0.6f, dt + dh);
        float bw = w * 0.175f, bh = h * 0.40f;
        _rJump.Set(w - pad - bw, h * 0.46f, w - pad, h * 0.46f + bh);
        _rGrab.Set(w - pad * 1.6f - bw * 2, h * 0.46f, w - pad * 1.6f - bw, h * 0.46f + bh);

        // Party Host Controls bar (visible ONLY on Player 1!)
        float hw = w * 0.155f, hh = h * 0.14f, hy = h * 0.22f, gap = w * 0.018f;
        float startX = (w - (hw * 4 + gap * 3)) * 0.5f;
        _rStart.Set(startX, hy, startX + hw, hy + hh);
        _rPause.Set(startX + (hw + gap), hy, startX + hw * 2 + gap, hy + hh);
        _rRestart.Set(startX + (hw + gap) * 2, hy, startX + hw * 3 + gap * 2, hy + hh);
        _rEnter.Set(startX + (hw + gap) * 3, hy, startX + hw * 4 + gap * 3, hy + hh);
    }

    protected override void OnDraw(Canvas canvas)
    {
        base.OnDraw(canvas);
        using var bg = new LinearGradient(0, 0, 0, Height, new[] { _bgTop.ToArgb(), _bgBot.ToArgb() }, null, Shader.TileMode.Clamp!);
        _fill.SetShader(bg);
        canvas.DrawRect(0, 0, Width, Height, _fill);
        _fill.SetShader(null);

        // Glowing outer theme frame so controllers are impossible to mix up!
        _border.Color = _accent;
        canvas.DrawRect(5, 5, Width - 5, Height - 5, _border);

        // Big Player Name + Role Pill
        _fill.Color = _accent;
        var pill = new RectF(Width * 0.22f, Height * 0.04f, Width * 0.78f, Height * 0.18f);
        canvas.DrawRoundRect(pill, 28, 28, _fill);
        _text.Color = _playerId == 2 ? Color.ParseColor("#0F172A") : Color.White;
        _text.TextSize = Height * 0.062f;
        canvas.DrawText(_playerLabel, pill.CenterX(), pill.CenterY() + _text.TextSize * 0.35f, _text);

        if (_isHost)
        {
            DrawBtn(canvas, _rStart, "▶ START", false, "#059669", "#10B981");
            DrawBtn(canvas, _rPause, "⏸ PAUSE", false, "#0284C7", "#38BDF8");
            DrawBtn(canvas, _rRestart, "↺ RESTART", false, "#B91C1C", "#F87171");
            DrawBtn(canvas, _rEnter, "✓ ENTER", false, "#7C3AED", "#A78BFA");
        }

        DrawBtn(canvas, _rLeft, "◀", _l, _padIdle, _padActive);
        DrawBtn(canvas, _rRight, "▶", _r, _padIdle, _padActive);
        DrawBtn(canvas, _rGrab, "GRAB", _g, "#B45309", "#F59E0B");
        DrawBtn(canvas, _rJump, "JUMP", _j, "#047857", "#10B981");
    }

    private void DrawBtn(Canvas c, RectF r, string label, bool pressed, string idle, string active)
    {
        float pressOffset = pressed ? 4f : 0f;
        var drawR = new RectF(r.Left, r.Top + pressOffset, r.Right, r.Bottom + pressOffset);
        _fill.Color = Color.Argb(95, 0, 0, 0);
        c.DrawRoundRect(r.Left, r.Top + 7f, r.Right, r.Bottom + 7f, 24, 24, _fill);

        _fill.Color = Color.ParseColor(pressed ? active : idle);
        c.DrawRoundRect(drawR, 24, 24, _fill);
        c.DrawRoundRect(drawR, 24, 24, _stroke);
        _text.Color = Color.White;
        _text.TextSize = label.Length <= 2 ? r.Height() * 0.36f : Math.Clamp(r.Height() * 0.32f, 14f, 34f);
        c.DrawText(label, drawR.CenterX(), drawR.CenterY() + _text.TextSize * 0.35f, _text);
    }

    public override bool OnTouchEvent(MotionEvent? e)
    {
        if (e == null) return false;
        var act = e.ActionMasked;
        if (_isHost && (act == MotionEventActions.Down || act == MotionEventActions.PointerDown))
        {
            float tx = e.GetX(e.ActionIndex), ty = e.GetY(e.ActionIndex);
            if (_rStart.Contains(tx, ty)) OnActionPressed?.Invoke("start");
            if (_rPause.Contains(tx, ty)) OnActionPressed?.Invoke("pause");
            if (_rRestart.Contains(tx, ty)) OnActionPressed?.Invoke("restart");
            if (_rEnter.Contains(tx, ty)) OnActionPressed?.Invoke("enter_dim");
        }
        int upIdx = (act == MotionEventActions.Up || act == MotionEventActions.PointerUp || act == MotionEventActions.Cancel) ? e.ActionIndex : -1;
        bool l = false, r = false, j = false, g = false;
        for (int i = 0; i < e.PointerCount; i++)
        {
            if (i == upIdx) continue;
            float x = e.GetX(i), y = e.GetY(i);
            if (_rLeft.Contains(x, y)) l = true;
            if (_rRight.Contains(x, y)) r = true;
            if (_rJump.Contains(x, y)) j = true;
            if (_rGrab.Contains(x, y)) g = true;
        }
        if (l != _l || r != _r || j != _j || g != _g)
        {
            _l = l; _r = r; _j = j; _g = g;
            Invalidate();
            OnStateChanged?.Invoke((r ? 1f : 0f) - (l ? 1f : 0f), j, g);
        }
        return true;
    }
}

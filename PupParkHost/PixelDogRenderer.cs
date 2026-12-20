using Android.Graphics;

namespace PupParkHost;

public static class PixelDogRenderer
{
    public static readonly (string Name, Color Main, Color Dark, Color Light, Color Snout, Color Collar, Color Tag)[] Palette =
    {
        ("Ruby",   Color.ParseColor("#FF4D5A"), Color.ParseColor("#B81D2C"), Color.ParseColor("#FF8FA3"), Color.ParseColor("#FFE5EC"), Color.ParseColor("#FFD166"), Color.ParseColor("#FFF3B0")),
        ("Sky",    Color.ParseColor("#3A86FF"), Color.ParseColor("#1D4ED8"), Color.ParseColor("#8ECAE6"), Color.ParseColor("#E0F2FE"), Color.ParseColor("#FFBE0B"), Color.ParseColor("#FFF3B0")),
        ("Sunny",  Color.ParseColor("#FFBE0B"), Color.ParseColor("#C97A00"), Color.ParseColor("#FFE169"), Color.ParseColor("#FEF9C3"), Color.ParseColor("#FB5607"), Color.White),
        ("Sprout", Color.ParseColor("#4AD66D"), Color.ParseColor("#1F7A38"), Color.ParseColor("#9EF0B5"), Color.ParseColor("#DCFCE7"), Color.ParseColor("#FF595E"), Color.ParseColor("#FFD166"))
    };

    private static readonly string[] SpriteIdle = {
        "....OO....OO....","...ODDO..ODDO...","...ODMMOOMDDO...","..ODMMMMMMMMO...",
        "..ODMLMMMMMMMO..","..OOMMEWMEWMMO..","..OOMMEEMEEBMO..",".OOOMMMSSSSNNO..",
        "OMMOMMMSSSSSO...","OO.OCCCCCCCCO...","...OMMMTTMMMO...","...OMMSSSSMMO...",
        "...OMMMMMMMMO...","...OOMOOOOOMO...","...OOMO..OOMO...","...OOO....OOO..."
    };
    private static readonly string[] SpriteRun1 = {
        "....OO....OO....","...ODDO..ODDO...","...ODMMOOMDDO...","..ODMMMMMMMMO...",
        "..ODMLMMMMMMMO..","..OOMMEWMEWMMO..","..OOMMEEMEEBMO..","OO.OMMMSSSSNNO..",
        "OMMOMMMSSSSSO...",".OO.OCCCCCCCCO..","...OMMMTTMMMO...","...OMMSSSSMMO...",
        "..OOMMMMMMMMOO..","..OOMO....OOMO..","..OOO......OOO..","................"
    };
    private static readonly string[] SpriteJump = {
        "...OOO....OOO...","..ODDO....ODDO..","..ODMMO..OMDDO..","..OOMMMMMMMMOO..",
        "...OMLMMMMMMMO..","...OMMEWMEWMMO..","...OMMEEMEEBMO..",".OOOMMMSSSSNNO..",
        "OMMOMMMSSSSSO...","OO.OCCCCCCCCO...","...OMMMTTMMMO...","..OOMMSSSSMMOO..",
        "..OOMOOOOOOMOO..","..OOO......OOO..","................","................"
    };

    private static readonly Paint Fill = new();
    private static readonly Paint Stroke = new(PaintFlags.AntiAlias) { StrokeWidth = 2.5f };
    private static readonly Paint Shadow = new(PaintFlags.AntiAlias) { Color = Color.Argb(80, 10, 14, 30) };
    private static readonly Paint TextPaint = new(PaintFlags.AntiAlias) { TextAlign = Paint.Align.Center, FakeBoldText = true };

    static PixelDogRenderer() { Stroke.SetStyle(Paint.Style.Stroke); }

    public static void DrawDog(Canvas canvas, Dog d, float time, bool isSelectedSolo, string worldId)
    {
        var pal = Palette[d.Id];
        var grid = !d.OnGround ? SpriteJump : (MathF.Abs(d.Vx) > 20f && ((int)(d.RunPhase * 12) % 2 == 0) ? SpriteRun1 : SpriteIdle);
        bool panic = !d.OnGround && d.Vy > 340f;
        bool blinking = !panic && ((time + d.Id * 1.4f) % 3.8f) > 3.66f;

        Color collar = worldId switch
        {
            "red" => Color.ParseColor("#FF2A54"),
            "blue" => Color.ParseColor("#38BDF8"),
            "violet" => Color.ParseColor("#C084FC"),
            _ => pal.Collar
        };

        float fx = MathF.Round(d.X + d.W / 2f), fy = MathF.Round(d.Y + d.H), px = 2.6f;
        if (d.OnGround) canvas.DrawOval(fx - 17f, fy - 4f, fx + 17f, fy + 4f, Shadow);

        canvas.Save();
        canvas.Translate(fx, fy);

        // Fix #9: Golden sparkle aura on fragment collect
        if (d.SparkleTimer > 0)
        {
            Stroke.Color = Color.Argb((int)(Math.Clamp(d.SparkleTimer, 0, 1) * 210), 255, 209, 102);
            canvas.DrawCircle(0, -d.H * 0.5f, 24f + (1f - d.SparkleTimer) * 14f, Stroke);
        }

        if (isSelectedSolo)
        {
            TextPaint.Color = Color.ParseColor("#FFD166"); TextPaint.TextSize = 14f;
            canvas.DrawText("▼", 0, -d.H - 28f + MathF.Sin(time * 8f) * 3f, TextPaint);
        }
        // Fix #9: Dizzy indicator in Reverse-Control zones
        if (d.IsReversed)
        {
            TextPaint.Color = Color.ParseColor("#E879F9"); TextPaint.TextSize = 14f;
            canvas.DrawText("◎", MathF.Sin(time * 9f) * 6f, -d.H - 36f, TextPaint);
        }

        string tag = string.IsNullOrWhiteSpace(d.DisplayName) ? $"P{d.Id + 1}" : d.DisplayName;
        float halfW = MathF.Max(16f, tag.Length * 4.2f + 8f);
        Fill.Color = Color.Argb(220, 20, 26, 48);
        canvas.DrawRoundRect(-halfW, -d.H - 24, halfW, -d.H - 9, 6, 6, Fill);
        TextPaint.Color = pal.Main; TextPaint.TextSize = 11f;
        canvas.DrawText(tag, 0, -d.H - 13, TextPaint);
        if (worldId != "main" && d.HasFragment)
        {
            Fill.Color = Color.ParseColor("#FFD166");
            canvas.DrawCircle(21, -d.H - 16, 4.5f, Fill);
        }
        if (d.FragDenyTimer > 0)
        {
            TextPaint.Color = Color.ParseColor("#FBBF24"); TextPaint.TextSize = 10f;
            canvas.DrawText("1 FRAG MAX!", 0, -d.H - 30, TextPaint);
        }

        float tilt = d.OnGround ? (d.Vx / 290f) * 4.5f : Math.Clamp(d.Vy / 650f, -1f, 1f) * 5f * d.Facing;
        canvas.Rotate(tilt);
        canvas.Scale(d.Facing * d.ScaleX, d.ScaleY);

        // Dimensional Cape / Cloak
        if (worldId != "main")
        {
            Fill.Color = Color.ParseColor(worldId == "red" ? "#DC2626" : (worldId == "blue" ? "#0284C7" : "#7E22CE"));
            using var cape = new Android.Graphics.Path();
            cape.MoveTo(-10, -22); cape.LineTo(-28, -8 + MathF.Sin(time * 14 + d.Id) * 4f); cape.LineTo(-14, -2); cape.Close();
            canvas.DrawPath(cape, Fill);
        }

        float ox = -8f * px, oy = -16f * px;
        for (int r = 0; r < 16; r++)
        {
            string row = grid[r];
            for (int c = 0; c < 16; c++)
            {
                char ch = row[c]; if (ch == '.') continue;
                Fill.Color = ch switch
                {
                    'O' => Color.ParseColor("#141A30"), 'M' => pal.Main, 'D' => pal.Dark, 'L' => pal.Light,
                    'S' => pal.Snout, 'E' => blinking ? pal.Main : (panic ? Color.White : Color.ParseColor("#141A30")),
                    'W' => blinking ? pal.Main : Color.White, 'B' => blinking ? Color.ParseColor("#141A30") : pal.Main,
                    'N' => Color.ParseColor("#141A30"), 'C' => collar, 'T' => pal.Tag, _ => pal.Main
                };
                canvas.DrawRect(ox + c * px, oy + r * px, ox + (c + 1) * px + 0.3f, oy + (r + 1) * px + 0.3f, Fill);
            }
        }

        // Dimensional Headgear / Outfit accent
        if (worldId == "red")
        {
            Fill.Color = Color.ParseColor("#FF2A54"); canvas.DrawRect(-2, -31, 15, -26, Fill);
            Fill.Color = Color.ParseColor("#FFD166"); canvas.DrawRect(2, -30, 11, -28, Fill);
        }
        else if (worldId == "blue")
        {
            Fill.Color = Color.ParseColor("#38BDF8"); canvas.DrawRect(-10, -18, 12, -13, Fill);
            Fill.Color = Color.ParseColor("#E0F2FE"); canvas.DrawRect(0, -31, 14, -27, Fill);
        }
        else if (worldId == "violet")
        {
            Fill.Color = Color.ParseColor("#581C87");
            using var hat = new Android.Graphics.Path();
            hat.MoveTo(-14, -40); hat.LineTo(14, -40); hat.LineTo(0, -58); hat.Close();
            canvas.DrawPath(hat, Fill);
            Fill.Color = Color.ParseColor("#FFD166"); canvas.DrawRect(-11, -43, 11, -39, Fill);
        }

        canvas.Restore();
    }
}

using Android.Graphics;

namespace PupParkHost;

public class Box
{
    public float X, Y, W, H;
    public Color FillColor = Color.ParseColor("#38B000");
    public bool IsIce;
    public bool CeilingSpikes;
    public Color? BarcodeColor;
    public CrumblePlatform? CrumbleRef;

    public bool Overlaps(Box o) => X < o.X + o.W && X + W > o.X && Y < o.Y + o.H && Y + H > o.Y;
}

public class Dog : Box
{
    public int Id;
    public string DisplayName = "";
    public float Vx, Vy;
    public int Facing = 1;
    public bool OnGround, WasOnGround;
    public float CoyoteTimer, JumpBufferTimer;
    public bool JumpHeldPrev, Grabbing;
    public Crate? GrabbedCrate;
    public float ScaleX = 1f, ScaleY = 1f, RunPhase, DustCooldown;
    public float LanternR = 210f;
    public bool IsReversed;
    public float SparkleTimer;
    public bool HasFragment;
    public float FragDenyTimer;
    public Checkpoint? MainCheckpoint;
    public Checkpoint? DimCheckpoint;
}

public class CrumblePlatform : Box
{
    public string State = "idle"; // idle | shaking | fallen
    public float Timer, OrigY;
}

public class ToggleBlock : Box
{
    public int Phase;
}

public class PlasmaTurret
{
    public float X, Y, Dir, Cooldown, Interval;
}

public class EnergyOrb
{
    public float X, Y, Vx, Vy, R, Life;
    public Color Color;
    public Color CoreColor = Color.White;
    public string Kind = "";
    public bool Gravity;
}

public class RiftCreature
{
    public float X, Y, MinX, MaxX, Speed, Cooldown, Windup;
    public int Dir = 1;
    public string Kind = "crimson_demon";
    public Color BodyColor, OrbColor, OrbCoreColor;
}

public class WindZone : Box
{
    public float ForceX, Period;
}

public class SeeSawBridge
{
    public float Cx, Cy, W, Angle, AngVel;
}

public class LaserGate : Box
{
    public int AllowedId;
    public string DisabledBy = "";
}

public class RisingLava : Box
{
    public float BaseY, MinY, Speed, TriggerX, EndX, GraceTimer;
    public bool Active;
}

public class ConveyorBelt : Box { public float BeltSpeed; }
public class SpringPad : Box { public float Power, BounceAnim; }
public class PressureButton : Box { public string Id = "", DoorId = ""; public int MinWeight = 1; public float HoldDuration, Timer; public bool Pressed, WasPressed; }
public class SlidingDoor : Box { public string Id = ""; public float ClosedY, OpenY; }
public class Crate : Box { public float Vx, Vy, StartX, StartY; public bool Heavy; }
public class PatrolSpark { public float X, Y, R, MinX, MaxX, Speed; public int Dir = 1; public Box AsBox() => new() { X = X - R, Y = Y - R, W = R * 2, H = R * 2 }; }
public class Checkpoint { public int Zone; public float X, Y; }
public class KeyFragment { public int Id; public float X, Y; public bool Collected; }
public class TorchPoint { public float X, Y; }
public class ZoneInfo { public float XStart; public string Name = "", Hint = ""; }

public class DimensionGate : Box
{
    public string Id = ""; // red | blue | violet
    public string Title = "";
    public Color GlowColor, DarkColor;
    public float ReturnX, ReturnY;
}

public class SignBoard : Box
{
    public string Title = "", Line1 = "", Line2 = "", Line3 = "";
}

public class SkyGate : Box
{
    public string KeyId = "", Title = "";
    public Color GateColor = Color.ParseColor("#FFD166");
    public float OpenOffset;
}

public class Particle
{
    public float X, Y, Vx, Vy, Size, Life, MaxLife;
    public Color Color;
    public Color CoreColor = Color.White;
    public string Kind = "";
    public bool Gravity;
}

public class WorldData
{
    public string Id = "main";
    public string Name = "";
    public Color SkyTop, SkyMid, SkyBot;
    public Color? BlockGlow;
    public bool DarkMode, ShowStars;
    public List<ZoneInfo> Zones = new();
    public List<Box> Solids = new();
    public List<CrumblePlatform> Crumbles = new();
    public List<ToggleBlock> Toggles = new();
    public List<PlasmaTurret> Turrets = new();
    public List<EnergyOrb> Orbs = new();
    public List<RiftCreature> Creatures = new();
    public List<WindZone> WindZones = new();
    public List<SeeSawBridge> SeeSaws = new();
    public List<Box> ReverseZones = new();
    public List<LaserGate> LaserGates = new();
    public RisingLava? RisingLava;
    public List<ConveyorBelt> Conveyors = new();
    public List<SpringPad> Springs = new();
    public List<PressureButton> Buttons = new();
    public List<SlidingDoor> Doors = new();
    public List<Crate> Crates = new();
    public List<PatrolSpark> Sparks = new();
    public List<DimensionGate> DimGates = new();
    public List<SignBoard> SignBoards = new();
    public List<SkyGate> SkyGates = new();
    public List<KeyFragment> Fragments = new();
    public List<TorchPoint> Torches = new();
    public Box? ReturnVoid;
    public Color ReturnVoidColor = Color.White;
    public List<Checkpoint> Checkpoints = new();
    public Box? GoalArea;
}

public class PlayerInput
{
    public float Dx;
    public bool Jump, Grab, Connected;
    public string PlayerName = "";
}

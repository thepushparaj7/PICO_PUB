using Android.Graphics;

namespace PupParkHost;

public static class WorldsData
{
    private const float FloorY = 580f;
    private static Color C(string hex) => Color.ParseColor(hex);
    private static Box Solid(float x, float y, float w, float h, string hex, bool ice = false, bool spikes = false, string? barcode = null) =>
        new() { X = x, Y = y, W = w, H = h, FillColor = C(hex), IsIce = ice, CeilingSpikes = spikes, BarcodeColor = barcode != null ? C(barcode) : null };

    public static WorldData CreateMainStage1()
    {
        var w = new WorldData
        {
            Id = "main",
            Name = "Stage 1: 4 Areas, 3 Dimensions & Final Gauntlet",
            SkyTop = C("#0077FF"), SkyMid = C("#38BDF8"), SkyBot = C("#FEF08A"),
            GoalArea = new Box { X = 9980, Y = FloorY - 140, W = 290, H = 140 }
        };

        w.SignBoards.AddRange(new[]
        {
            new SignBoard
            {
                X = 155, Y = FloorY - 122, W = 255, H = 86,
                Title = "★ AREA 1 — SEEKER'S SIGN ★",
                Line1 = "CROSS EACH AREA TO REACH ITS",
                Line2 = "DIMENSION, COLLECT KEY FRAGMENTS",
                Line3 = "& UNLOCK THE INFINITE SKY GATE! →"
            },
            new SignBoard
            {
                X = 6715, Y = FloorY - 122, W = 255, H = 86,
                Title = "⚠ AREA 4: VERY DIFFICULT ⚠",
                Line1 = "ALL 3 DIMENSIONS CLEARED!",
                Line2 = "NO MORE CHECKPOINTS AHEAD—",
                Line3 = "CONQUER THIS FINAL AREA TO WIN! →"
            }
        });

        w.SkyGates.AddRange(new[]
        {
            new SkyGate { KeyId = "red",    Title = "SKY GATE 1 (CRIMSON)", GateColor = C("#FF2A54"), X = 2120, Y = -2400, W = 66, H = FloorY + 2400 },
            new SkyGate { KeyId = "blue",   Title = "SKY GATE 2 (ABYSSAL)", GateColor = C("#38BDF8"), X = 4370, Y = -2400, W = 66, H = FloorY + 2400 },
            new SkyGate { KeyId = "violet", Title = "SKY GATE 3 (VOID)",    GateColor = C("#C084FC"), X = 6550, Y = -2400, W = 66, H = FloorY + 2400 }
        });

        w.Zones.AddRange(new[]
        {
            new ZoneInfo { XStart = 0,    Name = "Area 1: Crumbling Ice & Rhythm → Crimson Rift", Hint = "Cross Area 1 first, then enter Crimson Rift to unlock Sky Gate 1!" },
            new ZoneInfo { XStart = 2220, Name = "Area 2: Heavy Iron & Laser → Abyssal Rift", Hint = "Cross Area 2, then enter Abyssal Rift to unlock Sky Gate 2!" },
            new ZoneInfo { XStart = 4460, Name = "Area 3: Wind, See-Saw & Reverse → Void Sanctum", Hint = "Cross Area 3, then enter Void Sanctum to unlock Sky Gate 3!" },
            new ZoneInfo { XStart = 6650, Name = "Area 4: VERY DIFFICULT FINAL AREA", Hint = "No checkpoints ahead—conquer the final area to reach the Grand Goal!" }
        });

        w.Solids.AddRange(new[]
        {
            Solid(-60, -2400, 60, 3300, "#3A0CA3"),
            Solid(0,    FloorY, 390, 95, "#2EC4B6"),
            Solid(590,  FloorY, 300, 95, "#38BDF8", ice: true),
            Solid(770,  512,    42,  68, "#7209B7"),
            Solid(960,  540,    160, 85, "#2EC4B6"),
            Solid(1480, FloorY, 740, 95, "#38B000"),
            Solid(1760, 405,    215, 26, "#991B1B", barcode: "#FF2A54"),
            Solid(2220, FloorY, 1440, 95, "#4361EE"),
            Solid(2440, 470,    230,  24, "#7209B7"),
            Solid(3000, 120,    48,   260, "#3A0CA3"),
            Solid(3870, FloorY, 590,  95, "#4361EE"),
            Solid(4010, 395,    215,  26, "#1E3A8A", barcode: "#38BDF8"),
            Solid(4460, FloorY, 380, 95, "#2EC4B6"),
            Solid(5200, FloorY, 460, 95, "#38B000"),
            Solid(5290, 365,    240, 36, "#3A0CA3", spikes: true),
            Solid(5700, FloorY, 950, 95, "#4361EE"),
            Solid(6190, 395,    215, 26, "#4C1D95", barcode: "#C084FC"),
            Solid(6650, FloorY, 410, 95, "#2EC4B6"),
            Solid(7110, 495,    175, 26, "#7209B7"),
            Solid(7340, 395,    175, 26, "#7209B7"),
            Solid(7120, 290,    175, 26, "#4361EE"),
            Solid(7380, 210,    410, 38, "#38B000"),
            Solid(8000, 470,    260, 40, "#38BDF8", ice: true),
            Solid(8060, 315,    170, 32, "#3A0CA3", spikes: true),
            Solid(8420, 470,    230, 40, "#4361EE"),
            Solid(9090, 455,    270, 40, "#38BDF8", ice: true),
            Solid(9520, FloorY, 240, 95, "#7209B7"),
            Solid(9890, FloorY, 510, 95, "#2EC4B6"),
            Solid(10400, -700,  80,  1600, "#3A0CA3")
        });

        w.Crumbles.AddRange(new[]
        {
            new CrumblePlatform { X = 425,  Y = FloorY, W = 120, H = 26, OrigY = FloorY },
            new CrumblePlatform { X = 3705, Y = FloorY, W = 115, H = 26, OrigY = FloorY },
            new CrumblePlatform { X = 7845, Y = 365,    W = 110, H = 24, OrigY = 365 },
            new CrumblePlatform { X = 8290, Y = 470,    W = 100, H = 24, OrigY = 470 },
            new CrumblePlatform { X = 9385, Y = 525,    W = 105, H = 24, OrigY = 525 },
            new CrumblePlatform { X = 9775, Y = FloorY, W = 95,  H = 24, OrigY = FloorY }
        });

        w.Toggles.AddRange(new[]
        {
            new ToggleBlock { X = 1160, Y = 525, W = 115, H = 24, Phase = 0 },
            new ToggleBlock { X = 1320, Y = 490, W = 115, H = 24, Phase = 1 },
            new ToggleBlock { X = 8685, Y = 470, W = 110, H = 24, Phase = 0 },
            new ToggleBlock { X = 8830, Y = 440, W = 110, H = 24, Phase = 1 },
            new ToggleBlock { X = 8965, Y = 465, W = 105, H = 24, Phase = 0 }
        });

        w.Turrets.AddRange(new[]
        {
            new PlasmaTurret { X = 1515, Y = 525, Dir = -1, Cooldown = 1.5f, Interval = 2.4f },
            new PlasmaTurret { X = 7750, Y = 165, Dir = -1, Cooldown = 1.1f, Interval = 1.9f },
            new PlasmaTurret { X = 9320, Y = 405, Dir = -1, Cooldown = 1.3f, Interval = 2.0f },
            new PlasmaTurret { X = 9905, Y = 530, Dir = -1, Cooldown = 1.5f, Interval = 2.1f }
        });

        w.WindZones.AddRange(new[]
        {
            new WindZone { X = 4540, Y = 240, W = 270, H = 340, ForceX = -390f, Period = 3.4f },
            new WindZone { X = 8670, Y = 220, W = 390, H = 320, ForceX = -340f, Period = 3.2f }
        });
        w.SeeSaws.Add(new SeeSawBridge { Cx = 5020, Cy = 565, W = 280 });
        w.ReverseZones.AddRange(new[]
        {
            new Box { X = 5760, Y = 310, W = 320, H = 270 },
            new Box { X = 9100, Y = 260, W = 240, H = 200 }
        });
        w.LaserGates.Add(new LaserGate { X = 3260, Y = 420, W = 18, H = 160, AllowedId = 0, DisabledBy = "laser_off" });
        w.RisingLava = new RisingLava { X = 7070, Y = 690, BaseY = 690, MinY = 280, W = 740, H = 420, Speed = 38f, TriggerX = 7070, EndX = 7790 };
        w.Conveyors.Add(new ConveyorBelt { X = 2450, Y = 458, W = 210, H = 12, BeltSpeed = 140 });

        w.Springs.AddRange(new[]
        {
            new SpringPad { X = 1660, Y = FloorY - 18, W = 58, H = 18, Power = -780 },
            new SpringPad { X = 3925, Y = FloorY - 18, W = 58, H = 18, Power = -780 },
            new SpringPad { X = 5370, Y = FloorY - 18, W = 58, H = 18, Power = -790 },
            new SpringPad { X = 6110, Y = FloorY - 18, W = 58, H = 18, Power = -780 },
            new SpringPad { X = 6980, Y = FloorY - 18, W = 62, H = 18, Power = -770 },
            new SpringPad { X = 7180, Y = 272,         W = 62, H = 18, Power = -730 }
        });

        w.Buttons.AddRange(new[]
        {
            new PressureButton { Id = "mw_plate",  X = 2860, Y = FloorY - 14, W = 86, H = 14, FillColor = C("#FF2A54"), DoorId = "mw_door", MinWeight = 2 },
            new PressureButton { Id = "laser_off", X = 3170, Y = FloorY - 14, W = 58, H = 14, FillColor = C("#00F5D4"), HoldDuration = 6f }
        });
        w.Doors.Add(new SlidingDoor { Id = "mw_door", X = 3005, Y = 380, W = 38, H = 200, ClosedY = 380, OpenY = 190, FillColor = C("#FF2A54") });
        w.Crates.Add(new Crate { X = 2500, Y = 410, W = 48, H = 48, StartX = 2500, StartY = 410, Heavy = true });

        w.Sparks.AddRange(new[]
        {
            new PatrolSpark { X = 690,  Y = 552, R = 12, MinX = 610,  MaxX = 745,  Speed = 95 },
            new PatrolSpark { X = 5460, Y = 552, R = 12, MinX = 5420, MaxX = 5620, Speed = 115 },
            new PatrolSpark { X = 8110, Y = 442, R = 12, MinX = 8020, MaxX = 8230, Speed = 125 },
            new PatrolSpark { X = 9630, Y = 552, R = 12, MinX = 9540, MaxX = 9740, Speed = 130, Dir = -1 }
        });

        w.DimGates.AddRange(new[]
        {
            new DimensionGate { Id = "red",    X = 1805, Y = 235, W = 120, H = 170, Title = "CRIMSON RIFT", GlowColor = C("#FF2A54"), DarkColor = C("#450A0A"), ReturnX = 1815, ReturnY = 365 },
            new DimensionGate { Id = "blue",   X = 4055, Y = 225, W = 120, H = 170, Title = "ABYSSAL RIFT", GlowColor = C("#38BDF8"), DarkColor = C("#0C2461"), ReturnX = 4065, ReturnY = 355 },
            new DimensionGate { Id = "violet", X = 6235, Y = 225, W = 120, H = 170, Title = "VOID SANCTUM", GlowColor = C("#C084FC"), DarkColor = C("#2E1065"), ReturnX = 6245, ReturnY = 355 }
        });

        w.Checkpoints.AddRange(new[]
        {
            new Checkpoint { Zone = 1, X = 80,   Y = FloorY },
            new Checkpoint { Zone = 2, X = 4490, Y = FloorY },
            new Checkpoint { Zone = 3, X = 6680, Y = FloorY }
        });

        return w;
    }

    public static WorldData CreateDimension(string dimId, int fragCount)
    {
        bool isRed = dimId == "red", isBlue = dimId == "blue", isViolet = dimId == "violet";
        string blockHex = isRed ? "#2A0810" : (isBlue ? "#0A1938" : "#1E093A");
        string kind = isRed ? "crimson_demon" : (isBlue ? "frost_golem" : "void_wraith");
        Color glow = C(isRed ? "#FF2A54" : (isBlue ? "#38BDF8" : "#C084FC"));
        Color orbCol = C(isRed ? "#FF6B35" : (isBlue ? "#38BDF8" : "#E879F9"));
        Color orbCore = C(isRed ? "#FEF08A" : (isBlue ? "#FFFFFF" : "#090114"));

        var w = new WorldData
        {
            Id = dimId,
            Name = isRed ? "CRIMSON RIFT (DARK RED)" : (isBlue ? "ABYSSAL RIFT (DARK BLUE)" : "VOID SANCTUM (DARK VIOLET)"),
            SkyTop = C(isRed ? "#1A0206" : (isBlue ? "#020617" : "#0B0118")),
            SkyMid = C(isRed ? "#450612" : (isBlue ? "#0A1D4A" : "#230547")),
            SkyBot = C(isRed ? "#7F1D1D" : (isBlue ? "#172554" : "#3B0764")),
            BlockGlow = glow,
            DarkMode = isViolet,
            ShowStars = true,
            ReturnVoid = isRed
                ? new Box { X = 1965, Y = 470, W = 230, H = 320 }
                : new Box { X = 3200, Y = 470, W = 235, H = 320 },
            ReturnVoidColor = glow
        };

        w.Zones.Add(new ZoneInfo
        {
            XStart = 0,
            Name = w.Name,
            Hint = $"1 Fragment per pup! Collect {fragCount} Fragment(s), dodge monsters, then drop into 'JUMP HERE'!"
        });

        if (isRed)
        {
            w.Solids.AddRange(new[]
            {
                Solid(-60, -500, 60, 1400, blockHex),
                Solid(0, FloorY, 340, 95, blockHex),
                Solid(440, 515, 230, 75, blockHex),
                Solid(920, 450, 240, 75, blockHex),
                Solid(1360, 515, 280, 75, blockHex),
                Solid(1700, 420, 250, 70, blockHex),
                Solid(2210, -500, 60, 1400, blockHex)
            });
            w.Crumbles.AddRange(new[]
            {
                new CrumblePlatform { X = 715,  Y = 485, W = 120, H = 24, OrigY = 485 },
                new CrumblePlatform { X = 1200, Y = 485, W = 120, H = 24, OrigY = 485 }
            });
            w.Springs.Add(new SpringPad { X = 1565, Y = 497, W = 58, H = 18, Power = -760 });
            w.Creatures.AddRange(new[]
            {
                new RiftCreature { Kind = kind, X = 590,  Y = 473, MinX = 460,  MaxX = 635,  Speed = 68, Dir = 1,  Cooldown = 1.5f, BodyColor = glow, OrbColor = orbCol, OrbCoreColor = orbCore },
                new RiftCreature { Kind = kind, X = 1480, Y = 473, MinX = 1380, MaxX = 1580, Speed = 75, Dir = -1, Cooldown = 1.9f, BodyColor = glow, OrbColor = orbCol, OrbCoreColor = orbCore }
            });
            var redSpots = new (float x, float y)[] { (520, 455), (1020, 390), (1470, 450), (1790, 350) };
            for (int i = 0; i < Math.Clamp(fragCount, 1, 4); i++)
                w.Fragments.Add(new KeyFragment { Id = i, X = redSpots[i].x, Y = redSpots[i].y });
        }
        else
        {
            // Extended Abyssal Rift (Dark Blue) & Void Sanctum (Dark Violet): 3450px long!
            w.Solids.AddRange(new[]
            {
                Solid(-60, -500, 60, 1400, blockHex),
                Solid(0, FloorY, 340, 95, blockHex, ice: isBlue),
                Solid(440, 515, 240, 75, blockHex, ice: isBlue),
                Solid(920, 450, 250, 75, blockHex, ice: isBlue),
                Solid(1360, 515, 290, 75, blockHex, ice: isBlue),
                Solid(1740, 420, 250, 70, blockHex, ice: isBlue),
                Solid(2170, 455, 290, 75, blockHex, ice: isBlue),
                Solid(2630, 500, 250, 75, blockHex, ice: isBlue),
                Solid(2910, 410, 270, 70, blockHex, ice: isBlue),
                Solid(3450, -500, 60, 1400, blockHex)
            });
            w.Crumbles.AddRange(new[]
            {
                new CrumblePlatform { X = 720,  Y = 485, W = 120, H = 24, OrigY = 485 },
                new CrumblePlatform { X = 1205, Y = 485, W = 120, H = 24, OrigY = 485 },
                new CrumblePlatform { X = 2025, Y = 440, W = 115, H = 24, OrigY = 440 },
                new CrumblePlatform { X = 2495, Y = 485, W = 110, H = 24, OrigY = 485 }
            });
            if (isBlue)
            {
                w.Toggles.AddRange(new[]
                {
                    new ToggleBlock { X = 1620, Y = 455, W = 100, H = 22, Phase = 0 },
                    new ToggleBlock { X = 2490, Y = 425, W = 105, H = 22, Phase = 1 }
                });
                w.WindZones.Add(new WindZone { X = 2190, Y = 220, W = 260, H = 240, ForceX = -310f, Period = 3.4f });
            }
            if (isViolet)
            {
                w.Toggles.Add(new ToggleBlock { X = 2025, Y = 375, W = 105, H = 22, Phase = 0 });
                w.ReverseZones.AddRange(new[]
                {
                    new Box { X = 1370, Y = 280, W = 260, H = 235 },
                    new Box { X = 2635, Y = 260, W = 240, H = 240 }
                });
                w.Torches.AddRange(new[]
                {
                    new TorchPoint { X = 240, Y = FloorY - 36 }, new TorchPoint { X = 560, Y = 479 },
                    new TorchPoint { X = 1040, Y = 414 }, new TorchPoint { X = 1490, Y = 479 },
                    new TorchPoint { X = 1860, Y = 384 }, new TorchPoint { X = 2310, Y = 419 },
                    new TorchPoint { X = 2740, Y = 464 }, new TorchPoint { X = 3040, Y = 374 }
                });
            }
            w.Springs.AddRange(new[]
            {
                new SpringPad { X = 1580, Y = 497, W = 58, H = 18, Power = -760 },
                new SpringPad { X = 2805, Y = 482, W = 58, H = 18, Power = -770 }
            });
            w.Creatures.AddRange(new[]
            {
                new RiftCreature { Kind = kind, X = 590,  Y = 473, MinX = 460,  MaxX = 645,  Speed = 68, Dir = 1,  Cooldown = 1.5f, BodyColor = glow, OrbColor = orbCol, OrbCoreColor = orbCore },
                new RiftCreature { Kind = kind, X = 1490, Y = 473, MinX = 1380, MaxX = 1610, Speed = 75, Dir = -1, Cooldown = 1.8f, BodyColor = glow, OrbColor = orbCol, OrbCoreColor = orbCore },
                new RiftCreature { Kind = kind, X = 2310, Y = 413, MinX = 2190, MaxX = 2425, Speed = 82, Dir = 1,  Cooldown = 1.7f, BodyColor = glow, OrbColor = orbCol, OrbCoreColor = orbCore }
            });
            var extSpots = new (float x, float y)[] { (540, 455), (1470, 450), (2290, 390), (2990, 350) };
            for (int i = 0; i < Math.Clamp(fragCount, 1, 4); i++)
                w.Fragments.Add(new KeyFragment { Id = i, X = extSpots[i].x, Y = extSpots[i].y });
        }

        w.Checkpoints.Add(new Checkpoint { Zone = 1, X = 90, Y = FloorY });
        return w;
    }
}

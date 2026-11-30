namespace Ravensguard.Art.Rig;

/// <summary>Pose keyframes per action. Authored for the blade stance; the pole stance re-poses the right arm to hold a spear.
/// Angles are degrees, see <see cref="Pose"/>. Frames 2 and 3 of a cycle are the mirror of frames 0 and 1.</summary>
public static class RigPoses
{
    /// <summary>Actions named in the plan (§2.7) that are not posed yet. They are listed in the index so the game can fall back.</summary>
    public static readonly string[] Todo = { "carry", "work" };

    /// <summary>Phase 4 (P4-C) added parry, stagger and crawl (the combat set of plan 2.7: idle, wind-up, strike, recover, block, parry, hit-react, stagger, fall, crawl).</summary>
    public static readonly string[] Actions = { "idle", "walk", "jog", "windup", "strike", "recover", "block", "hitreact", "fall", "ride", "lie", "parry", "stagger", "crawl" };

    static Limb L(float swing = 0, float abd = 0, float flex = 0, float end = 0) => new(swing, abd, flex, end);

    static Pose Idle0() => new()
    {
        ArmL = L(4, 2, 10), ArmR = L(3, 2, 8), LegL = L(0, 2), LegR = L(0, 2), WSwing = 14, WAbd = 8,
    };

    public static Pose[] Frames(string action, Stance st)
    {
        var f = Blade(action);
        if (action is "walk" or "jog")
            // the limbs are longer than in the first rig (26 px legs, 24 px arms): the same stride in pixels needs smaller angles
            f = f.Select(q =>
            {
                var r = q.Clone(); float lk = action == "jog" ? .55f : .85f, ak = action == "jog" ? .55f : .6f;
                r.LegL.Swing *= lk; r.LegR.Swing *= lk; r.ArmL.Swing *= ak; r.ArmR.Swing *= ak;
                if (action == "jog") { r.Tilt = .3f; r.TLean = 6; }
                return r;
            }).ToArray();
        if (st == Stance.Pole) f = f.Select((p, i) => Pole(action, i, p.Clone())).ToArray();
        return f;
    }

    static Pose[] Blade(string action)
    {
        switch (action)
        {
            case "idle":
            {
                var a = Idle0();
                var b = Idle0(); b.UpperZ = -1; b.ArmL = L(5, 3, 12); b.ArmR = L(4, 3, 10); b.HPitch = 3;
                return new[] { a, b };
            }
            case "walk":
            {
                var c = new Pose
                {
                    Yaw = -6, TYaw = 10, TLean = 3, LegR = L(24, 2, 4, 12), LegL = L(-22, 2, 16, -28),
                    ArmR = L(-20, 4, 10), ArmL = L(24, 4, 26), WSwing = 14, WAbd = 8,
                };
                var p = new Pose
                {
                    Yaw = 0, TYaw = 0, TLean = 3, LegR = L(3, 2, 8, 0), LegL = L(16, 2, 40, -12),
                    ArmR = L(-2, 4, 10), ArmL = L(4, 4, 24), WSwing = 14, WAbd = 8,
                };
                return new[] { c, p, c.Mirror(), p.Mirror() };
            }
            case "jog":
            {
                var c = new Pose
                {
                    Yaw = -7, TYaw = 12, TLean = 13, LegR = L(22, 2, 10, 14), LegL = L(-13, 2, 52, -26),
                    ArmR = L(-14, 5, 56), ArmL = L(12, 5, 42), WSwing = 12, WAbd = 8, HPitch = -6,
                };
                var p = new Pose
                {
                    Yaw = 0, TYaw = 0, TLean = 13, LegR = L(4, 2, 12, 0), LegL = L(50, 2, 88, -25),
                    ArmR = L(-6, 5, 54), ArmL = L(8, 5, 44), WSwing = 12, WAbd = 8, HPitch = -6,
                };
                return new[] { c, p, c.Mirror(), p.Mirror() };
            }
            case "windup":
                return new[]
                {
                    new Pose { Fwd = -2, Yaw = -8, TYaw = 18, TLean = -4, HYaw = -10, LegL = L(22, 3, 12), LegR = L(-14, 3, 14), ArmR = L(32, 20, 100), ArmL = L(30, 4, 50), WSwing = 214, WAbd = 5 },
                    new Pose { Fwd = -2, Yaw = -12, TYaw = 32, TLean = -10, HYaw = -16, LegL = L(26, 3, 14), LegR = L(-18, 3, 22), ArmR = L(26, 30, 125), ArmL = L(34, 4, 60), WSwing = 240, WAbd = 8, UpperZ = -1 },
                };
            case "strike":
                return new[]
                {
                    new Pose { Fwd = -4, Yaw = 6, TYaw = -14, TLean = 12, HYaw = 6, LegL = L(28, 3, 22), LegR = L(-22, 3, 8), ArmR = L(52, 8, 30), ArmL = L(20, 6, 40), WSwing = 60, WAbd = 4 },
                    new Pose { Fwd = -3, Yaw = 12, TYaw = -26, TLean = 22, HYaw = 10, LegL = L(32, 3, 32), LegR = L(-20, 3, 6), ArmR = L(42, 5, 18), ArmL = L(-10, 8, 40), WSwing = 28, WAbd = 4, UpperZ = -1 },
                };
            case "recover":
                return new[] { new Pose { Fwd = -3, Yaw = 4, TYaw = -8, TLean = 8, LegL = L(18, 3, 14), LegR = L(-14, 3, 10), ArmR = L(35, 8, 35), ArmL = L(20, 6, 40), WSwing = 28, WAbd = 6 } };
            case "block":
                return new[] { new Pose { Fwd = -3, Yaw = -4, TYaw = 8, TLean = 8, HPitch = 6, LegL = L(24, 3, 30), LegR = L(-12, 3, 26), ArmL = L(60, 2, 55), ArmR = L(35, 10, 80), WSwing = 150, WAbd = 12, UpperZ = -1 } };
            case "hitreact":
                return new[] { new Pose { Fwd = -2, Yaw = 8, TLean = -14, HPitch = -10, UpperZ = -1, LegL = L(-10, 4, 8), LegR = L(16, 4, 10), ArmL = L(40, 16, 30), ArmR = L(34, 16, 40), WSwing = 25, WAbd = 15 } };
            case "fall":
                return new[]
                {
                    new Pose { Fwd = -2, Pitch = 8, TLean = -4, HPitch = -8, LegL = L(10, 2, 20), LegR = L(-5, 2, 10), ArmL = L(20, 14, 20), ArmR = L(24, 14, 20), WSwing = 30, WAbd = 15 },
                    new Pose { Fwd = -2, Pitch = 6, TLean = -14, HPitch = -14, UpperZ = -1, LegL = L(24, 3, 72), LegR = L(8, 3, 60), ArmL = L(24, 16, 10), ArmR = L(26, 16, 10), WSwing = 25, WAbd = 20 },
                    // the frame is 32 px wide, so a body lying flat cannot fit: the last frame is a collapse onto the knees
                    new Pose { TLean = 36, HPitch = 24, UpperZ = -1, LegL = L(4, 6, 104), LegR = L(-2, 6, 100), ArmL = L(40, 14, 30), ArmR = L(38, 14, 30), WSwing = 25, WAbd = 10 },
                };
            case "parry":
                // the blade thrown across the line of the blow, high and forward: a short, sharp beat
                return new[] { new Pose { Fwd = -2, Yaw = -6, TYaw = 14, TLean = 6, HPitch = 4, LegL = L(22, 3, 24), LegR = L(-14, 3, 20), ArmL = L(36, 8, 50), ArmR = L(62, 22, 64), WSwing = 118, WAbd = 42, UpperZ = -1 } };
            case "stagger":
                // knocked off balance: weight thrown back, feet scrambling, arms flung out
                return new[] { new Pose { Fwd = -3, Yaw = 10, TLean = -20, HPitch = -14, Roll = 4, LegL = L(-16, 8, 12), LegR = L(20, 8, 26), ArmL = L(30, 34, 20), ArmR = L(18, 30, 34), WSwing = 40, WAbd = 28 } };
            case "crawl":
                // down but conscious: on the knees, leaning forward on one hand, dragging along (two frames)
                return new[]
                {
                    new Pose { Fwd = -8, TLean = 30, HPitch = -20, UpperZ = -1, LegL = L(-30, 6, 95), LegR = L(-20, 6, 105), ArmL = L(62, 8, 6), ArmR = L(40, 10, 24), WSwing = 30, WAbd = 20 },
                    new Pose { Fwd = -8, TLean = 34, HPitch = -22, UpperZ = -1, LegL = L(-20, 6, 105), LegR = L(-30, 6, 95), ArmL = L(44, 10, 24), ArmR = L(60, 8, 8), WSwing = 34, WAbd = 20 },
                };
            case "lie":
                // lying on the back, seen from straight above (a sleeper on a bed): head up the sprite, feet down, arms along the sides, knees a little bent
                return new[] { new Pose { Pitch = 90, Tilt = 1f, ArmL = L(2, 10, 8), ArmR = L(2, 10, 8), LegL = L(0, 3, 4), LegR = L(0, 3, 4), WSwing = 0, WAbd = 0 } };
            case "ride":
                // sitting astride (side view): thighs forward and nearly level, shins hanging, back straight, hands forward on the reins; the horse sprite is drawn behind
                return new[] { new Pose { TLean = 4, HPitch = 2, LegL = L(80, 4, 80, 8), LegR = L(72, 4, 74, 8), ArmL = L(40, 4, 64), ArmR = L(36, 4, 60), WSwing = 14, WAbd = 8 } };
            default: throw new ArgumentException("unknown action " + action);
        }
    }

    /// <summary>Right arm holds a spear; the rest of the body keeps the blade-stance motion.</summary>
    static Pose Pole(string action, int i, Pose p)
    {
        switch (action)
        {
            case "idle": case "walk":
                p.ArmR = L(14, 8, 30); p.WSwing = 176; p.WAbd = 3; break;
            case "jog":
                p.ArmR = L(14, 8, 30); p.WSwing = 196; p.WAbd = 3; break;
            case "windup":
                if (i == 0) { p.ArmR = L(12, 22, 70); p.WSwing = 112; p.WAbd = 0; }
                else { p.ArmR = L(-8, 28, 58); p.WSwing = 96; p.WAbd = 0; }
                break;
            case "strike":
                if (i == 0) { p.ArmR = L(62, 4, 12); p.WSwing = 92; p.WAbd = 0; }
                else { p.ArmR = L(86, 2, 2); p.WSwing = 86; p.WAbd = 0; }
                break;
            case "recover": p.ArmR = L(40, 10, 40); p.WSwing = 128; p.WAbd = 0; break;
            case "block": p.ArmR = L(60, -8, 70); p.WSwing = 8; p.WAbd = 82; break;
            case "hitreact": p.WSwing = 150; p.WAbd = 30; break;
            case "fall": p.WSwing = i == 0 ? 150 : i == 1 ? 115 : 92; p.WAbd = i * 30; break;
            case "parry": p.ArmR = L(56, -6, 62); p.WSwing = 24; p.WAbd = 76; break;
            case "stagger": p.WSwing = 140; p.WAbd = 34; break;
            case "crawl": p.WSwing = 96; p.WAbd = 40; break;
        }
        return p;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Ravensguard.Sim.Carts;
using Ravensguard.Sim.Combat.Melee2;
using Ravensguard.Sim.Siege;

namespace Ravensguard.Game.World.Combat;

/// <summary>
/// War machines in the combat stance (P8-PP-1g): the wagon fort's wagons (boards down while they roll to their places, up once unhitched and ready to chain, side or end view by the way each lies) with the chains hung between them, the chariots (eight
/// facings, the wheel turning while the car moves), the cheval-de-frise, the siege ladders (raised, pushed off, falling, down) and the towers (drawbridge up or down). They are read from the fight's layers each frame and drawn in the order of their
/// ground point among the fighters; the sim decides everything, this only draws it. <see cref="DemoWar"/> adds hand-made props (screenshots).
/// </summary>
public partial class FightView
{
    /// <summary>Hand-made props drawn with the fight's own (the demo's war scene).</summary>
    public readonly List<WarProp> DemoWar = new();
    /// <summary>Chains to draw by hand (the demo): two ends in mm.</summary>
    public readonly List<(int X0, int Y0, int X1, int Y1)> DemoChains = new();

    readonly Dictionary<ulong, (int X, int Y, double Phase)> _rolled = new();
    double _warTime;

    /// <summary>The wheel frame of a machine: it turns while the machine moves (a frame is a quarter of a spoke gap, about 6 cm of travel; fast cars are shown at a steady 14 frames a second so they do not strobe).</summary>
    int RollOf(ulong id, int x, int y)
    {
        double now = Time.GetTicksMsec() / 1000.0, dt = Math.Clamp(now - _warTime, 1.0 / 240, 0.1);
        if (!_rolled.TryGetValue(id, out var r)) { _rolled[id] = (x, y, 0); return 0; }
        double moved = Math.Sqrt((double)(x - r.X) * (x - r.X) + (double)(y - r.Y) * (y - r.Y));
        double phase = r.Phase + (moved > 1 ? Math.Min(moved / 60.0, 14 * dt) : 0);        // frames turned since the last draw, never more than the strobe cap
        _rolled[id] = (x, y, phase);
        return (int)phase;
    }

    /// <summary>The war props of the fight's layers, in the fight's plane.</summary>
    List<WarProp> CollectWar(List<(int X0, int Y0, int X1, int Y1, bool Slack)> chains)
    {
        var l = new List<WarProp>();
        double now = Time.GetTicksMsec() / 1000.0;
        if (W.Fort is { } fl)
        {
            var fort = fl.Fort; long ox = fort.OriginX, oy = fort.OriginY;
            for (int i = 0; i < fort.Slots.Count; i++)
            {
                var sl = fort.Slots[i];
                if (fort.Rides.Vehicles.Find(sl.Vehicle) is not { } v) continue;
                int x = (int)(v.XMm - ox), y = (int)(v.YMm - oy);
                l.Add(new WarProp(WarKind.Wagon, x, y, v.Facing, fl.Team, sl.Ready ? 1 : 0, sl.Ready ? 0 : RollOf(v.Id.Value, x, y)));
            }
            // the chain in the gap after wagon i hangs between its two neighbours' ends
            for (int i = 0; i < fort.Chains.Count && fort.Slots.Count > 1; i++)
            {
                var c = fort.Chains[i]; if (c.State is ChainState.Waiting or ChainState.Open) continue;
                var a = fort.Slots[i]; var b = fort.Slots[(i + 1) % fort.Slots.Count];
                if (fort.Rides.Vehicles.Find(a.Vehicle) is not { } va || fort.Rides.Vehicles.Find(b.Vehicle) is not { } vb) continue;
                var pa = EndToward(va, c.X, c.Y); var pb = EndToward(vb, c.X, c.Y);
                chains.Add(((int)(pa.X - ox), (int)(pa.Y - oy), (int)(pb.X - ox), (int)(pb.Y - oy), c.State is ChainState.Cutting or ChainState.Unchaining));
            }
            foreach (var cv in fl.Chevaux) l.Add(new WarProp(WarKind.Cheval, cv.X, cv.Y, cv.Heading, fl.Team));
        }
        if (W.Chariots is { } cl)
            foreach (var car in cl.Cars)
            {
                if (cl.Book.Rides.Vehicles.Find(car.Car.Vehicle) is not { } v) continue;
                int x = (int)v.XMm, y = (int)v.YMm;
                l.Add(new WarProp(WarKind.Chariot, x, y, v.Facing, car.Team, 0, RollOf(v.Id.Value, x, y)));
            }
        if (W.Assault is { } al)
        {
            long ox = al.OriginX, oy = al.OriginY;
            foreach (var lad in al.Ladders)
            {
                int fx = (int)(lad.FootX * 1000L + 500 - ox), fy = (int)(lad.FootY * 1000L + 500 - oy);
                bool mirror = lad.TopX < lad.FootX, sideways = Math.Abs(lad.TopX - lad.FootX) < Math.Abs(lad.TopY - lad.FootY);
                long age = W.Tick - lad.StageSince;
                int frame = lad.Stage switch
                {
                    LadderStage.Carried => -1,
                    LadderStage.Raising => age < 27 ? 3 : age < 54 ? 2 : 1,                  // the climb back to the wall: down, leaning out, upright
                    LadderStage.Standing => sideways ? 1 : 0,                              // against a wall to the north or south it is seen end on: upright
                    _ => age < 6 ? 1 : age < 14 ? 2 : 3,                                    // pushed off: upright, falling, down
                };
                if (frame < 0) continue;
                l.Add(new WarProp(WarKind.Ladder, fx, fy, 0, lad.Team, frame, 0, mirror));
            }
            foreach (var tw in al.Towers)
            {
                if (tw.X == long.MinValue || tw.Fallen) continue;
                l.Add(new WarProp(WarKind.Tower, (int)(tw.X - ox), (int)(tw.Y - oy), tw.Facing, 0, tw.Down ? 1 : 0));
            }
        }
        l.AddRange(DemoWar);
        _warTime = now;
        return l;
    }

    /// <summary>The end of a wagon (along its length) that lies nearer a point, in world mm.</summary>
    static (long X, long Y) EndToward(VehicleRow v, long px, long py)
    {
        double a = v.Facing * Math.Tau / 256, hx = Math.Cos(a) * 1600, hy = Math.Sin(a) * 1600;
        double d1 = Math.Pow(v.XMm + hx - px, 2) + Math.Pow(v.YMm + hy - py, 2), d2 = Math.Pow(v.XMm - hx - px, 2) + Math.Pow(v.YMm - hy - py, 2);
        return d1 <= d2 ? ((long)(v.XMm + hx), (long)(v.YMm + hy)) : ((long)(v.XMm - hx), (long)(v.YMm - hy));
    }

    /// <summary>A prop's place in the draw order among the fighters: things lying on the ground go first, standing things by their ground point.</summary>
    static int WarOrder(WarProp p) => p.Kind == WarKind.Cheval || (p.Kind == WarKind.Ladder && p.State >= 2) ? -50000 : p.YMm;

    /// <summary>Draws the fighters (unless the crowd layer does) and the war props together, back to front.</summary>
    void DrawFightersAndWar()
    {
        var slack = new List<(int X0, int Y0, int X1, int Y1, bool Slack)>();
        var props = CollectWar(slack);
        foreach (var (x0, y0, x1, y1) in DemoChains) slack.Add((x0, y0, x1, y1, false));
        float scale = Ppm / WarArt.PxPerM;
        int heroTeam = HeroF?.Team ?? 0;
        foreach (var c in slack) DrawChain(c.X0, c.Y0, c.X1, c.Y1, c.Slack, scale);
        var order = props.Select(p => (Y: WarOrder(p), P: p)).OrderBy(t => t.Y).ToList();
        int k = 0;
        void Props(int upTo) { while (k < order.Count && order[k].Y <= upTo) { DrawWar(order[k].P, scale, heroTeam); k++; } }
        if (_crowd == null)
        {
            foreach (var f in W.Fighters.OrderBy(f => (f.Act is FAct.Down or FAct.Dead ? -100000 : 0) + f.Y))
            {
                Props((f.Act is FAct.Down or FAct.Dead ? -100000 : 0) + f.Y);
                DrawFighter(f);
            }
        }
        else DrawBattleMarks();                                                  // the crowd layer draws the soldiers; this draws the hero's ring and the selected formations' outlines
        Props(int.MaxValue);
    }

    void DrawWar(WarProp p, float scale, int heroTeam)
    {
        var at = Screen(p.XMm, p.YMm);
        string faction = WarArt.Faction(p.Team, heroTeam);
        float width = p.Kind switch { WarKind.Wagon => 3.4f, WarKind.Chariot => 2.8f, WarKind.Tower => 3.4f, _ => 0f };
        if (width > 0) WarArt.Shadow(this, at, width * Ppm);
        WarArt.Draw(this, ArtAtlas.Shared, p, at, scale, faction);
    }

    /// <summary>A chain between two wagon ends: a sagging line of iron links (the palette's m3 with a darker m1 under it); a chain being cut hangs slack.</summary>
    void DrawChain(int x0, int y0, int x1, int y1, bool slack, float scale)
    {
        var lift = new Vector2(0, -24 * scale);                           // the hooks are on the bed, about a metre up
        var a = Screen(x0, y0) + lift; var b = Screen(x1, y1) + lift;
        int n = Math.Max(4, (int)(a.DistanceTo(b) / (3 * scale)));
        var pts = new Vector2[n + 1];
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n;
            pts[i] = a.Lerp(b, t) + new Vector2(0, MathF.Sin(t * MathF.PI) * (slack ? 7 : 3) * scale);
        }
        DrawPolyline(pts, new Color(0x2e / 255f, 0x30 / 255f, 0x34 / 255f), 3 * scale);
        DrawPolyline(pts, new Color(0x7a / 255f, 0x7f / 255f, 0x86 / 255f), 1.5f * scale);
    }
}

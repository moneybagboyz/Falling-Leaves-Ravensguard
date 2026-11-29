using System.Runtime.CompilerServices;
using Ravensguard.Content;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.WorldGen.Chunks;
using Ravensguard.Sim.WorldGen.Region;

namespace Ravensguard.Sim.Siege;

/// <summary>An engine standing on a tower top or wall platform: the metre cell, the build piece and the engine stat of the same id.</summary>
public readonly record struct WallMount(int X, int Y, string Piece, string Stat);

/// <summary>
/// P8-TW-1 (town walls 9): the engines on the walls. A mount is a build piece (<c>mount_springald</c>, <c>mount_great_crossbow</c>, <c>mount_traction_trebuchet</c>) on the platform level of a tower or gate; it stands while the piece and the wall
/// under it do, and is a target of the besiegers' shots like any wall piece. The garrison man them in order of the mounts' cells, as many as it has crew for (the stat's <c>crew</c>); each siege hour of daylight each manned mount looses the shots its reload
/// allows (the whole seconds of the hour over <c>reload_s</c>, stateless) by <see cref="EngineBook.Landing"/> and <see cref="EngineBook.Impact"/>, the path the besiegers' engines shoot by: at the nearest besieging engine in its range (counter-battery),
/// else the camp. Nothing here draws but the landing (stream 0x7C0, the engine id a function of the mount's cell).
/// </summary>
public static class WallBattery
{
    public const int DefenderEngineering = 20;
    private static readonly ConditionalWeakTable<PlacedTownWall, List<WallMount>> Positions = new();

    /// <summary>The mounts a circuit's units are drawn with (all rings; a mount only counts where it stands), in unit order.</summary>
    public static IReadOnlyList<WallMount> Planned(PlacedTownWall tw) => Positions.GetValue(tw, w =>
    {
        var list = new List<WallMount>();
        foreach (var u in TownWallUnits.All(w))
        {
            if (u.Kind is not (UnitKind.StoneTower or UnitKind.StoneGate) || TownWallGrids.Grid(w, u, w.Tier) is not { } g || g.Level(1) is not { } lv) continue;
            var (bx, by, bw, _) = TownWallUnits.BoxOf(w, u);
            for (int i = 0; i < lv.Fixture.Length; i++) if (lv.Fixture[i] is { } f && f.StartsWith("mount_", StringComparison.Ordinal)) list.Add(new WallMount(bx + i % bw, by + i / bw, f, f["mount_".Length..]));
        }
        return list;
    });

    /// <summary>The mounts of a circuit that stand now: the piece at the platform level and a wall cell under it.</summary>
    public static List<WallMount> Standing(PlacedTownWall tw, WallWorld walls)
    {
        var list = new List<WallMount>();
        foreach (var m in Planned(tw))
        {
            var fix = walls.Palette.Id(TileCode.Fixture(walls.CodeAt(m.X, m.Y, 1)));
            if (fix != m.Piece && walls.Construction?.BuiltAt(m.X, m.Y, 1, Ravensguard.Sim.Construction.GhostSlot.Fixture)?.Piece != m.Piece) continue;
            if (walls.Walls.Stat(walls.Construction?.BuiltAt(m.X, m.Y, 0)?.Piece ?? walls.StructureAt(m.X, m.Y, 0)) == null) continue;     // no wall under it: the tower is down
            list.Add(m);
        }
        return list;
    }

    /// <summary>The mounts the garrison can man: in the order of the list, while the crew lasts.</summary>
    public static List<WallMount> Manned(IReadOnlyList<WallMount> standing, int garrison, EngineTable table)
    {
        var list = new List<WallMount>();
        foreach (var m in standing)
        {
            var st = table.Stat(m.Stat); if (st == null) continue;
            if (garrison < st.Crew) continue;
            garrison -= st.Crew; list.Add(m);
        }
        return list;
    }

    /// <summary>The shots a stat looses in one hour of the world's clock: the whole reloads that finish in it (stateless: the same hour always gives the same count).</summary>
    public static int ShotsInHour(EngineStatDef st, long hour)
        => st.ReloadS <= 0 ? 0 : (int)(((hour + 1) * 3600) / st.ReloadS - (hour * 3600) / st.ReloadS);

    /// <summary>
    /// One siege hour of the defenders' battery: returns the shots loosed. <paramref name="campXMm"/> and <paramref name="campYMm"/> are the besiegers' camp. A no-op outside the shooting hours (the besiegers' own rule), with no standing mount or no crew.
    /// </summary>
    public static int Hour(PlacedTownWall tw, SiegeKit kit, WallWorld walls, Func<int> garrison, long hour, long campXMm, long campYMm, EntityId cause)
    {
        var book = kit.Book;
        if (!book.ShootingHour(hour % 24)) return 0;
        var standing = Standing(tw, walls); if (standing.Count == 0) return 0;
        var manned = Manned(standing, garrison(), book.Table);
        if (manned.Count == 0) return 0;
        kit.World.Walls = walls; kit.World.Cause = cause;
        int shots = 0;
        foreach (var m in manned)
        {
            var st = book.Table.Stat(m.Stat)!;
            long mx = m.X * 1000L + 500, my = m.Y * 1000L + 500;
            // the nearest besieging engine in range, ties by the engine's id; else the camp
            long tx = campXMm, ty = campYMm; bool engine = false; long best = long.MaxValue;
            foreach (var e in book.Engines.Values)
            {
                if (e.Disabled || e.Toppled || book.VehicleOf(e) is not { } v) continue;
                long dx = v.XMm - mx, dy = v.YMm - my, d2 = dx * dx + dy * dy;
                if (d2 < (long)st.MinRangeM * st.MinRangeM * 1_000_000 || d2 > (long)st.MaxRangeM * st.MaxRangeM * 1_000_000 || d2 >= best) continue;
                best = d2; tx = v.XMm; ty = v.YMm; engine = true;
            }
            if (!engine)
            {
                long dx = campXMm - mx, dy = campYMm - my, d2 = dx * dx + dy * dy;
                if (d2 < (long)st.MinRangeM * st.MinRangeM * 1_000_000 || d2 > (long)st.MaxRangeM * st.MaxRangeM * 1_000_000) continue;
            }
            int n = ShotsInHour(st, hour);
            var id = new EntityId(0x57414C4C00000000UL ^ ((ulong)(uint)m.X << 16) ^ (uint)m.Y);
            long momentum = (long)st.ShotG * st.ShotMmps / 1000;
            string note = book.Table.Kind(m.Stat) == EngineKind.Trebuchet ? "ch_note_sg_stone" : "ch_note_sg_bolt";
            for (int i = 0; i < n; i++)
            {
                uint serial = (uint)((hour * 3600) / Math.Max(1, st.ReloadS) + i);
                var (lx, ly) = book.Landing(id, serial, mx, my, tx, ty, DefenderEngineering, st);
                book.Impact(lx, ly, 0, momentum, note, hour * 3600 + i * Math.Max(1, st.ReloadS), kit.World, id.Value ^ ((ulong)serial << 40));
                shots++;
            }
        }
        return shots;
    }
}

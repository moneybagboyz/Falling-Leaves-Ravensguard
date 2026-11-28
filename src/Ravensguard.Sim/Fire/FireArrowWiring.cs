using Ravensguard.Sim.Combat.Melee2;
using Ravensguard.Sim.Core;

namespace Ravensguard.Sim.Burning;

/// <summary>
/// P8-LW-5 (leftovers 3.9): the game's side of a fire arrow. <c>FightWorld.FireArrowLanded</c> tells where an arrow came down in the bubble's millimetres; this maps that onto the fire world's cells (the bubble's origin plus the point,
/// in metres), strikes the topmost cell of that column whose fuel burns (a roof first, then an upper floor, then the ground's fixtures) with <see cref="FireArrows.Strike"/> (stream 0x851 keyed on the shot's serial), and lets the
/// fire run as Phase 6 fire, its cause a war's (<see cref="FireArrows.Cause"/>). Generated buildings are adopted into the room world first. Integer only.
/// </summary>
public static class FireArrowWiring
{
    /// <summary>The highest storey an arrow can find fuel on (a roof over three floors).</summary>
    public const int TopZ = 3;

    private static int FloorDiv(long a, int b) => (int)(a >= 0 ? a / b : -((-a + b - 1) / b));

    /// <summary>The world cell (metres) of a point in the bubble (millimetres) given the bubble's origin on the continent (millimetres).</summary>
    public static (int X, int Y) CellOf((long X, long Y) originMm, int xMm, int yMm) => (FloorDiv(originMm.X + xMm, 1000), FloorDiv(originMm.Y + yMm, 1000));

    /// <summary>The topmost storey of the column (x, y) whose fuel burns, or null when nothing there does (stone, bare ground).</summary>
    public static int? TopmostFuel(FireWorld fire, int x, int y)
    {
        fire.EnsureAdopted(x, y);
        for (int z = TopZ; z >= 0; z--) if (fire.FuelAt(x, y, z).Burns) return z;
        return null;
    }

    /// <summary>An arrow came down at (xMm, yMm) of the bubble: strikes the column's topmost fuel. Returns whether a cell took light.</summary>
    public static bool Land(FireWorld fire, (long X, long Y) originMm, int xMm, int yMm, uint serial, ulong seed, bool wet, long gameSec, EntityId shooter)
    {
        var (cx, cy) = CellOf(originMm, xMm, yMm);
        return TopmostFuel(fire, cx, cy) is int z && FireArrows.Strike(fire, cx, cy, z, gameSec, seed, serial, wet, shooter);
    }

    /// <summary>Sets <see cref="FightWorld.FireArrowLanded"/> so the fight's fire arrows light the fire world (the bubble calls this when it opens over a world that has one).</summary>
    public static void Attach(FightWorld w, FireWorld fire, (long X, long Y) originMm, ulong seed, Func<bool>? wet = null)
        => w.FireArrowLanded = (x, y, serial, shooter) => Land(fire, originMm, x, y, serial, seed, wet?.Invoke() ?? false, w.GameSec, EntityId.None);
}

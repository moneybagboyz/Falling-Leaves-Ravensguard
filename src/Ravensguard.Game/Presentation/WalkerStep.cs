using System;

namespace Ravensguard.Game.Presentation;

/// <summary>
/// How a worker walks to a station (P8-PP-2, presentation polish 2.2: construction workers and live staff walk to their stations as LOD-bridge people). The sim says which cell a worker belongs at; the view
/// walks the figure there at the bridge's walking pace instead of putting it there, so a crew arrives along the street the way a live person does. A worker far from the station (a teleport of the hero, a
/// new street window) is set down on it. Pure arithmetic in pixels for the tests.
/// </summary>
public static class WalkerStep
{
    /// <summary>The bridge's walk, a brisk 5 m/s (abstract spec decision A2), in pixels a second at 32 px a metre.</summary>
    public const float SpeedPx = 5f * 32f;
    /// <summary>Farther than this from the station (30 m) and the figure is set down on it.</summary>
    public const float TeleportPx = 30f * 32f;
    /// <summary>Where a new figure first stands: 5 m west of its station, so it walks in.</summary>
    public const float ArriveFromPx = 5f * 32f;

    /// <summary>Moves one step of <paramref name="dt"/> seconds toward the target; true while still walking, with the facing (dx, dy) of the step.</summary>
    public static bool Move(ref float x, ref float y, float tx, float ty, float dt, out float dx, out float dy)
    {
        dx = tx - x; dy = ty - y;
        float d = MathF.Sqrt(dx * dx + dy * dy);
        if (d <= 0.5f) { x = tx; y = ty; return false; }
        if (d >= TeleportPx) { x = tx; y = ty; return false; }
        float step = SpeedPx * Math.Max(0f, dt);
        if (step >= d) { x = tx; y = ty; return true; }
        x += dx / d * step; y += dy / d * step;
        return true;
    }
}

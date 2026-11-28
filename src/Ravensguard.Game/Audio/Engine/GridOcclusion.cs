using System;

namespace Ravensguard.Game.Audio.Engine;

/// <summary>
/// Occlusion over a wall grid (audio spec 3.2): walks the cells on the line between a sound and the listener at one cell a step and counts the wall cells (the cell of either end does not
/// count). <paramref name="isWall"/> answers for a cell of the sound's own storey; levels between are the difference in storeys. A snapshot reader, never a writer.
/// </summary>
public sealed class GridOcclusion(Func<int, int, int, bool> isWall, int cellMm = 1000) : IOcclusionProbe
{
    public (int Walls, int Levels) Between(long ax, long ay, int alevel, long bx, long by, int blevel)
    {
        int levels = Math.Abs(alevel - blevel), walls = 0;
        long dx = bx - ax, dy = by - ay;
        int steps = (int)Math.Max(1, Math.Max(Math.Abs(dx), Math.Abs(dy)) / cellMm);
        int lastCx = int.MinValue, lastCy = int.MinValue;
        int ac = (int)Math.Floor(ax / (double)cellMm), ar = (int)Math.Floor(ay / (double)cellMm), bc = (int)Math.Floor(bx / (double)cellMm), br = (int)Math.Floor(by / (double)cellMm);
        for (int i = 1; i < steps; i++)
        {
            int cx = (int)Math.Floor((ax + dx * i / (double)steps) / cellMm), cy = (int)Math.Floor((ay + dy * i / (double)steps) / cellMm);
            if ((cx == lastCx && cy == lastCy) || (cx == ac && cy == ar) || (cx == bc && cy == br)) continue;
            lastCx = cx; lastCy = cy;
            if (isWall(cx, cy, alevel)) walls++;
        }
        return (walls, levels);
    }
}

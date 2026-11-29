using System.Collections.Generic;

namespace Ravensguard.Game.Presentation;

/// <summary>
/// The horse wound diagram of the mounted paper-doll (P8-PP-2, presentation polish 2.2): the mount's parts as boxes of a side view, so a called shot at the horse shows where it is hurt. Each cell names a part of
/// the horse body plan (<c>content/base/bodies/horse.jsonc</c>) by its plan id, with the side suffix for the legs (<c>_l</c> is the near side, <c>_r</c> the far side, drawn a little behind). Plain C# for the tests, which check
/// that every targetable part of the plan has a cell.
/// </summary>
public static class HorseDiagram
{
    public const int Width = 112, Height = 90;

    /// <summary>A cell: the plan's part id, its box (x, y, w, h) in diagram pixels, and whether it is the far side (drawn darker).</summary>
    public readonly record struct Cell(string PartId, int X, int Y, int W, int H, bool Far);

    public static readonly IReadOnlyList<Cell> Cells =
    [
        new("rump", 8, 26, 26, 28, false), new("belly", 34, 32, 22, 22, false), new("chest", 56, 26, 26, 28, false),
        new("neck", 72, 6, 16, 26, false), new("head", 86, 0, 24, 16, false),
        new("hind_leg_u_r", 20, 54, 9, 17, true), new("hind_leg_l_r", 20, 71, 9, 17, true), new("fore_leg_u_r", 70, 54, 9, 17, true), new("fore_leg_l_r", 70, 71, 9, 17, true),
        new("hind_leg_u_l", 11, 54, 9, 17, false), new("hind_leg_l_l", 11, 71, 9, 17, false), new("fore_leg_u_l", 61, 54, 9, 17, false), new("fore_leg_l_l", 61, 71, 9, 17, false),
    ];

    /// <summary>The wound shade of a part: 0 none, 1 a wound, 2 bleeding, 3 missing.</summary>
    public static int Shade(bool missing, bool bleeding, bool wounded) => missing ? 3 : bleeding ? 2 : wounded ? 1 : 0;
}

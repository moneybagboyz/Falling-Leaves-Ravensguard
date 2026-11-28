using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Ravensguard.Game.Presentation;

/// <summary>
/// The text of a survey report for the clipboard (P8-PP-2, presentation polish 2.2: copying a survey report): a heading, then a line for each thing known, ordered by tile and resource, so a pasted survey reads the same
/// every time. The lines are made by the caller in the player's language; this keeps their order and bounds the length. Plain C# for the tests.
/// </summary>
public static class SurveyCopy
{
    public const int MaxLines = 400;

    /// <summary>One thing known: its tile (row-major in the region), the resource code and its line of text.</summary>
    public readonly record struct Line(int Tile, int Resource, string Text);

    public static string Text(string heading, IEnumerable<Line> lines)
    {
        var sb = new StringBuilder(heading).Append('\n');
        foreach (var l in lines.OrderBy(l => l.Tile).ThenBy(l => l.Resource).Take(MaxLines)) sb.Append(l.Text).Append('\n');
        return sb.ToString();
    }
}

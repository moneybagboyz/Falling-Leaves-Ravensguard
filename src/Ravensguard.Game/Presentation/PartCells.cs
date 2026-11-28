using System;
using System.Collections.Generic;
using System.Linq;

namespace Ravensguard.Game.Presentation;

/// <summary>The state of a vehicle cell for the part grid: what its worst part is. Each has its own mark as well as its colour (a tick, a cross, a ring, a half).</summary>
public enum CellState : byte { Whole, Worn, Broken, ToFit, Fitting }

/// <summary>One cell of the part grid: its place (column, row from the rear, deck), the state of its worst part, the least hit points among its parts in permille and how many parts stack there.</summary>
public readonly record struct PartCell(int X, int Y, int Deck, CellState State, int HpPm, int Parts);

/// <summary>
/// The part grid of the vehicle panel (P8-PP-2, presentation polish 2.2: the vehicle panel as a part grid): the parts of a vehicle folded to one cell per place, each showing its worst part, so a broken axle or a wheel still to
/// fit is seen where it is. Plain C# for the tests.
/// </summary>
public static class PartCells
{
    /// <summary>A part as the grid reads it: its place, its state (0 ghost, 1 in progress, 2 built, 3 broken, as the sim's <c>PartState</c>) and its hit points as permille of the part's whole.</summary>
    public readonly record struct Part(int X, int Y, int Deck, int State, int HpPm);

    /// <summary>The state of one part: a ghost is to fit, in progress is fitting, broken is broken, a built part below 700 permille is worn.</summary>
    public static CellState Of(int state, int hpPm) => state switch { 0 => CellState.ToFit, 1 => CellState.Fitting, 3 => CellState.Broken, _ => hpPm < 700 ? CellState.Worn : CellState.Whole };

    /// <summary>Folds parts to cells, ordered by deck, row, column. The worst state of a cell is the one that shows (broken, then to fit, fitting, worn, whole).</summary>
    public static IReadOnlyList<PartCell> Fold(IEnumerable<Part> parts)
    {
        static int Rank(CellState s) => s switch { CellState.Broken => 4, CellState.ToFit => 3, CellState.Fitting => 2, CellState.Worn => 1, _ => 0 };
        var cells = new Dictionary<(int, int, int), PartCell>();
        foreach (var p in parts)
        {
            var s = Of(p.State, p.HpPm); var key = (p.Deck, p.Y, p.X);
            if (!cells.TryGetValue(key, out var c)) cells[key] = new PartCell(p.X, p.Y, p.Deck, s, p.State is 2 or 3 ? p.HpPm : 1000, 1);
            else cells[key] = c with { State = Rank(s) > Rank(c.State) ? s : c.State, HpPm = p.State is 2 or 3 ? Math.Min(c.HpPm, p.HpPm) : c.HpPm, Parts = c.Parts + 1 };
        }
        return [.. cells.Values.OrderBy(c => c.Deck).ThenBy(c => c.Y).ThenBy(c => c.X)];
    }

    /// <summary>The mark drawn in a cell besides its colour: a tick (whole), a tilde (worn), a cross (broken), a ring (to fit), a half disc (fitting).</summary>
    public static string Mark(CellState s) => s switch { CellState.Whole => "+", CellState.Worn => "~", CellState.Broken => "x", CellState.ToFit => "o", _ => "/" };
}

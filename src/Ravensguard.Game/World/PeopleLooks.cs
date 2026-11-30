using System.Collections.Generic;
using System.Linq;
using Ravensguard.Sim.People;

namespace Ravensguard.Game.World;

/// <summary>
/// Puts a person's chosen look (<see cref="Appearance"/>: hair style, hair colour, skin tone, all from the stable id) on a layer list and on a figure: the hair layer of the style replaces any other, and
/// <see cref="RigActor.Paint"/> swaps the baked brown hair and fair skin for the person's own. Under a hood or a helm the long styles are drawn short (the hair is under it).
/// </summary>
public static class PeopleLooks
{
    /// <summary>The layers with the style's hair layer in place of any hair layer they had.</summary>
    public static string[] WithHair(IEnumerable<string> layers, Appearance.Look look)
    {
        var l = layers.Where(x => !x.StartsWith("hair_", System.StringComparison.Ordinal)).ToList();
        int style = look.HairStyle;
        if ((l.Contains("hood") || l.Contains("helm")) && style is Appearance.Long or Appearance.Braided or Appearance.Tied) style = Appearance.Short;
        int at = l.IndexOf("body");
        l.Insert(at + 1, "hair_" + Appearance.HairStyles[style]);
        return [.. l];
    }

    /// <summary>A stable number for a name (string.GetHashCode differs between runs).</summary>
    public static ulong StableId(string s)
    {
        ulong h = 1469598103934665603UL;
        foreach (char c in s) { h ^= c; h *= 1099511628211UL; }
        return h;
    }
}

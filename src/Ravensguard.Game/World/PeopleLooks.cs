using System.Collections.Generic;
using System.Linq;
using Ravensguard.Content;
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

    static readonly string[] BodyArmour = ["mail", "plate", "surcoat", "gambeson"];

    /// <summary>
    /// A woman's layers: with no body armour (mail, plate, a surcoat or a gambeson) the tunic is her dress; with none of either she gets the dress after the shirt. In armour she stays in armour. Men's layers are returned as they are.
    /// </summary>
    public static string[] Gown(IEnumerable<string> layers, bool female)
    {
        var l = layers.ToList();
        if (!female || l.Any(x => System.Array.IndexOf(BodyArmour, x) >= 0)) return [.. l];
        int t = l.IndexOf("tunic");
        if (t >= 0) { if (l.Contains("dress")) l.RemoveAt(t); else l[t] = "dress"; }
        else if (!l.Contains("dress")) l.Insert(System.Math.Max(l.IndexOf("linen"), l.IndexOf("body")) + 1, "dress");
        return [.. l];
    }

    static ContentDatabase? _biasDb;
    static readonly Dictionary<int, Appearance.Bias?> _bias = new();
    /// <summary>The look bias of a culture index (its content's <c>looks</c> weights), or null for the plain mix. Cached per content database.</summary>
    public static Appearance.Bias? BiasOf(ContentDatabase? db, int culture)
    {
        if (db == null || culture < 0) return null;
        if (!ReferenceEquals(db, _biasDb)) { _bias.Clear(); _biasDb = db; }
        if (_bias.TryGetValue(culture, out var b)) return b;
        var l = Ravensguard.Sim.Faith.ReligionBook.CultureOf(db, culture)?.Looks;
        return _bias[culture] = l == null ? null : Appearance.Bias.FromMaps(l.Hair, l.Skin);
    }

    /// <summary>A stable number for a name (string.GetHashCode differs between runs).</summary>
    public static ulong StableId(string s)
    {
        ulong h = 1469598103934665603UL;
        foreach (char c in s) { h ^= c; h *= 1099511628211UL; }
        return h;
    }
}

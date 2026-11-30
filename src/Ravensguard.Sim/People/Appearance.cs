using System;
using System.Collections.Generic;
using Ravensguard.Sim.Core;

namespace Ravensguard.Sim.People;

/// <summary>
/// How a person looks, chosen from their stable id (view only, never fed back into the sim): one of six hair styles, one of eight hair colours and one of five skin tones. The same id, sex and age always give the
/// same look. Women mostly wear their hair long, braided or tied; the old go grey and then white; men go bald with age; children never do.
/// </summary>
public static class Appearance
{
    public static readonly string[] HairStyles = ["cropped", "short", "tied", "long", "braided", "bald"];
    public static readonly string[] HairColours = ["black", "dark_brown", "brown", "auburn", "red", "blonde", "grey", "white"];
    public static readonly string[] SkinTones = ["pale", "fair", "olive", "brown", "dark"];

    public const int Cropped = 0, Short = 1, Tied = 2, Long = 3, Braided = 4, Bald = 5;
    public const int Grey = 6, White = 7;

    public readonly record struct Look(int HairStyle, int HairColour, int Skin)
    {
        public string StyleName => HairStyles[HairStyle];
        public string ColourName => HairColours[HairColour];
        public string SkinName => SkinTones[Skin];
    }

    // out of 12: black 2, dark brown 3, brown 3, auburn 1, red 1, blonde 2
    static readonly int[] ColourBag = [0, 0, 1, 1, 1, 2, 2, 2, 3, 4, 5, 5];
    // out of 12: pale 3, fair 5, olive 2, brown 1, dark 1
    static readonly int[] SkinBag = [0, 0, 0, 1, 1, 1, 1, 1, 2, 2, 3, 4];

    /// <summary>A culture's weights over the hair colours and skin tones (one weight per entry of <see cref="HairColours"/> and <see cref="SkinTones"/>; an all-zero row means no bias).</summary>
    public sealed record Bias(int[] Hair, int[] Skin)
    {
        /// <summary>Builds a bias from content's name to weight maps; names not listed weigh 0, unknown names are ignored.</summary>
        public static Bias FromMaps(IReadOnlyDictionary<string, int>? hair, IReadOnlyDictionary<string, int>? skin)
        {
            var h = new int[HairColours.Length]; var s = new int[SkinTones.Length];
            if (hair != null) foreach (var (k, w) in hair) { int i = Array.IndexOf(HairColours, k); if (i >= 0) h[i] = Math.Max(0, w); }
            if (skin != null) foreach (var (k, w) in skin) { int i = Array.IndexOf(SkinTones, k); if (i >= 0) s[i] = Math.Max(0, w); }
            return new Bias(h, s);
        }
    }

    static int Pick(int[] weights, int[] bag, ulong h)
    {
        int total = 0; foreach (var w in weights) total += w;
        if (total <= 0) return bag[(int)(h % (ulong)bag.Length)];
        int r = (int)(h % (ulong)total);
        for (int i = 0; i < weights.Length; i++) { if (r < weights[i]) return i; r -= weights[i]; }
        return bag[(int)(h % (ulong)bag.Length)];
    }

    /// <summary>The look of a person. <paramref name="ageYears"/> below 0 means unknown (treated as a grown adult).</summary>
    /// <param name="bias">Their culture's weights over hair colour and skin tone (null: the plain mix); the draw is the same stable one, only its table differs.</param>
    public static Look Of(ulong personId, Sex sex, int ageYears, Bias? bias = null)
    {
        ulong h = DetRng.Mix(personId ^ 0x4C4F4F4B53554954UL);
        int age = ageYears < 0 ? 30 : ageYears;
        bool child = age < 14;
        int r = (int)(h % 12); h = DetRng.Mix(h);
        int style;
        if (sex == Sex.Female)
            style = r switch { < 5 => Long, < 7 => Braided, < 10 => Tied, < 11 => Short, _ => child ? Short : Cropped };
        else
        {
            style = r switch { < 3 => Cropped, < 7 => Short, < 8 => Tied, < 9 => Long, < 10 => Braided, _ => Short };
            if (child && style == Long) style = Short;
            // men thin with age: past fifty a third go bald; an odd one earlier
            if (!child && ((age >= 50 && (h % 3) == 0) || (age >= 35 && (h % 17) == 0))) style = Bald;
        }
        h = DetRng.Mix(h);
        int colour = bias != null ? Pick(bias.Hair, ColourBag, h) : ColourBag[(int)(h % (ulong)ColourBag.Length)]; h = DetRng.Mix(h);
        int grey = (int)(h % 100); h = DetRng.Mix(h);
        // greying: from forty a growing share, mostly white from the late sixties
        int chance = age < 40 ? 0 : Math.Min(100, (age - 38) * 5);
        if (grey < chance) colour = (age >= 68 && grey % 3 != 0) || age >= 78 ? White : Grey;
        int skin = bias != null ? Pick(bias.Skin, SkinBag, h) : SkinBag[(int)(h % (ulong)SkinBag.Length)];
        return new Look(style, colour, skin);
    }
}

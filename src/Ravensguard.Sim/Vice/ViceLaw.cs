using Ravensguard.Sim.Core;
using RegionData = Ravensguard.Sim.WorldGen.Region.Region;

namespace Ravensguard.Sim.Vice;

/// <summary>
/// The law of the vices (P8-LV-3 spec 1): each culture names a stance for gaming houses and for the baths; a fief's lord may differ. An AI lord's stance is drawn once from his fief (stream 0x8D0: a lax lord one in
/// seven, a stern one one in seven), a faith that condemns the vice tightens its lords one step, and a hero lord's own order (<see cref="ViceBook.Stances"/>) beats all of it. Pure over the book, the seed and the region:
/// the same place gives the same answer however often it is asked, and nothing is saved.
/// </summary>
public static class ViceLaw
{
    /// <summary>A lord is lax below this draw (permille) and stern at or above the other.</summary>
    public const int LaxLordPm = 150, SternLordPm = 850;
    /// <summary>The licence for a season, in mites, paid to the fief treasury (a gaming house, the baths).</summary>
    public const long GamingLicence = 600, StewsLicence = 900;
    /// <summary>What the guards fine a raided house (capped at its box), and the raids after which it is shut.</summary>
    public const long RaidFine = 400;
    public const int RaidsToClose = 2;

    public static string Id(ViceKind k) => k == ViceKind.Gaming ? "gaming" : "stews";
    public static ViceKind? KindOf(string? vice) => vice switch { "gaming" => ViceKind.Gaming, "stews" => ViceKind.Stews, _ => null };
    public static long LicenceOf(ViceKind k) => k == ViceKind.Gaming ? GamingLicence : StewsLicence;
    public static string CrimeOf(ViceKind k) => k == ViceKind.Gaming ? "unlicensed_gaming" : "unlicensed_stews";
    public static ViceStance Parse(string? s, ViceStance dflt) => s switch { "free" => ViceStance.Free, "licensed" => ViceStance.Licensed, "banned" => ViceStance.Banned, _ => dflt };
    public static ViceView ParseView(string? s) => s switch { "accept" => ViceView.Accept, "condemn" => ViceView.Condemn, _ => ViceView.Frown };

    /// <summary>The law of <paramref name="kind"/> in a settlement.</summary>
    public static ViceStance StanceAt(ViceBook book, ulong seed, RegionData region, int settlement, ViceKind kind)
    {
        if ((uint)settlement >= (uint)region.Settlements.Count) return ViceStance.Banned;
        var set = region.Settlements[settlement]; int fief = set.FiefIndex;
        if (fief >= 0 && book.Stances.TryGetValue((fief, (byte)kind), out var own)) return (ViceStance)own;
        var arr = kind == ViceKind.Gaming ? book.CultureGaming : book.CultureStews;
        int c = set.Culture;
        int step = (c >= 0 && c < arr.Length ? (int)arr[c] : kind == ViceKind.Gaming ? (int)ViceStance.Licensed : (int)ViceStance.Banned);
        if (fief >= 0)
        {
            int d = DetRng.Range(seed, 0, (ulong)(uint)fief * 2UL + (ulong)kind, RngStreams.ViceStance, 0, 0, 1000);
            step += d < LaxLordPm ? -1 : d >= SternLordPm ? 1 : 0;
        }
        if (ViewAt(book, set.Culture) == ViceView.Condemn) step++;
        return (ViceStance)Math.Clamp(step, 0, 2);
    }

    /// <summary>The view of the vices of the faith of a culture.</summary>
    public static ViceView ViewAt(ViceBook book, int culture) => culture >= 0 && culture < book.CultureView.Length ? book.CultureView[culture] : ViceView.Frown;

    /// <summary>Whether a house of the vice may stand open today: a free place, or a licensed one whose licence is paid for this season.</summary>
    public static bool Legal(ViceStance stance, HouseRow row, int season) => stance == ViceStance.Free || stance == ViceStance.Licensed && row.LicenceSeason == season;
}

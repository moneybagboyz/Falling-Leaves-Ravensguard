using Ravensguard.Sim.Abstract;

namespace Ravensguard.Sim.People.Vital;

/// <summary>
/// P8-EA-1b: the living gate of marriage, the half of "housing and land regulate population" (plan 4A.2) that the dwelling gate alone left out. The historical niche: a couple marries when it has a
/// dwelling and a living, which is either a holding of enough arable acres for the household (plan 3a: about 2.3 acres a head, <see cref="VitalRates.LivingAcresPerHeadX10"/>) or a paid place
/// (an employer, a craft or trade of one's own, service). Gentry live by their rents. Integer maths only; no random draw; the snapshot is made once a round and read in stable id order.
/// </summary>
public sealed class Livelihood
{
    private readonly SimWorld _w;
    private readonly int[] _acres;
    private readonly int _perHeadX10;
    private readonly Production.LabourMarket? _labour;

    private Livelihood(SimWorld w)
    {
        _w = w; _perHeadX10 = w.Rates.LivingAcresPerHeadX10; _labour = w.Get<EconomyWorld>()?.Labour;
        var pop = w.Population; _acres = new int[w.Households.Count];
        var holders = pop.ParcelHolder; var parcels = pop.Region.Parcels;
        for (int p = 0; p < holders.Length && p < parcels.Count; p++)
        {
            int h = holders[p];
            if (h >= 0 && h < _acres.Length) _acres[h] += parcels[p].FieldCount;
        }
    }

    /// <summary>The gate for a world, or null when its rates carry none (a world without an economy).</summary>
    public static Livelihood? For(SimWorld w) => w.Rates.LivingAcresPerHeadX10 > 0 ? new Livelihood(w) : null;

    /// <summary>Arable acres (field acres of the parcels it holds) of household <paramref name="hh"/>.</summary>
    public int AcresOf(int hh) => (uint)hh < (uint)_acres.Length ? _acres[hh] : 0;

    /// <summary>True when household <paramref name="hh"/>, with <paramref name="extra"/> more mouths, lives by its own land: its acres cover the head count at the plan's acres a head. A gentry household lives by its rents.</summary>
    public bool Landed(int hh, int extra)
    {
        var hht = _w.Households;
        if (hht.Class[hh] == SocialClass.Gentry) return true;
        return (long)AcresOf(hh) * 10 >= (long)_perHeadX10 * (hht.MemberCount[hh] + extra);
    }

    /// <summary>True when the person holds a paid place: on a business's books, an employer, or a craft, trade or service of his own. A farm hand, a labourer or a spinner has none (a farm lives by its land).</summary>
    public bool Paid(int p)
    {
        var pt = _w.People;
        if (pt.Employer[p] >= 0 || (_labour?.IsStaff(p) ?? false)) return true;
        return pt.Occupation[p] is not (Occupation.None or Occupation.Labourer or Occupation.Spinner or Occupation.Farmer or Occupation.Ploughman or Occupation.Shepherd);
    }

    /// <summary>True when a couple of these two would have a living: a paid place of either, or land at the household of either that has room for one more.</summary>
    public bool Couple(int man, int woman)
    {
        var pt = _w.People;
        return Paid(man) || Paid(woman) || Landed(pt.Household[man], 1) || Landed(pt.Household[woman], 1);
    }
}

using Ravensguard.Sim.Abstract;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.People;
using Ravensguard.Sim.People.Vital;
using Ravensguard.Sim.Tests.Economy;

namespace Ravensguard.Sim.Tests.PopulationRates;

/// <summary>
/// P8-EA-1b: the living gate of marriage (plan 4A.2, "housing and land regulate population"). A couple weds only when it has a dwelling and a living: a holding of enough arable acres for
/// the household (2.3 acres a head) or a paid place (an employer, a craft, service). A couple with a dwelling and no living does not wed, and does not wait for a cottage either.
/// </summary>
public class LivingGateTests
{
    private static readonly VitalRates Gated = VitalRates.Default with { MarryChancePctPerSeason = 100, ChronicleEveryEvent = true, LivingAcresPerHeadX10 = 23 };

    private static (Synth S, SimWorld W) TenCouples(int vacancies, Action<Synth, int>? grooms = null)
    {
        var s = new Synth();
        for (int i = 0; i < 10; i++)
        {
            int girl = s.Household(3, (Sex.Male, 50), (Sex.Female, 48), (Sex.Female, 20));       // beds 3: full, so the stem family cannot take a groom in
            s.Marry(s.MemberOf(girl, 0), s.MemberOf(girl, 1));
            s.People.Father[s.MemberOf(girl, 2)] = s.MemberOf(girl, 0); s.People.Mother[s.MemberOf(girl, 2)] = s.MemberOf(girl, 1);
            int boy = s.Household(3, (Sex.Male, 50), (Sex.Female, 48), (Sex.Male, 23));
            s.Marry(s.MemberOf(boy, 0), s.MemberOf(boy, 1));
            s.People.Father[s.MemberOf(boy, 2)] = s.MemberOf(boy, 0); s.People.Mother[s.MemberOf(boy, 2)] = s.MemberOf(boy, 1);
            grooms?.Invoke(s, s.MemberOf(boy, 2));
        }
        s.Vacancies(vacancies);
        return (s, s.Build(Gated));
    }

    [Fact]
    public void ThreeVacantDwellings_ButNoLiving_MakeNoWeddings_AndNobodyWaitsForACottage()
    {
        var (_, w) = TenCouples(3);
        int hh0 = w.Households.Count;
        int weddings = Marriage.Run(w, GameTime.FromGameHours(w.State.HourDone), new RegionOutbox(w.Ids), seasonal: true);
        Assert.Equal(0, weddings);
        Assert.Equal(hh0, w.Households.Count);
        Assert.DoesNotContain(Enumerable.Range(0, w.People.Count), i => w.People.MarriageWait[i] > 0);        // the growth builds no cottage for them: it counts the women who wait
    }

    [Fact]
    public void ThreeVacantDwellings_AndThreePaidGrooms_MakeThreeWeddings_OfThosePaidGrooms()
    {
        var paid = new List<int>();
        var (_, w) = TenCouples(3, (s, groom) => { if (paid.Count < 3) { s.People.Occupation[groom] = Occupation.Smith; paid.Add(groom); } });
        int weddings = Marriage.Run(w, GameTime.FromGameHours(w.State.HourDone), new RegionOutbox(w.Ids), seasonal: true);
        Assert.Equal(3, weddings);
        Assert.All(paid, g => Assert.True(w.People.Spouse[g] >= 0, "a groom with a trade weds"));
        Assert.Equal(3, Enumerable.Range(0, w.People.Count).Count(i => w.People.Sex[i] == Sex.Male && w.AgeOn(i, w.State.HourDone / 24) == 23 && w.People.Spouse[i] >= 0));
    }

    [Fact]
    public void AMenialHand_HasNoLiving_ButAHiredHand_Has()
    {
        var (_, w) = TenCouples(3, (s, groom) => s.People.Occupation[groom] = Occupation.Labourer);
        Assert.Equal(0, Marriage.Run(w, GameTime.FromGameHours(w.State.HourDone), new RegionOutbox(w.Ids), seasonal: true));
        var (s2, w2) = TenCouples(3, (s, groom) => s.People.Occupation[groom] = Occupation.Labourer);
        for (int i = 0; i < w2.People.Count; i++) if (w2.AgeOn(i, w2.State.HourDone / 24) == 23 && w2.People.Sex[i] == Sex.Male) w2.People.Employer[i] = 0;      // on a business's books
        Assert.Equal(3, Marriage.Run(w2, GameTime.FromGameHours(w2.State.HourDone), new RegionOutbox(w2.Ids), seasonal: true));
        _ = s2;
    }

    /// <summary>A widower head with a free bed and a bride in her parents' full house; the widower's household holds a parcel of <paramref name="acres"/> or more field acres and <paramref name="extra"/> more people.</summary>
    private static (SimWorld W, int Groom, int Bride, int Acres) Widower(int extra)
    {
        var s = new Synth();
        var members = new List<(Sex, int)> { (Sex.Male, 30) };
        for (int i = 0; i < extra; i++) members.Add((Sex.Female, 8));
        int man = s.Household(40, members.ToArray());
        int girl = s.Household(3, (Sex.Male, 50), (Sex.Female, 48), (Sex.Female, 24));
        s.Marry(s.MemberOf(girl, 0), s.MemberOf(girl, 1));
        s.People.Father[s.MemberOf(girl, 2)] = s.MemberOf(girl, 0); s.People.Mother[s.MemberOf(girl, 2)] = s.MemberOf(girl, 1);
        var w = s.Build(Gated);
        var parcels = w.Population.Region.Parcels;
        int pi = Enumerable.Range(0, parcels.Count).OrderByDescending(i => parcels[i].FieldCount).ThenBy(i => i).First();
        w.Population.ParcelHolder[pi] = man; w.Households.ParcelCount[man] = 1;
        return (w, s.MemberOf(man, 0), s.MemberOf(girl, 2), parcels[pi].FieldCount);
    }

    [Fact]
    public void AHoldingOfEnoughAcres_IsALiving_ForTheBrideWhoJoinsIt()
    {
        var (w, groom, bride, acres) = Widower(extra: 1);
        Assert.True(acres * 10 >= 23 * 3, "the test parcel covers three mouths: " + acres);
        Assert.Equal(1, Marriage.Run(w, GameTime.FromGameHours(w.State.HourDone), new RegionOutbox(w.Ids), seasonal: true));
        Assert.Equal(groom, w.People.Spouse[bride]);
    }

    [Fact]
    public void AHoldingTooSmallForOneMoreMouth_IsNoLiving()
    {
        var (w, _, bride, acres) = Widower(extra: 1);
        int mouths = acres * 10 / 23;                                                       // the people the parcel feeds at 2.3 acres a head
        var (w2, _, bride2, _) = Widower(extra: mouths - 1);                               // that many already under the roof: one more is one too many
        Assert.Equal(0, Marriage.Run(w2, GameTime.FromGameHours(w2.State.HourDone), new RegionOutbox(w2.Ids), seasonal: true));
        Assert.True(w2.People.Spouse[bride2] < 0);
        Assert.Equal(1, Marriage.Run(w, GameTime.FromGameHours(w.State.HourDone), new RegionOutbox(w.Ids), seasonal: true));      // while the household with room weds
        Assert.True(w.People.Spouse[bride] >= 0);
    }

    /// <summary>Thirty empty dwellings and a head count: the surplus pull of the immigration quota (the empty dwellings the region's own waiting couples do not need).</summary>
    private static long Quota(VitalRates rates, long alive)
    {
        var s = new Synth(); s.Household(5, (Sex.Male, 30), (Sex.Female, 28)); s.Vacancies(30);
        var w = s.Build(rates);
        w.Vital.Alive = alive; w.Vital.Year(0);                                              // the year row remembers the head count the region started with: no shortfall
        return PopulationMigrationSystem.ImmigrationQuota(w);
    }

    [Fact]
    public void EmptyDwellings_DrawSettlersOnlyWhileTheFieldsStillFeedThem_AtTwoAndAThirdAcresAHead()
    {
        var region = new Synth().Build(Gated).Population.Region;
        long acres = region.Parcels.Sum(p => p.FieldCount), feeds = acres * 10 / 23;
        Assert.True(Quota(Gated, feeds + 5_000) == 0, "a region over what its fields feed takes no surplus settlers");
        Assert.True(Quota(Gated, feeds - 5_000) > 0, "a region under it does");
        Assert.True(Quota(VitalRates.Default, feeds + 5_000) > 0, "without the gate the empty dwellings alone draw them");
    }

    [Fact]
    public void WithoutTheGate_EveryCoupleWithAHomeWeds()
    {
        var s = new Synth();
        for (int i = 0; i < 4; i++)
        {
            int g = s.Household(3, (Sex.Male, 50), (Sex.Female, 48), (Sex.Female, 20)); s.Marry(s.MemberOf(g, 0), s.MemberOf(g, 1));
            int b = s.Household(3, (Sex.Male, 50), (Sex.Female, 48), (Sex.Male, 23)); s.Marry(s.MemberOf(b, 0), s.MemberOf(b, 1));
        }
        s.Vacancies(2);
        var w = s.Build(VitalRates.Default with { MarryChancePctPerSeason = 100 });
        Assert.Equal(2, Marriage.Run(w, GameTime.FromGameHours(w.State.HourDone), new RegionOutbox(w.Ids), seasonal: true));
    }
}

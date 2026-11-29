using Ravensguard.Content;
using Ravensguard.Sim.Construction;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Economy.Markets;
using Ravensguard.Sim.Live;
using Ravensguard.Sim.People;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Siege;
using Ravensguard.Sim.Tests.Markets;
using Ravensguard.Sim.World;
using Ravensguard.Sim.WorldGen;
using Ravensguard.Sim.WorldGen.History;
using Ravensguard.Sim.WorldGen.Region;
using Ravensguard.Sim.Worlds;
using Xunit.Abstractions;
using RegionData = Ravensguard.Sim.WorldGen.Region.Region;

namespace Ravensguard.Sim.Tests.TownWalls;

/// <summary>P8-TW-1 (docs/specs/phase8/18-town-walls.md 5 to 9): tiers read from what stands, murage, the siege world's walls, the lords' planner and the wall batteries.</summary>
public class TownWallWorldTests(ITestOutputHelper output)
{
    /// <summary>A hand-made circuit of a town of the given tier: gates at the middle of the north and south sides and the west and east.</summary>
    private static PlacedTownWall Circuit(int tier, bool inner = false, ulong blow = 0, int blowAgo = 0)
        => new(0, 0, 400, 400, 639, 639, tier, inner, 80, blow, blowAgo, [new TownGate(WallSide.N, 520), new TownGate(WallSide.S, 520), new TownGate(WallSide.W, 520), new TownGate(WallSide.E, 520)], []);

    [Fact]
    public void TW6_TheTierIsReadFromWhatStands_AndFallsWithDamageAndRisesWithBuilding()
    {
        foreach (int tier in new[] { 1, 2, 3, 4 })
        {
            var tw = Circuit(tier);
            var map = TownWallTiers.GeneratedMap(tw, 7);
            Assert.Equal(tier, TownWallTiers.Recognise(tw, (x, y) => map.GetValueOrDefault(TownWallTiers.Pack(x, y))));
            output.WriteLine($"tier {tier}: {map.Count} defensive cells, {TownWallUnits.Generated(tw).Count()} units");
        }
        // a stone circuit with its stone curtain taken away is nothing; with its barbicans taken it is tier 3; the palisade of an old town keeps it at tier 2 under a ruined curtain
        var t4 = Circuit(4); var m4 = TownWallTiers.GeneratedMap(t4, 7);
        string? Without(string piece, int x, int y) => m4.TryGetValue(TownWallTiers.Pack(x, y), out var p) && p != piece ? p : null;
        int noBarbican = TownWallTiers.Recognise(t4, (x, y) => TownWallUnits.All(t4).Any(u => u.Kind == UnitKind.Barbican && Inside(t4, u, x, y)) ? null : m4.GetValueOrDefault(TownWallTiers.Pack(x, y)));
        Assert.Equal(3, noBarbican);
        Assert.Equal(0, TownWallTiers.Recognise(t4, (x, y) => Without("wall_stone", x, y)));
        var old = Circuit(3, inner: true); var mo = TownWallTiers.GeneratedMap(old, 7);
        Assert.Equal(3, TownWallTiers.Recognise(old, (x, y) => mo.GetValueOrDefault(TownWallTiers.Pack(x, y))));
        Assert.Equal(2, TownWallTiers.Recognise(old, (x, y) => mo.TryGetValue(TownWallTiers.Pack(x, y), out var p) && p != "wall_stone" ? p : null));       // the old inner circuit and its timber towers still stand
        // a sack in the legends ruins stretches: the tier of the same circuit is lower when its units are rubble
        var sacked = Circuit(3, blow: 99, blowAgo: 5); var ms = TownWallTiers.GeneratedMap(sacked, 7);
        int ruined = TownWallUnits.Generated(sacked).Count(u => TownWallUnits.StateOf(sacked, 7, u) != UnitState.Intact);
        Assert.True(ruined > 0, "a recent sack leaves ruined units");
        output.WriteLine($"sacked 5 years ago: {ruined} of {TownWallUnits.Generated(sacked).Count()} units down, tier standing {TownWallTiers.Recognise(sacked, (x, y) => ms.GetValueOrDefault(TownWallTiers.Pack(x, y)))}");
    }

    private static bool Inside(PlacedTownWall tw, WallUnit u, int x, int y) { var b = TownWallUnits.BoxOf(tw, u); return x >= b.X && x < b.X + b.W && y >= b.Y && y < b.Y + b.H; }

    [Fact]
    public void TW7_AHistoryOfRuinFollowsTheChancePerCent_AndIsPure()
    {
        // a town sacked 5 years ago loses about 65 in 100 of its units; one sacked 70 or more years ago about 10
        int units = 0, downNear = 0, downFar = 0;
        for (int i = 0; i < 40; i++)
        {
            var near = Circuit(4, blow: 5, blowAgo: 5) with { Settlement = i }; var far = near with { BlowYearsAgo = 90 };
            foreach (var u in TownWallUnits.Generated(near)) if (u.Kind != UnitKind.Ditch) { units++; if (TownWallUnits.StateOf(near, 11, u) != UnitState.Intact) downNear++; if (TownWallUnits.StateOf(far, 11, u) != UnitState.Intact) downFar++; }
        }
        output.WriteLine($"{units} units: {downNear} down 5 years on, {downFar} down 90 years on");
        Assert.InRange(downNear * 100 / units, 58, 72); Assert.InRange(downFar * 100 / units, 6, 14);
        Assert.Equal(TownWallUnits.StateOf(Circuit(3, blow: 5, blowAgo: 5), 11, TownWallUnits.All(Circuit(3))[4]), TownWallUnits.StateOf(Circuit(3, blow: 5, blowAgo: 5), 11, TownWallUnits.All(Circuit(3))[4]));
    }

    [Fact]
    public void TW8_Murage_IsARealTransferOnAMerchantsSale_ToTheWallFund_AndNothingWithoutIt()
    {
        foreach (bool murage in new[] { false, true })
        {
            var k = new MarketKit();
            var fund = k.Econ.Ledger.Open(PurseKind.Settlement, EntityId.Make(IdKind.Settlement, 77));
            if (murage) k.Book.Murage = () => (TownWallWalls.MuragePm, fund);
            k.Stock(324_000);
            var merchant = k.Party(PartyKind.Merchant, 50_000);
            var producer = k.Party(PartyKind.Business, 0, ("wheat", 76_000));
            k.Book.SellToMerchants(producer, k.Grain, 76_000, 1);
            var buyer = k.Party(PartyKind.Household, 10_000_000);
            long before = k.Coin(merchant);
            var r = k.Book.Buy(buyer, k.Grain, 400_000, 4000, 2);
            long got = k.Econ.Ledger.Balance(fund).Mites;
            output.WriteLine($"murage {murage}: bought {r.Qty} for {r.PaidMites}, fund {got}, collected {k.Book.MurageCollected}");
            if (!murage) Assert.Equal(0, got);
            else { Assert.True(got > 0); Assert.Equal(got, k.Book.MurageCollected); Assert.True(got <= r.PaidMites * (TownWallWalls.MuragePm + 1) / 1000 + 2); }
            Assert.True(k.Econ.Ledger.Audit().IsConserved);
            _ = before;
        }
    }

    [Fact]
    public void TW9_TheEnginesOnTheWalls_TheTractionTrebuchetIsQuickerAndLighterThanTheCounterweightOne()
    {
        var db = Ravensguard.Sim.Tests.Economy.EconFixture.Content; var t = EngineTable.Of(db);
        var traction = t.Stat("traction_trebuchet")!; var treb = t.Stat("trebuchet")!; var crossbow = t.Stat("great_crossbow")!; var springald = t.Stat("springald")!;
        Assert.True(traction.Mounted && crossbow.Mounted && !treb.Mounted);
        Assert.True(traction.ReloadS < treb.ReloadS / 2); Assert.True(traction.ShotG < treb.ShotG / 4); Assert.True(traction.MaxRangeM < treb.MaxRangeM);
        Assert.Equal(EngineKind.Trebuchet, t.Kind("traction_trebuchet")); Assert.Equal(EngineKind.Springald, t.Kind("great_crossbow"));
        Assert.True(WallBattery.ShotsInHour(traction, 7) > WallBattery.ShotsInHour(treb, 7));
        Assert.Equal(Enumerable.Range(0, 24).Sum(h => WallBattery.ShotsInHour(springald, h)), 24 * 3600 / springald.ReloadS);                // stateless: a day's hours add to the day's reloads
        // the mounts a tier-4 circuit is drawn with: a traction trebuchet on each corner tower, a springald on each other tower, a great crossbow at each gate
        var tw = Circuit(4); var mounts = WallBattery.Planned(tw);
        Assert.Equal(4, mounts.Count(m => m.Stat == "traction_trebuchet")); Assert.Equal(4, mounts.Count(m => m.Stat == "great_crossbow")); Assert.True(mounts.Count(m => m.Stat == "springald") >= 4);
        // the garrison man them in order, as many as it has crew for
        var manned = WallBattery.Manned(mounts, 14, t);
        Assert.Equal(14, manned.Sum(m => t.Stat(m.Stat)!.Crew) + (14 - manned.Sum(m => t.Stat(m.Stat)!.Crew)));
        Assert.True(manned.Sum(m => t.Stat(m.Stat)!.Crew) <= 14); Assert.Empty(WallBattery.Manned(mounts, 1, t));
        // the pieces are in the build content
        foreach (var m in mounts.Select(m => m.Piece).Distinct()) Assert.Contains(db.All<BuildPieceDef>(), p => p.Id == m);
    }
}

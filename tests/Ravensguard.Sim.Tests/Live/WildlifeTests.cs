using Ravensguard.Content;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Goods;
using Ravensguard.Sim.Live;
using Ravensguard.Sim.Production;
using Ravensguard.Sim.Tests.Economy;
using Ravensguard.Sim.Travel;
using Ravensguard.Sim.WorldGen;
using Ravensguard.Sim.WorldGen.Region;

namespace Ravensguard.Sim.Tests.Live;

/// <summary>P8-LV-1 (docs/specs/phase8/19-living-wildlife.md): the animals of the bubble are the books' cache. Every layer here is built by hand and private to its test; no shared region is touched.</summary>
public class WildlifeTests
{
    private const int N = RegionSettings.Tiles;
    private const ulong Seed = 77;
    private static readonly Season Summer = Season.Summer;

    private static ResourceLayer Layer(long perTile) { var l = new ResourceLayer(); AddCell(l, 30, 30, perTile); return l; }
    private static void AddCell(ResourceLayer l, int cx, int cy, long perTile)
    {
        for (int dy = 0; dy < 8; dy++) for (int dx = 0; dx < 8; dx++) l.Add((cy * 8 + dy) * N + cx * 8 + dx, ResourceKind.Game, perTile, perTile);
    }
    private static long CellMidMm(int c) => (c * 512L + 256) * 1000;
    private static (long X, long Y)[] Centre(long dxM = 0, long dyM = 0) => [(CellMidMm(30) + dxM * 1000, CellMidMm(30) + dyM * 1000)];
    private static WildlifeRecords Rec(ResourceLayer l, IReadOnlyList<WildSettlement>? s = null, Biome b = Biome.TemperateForest) => new(1, 0, 0, Seed, l, _ => b, s ?? []);
    private static WildlifeBridge NewBridge() => new(EconFixture.Content);
    private static TravelState Travel(ulong seed = 5)
    {
        var goods = EconFixture.Catalog();
        return new TravelState(EconFixture.Content, seed, goods, new MassLedger(goods.Count)) { GameStartSec = 0, HeroId = EntityId.Make(IdKind.Person, 1) };
    }

    private static readonly long Noon = 12 * 3600 + 5 * 86400;
    private static readonly long Dusk = 18 * 3600 + 5 * 86400, Night = 23 * 3600 + 5 * 86400;

    [Fact]
    public void LV1_AHerdIsTheStockOfItsCell_HeadsFromTheBook()
    {
        var l = Layer(500_000);
        var herds = WildlifeRecordsDerive.Derive([Rec(l)], EconFixture.Content, Centre(), Summer, 1);
        var h = herds.Single(x => x.Source == HerdSource.Game);
        var sp = EconFixture.Content.All<GameSpeciesDef>().Single(d => d.Id == h.Species);
        Assert.Equal(Math.Min(12, 32_000_000L / (sp.MassKg * 12_500)), h.Heads);
        var thin = Layer(62_500);                                                       // 64 x 62,500 = 4,000,000 micro: 320 kg of animal
        foreach (var r in WildlifeRecordsDerive.Derive([Rec(thin)], EconFixture.Content, Centre(), Summer, 1).Where(x => x.Source == HerdSource.Game))
        {
            var s2 = EconFixture.Content.All<GameSpeciesDef>().Single(d => d.Id == r.Species);
            Assert.Equal((int)(4_000_000L / (s2.MassKg * 12_500)), r.Heads);
        }
    }

    [Fact]
    public void LV2_PromotingAndDemoting_NeverTouchesTheBook()
    {
        var l = Layer(500_000); long before = l.Totals(ResourceKind.Game).Stock;
        var b = NewBridge(); b.Refresh([Rec(l)], Centre(), Noon, Summer, 1);
        Assert.True(b.Count > 0);
        b.Step(Noon, Summer, [], 30, false, Seed); b.Step(Noon + 90, Summer, [], 30, false, Seed);
        b.Refresh([Rec(l)], Centre(300), Noon + 90, Summer, 1);          // the centre walks 300 m off: the herd is beyond 200 m
        Assert.True(b.Count > 0);                                         // not yet: the timer has not run
        b.Refresh([Rec(l)], Centre(300), Noon + 400, Summer, 1);
        Assert.Equal(0, b.Count);
        Assert.Equal(before, l.Totals(ResourceKind.Game).Stock);
    }

    [Fact]
    public void LV3_TheSameDay_AtOneSecondAndInBigSteps_PutsTheAnimalsInTheSameBeds()
    {
        List<(ulong, long, long)> Run(int stride)
        {
            var l = Layer(500_000); var b = NewBridge(); b.Refresh([Rec(l)], Centre(), Noon, Summer, 1);
            for (long t = Noon; t <= Noon + 1800; t += stride) b.Step(t, Summer, [], 30, false, Seed);
            b.Step(Noon + 1800, Summer, [], 30, false, Seed);
            return [.. b.Animals.Select(a => (a.Id, a.XMm, a.YMm))];
        }
        Assert.Equal(Run(1), Run(20)); Assert.Equal(Run(1), Run(120));
    }

    [Fact]
    public void LV4_TheDayShapesTheHerd_RestAtMidday_GrazeAtDusk_RestInTheNight()
    {
        Assert.Equal(BeastMode.Rest, WildlifeBridge.Rhythm(BeastKind.Deer, Noon, Summer));
        Assert.Equal(BeastMode.Graze, WildlifeBridge.Rhythm(BeastKind.Deer, Dusk, Summer));
        Assert.Equal(BeastMode.Rest, WildlifeBridge.Rhythm(BeastKind.Boar, 2 * 3600, Summer));
        Assert.Equal(BeastMode.Fold, WildlifeBridge.Rhythm(BeastKind.Sheep, 23 * 3600, Summer));
        Assert.Equal(BeastMode.Graze, WildlifeBridge.Rhythm(BeastKind.Sheep, 11 * 3600, Summer));
        Assert.Equal(BeastMode.Fold, WildlifeBridge.Rhythm(BeastKind.Cattle, 16 * 3600, Season.Winter));
    }

    [Fact]
    public void LV5_APersonWalkingUp_SendsTheHerdOff_ASneakingOneIsNotSeenAtTheSameDistance()
    {
        bool Flees(bool sneak)
        {
            var l = Layer(500_000); var b = NewBridge(); b.Refresh([Rec(l)], Centre(), Dusk, Summer, 1);
            b.Step(Dusk, Summer, [], 30, false, Seed); var a0 = b.Animals.First();
            b.Step(Dusk + 1, Summer, [new(EntityId.None, a0.XMm - 20_000, a0.YMm, sneak, false)], 30, false, Seed);       // 20 m: inside the walker's 30 m, outside the sneaker's 15 m
            return b.Animals.Any(a => a.Mode == BeastMode.Flee);
        }
        Assert.True(Flees(false)); Assert.False(Flees(true));
    }

    [Fact]
    public void LV6_AKill_TakesItsMassOffTheTilesStock_AndTheHerdReadsTheBook()
    {
        var l = Layer(62_500); var t = Travel();                 // 4,000,000 micro: 320 kg of game
        var b = NewBridge(); b.Refresh([Rec(l)], Centre(), Dusk, Summer, 1);
        int heads = b.Count; Assert.True(heads >= 1);
        b.Step(Dusk, Summer, [], 30, false, Seed);
        var a = b.Animals.First(x => x.Source == HerdSource.Game); long before = l.Totals(ResourceKind.Game).Stock;
        TakeResult res = TakeResult.Missed; Carcass? car = null; long now = Dusk;
        for (int i = 0; i < 60 && res != TakeResult.Taken; i++, now += 60)
        {
            var cur = b.Animals.FirstOrDefault(x => x.Id == a.Id);
            (res, car) = b.Take(a.Id, t, l, cur.XMm, cur.YMm, 100, true, now);
            if (res != TakeResult.Missed && res != TakeResult.Taken) break;
            if (res == TakeResult.Missed) { for (long s = now + 1; s <= now + 59; s++) b.Step(s, Summer, [], 0, false, Seed); }      // the herd goes off, calms and the hunter tries again
            var back = b.Animals.FirstOrDefault(x => x.Id == a.Id);
        }
        Assert.Equal(TakeResult.Taken, res); Assert.NotNull(car);
        Assert.Equal(car!.MassG * 25 / 2, before - l.Totals(ResourceKind.Game).Stock);     // the one book paid for it
        b.Refresh([Rec(l)], Centre(), now, Summer, 1);
        int bookHeads = WildlifeRecordsDerive.Derive([Rec(l)], EconFixture.Content, Centre(), Summer, 1).Where(h => h.Source == HerdSource.Game).Sum(h => h.Heads);
        Assert.Equal(bookHeads, b.Animals.Count(x => x.Source == HerdSource.Game));
        Assert.True(bookHeads <= heads);
    }

    [Fact]
    public void LV7_ADistantAnimal_CannotBeTaken_AndANonGameAnimalNever()
    {
        var l = Layer(500_000); var t = Travel(); var b = NewBridge(); b.Refresh([Rec(l, [new(0, 15_616, 15_616, 20, 30, 6)])], Centre(), Night, Summer, 1);
        b.Step(Night, Summer, [], 30, false, Seed);
        var game = b.Animals.First(a => a.Source == HerdSource.Game);
        Assert.Equal(TakeResult.TooFar, b.Take(game.Id, t, l, game.XMm + 60_000, game.YMm, 50, true, Dusk).Result);
        var sheep = b.Animals.First(a => a.Kind == BeastKind.Sheep);
        Assert.Equal(TakeResult.NotGame, b.Take(sheep.Id, t, l, sheep.XMm, sheep.YMm, 50, true, Dusk).Result);
    }

    [Fact]
    public void LV8_TheFarmBooksGiveTheFlocksAndHerds_OneForOne_UpToWhatIsShown()
    {
        var rec = Rec(new ResourceLayer(), [new(0, 15_616, 15_616, 30, 12, 9), new(1, 15_700, 15_700, 8, 90, 70)]);
        var herds = WildlifeRecordsDerive.Derive([rec], EconFixture.Content, Centre(), Summer, 1);
        Assert.Equal(12, herds.Single(h => h.Id == WildlifeRecordsDerive.IdOf(1, HerdSource.Farm, 0)).Heads);
        Assert.Equal(9, herds.Single(h => h.Id == WildlifeRecordsDerive.IdOf(1, HerdSource.Farm, 1)).Heads);
        Assert.Equal(WildlifeRecordsDerive.ShownSheep, herds.Single(h => h.Id == WildlifeRecordsDerive.IdOf(1, HerdSource.Farm, 8)).Heads);
        Assert.Equal(WildlifeRecordsDerive.ShownCattle, herds.Single(h => h.Id == WildlifeRecordsDerive.IdOf(1, HerdSource.Farm, 9)).Heads);
        foreach (var k in new[] { BeastKind.Pig, BeastKind.Poultry, BeastKind.Dog, BeastKind.Cat, BeastKind.Bird }) Assert.Contains(herds, h => h.Kind == k);
    }

    [Fact]
    public void LV9_Livestock_IsFoldedByNight_AndGrazesTheFieldsByDay()
    {
        var b = NewBridge(); var rec = Rec(new ResourceLayer(), [new(0, 15_616, 15_616, 30, 12, 9)]);
        long day = 11 * 3600 + 5 * 86400, night = 23 * 3600 + 5 * 86400;
        b.Refresh([rec], Centre(), day, Summer, 1); b.Step(day, Summer, [], 30, false, Seed);
        Assert.Contains(b.Animals, a => a.Kind == BeastKind.Sheep && a.Mode == BeastMode.Graze);
        b.Step(night, Summer, [], 30, false, Seed);
        Assert.All(b.Animals.Where(a => a.Kind is BeastKind.Sheep or BeastKind.Cattle), a => Assert.Equal(BeastMode.Fold, a.Mode));
    }

    [Fact]
    public void LV10_Wolves_HuntThePrey_AndTheirKillComesOffTheStock()
    {
        var l = new ResourceLayer(); AddCell(l, 30, 30, 500_000);
        int year = Enumerable.Range(1, 200).First(y => WildlifeRecordsDerive.Derive([Rec(l)], EconFixture.Content, Centre(), Summer, y).Any(h => h.Source == HerdSource.Pack));
        var b = NewBridge(); long t0 = Dusk; b.Refresh([Rec(l)], Centre(), t0, Summer, year);
        var wolf = b.All.First(x => x.Kind == BeastKind.Wolf); Assert.Equal("wolf", wolf.Kit); Assert.Equal("quadruped", wolf.Plan);
        long before = l.Totals(ResourceKind.Game).Stock; PredationKill? kill = null;
        for (long t = t0 + 1; t < t0 + 3 * 3600 && kill == null; t++) { b.Step(t, Summer, [], 30, false, Seed); var k = b.TakeKills(); if (k.Count > 0) kill = k[0]; }
        Assert.NotNull(kill);
        Assert.Equal(before, l.Totals(ResourceKind.Game).Stock);                 // nothing moves until the caller applies it
        long taken = WildlifeBridge.ApplyPredation(l, kill!.Value, 5);
        Assert.True(taken > 0); Assert.Equal(before - taken, l.Totals(ResourceKind.Game).Stock);
    }

    [Fact]
    public void LV11_InAHardWinter_TheWolvesStalkThePerson_AndCloseOnHim()
    {
        var l = new ResourceLayer(); AddCell(l, 30, 30, 500_000);
        int year = Enumerable.Range(1, 200).First(y => WildlifeRecordsDerive.Derive([Rec(l)], EconFixture.Content, Centre(), Season.Winter, y).Any(h => h.Source == HerdSource.Pack));
        var b = NewBridge(); long t0 = 20 * 3600 + 5 * 86400; b.Refresh([Rec(l)], Centre(), t0, Season.Winter, year);
        var w0 = b.All.First(x => x.Kind == BeastKind.Wolf);
        var man = new WildlifeBridge.Watcher(EntityId.Make(IdKind.Person, 9), w0.X + 80_000, w0.Y, false, false);
        bool stalked = false, threat = false;
        for (long t = t0; t < t0 + 900; t++) { b.Step(t, Season.Winter, [man], 30, true, Seed); stalked |= b.All.Any(x => x.Kind == BeastKind.Wolf && x.Mode == BeastMode.Stalk); threat |= b.TakeThreats().Count > 0; }
        Assert.True(stalked); Assert.True(threat);
        var b2 = NewBridge(); b2.Refresh([Rec(l)], Centre(), t0, Season.Winter, year);       // an ordinary winter: the same pack leaves him alone
        for (long t = t0; t < t0 + 300; t++) b2.Step(t, Season.Winter, [man], 30, false, Seed);
        Assert.DoesNotContain(b2.All, x => x.Mode == BeastMode.Stalk);
    }

    [Fact]
    public void LV12_TheRoadsWolvesAndBear_AreLiveAnimalsWithTheExistingKits()
    {
        var b = NewBridge(); var ids = b.SpawnRoad("wolf", 4, 1_000_000, 2_000_000, 100_000);
        var bear = b.SpawnRoad("bear", 1, 1_000_000, 2_000_000, 100_000);
        Assert.Equal(4, ids.Count); Assert.Equal(5, b.Count);
        Assert.All(ids, id => { Assert.Equal("wolf", b.Get(id)!.Kit); Assert.Equal(HerdSource.Road, b.Get(id)!.Source); });
        Assert.Equal("bear", b.Get(bear[0])!.Kit); Assert.Equal("cave_beast", b.Get(bear[0])!.Plan);
        for (long t = 100_000; t < 100_030; t++) b.Step(t, Summer, [new(EntityId.None, 1_000_000, 2_000_000, false, false)], 30, false, Seed);
        Assert.All(b.All, a => Assert.True(Math.Abs(a.X - 1_000_000) + Math.Abs(a.Y - 2_000_000) < 12_000));     // closed to a few metres of the hero
        Assert.Equal(5, b.Release([.. ids, .. bear])); Assert.Equal(0, b.Count);
        foreach (var k in new[] { "wolf", "bear" }) Assert.True(EconFixture.Content.TryGet<FightKitDef>(k, out _));
    }

    [Fact]
    public void LV13_TracksListTheGameOnly_NearestFirst()
    {
        var l = Layer(500_000); var b = NewBridge(); b.Refresh([Rec(l, [new(0, 15_616, 15_616, 30, 12, 9)])], Centre(), Dusk, Summer, 1);
        b.Step(Dusk, Summer, [], 30, false, Seed);
        var tr = b.Tracks(CellMidMm(30), CellMidMm(30), 300);
        Assert.NotEmpty(tr); Assert.All(tr, t => Assert.True(b.Get(t.Id)!.StockBacked));
        Assert.Equal(tr.Select(t => t.DistM).OrderBy(x => x), tr.Select(t => t.DistM));
    }

    [Fact]
    public void LV14_TheStreamsAreDistinctAndInTheOwnedRange()
    {
        uint[] s = [RngStreams.WildHerdSpecies, RngStreams.WildWolfPack, RngStreams.WildWaypoint, RngStreams.WildMemberOffset, RngStreams.WildShot, RngStreams.WildPredation];
        Assert.Equal(s.Length, s.Distinct().Count()); Assert.All(s, x => Assert.InRange(x, 0x8C0u, 0x8CFu));
    }
}

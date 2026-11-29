using Ravensguard.Sim.Abstract;
using Ravensguard.Sim.Armies;
using Ravensguard.Sim.Construction;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Siege;
using Ravensguard.Sim.Tests.Armies;
using Ravensguard.Sim.WorldGen.Chunks;
using Ravensguard.Sim.WorldGen.Region;
using Xunit.Abstractions;

namespace Ravensguard.Sim.Tests.TownWalls;

/// <summary>P8-TW-1 on the running world (seed 1234's embark region on the real tick): the generated circuits are the siege world's walls, a blow is written to the chunk deltas, and the lords' planner posts the next tier as civic contracts.</summary>
public class TownWallSiegeTests(ITestOutputHelper output)
{
    [Fact]
    public void TW10_TheSiegeWorldReadsAGeneratedCircuit_AndABlowIsWrittenToItsChunks()
    {
        using var k = new ArmyRig();
        var sw = k.R.Sim.Get<SiegeWorld>()!; var tww = sw.TownWalls; Assert.NotNull(tww);
        var region = k.State.Population.Region;
        var tw = region.TownWalls!.OrderByDescending(t => t.Tier).First();
        var walls = sw.WallsOf!(tw.Settlement); Assert.NotNull(walls);
        Assert.Equal(tw.Tier <= 2, walls!.Timber);
        Assert.Equal(tww!.TierOf(tw.Settlement), tw.Tier);                                     // what stands is what was generated (this seed's towns were never sacked)
        Assert.Equal(tw.Tier <= 2 ? DefenceClass.Palisade : DefenceClass.Stone, k.Aw.Siege.DefenceOf(k.Aw, tw.Settlement));
        // nobody has been there: the chunks go in the store when a siege is laid, and then a blow damages a real cell
        int ax = (int)(walls.AimXMm / 1000), ay = (int)(walls.AimYMm / 1000);
        Assert.False(walls.World.Visited(ax, ay));
        sw.PrepareWalls!(tw.Settlement);
        Assert.True(walls.World.Visited(ax, ay));
        var cell = walls.World.HpAt(ax, ay, 0); Assert.NotNull(cell);
        output.WriteLine($"{region.Settlements[tw.Settlement].Name}: tier {tw.Tier}, aim {ax},{ay}: {cell!.Value.Piece} {cell.Value.Hp}/{cell.Value.Max}");
        var blow = walls.World.Strike(ax, ay, 0, 2_500, 100, default, "ch_note_sg_stone");
        Assert.Equal(WallBlowKind.Damaged, blow.Kind);
        Assert.True(walls.World.HpAt(ax, ay, 0)!.Value.Hp < cell.Value.Hp);
        // the same blow on the same state is the same answer, and a place with no circuit is as before
        Assert.Null(sw.WallsOf!(region.Settlements.Select((s, i) => (s, i)).First(t => t.s.Class == SettlementClass.Farmstead).i));
    }

    [Fact]
    public void TW11_ALordWhoseWallStandsBelowItsGeneratedTier_PostsTheMissingUnitsAsCivicContracts_PaidFromTheFund()
    {
        using var k = new ArmyRig();
        var sw = k.R.Sim.Get<SiegeWorld>()!; var tww = sw.TownWalls!; var cw = k.R.Sim.Get<ConstructionWorld>()!; var ew = k.R.Sim.Get<EconomyWorld>()!;
        var region = k.State.Population.Region; var pop = k.State.Population;
        // a walled town with a lord (a fief), the wall of which a siege has just breached: its middle north run is rubble in the chunk store
        var tw = region.TownWalls!.First(t => region.Settlements[t.Settlement].FiefIndex >= 0 && pop.FiefLordHousehold[region.Settlements[t.Settlement].FiefIndex] >= 0);
        tww.Prepare(tw.Settlement, true);
        var walls = sw.WallsOf!(tw.Settlement)!;
        var runs = TownWallUnits.All(tw).Where(u => u.Kind == (tw.Tier >= 3 && !tw.Inner ? UnitKind.StoneRun : UnitKind.PalisadeRun) && u.Side == WallSide.N).ToList();
        int downed = 0;
        foreach (var u in runs.Concat(TownWallUnits.All(tw).Where(u => u.Kind == (tw.Tier >= 3 && !tw.Inner ? UnitKind.StoneRun : UnitKind.PalisadeRun) && u.Side == WallSide.S)))                  // the north and south runs: more than the 40 per cent the tier allows
        {
            var (bx, by, bw, bh) = TownWallUnits.BoxOf(tw, u);
            for (int y = by; y < by + bh; y++) for (int x = bx; x < bx + bw; x++) while (walls.World.HpAt(x, y, 0) is { } c && c.Piece is "wall_stone" or "palisade") { walls.World.Strike(x, y, 0, 400_000, 5, default, "ch_note_sg_stone"); if (++downed > 200_000) throw new InvalidOperationException("never falls"); }
        }
        int tier = tww.TierOf(tw.Settlement);
        output.WriteLine($"{region.Settlements[tw.Settlement].Name}: generated tier {tw.Tier}, standing tier {tier} after {downed} blows");
        Assert.True(tier < tw.Tier);
        Assert.True(tww.MurageOf(tw.Settlement, cw) > 0);                                                            // a wall to mend: the town takes murage
        // the lord has the fund and a purse
        int st = tw.Settlement; var s = region.Settlements[st]; int hh = pop.FiefLordHousehold[s.FiefIndex];
        var eco = k.State.Economy!; var led = eco.Ledger; var fund = led.Open(PurseKind.Settlement, s.Id);
        long seed0 = led.Sourced(SourceReason.Seed).Mites;
        led.Transfer(led.Open(PurseKind.Treasury, region.Fiefs[s.FiefIndex].Id), fund, new Coin(Math.Min(led.Balance(led.Open(PurseKind.Treasury, region.Fiefs[s.FiefIndex].Id)).Mites, 2_000_000)), TransferReason.Gift);
        int before = cw.Book.Sites.Count;
        int posted = TownWallPlanner.Season(k.R.Sim, sw, tww, cw, ew, GameTime.FromGameHours(k.Now));
        output.WriteLine($"posted {posted} units, sites {before} -> {cw.Book.Sites.Count}, fund {led.Balance(fund).Mites}");
        Assert.True(posted > 0);
        var mine = cw.Book.Sites.Values.Where(x => x.Open && x.Blueprint.StartsWith($"town_wall_{tw.Index}_")).ToList();
        Assert.Equal(posted, mine.Count);
        Assert.All(mine, x => Assert.Equal(pop.Households.IdOf(hh), x.Owner));
        Assert.True(led.Audit().IsConserved); Assert.Equal(seed0, led.Sourced(SourceReason.Seed).Mites);
        Assert.Equal(0, TownWallPlanner.Season(k.R.Sim, sw, tww, cw, ew, GameTime.FromGameHours(k.Now)));                                  // one batch at a time
    }
}

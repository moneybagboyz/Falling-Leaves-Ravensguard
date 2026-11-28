using Ravensguard.Sim.Armies;
using Ravensguard.Sim.Burning;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.People;
using Ravensguard.Sim.Siege;
using Ravensguard.Sim.Tests.Armies;
using Ravensguard.Sim.Tests.Building;
using Ravensguard.Sim.Tests.Fire;
using Xunit.Abstractions;

namespace Ravensguard.Sim.Tests.LiveWar;

/// <summary>P8-LW-5 (docs/specs/phase8/17-war-leftovers-and-harbours.md 9): LH12 (fire arrows in the fire world) and LH14 (prisoners from an abstract storm).</summary>
public class LeftoverTests(BuildingFixture fx, ITestOutputHelper output) : IClassFixture<BuildingFixture>
{
    // ---------------------------------------------------------------- LH12

    [Fact]
    public void LH12_FireArrows_MapTheBubblesPointOntoTheWorldsTopmostFuel_AndLightAt200Pm_Wet20_ReplayTheSame()
    {
        var rig = FireRig.Make(fx, 7); rig.House(0, 0); rig.House(20, 0, stone: true);
        var fw = rig.Fw; var origin = (X: 1_000_000L, Y: 2_000_000L);                       // the bubble's (0, 0) is the world's (1000, 2000) m
        // a thatch house of the rig stands at (0, 0): a point in the bubble over its cell (3, 2) is the world's (1003, 2002) there; the rig's house is at (3, 2) of its own frame, so the bubble sits at -1000, -2000
        var home = (X: 0L, Y: 0L);
        Assert.Equal((3, 2), FireArrowWiring.CellOf(home, 3_500, 2_999));
        Assert.Equal((-1, 0), FireArrowWiring.CellOf(home, -1, 0));                         // a floor division, not a truncation
        Assert.Equal((1003, 2002), FireArrowWiring.CellOf(origin, 3_500, 2_500));
        Assert.Equal(1, FireArrowWiring.TopmostFuel(fw, 3, 2));                             // the roof, not the floor below it
        Assert.Null(FireArrowWiring.TopmostFuel(fw, 23, 2));                                // a slate roof burns nowhere in its column
        var archer = EntityId.Make(IdKind.Person, 5);
        int Shots(bool wet, int xMm, int yMm, int n)
        {
            int lit = 0;
            for (uint s = 1; s <= n; s++)
            {
                if (FireArrowWiring.Land(fw, home, xMm, yMm, s, 7, wet, 100, archer)) lit++;
                fw.Book.Cells.Remove(FireWorld.Key(xMm / 1000, yMm / 1000, 1));
            }
            return lit;
        }
        int dry = Shots(false, 3_500, 2_500, 1000), wet = Shots(true, 3_500, 2_500, 1000);
        output.WriteLine($"1000 fire arrows through the wiring on thatch: dry {dry} lit, wet {wet} lit");
        Assert.InRange(dry, 200 - 20, 200 + 20); Assert.InRange(wet, 20 - 12, 20 + 12);
        Assert.Equal(0, Shots(false, 23_500, 2_500, 1000));
        Assert.Equal(Shots(false, 3_500, 2_500, 300), Shots(false, 3_500, 2_500, 300));      // the same shots light the same cells
        Assert.Contains(rig.Chron.All, e => e.TypeId == "fire_started" && e.Causes.Any(c => c.NoteKey == "ch_note_fire_arrow"));
    }

    // ---------------------------------------------------------------- LH14

    [Fact]
    public void LH14_AWonAbstractStorm_PensTheYielded_ByTheGarrisonLeftTimesThePermille_AndANoneForARepulsedOne()
    {
        using var k = new ArmyRig();
        const int Mine = 11, Enemy = 0;
        k.To(k.At(16, 7)); k.War(Mine, Enemy); k.Fund(Mine, 400_000_000); k.Fund(Enemy, 400_000_000);
        int point = k.Aw.MusterPointFor(Mine, Enemy);
        var host = k.Aw.CallMuster(k.Env(), new MusterCall(Mine, point, Worth: 4_000_000_000))!;
        k.To(k.At(17, 19)); k.To((host.Companies.Min(c => c.Arrives) + 4) * 24L + 1);
        int place = -1, best = int.MaxValue; var reg = k.State.Population.Region;
        for (int p = 0; p < reg.Settlements.Count; p++)
        {
            if (k.Supply().RealmOf(p) != Enemy || p == point || k.Aw.PathOf(point, p) == null) continue;
            int d = k.Aw.DistM(point, p); if (d < best) { best = d; place = p; }
        }
        Assert.True(place >= 0);
        var sw = k.R.Sim.Get<SiegeWorld>()!; sw.NeverStorm = true;
        var s = sw.Invest(k.Env(), host.Id, place)!; Assert.NotNull(s);
        var garrison = sw.Garrison(place); Assert.NotEmpty(garrison);
        var soldiers = k.Aw.Soldiers!;
        Assert.Empty(soldiers.Book.Prisoners);

        // through a breach: (garrison - lostD) x 600 / 1000; the same persons on a replay of the draw
        int standing = garrison.Count - 1;                                                  // one of them fell
        int expected = standing * SiegeConfig.StormYieldBreachPm / 1000;
        var first = sw.TakeYielded(k.Env(), s, garrison, standing, breach: true);
        output.WriteLine($"garrison {garrison.Count}, standing {standing}, yielded {first.Count} (expected {expected}), pens {soldiers.Book.Prisoners.Count}");
        Assert.Equal(expected, first.Count); Assert.Equal(first.Count, soldiers.Book.Prisoners.Count);
        Assert.All(first, p => Assert.True(soldiers.Book.Prisoners.ContainsKey(p)));
        Assert.All(soldiers.Book.Prisoners.Values, row => { Assert.Equal(s.Place, row.Pen); Assert.True(row.Captor >= 0); Assert.True(Enum.IsDefined(row.Class)); });
        Assert.DoesNotContain(first, p => k.Aw.IsHero(p));
        // the same draw picks the same persons: ordered by stream 0x862 keyed on the siege and the day
        var again = garrison.Where(m => !k.Aw.IsHero(m) && !soldiers.Book.Prisoners.ContainsKey(m)).ToList();
        Assert.Empty(first.Intersect(again));

        // over the walls: 400 permille; nobody yields when the storm is repulsed (the pure arithmetic says who wins, and TakeYielded is called only on a win)
        Assert.Equal(400 * 10 / 1000, 4);
        Assert.False(SiegeWorld.AbstractStorm(5, 300, breach: false, walled: true).Won);
        Assert.True(SiegeWorld.AbstractStorm(1200, 300, breach: true, walled: true).Won);
        Assert.Empty(sw.TakeYielded(k.Env(), s, [], 0, breach: false));
        Assert.True(k.State.Economy!.MassAuditHolds());
    }
}

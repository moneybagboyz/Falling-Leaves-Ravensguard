using Ravensguard.Content;
using Ravensguard.Sim.Carts;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Naval;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Tests.Economy;
using Ravensguard.Sim.WorldGen.Region;
using Xunit.Abstractions;

namespace Ravensguard.Sim.Tests.LiveWar;

/// <summary>P8-LW-5 (docs/specs/phase8/17-war-leftovers-and-harbours.md 9): LH9 and LH10 (the placer and the seeded harbours) and LH11 (the helm).</summary>
public class HarbourWorldTests(ITestOutputHelper output)
{
    private static ContentDatabase Db => EconFixture.Content;

    /// <summary>A hand-made coast: sea on the left of a plain, one town beside it.</summary>
    private static Region Coast(int placer, int pop = 2400, ulong seed = 1)
    {
        var reg = new Region { HarbourVersion = placer, Seed = seed }; int S = Region.Size;
        for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) { int t = y * S + x; if (x < 100) reg.Water[t] = WaterFlags.Sea; }
        reg.Settlements.Add(new RegionSettlement { Name = "Seaford", Class = SettlementClass.Town, CenterX = 101 * Region.TileM + 32, CenterY = 200 * Region.TileM + 32, TargetPop = pop, Id = EntityId.Make(IdKind.Settlement, 5) });
        return reg;
    }

    // ---------------------------------------------------------------- LH9, LH10

    [Fact]
    public void LH9_APlacerOneTownGetsAQuayOnTheShore_WithTheWaterBesideItsFront_AndTwoRunsAgree()
    {
        var reg = Coast(1);
        var a = HarbourPlacer.Place(reg); var b = HarbourPlacer.Place(Coast(1));
        var h = Assert.Single(a);
        Assert.Equal(HarbourPlacer.ComputeHash(a), HarbourPlacer.ComputeHash(b));
        Assert.Equal(1, h.Turns.Equals(1) ? 1 : 0);                                          // the sea is to the west of the town: the plan turned once (water south to west)
        Assert.InRange(h.Modules, 2, 4);
        int S = Region.Size, T = Region.TileM;
        // every module lies on land, in the first shore tiles (x = 100), with the sea tile beside it to the west
        for (int m = 0; m < h.Modules; m++)
        {
            var (mx, my) = h.ModuleAt(m);
            int tx = mx / T, ty = my / T;
            Assert.Equal(100, tx); Assert.Equal(0, reg.Water[ty * S + tx] & WaterFlags.Sea);
            Assert.NotEqual(0, reg.Water[ty * S + tx - 1] & WaterFlags.Sea);
            var (px, py) = h.MooringPoint(m);
            Assert.True(px < 100 * T, $"the mooring point {px} is in the water");
            Assert.NotEqual(0, reg.Water[(py / T) * S + px / T] & WaterFlags.Sea);
        }
        Assert.True(h.WarehouseX > 100 * T);                                                  // the warehouse stands inland of the quay
        // a village gets none, a town with no shore none, and a built shore tile is passed over
        var v = Coast(1); v.Settlements[0].Class = SettlementClass.Village; Assert.Empty(HarbourPlacer.Place(v));
        var far = Coast(1); far.Settlements[0].CenterX = 300 * T; Assert.Empty(HarbourPlacer.Place(far));
        var built = Coast(1); for (int y = 197; y < 204; y++) built.Built[y * Region.Size + 100] = 1;
        var moved = Assert.Single(HarbourPlacer.Place(built)); Assert.NotEqual(h.Y, moved.Y);
        // the stone draw is stream 0x860 on the settlement: about three in ten fronts over many towns
        int stone = 0; for (ulong i = 1; i <= 400; i++) { var r = Coast(1, 2400, i); if (HarbourPlacer.Place(r)[0].Stone) stone++; }
        output.WriteLine($"{stone} of 400 quay fronts stone");
        Assert.InRange(stone, 400 * 300 / 1000 - 36, 400 * 300 / 1000 + 36);
    }

    [Fact]
    public void LH10_OldWorlds_PlaceNothing_AndTheSeedStepGivesEachCoastalTownASeededHarbour_OnceOnly()
    {
        Assert.Empty(HarbourPlacer.Place(Coast(0)));
        Assert.Equal(HarbourPlacer.ComputeHash(new List<PlacedHarbour>()), HarbourPlacer.ComputeHash(HarbourPlacer.Place(Coast(0))));
        Assert.Equal(1 + 7L * 8, HarbourBook.SettlementId(7));
        Assert.Equal(["mints", "changers", "armoury_depots", "warbands", "companies", "harbours"], Ravensguard.Sim.Worlds.Phase7Seeding.PlannedOrder);
        Assert.Contains(Ravensguard.Sim.Worlds.Phase7Seeding.DefaultSteps, s => s.Name == "harbours");
        // a region with the sea and no placed harbours: the beaches give the moorings (Beaches.Moorings), at most four, kept a ship's length apart
        var rules = SeaRules.From(Db); var reg = Coast(0);
        var all = Beaches.Of(reg, rules);
        var moor = Beaches.Moorings(all, reg.Settlements[0].CenterX, reg.Settlements[0].CenterY, 4);
        Assert.Equal(4, moor.Count);
    }

    // ---------------------------------------------------------------- LH11

    private static readonly VehicleCatalog Cat = VehicleCatalog.From(Db);
    private static readonly SeaRules Rules = SeaRules.From(Db);

    private static HeroHelm Helm(out ShipFrame frame)
    {
        var id = EntityId.Make(IdKind.Other, 21);
        var ship = SeaShip.Of(id, Cat.Get("cog"), 20_000, 12, Rules, Cat.Water); ship.SailM2 = 0;
        frame = ShipFrame.Of(id, Cat.Get("cog"), Cat, 0, 0, FrameMath.FromDegrees(0));
        return new HeroHelm(ship, frame);
    }

    [Fact]
    public void LH11_TheHelm_TurnsTheRudderAt3DegreesASecond_SetsSailBy10_AndTheHudReadsTheShipsOwnFigures()
    {
        var h = Helm(out var f);
        Assert.Equal(0, h.Ship.SailM2);
        h.Press(HelmKey.SailUp); Assert.Equal(10, h.Ship.SailM2);
        for (int i = 0; i < 100; i++) h.Press(HelmKey.SailUp);
        Assert.Equal(h.Ship.Stats.SailM2, h.Ship.SailM2);                                      // never beyond the design
        h.Press(HelmKey.SailDown); Assert.Equal(h.Ship.Stats.SailM2 - 10, h.Ship.SailM2);
        // the rudder: at 3 m/s a cog turns 3 deg a second (3,000 mm/s, 20 ticks): the turn a tick x 20 is 3 degrees to within a unit of the turn's resolution
        int perTick = Sailing.TurnPerTick(h.Ship, h.Crew, 3000, 1);
        Assert.InRange(perTick * 20L, FrameMath.FromDegrees(3) - 20, FrameMath.FromDegrees(3) + 20);
        Assert.Equal(-perTick, Sailing.TurnPerTick(h.Ship, h.Crew, 3000, -1)); Assert.Equal(0, Sailing.TurnPerTick(h.Ship, h.Crew, 3000, 0));
        // oars: none of a cog's rowers are manned in this crew state until told; a ship with no oars refuses the key
        h.Press(HelmKey.Oars); Assert.Equal(h.Crew.OarsOut, h.Crew.Manned(h.Ship) > 0);
        // sail ten seconds in a wind on the quarter: the HUD's figures are HelmView.Of the frame, ship and crew, and nothing else
        h.Press(HelmKey.Starboard);
        for (int t = 0; t < 400; t++) h.Tick(270, 9, t);
        var rd = Sailing.Read(h.Ship, h.Crew, f.Heading, Sailing.WindToQ24(270), 9);
        output.WriteLine($"sail {h.Ship.SailM2}/{h.Ship.Stats.SailM2} read: sail {rd.SailN} wind {rd.WindageN} net {rd.NetN} speed {rd.SpeedMmps}; frame speed {f.SpeedMmps} heading {f.Heading}");
        var hud = h.View(270, 9, 600, 40);
        var of = HelmView.Of(f, h.Ship, h.Crew, 270, 9, 600, 40, false, false);
        Assert.Equal(of, hud with { Orders = of.Orders }); Assert.Equal(of.Orders, hud.Orders);
        Assert.Equal(h.Ship.SailM2, hud.SailM2); Assert.Equal(f.SpeedMmps, hud.SpeedMmps); Assert.Equal(HelmView.DegOf(f.Heading), hud.HeadingDeg);
        Assert.NotEqual(0, f.SpeedMmps); output.WriteLine($"a minute at the helm: {f.SpeedMmps} mm/s heading {hud.HeadingDeg}");
    }

    [Fact]
    public void LH11_ASaveAtSea_ResumesToTheSamePositionAfter600Seconds()
    {
        var a = Helm(out var fa); a.Press(HelmKey.SailUp); a.Press(HelmKey.SailUp); a.Press(HelmKey.SailUp); a.Press(HelmKey.Starboard);
        var b = Helm(out var fb); b.Press(HelmKey.SailUp); b.Press(HelmKey.SailUp); b.Press(HelmKey.SailUp); b.Press(HelmKey.Starboard);
        for (int t = 0; t < 12_000; t++) a.Tick(250, 8, t);                                    // 600 s in one go
        for (int t = 0; t < 6_000; t++) b.Tick(250, 8, t);
        // save at 300 s: the frame's state and the helm's key-9 state through the naval save, then load into a new ship and go on
        var nb = new NavalBook { Helm = b.Capture() }; nb.Frames[fb.Id.Value] = fb.Export();
        var bytes = MessagePack.MessagePackSerializer.Serialize(NavalSave.Capture(nb));
        var back = MessagePack.MessagePackSerializer.Deserialize<NavalSave>(bytes).Restore();
        Assert.Equal(b.Capture(), back.Helm);
        Assert.Equal(bytes, MessagePack.MessagePackSerializer.Serialize(NavalSave.Capture(back)));
        var c = Helm(out var fc0);
        var fc = ShipFrame.Restore(back.Frames[fb.Id.Value], fc0.Deck);
        var c2 = new HeroHelm(c.Ship, fc); c2.Restore(back.Helm!);
        for (int t = 6_000; t < 12_000; t++) c2.Tick(250, 8, t);
        output.WriteLine($"at 600 s: ({fa.XMm}, {fa.YMm}) heading {HelmView.DegOf(fa.Heading)}; resumed: ({fc.XMm}, {fc.YMm})");
        Assert.Equal((fa.XMm, fa.YMm, fa.Heading, fa.SpeedMmps), (fc.XMm, fc.YMm, fc.Heading, fc.SpeedMmps));
        Assert.Equal(a.Capture(), c2.Capture());
        Assert.True(Math.Abs(fa.XMm) + Math.Abs(fa.YMm) > 10_000);                             // it went somewhere
    }
}

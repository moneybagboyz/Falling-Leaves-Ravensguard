using Ravensguard.Sim.Animals;
using Ravensguard.Sim.Carts;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Goods;
using Ravensguard.Sim.Naval;
using Ravensguard.Sim.Tests.Economy;
using Xunit.Abstractions;

namespace Ravensguard.Sim.Tests.LiveWar;

/// <summary>P8-LW-5b (docs/specs/phase8/17-war-leftovers-and-harbours.md 9): LH11's game half, the ride book's helm (PlanBoat hands the step to HeroHelm; the naval book keeps the frame and key 9).</summary>
public class HelmRideTests(ITestOutputHelper output)
{
    private static RideBook Book() { var goods = EconFixture.Catalog(); return new RideBook(EconFixture.Content, goods, new MassLedger(goods.Count), 7); }

    private static (RideBook Rides, VehicleRow Ship, NavalBook Nav) Aboard(string design = "cog")
    {
        var rides = Book(); var nav = new NavalBook();
        var ship = rides.Vehicles.Create(rides.Templates.Get(design), EntityId.None, 0, 0); ship.Water = WaterState.Afloat;
        rides.PlaceHero(0, 0);
        rides.WaterNow = () => new BoatWater(9000, 0, 0, 0, 0, false, 0);
        rides.SeaWind = () => (270, 9);
        HelmDesk.Attach(rides, () => nav, SeaRules.Default, EntityId.Make(IdKind.Person, 1));
        Assert.True(rides.StartDriving());
        return (rides, ship, nav);
    }

    [Fact]
    public void ACogTheHeroDrives_HasAHelm_SailsByIt_AndTheNavalBookKeepsItsFrameAndKeyNine()
    {
        var (rides, ship, nav) = Aboard();
        Assert.True(HelmDesk.IsSeaShip(rides, ship));
        long sec = 1000;
        rides.Plan(false, false, sec);                                         // the first game second opens the helm
        Assert.NotNull(rides.Helm); Assert.Equal(ship.Id, rides.Helm!.Ship.Id);
        for (int i = 0; i < 3; i++) rides.PressHelm(HelmKey.SailUp);
        rides.PressHelm(HelmKey.Starboard);
        long moved = 0;
        for (int t = 0; t < 400; t++)
        {
            var step = rides.Plan(false, false, ++sec); moved += step.SpeedMmPerGs;
            rides.Account(step, step.SpeedMmPerGs, sec, false);
        }
        var f = rides.Helm!.Frame;
        output.WriteLine($"400 ticks: frame ({f.XMm}, {f.YMm}) speed {f.SpeedMmps} heading {HelmView.DegOf(f.Heading)}; stepped {moved} mm");
        Assert.NotEqual(0, f.SpeedMmps); Assert.True(moved > 1000);
        Assert.Equal((f.XMm, f.YMm), ((int)ship.XMm, (int)ship.YMm));           // the vehicle lies where its frame is
        Assert.Equal(rides.Helm.Capture(), nav.Helm); var saved = nav.Frames[ship.Id.Value]; Assert.Equal((f.XMm, f.YMm, f.Heading, f.SpeedMmps), (saved.X, saved.Y, saved.Heading, saved.Speed));
        // leaving the helm clears key 9 and keeps the frame; sitting down again at the same place resumes the same ship
        rides.StopDriving();
        Assert.Null(rides.Helm); Assert.Null(nav.Helm); Assert.Equal(f.XMm, nav.Frames[ship.Id.Value].X);
        rides.PlaceHero(ship.XMm, ship.YMm); Assert.True(rides.StartDriving());
        rides.Plan(false, false, ++sec);
        Assert.NotNull(rides.Helm); Assert.True(Math.Abs(rides.Helm!.Frame.XMm - f.XMm) < 5_000);
    }

    [Fact]
    public void ARiverBoat_GetsNoHelm_AndAShipAground_DoesNotMove()
    {
        var (rides, river, nav) = Aboard("rowing_boat");
        Assert.False(HelmDesk.IsSeaShip(rides, river));
        rides.Plan(false, false, 5);
        Assert.Null(rides.Helm); Assert.Null(nav.Helm);
        var (r2, ship, _) = Aboard();
        r2.WaterNow = () => null;                                              // not water: aground
        var step = r2.Plan(false, false, 9);
        Assert.Equal(0, step.SpeedMmPerGs); Assert.True(step.Blocked);
        Assert.Equal((0, 0), ((int)ship.XMm, (int)ship.YMm));
    }

    [Fact]
    public void AShipThatIsAnothersMans_IsNotTheHerosToSail()
    {
        var rides = Book(); var nav = new NavalBook();
        var ship = rides.Vehicles.Create(rides.Templates.Get("cog"), EntityId.Make(IdKind.Person, 77), 0, 0); ship.Water = WaterState.Afloat;
        rides.PlaceHero(0, 0); rides.WaterNow = () => new BoatWater(9000, 0, 0, 0, 0, false, 0);
        HelmDesk.Attach(rides, () => nav, SeaRules.Default, EntityId.Make(IdKind.Person, 1));
        Assert.True(rides.StartDriving());
        rides.Plan(false, false, 3);
        Assert.Null(rides.Helm);
    }
}

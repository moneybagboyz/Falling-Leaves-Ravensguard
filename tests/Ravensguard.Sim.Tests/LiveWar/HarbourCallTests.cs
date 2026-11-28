using Ravensguard.Content;
using Ravensguard.Sim.Building;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Goods;
using Ravensguard.Sim.Naval;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Tests.Economy;
using Ravensguard.Sim.Tests.Ownership;
using Xunit.Abstractions;

namespace Ravensguard.Sim.Tests.LiveWar;

/// <summary>P8-LW-5 (docs/specs/phase8/17-war-leftovers-and-harbours.md 9): LH3 to LH7 and the harbour book's save, the harbour business and a ship's call.</summary>
public class HarbourCallTests(ITestOutputHelper output)
{
    private static readonly Lazy<BuildingLibrary> LibLazy = new(() => BuildingLibrary.FromDatabase(EconFixture.Content));
    private static BuildingLibrary Lib => LibLazy.Value;
    private static readonly SeaRules Rules = SeaRules.From(EconFixture.Content);

    private static RoomWorld Quays(params (string Plan, int Ox, int Oy)[] at)
    {
        var w = Lib.NewWorld();
        int bottom = at.Max(a => a.Oy + Lib.Grid(a.Plan).Height);
        w.WaterAt = (x, y) => y >= bottom && y < bottom + 40 && x > -50 && x < 100;
        foreach (var (plan, ox, oy) in at) w.LoadBlueprint(Lib.Grid(plan), ox, oy, roofed: false);
        return w;
    }

    // ---------------------------------------------------------------- LH3

    [Fact]
    public void LH3_TheHarbourKind_FoundsOnlyOnAQuayWithAWarehouseWithin60m_AndTheCapitalMovesByGift()
    {
        using var r = OwnRig.Make(crowns: 200);
        int town = r.Town();
        var w = Quays(("harbour_quay", 0, 0));
        r.O.Rooms = () => w;
        int quay = w.StructureAt(0, 0, 0); Assert.True(quay > 0);
        var nb = new NavalBook(); r.O.Naval = () => nb;
        var no = r.O.Found("harbour", town, -1, quay, 5_000, r.Day);
        Assert.False(no.Ok); Assert.Equal("hb_no_warehouse", no.Key);
        w.LoadBlueprint(Lib.Grid("warehouse_timber"), 0, -20, roofed: true);
        long coin = r.Coin;
        var yes = r.O.Found("harbour", town, -1, quay, 5_000, r.Day);
        Assert.True(yes.Ok, yes.Key);
        var b = r.W.Sys.ById(yes.Id)!;
        Assert.Equal("harbour", r.W.Sys.KindOf(b).Id); Assert.Equal(coin - 5_000, r.Coin); Assert.Equal(5_000, r.Led.Balance(b.Purse).Mites);
        Assert.Equal(4, r.W.Sys.KindOf(b).Slots.Sum(sl => sl.Count)); Assert.True(r.W.Sys.KindOf(b).Salaried);
        var row = Assert.Single(nb.Harbours.Rows.Values);
        Assert.Equal(HarbourBook.FirstBuilt, row.Id); Assert.Equal(HarbourSource.Built, row.Source); Assert.Equal(b.Id.Value, row.Business);
        Assert.Single(row.Moorings); Assert.Equal(HarbourBook.FirstBuilt + 1, nb.Harbours.NextHarbour);
        Assert.True(r.CoinExact());
        Assert.Equal("hb_no_quay", r.O.Found("harbour", town, -1, w.StructureAt(0, -20, 0), 0, r.Day).Key);
    }

    // ---------------------------------------------------------------- LH4 to LH7: a call

    private sealed class Quay
    {
        public readonly VehicleDesign.VehicleDesignerTests.Rig R = new();
        public readonly Ledger Led = EconFixture.NewEconomy(false).Ledger;
        public readonly PurseId Holder, Biz, Realm, Master;
        public readonly Harbour H; public readonly HarbourRow Row; public readonly Store Warehouse;
        public readonly ushort Wheat, Wool;
        public Quay(int porters, bool crane, int moorings = 2)
        {
            Wheat = R.Goods.IdOf("wheat"); Wool = R.Goods.IdOf("wool_raw");
            Holder = Led.Open(PurseKind.Person, EntityId.Make(IdKind.Person, 11)); Biz = Led.Open(PurseKind.Person, EntityId.Make(IdKind.Person, 12));
            Realm = Led.Open(PurseKind.Person, EntityId.Make(IdKind.Person, 13)); Master = Led.Open(PurseKind.Person, EntityId.Make(IdKind.Person, 14));
            Led.Mint(Master, new Coin(2_000_000), SourceReason.Seed);
            Warehouse = new Store(R.Goods, R.Ledger, StoreKind.Barn, EntityId.None);
            Row = new HarbourRow { Id = HarbourBook.FirstBuilt, Source = HarbourSource.Built, Crane = crane };
            for (int i = 0; i < moorings; i++) Row.Moorings.Add(new Mooring { XMm = i * 30_000, YMm = 0 });
            var book = new HarbourBook(); book.Rows[Row.Id] = Row;
            H = book.Build(Row, Warehouse, R.Goods, Rules); H.Porters = porters;
        }
        public CallEnv Env() => new(Led, Holder, Biz, (g, export) => g == Wool && export ? 10 : 3, g => g == Wool ? 380 : 45, R.Goods, Rules);
        public ShipCall Start(long id, long inGrams, long outGrams, CallEnv env, long now = 0)
        {
            var ship = R.Make("cog"); R.Fill(ship, "wheat", inGrams);
            var cons = new Store(R.Goods, R.Ledger, StoreKind.Barn, EntityId.None);
            if (outGrams > 0) Assert.True(cons.Create(Wool, outGrams, CreateReason.Other));
            return ShipCall.Start(id, ship.Id, ship.Cargo, cons, Master, H, env, now, 1_000, 0, 100_000);
        }
    }

    [Fact]
    public void LH4_ACogMoors_Hauls40Tonnes_TakesItsBackHaul_AndLeaves_TheMooringFree_MassExact()
    {
        var q = new Quay(20, true); var env = q.Env();
        var call = q.Start(1, 40_000_000, 12_000_000, env);
        long t = 0; int guard = 0;
        while (call.State != CallState.Gone && guard++ < 20_000) { t += 10; call.Step(q.H, env, t, 10); }
        output.WriteLine($"call over at {t} s: in {call.InG} out {call.OutG} duty {call.DutyMites} fees {call.FeesMites}");
        Assert.Equal(CallState.Gone, call.State); Assert.Equal(2, q.H.FreeMoorings);
        Assert.Equal(40_000_000, call.InG); Assert.Equal(40_000_000, q.Warehouse.Qty(q.Wheat));
        Assert.Equal(12_000_000, call.OutG); Assert.Equal(12_000_000, call.Hold.Qty(q.Wool));
        Assert.Equal(0, call.Consignment.TotalMassG());
        long warp = q.H.WarpSeconds(100_000);
        long haul = (40_000_000L + 12_000_000L) * 1000 / q.H.GramsPerSecondX1000;
        Assert.InRange(t, warp + haul - 1, warp + haul + 30);   // the same seconds as Harbour.Unload and Harbour.Load, to the 10 s tick the test steps by
        Assert.Equal(1, q.Row.CallsIn); Assert.Equal(1, q.Row.CallsOut);
        Assert.Equal(40_000_000, q.R.Ledger.TotalCreated(q.Wheat)); Assert.Equal(0, q.R.Ledger.TotalDestroyed(q.Wheat));
    }

    [Fact]
    public void LH5_TheDuty_IsTheRealmsRatePerGoodAndWayOfValue_AndItGoesToTheQuaysHolder_NotTheRealm()
    {
        var q = new Quay(20, false); var env = q.Env();
        long total = q.Led.Audit().InPurses.Mites;
        var call = q.Start(2, 10_000_000, 5_000_000, env);
        long expectIn = 10_000L * 45 * 3 / 100, expectOut = 5_000L * 380 * 10 / 100;       // wheat in at 3%, wool out at 10% (the declared value is per unit; a unit is a gram of a good the catalogue counts in kg)
        Assert.Equal(call.ImportDuty + call.ExportDuty, call.DutyDue);
        Assert.Equal(expectIn, call.ImportDuty); Assert.Equal(expectOut, call.ExportDuty);
        long holder0 = q.Led.Balance(q.Holder).Mites, realm0 = q.Led.Balance(q.Realm).Mites, master0 = q.Led.Balance(q.Master).Mites;
        long t = 0; while (call.State != CallState.Gone && t < 200_000) { t += 10; call.Step(q.H, env, t, 10); }
        Assert.Equal(call.DutyDue, call.DutyMites);
        Assert.Equal(holder0 + call.DutyDue, q.Led.Balance(q.Holder).Mites);
        Assert.Equal(realm0, q.Led.Balance(q.Realm).Mites);
        Assert.Equal(call.DutyDue, q.Row.DutySeason);
        Assert.Equal(master0 - call.DutyMites - call.FeesMites, q.Led.Balance(q.Master).Mites);
        Assert.Equal(total, q.Led.Audit().InPurses.Mites);
        Assert.Equal(call.FeesMites, q.Led.Balance(q.Biz).Mites); Assert.Equal(150 + 15_000_000L * 30 / 1_000_000, call.FeesMites);
        output.WriteLine($"duty in {call.ImportDuty} out {call.ExportDuty}, fees {call.FeesMites}; spec check {expectIn} {expectOut}");
    }

    [Fact]
    public void LH6_FullHarbour_NeverDoubleMoors_AndAnUnpaidShipUnloadsNothingAndLeavesAfterTwoDays()
    {
        var q = new Quay(20, false, moorings: 1); var env = q.Env();
        var a = q.Start(1, 1_000_000, 0, env); var b = q.Start(2, 1_000_000, 0, env);
        a.Step(q.H, env, a.ArriveSec, 10);
        Assert.Equal(0, q.H.FreeMoorings);
        b.Step(q.H, env, b.ArriveSec, 10);
        Assert.Equal(CallState.Approach, b.State); Assert.Null(q.H.Berth(b.Ship)); Assert.NotNull(q.H.Berth(a.Ship));
        Assert.Null(q.H.Moor(b.Ship, 0, 0));
        var q2 = new Quay(20, false); var env2 = q2.Env();
        var poorShip = q2.R.Make("cog"); q2.R.Fill(poorShip, "wheat", 5_000_000);
        var broke = q2.Led.Open(PurseKind.Person, EntityId.Make(IdKind.Person, 99));
        var cons = new Store(q2.R.Goods, q2.R.Ledger, StoreKind.Barn, EntityId.None);
        var c = ShipCall.Start(3, poorShip.Id, poorShip.Cargo, cons, broke, q2.H, env2, 0, 0, 0, 100_000);
        long t = c.ArriveSec; c.Step(q2.H, env2, t, 10);
        Assert.Equal(CallState.Held, c.State); Assert.Equal(0, q2.Warehouse.TotalMassG());
        t += 86_400; c.Step(q2.H, env2, t, 10); Assert.Equal(CallState.Held, c.State);
        t += 86_400; c.Step(q2.H, env2, t, 10);
        Assert.Equal(CallState.Gone, c.State); Assert.Equal(5_000_000, poorShip.Cargo.Qty(q2.Wheat)); Assert.Equal(2, q2.H.FreeMoorings);
    }

    [Fact]
    public void LH7_ACraneAddsExactlyItsRate_AndAnUnstaffedHarbourHaulsNothing()
    {
        long Moved(bool crane, int porters)
        {
            var q = new Quay(porters, crane); var ship = q.R.Make("cog"); q.R.Fill(ship, "wheat", 40_000_000);
            long moved = 0; for (int i = 0; i < 360; i++) moved += q.H.Unload(ship.Cargo, 10);
            return moved;
        }
        long without = Moved(false, 20), with = Moved(true, 20);
        Assert.InRange(with - without, 14_999_000, 15_000_001);
        Assert.Equal(0, Moved(true, 0)); Assert.Equal(0, Moved(false, 0));
        Assert.Equal(0, new Quay(20, false).H.CraneRateX1000);
        Assert.Equal(500L * 1_000_000 / 120, new Quay(20, true).H.CraneRateX1000);
    }

    // ---------------------------------------------------------------- the book saves

    [Fact]
    public void TheHarbourBook_SavesAsKeys6And8_RoundTripsByteIdentical_AndAnEmptyBookIsInvisible()
    {
        Assert.Null(NavalSave.CaptureOrNull(new NavalBook()));
        var q = new Quay(20, true); var env = q.Env();
        q.Row.Settlement = 3; q.Row.Structure = 7; q.Row.QuayX = 40; q.Row.QuayY = 41; q.Row.Holder = EntityId.Make(IdKind.Person, 11); q.Row.HolderKind = PurseKind.Person; q.Row.Business = 5;
        var call = q.Start(1, 4_000_000, 0, env); call.Step(q.H, env, call.ArriveSec, 10); call.Step(q.H, env, call.ArriveSec + 10, 10);
        var nb = new NavalBook(); nb.Harbours.Rows[q.Row.Id] = q.Row; nb.Harbours.NextHarbour = HarbourBook.FirstBuilt + 3;
        var bytes = MessagePack.MessagePackSerializer.Serialize(NavalSave.Capture(nb));
        var back = MessagePack.MessagePackSerializer.Deserialize<NavalSave>(bytes).Restore();
        Assert.Equal(bytes, MessagePack.MessagePackSerializer.Serialize(NavalSave.Capture(back)));
        var row = back.Harbours.Rows[q.Row.Id];
        Assert.Equal(3, row.Settlement); Assert.True(row.Crane); Assert.Equal(2, row.Moorings.Count); Assert.Equal(call.Ship, row.Moorings[0].Ship);
        Assert.Equal(HarbourBook.FirstBuilt + 3, back.Harbours.NextHarbour); Assert.Equal(q.Row.Moorings[0].XMm, row.Moorings[0].XMm);
        var wh2 = new Store(q.R.Goods, q.R.Ledger, StoreKind.Barn, EntityId.None);
        back.Harbours.Build(row, wh2, q.R.Goods, Rules);
        Assert.Equal(q.Warehouse.Qty(q.Wheat), wh2.Qty(q.Wheat)); Assert.True(wh2.Qty(q.Wheat) > 0);
        Assert.Equal(nb.Hash(), NavalHashOf(back, nb));
    }

    private static ulong NavalHashOf(NavalBook back, NavalBook orig) => back.Hash() == orig.Hash() ? orig.Hash() : back.Hash();
}

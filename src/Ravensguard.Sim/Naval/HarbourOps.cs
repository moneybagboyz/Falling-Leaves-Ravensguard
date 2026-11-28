using System.Runtime.CompilerServices;
using Ravensguard.Sim.People;
using Ravensguard.Sim.Abstract;
using Ravensguard.Sim.Armies;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Goods;
using Ravensguard.Sim.Land;
using Ravensguard.Sim.Production;
using Ravensguard.Sim.Rule;

namespace Ravensguard.Sim.Naval;

/// <summary>A working harbour as the continent's planner sees it: its row, the settlement its quay lies in, and how many moorings no call holds.</summary>
public sealed record SeaGate(HarbourRow Row, int Settlement, int FreeMoorings);

/// <summary>
/// P8-LW-5b (harbours 3.3, 3.4, 3.5, R1): the world's side of the harbours, over the naval book. It opens the harbour business of a seeded or generated harbour (the lord's, with a float for the first wage days), keeps the live
/// <see cref="Harbour"/> of every row (its warehouse a store of the economy, its porters the business's staff in the working hours, its crane), names the working harbours a merchant's trip may use as sea gates, and builds the
/// <see cref="CallEnv"/> a ship's call is stepped in: the duty to the holder of the quay's land at the realm's rate, the fees to the business. A pure function of the saved world; no draw.
/// </summary>
public sealed class HarbourOps
{
    private static readonly ConditionalWeakTable<EconomyWorld, HarbourOps> Cache = new();

    private readonly EconomyWorld _ew;
    private readonly SimWorld _w;
    private readonly ArmyWorld _aw;
    private SeaRaidHost _host => _aw.Sea!;
    private HarbourOps(EconomyWorld ew, ArmyWorld aw) { _ew = ew; _w = ew.World; _aw = aw; }

    /// <summary>The harbour world of a simulated world, or null while it has no economy or no naval host (a world with no sea).</summary>
    public static HarbourOps? For(SimWorld w)
    {
        var ew = w.Get<EconomyWorld>(); var aw = w.Get<ArmyWorld>();
        if (ew == null || aw?.Sea == null) return null;
        return Cache.TryGetValue(ew, out var ops) ? ops : Cache.GetValue(ew, e => new HarbourOps(e, aw));
    }

    public SeaRules Rules => _host.Rules;
    public NavalBook? Peek => _host.Peek();
    public NavalBook Book => _host.Ensure();
    public EconomyWorld Economy => _ew;
    public int HomeRegion => _host.HomeRegion;

    /// <summary>The kilometres of sea between this region and another, by the sea edges (null: none).</summary>
    public int? SeaKm(int neighbour) { foreach (var e in _host.Edges()) if ((e.A == HomeRegion && e.B == neighbour) || (e.B == HomeRegion && e.A == neighbour)) return e.LengthKm; return null; }

    /// <summary>The regions across this region's sea edges, ascending.</summary>
    public IEnumerable<int> SeaNeighbours() => _host.Edges().Where(e => e.A == HomeRegion || e.B == HomeRegion).Select(e => e.A == HomeRegion ? e.B : e.A).Distinct().OrderBy(x => x);

    // ------------------------------------------------------------------ the day: businesses and live harbours

    /// <summary>
    /// Opens the harbour business of every seeded or generated harbour that has none (the lord of its settlement owns it and floats the first thirty wage days), and puts each row's live harbour in place. Returns the rows opened
    /// this call (for the chronicle). Rows by id.
    /// </summary>
    public List<HarbourRow> Daily(bool seasonStart)
    {
        var opened = new List<HarbourRow>(); var nb = Peek; if (nb == null) return opened;
        bool any = false;
        foreach (var row in nb.Harbours.Rows.Values)
        {
            if (seasonStart) row.DutySeason = 0;
            if (row.Business != 0 || row.Source == HarbourSource.Built) continue;
            if (OpenBusiness(row)) { opened.Add(row); any = true; }
        }
        if (any) _ew.Labour.Rebuild();
        foreach (var row in nb.Harbours.Rows.Values) Live(row, 12);
        return opened;
    }

    /// <summary>The harbour business of a row, the lord of its settlement its owner, with thirty wage days floated from the holder's purse; false when there is no kind or no lord (tried again tomorrow).</summary>
    public bool OpenBusiness(HarbourRow row)
    {
        var prod = _ew.Production; var kind = prod.Content.Kinds.FirstOrDefault(k => k.Id == "harbour"); if (kind == null) return false;
        var pop = _w.Population; var led = _w.Economy.Ledger; var region = pop.Region;
        if ((uint)row.Settlement >= (uint)region.Settlements.Count) return false;
        int fief = region.Settlements[row.Settlement].FiefIndex;
        int lord = fief >= 0 && fief < pop.FiefLord.Length ? pop.FiefLord[fief] : -1;
        if (lord < 0 || pop.People.Household[lord] < 0) return false;
        var b = prod.NewBusiness(kind, row.Settlement, -1, lord); b.OwnerWorks = false;
        var (hid, hkind) = row.HolderKind == default && row.Holder.Value == 0 ? LandRegistry.LordOf(pop, row.Settlement) : (row.Holder, row.HolderKind);
        if (led.TryFind(hkind, hid, out var from))
        {
            long float_ = Math.Min(4L * Math.Max(1, (int)b.WageOfferMites) * 30, led.Balance(from).Mites / 5);
            if (float_ > 0 && led.Transfer(from, b.Purse, new Coin(float_), TransferReason.Gift)) { b.Capital = float_; b.CashStart = float_; }
        }
        row.Business = b.Id.Value;
        return true;
    }

    /// <summary>
    /// Harbours of AI lords' building (harbours 3.6): a recognised <c>harbour</c> room of the construction world with a warehouse within 60 m and no row yet, whose quay is not on land the hero holds (he opens his own by hand), gets a built row
    /// and the lord's business. Returns the rows made (for the chronicle). Rooms by structure id.
    /// </summary>
    public List<HarbourRow> FoundBuilt(Ravensguard.Sim.Building.RoomWorld rw)
    {
        var made = new List<HarbourRow>(); var region = _w.Population.Region; var land = _w.Get<LandWorld>();
        foreach (var room in rw.Rooms.Where(r => r.Primary?.Id == "harbour").OrderBy(r => rw.StructureAt(r.Origin.X, r.Origin.Y, r.Z)).ToList())
        {
            int structure = rw.StructureAt(room.Origin.X, room.Origin.Y, room.Z);
            if (structure <= 0 || (Peek?.Harbours.Rows.Values.Any(r => r.Structure == structure) ?? false) || HarbourBook.WarehouseNear(rw, room) == null) continue;
            var first = room.Cells.OrderBy(c => c.Y).ThenBy(c => c.X).First();
            var held = land?.Registry().HolderAt(first.X, first.Y);   // P8-HR-1: a hero-held harbour is the hero's own, whichever id the run's hero has (the default id, or a person row of status Hero)
            if (held is { } hh && (hh.Holder == EconomyState.HeroOwner || _w.Population.People.IndexOf(hh.Holder) is >= 0 and var hr && _w.Population.People.Status[hr] == PersonStatus.Hero)) continue;
            int near = 0; long bd = long.MaxValue;
            for (int s = 0; s < region.Settlements.Count; s++) { long dx = region.Settlements[s].CenterX - first.X, dy = region.Settlements[s].CenterY - first.Y, d = dx * dx + dy * dy; if (d < bd) { bd = d; near = s; } }
            if (bd > 2000L * 2000) near = -1;
            if (near < 0) continue;
            var row = Book.Harbours.FromRoom(rw, room, near); if (row == null) continue;
            var (id, kind) = held ?? LandRegistry.LordOf(_w.Population, near); row.Holder = id; row.HolderKind = kind;
            if (OpenBusiness(row)) { made.Add(row); _ew.Labour.Rebuild(); }
        }
        return made;
    }

    /// <summary>The warehouse's owner id: a store of the economy per harbour.</summary>
    public static EntityId WarehouseOwnerOf(long harbour) => EntityId.MakeIn(IdKind.Other, 0, 0x7F1_0000UL + (ulong)harbour);

    /// <summary>The live harbour of a row for this hour of the day: made on first use (its warehouse a store of the economy), its porters the business's staff from 6 to 18, its crane as the row has it.</summary>
    public Harbour Live(HarbourRow row, int hourOfDay)
    {
        var eco = _w.Economy;
        if (row.Live == null)
        {
            if (row.Warehouse == null)
            {
                // the warehouse is a store of the economy (saved with it, so the mass ledger counts it): on a load it is the one the economy restored
                if (row.WarehouseOwner.Value == 0) row.WarehouseOwner = WarehouseOwnerOf(row.Id);
                row.Warehouse = eco.OpenStore(StoreKind.Barn, row.WarehouseOwner, 0, 0, enforce: false); row.PendingStock = null;
            }
            Book.Harbours.Build(row, row.Warehouse, eco.Goods, Rules);
        }
        var h = row.Live!;
        h.Porters = hourOfDay is >= 6 and < 18 && BusinessOf(row) is { State: BusinessState.Open } b ? b.Staff.Count : 0;
        return h;
    }

    public Business? BusinessOf(HarbourRow row) => row.Business == 0 ? null : _ew.Production.ById(new EntityId(row.Business));

    /// <summary>The harbours a merchant's trip may use as sea gates today: a business open and staffed, a mooring no call holds, in id order.</summary>
    public List<SeaGate> Working()
    {
        var list = new List<SeaGate>(); var nb = Peek; if (nb == null) return list;
        foreach (var row in nb.Harbours.Rows.Values)
        {
            if (BusinessOf(row) is not { State: BusinessState.Open } b || b.Staff.Count == 0 || row.Moorings.Count == 0) continue;
            int busy = nb.Calls.Values.Count(c => c.Harbour == row.Id && c.State != CallState.Gone);
            if (row.Moorings.Count - busy <= 0) continue;
            list.Add(new SeaGate(row, row.Settlement, row.Moorings.Count - busy));
        }
        return list;
    }

    // ------------------------------------------------------------------ the call's world

    /// <summary>The purse that takes a harbour's customs: the quay's holder (a person, a household, a treasury), else the lord of its settlement (3.5).</summary>
    public PurseId HolderPurse(HarbourRow row)
    {
        var led = _w.Economy.Ledger; var (id, kind) = row.Holder.Value != 0 ? (row.Holder, row.HolderKind) : LandRegistry.LordOf(_w.Population, row.Settlement);
        return led.TryFind(kind, id, out var p) ? p : led.Open(kind, id);
    }

    /// <summary>What a call at this harbour is stepped in: duty to the holder at the realm's rate by good and way, fees to the business, the value of a good from the settlement's book.</summary>
    public CallEnv Env(HarbourRow row)
    {
        var eco = _w.Economy; var rb = _w.Get<RuleBook>(); int realm = RuleCustoms.RealmOf(_w, row.Settlement);
        var book = _ew.Markets.BookForSettlement(row.Settlement);
        PurseId? biz = BusinessOf(row) is { } b ? b.Purse : null;
        return new CallEnv(eco.Ledger, HolderPurse(row), biz,
            (g, export) => rb != null && realm >= 0 ? RuleCustoms.RatePct(rb, realm, eco.Goods.StringId(g), export) : Rules.D.CustomsPct,
            g => 1, eco.Goods, Rules)
        {
            ValueOf = (g, q) => book == null ? 0 : (long)(((Int128)book.Goods[g].RefMicro * q + 500_000) / 1_000_000),
        };
    }

    /// <summary>Whether the call's stores and purse are bound (after a load they are found again by their owners).</summary>
    public bool Bind(ShipCall c)
    {
        var eco = _w.Economy;
        if (c.Hold == null) c.Hold = eco.OpenStore(StoreKind.Chest, c.HoldOwner, 0, 0, enforce: false);
        if (c.Consignment == null) c.Consignment = eco.OpenStore(StoreKind.Chest, c.ConsignOwner, 0, 0, enforce: false);
        return true;
    }

    /// <summary>Steps a call by <paramref name="seconds"/> to <paramref name="nowSec"/>; true while it runs.</summary>
    public bool StepCall(ShipCall c, long nowSec, int seconds)
    {
        var nb = Peek; if (nb == null || !nb.Harbours.Rows.TryGetValue(c.Harbour, out var row)) return false;
        Bind(c);
        var h = Live(row, (int)(nowSec / 3600 % 24));
        return c.Step(h, Env(row), nowSec, seconds);
    }
}

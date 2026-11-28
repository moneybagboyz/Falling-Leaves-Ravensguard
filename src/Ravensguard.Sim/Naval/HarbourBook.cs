using Ravensguard.Sim.Building;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Goods;

namespace Ravensguard.Sim.Naval;

/// <summary>Where a harbour came from (harbours 3.3): built by hand or by an AI lord's contract from a recognised quay room, generated with a new world, or seeded by Phase 7's step. Append only.</summary>
public enum HarbourSource : byte { Built, Generated, Seeded }

/// <summary>
/// P8-LW-5 (harbours 3.3): one harbour of the naval book. The runtime <see cref="Harbour"/> (moorings, warehouse, porters, crane) is built from it; the row is what a save keeps. Ids: generated and seeded
/// <c>1 + settlement x 8</c>, built ones from <see cref="HarbourBook.NextHarbour"/> (from 1,000,000).
/// </summary>
public sealed class HarbourRow
{
    public long Id;
    /// <summary>The nearest settlement within 2 km, -1 for none.</summary>
    public int Settlement = -1;
    public HarbourSource Source;
    /// <summary>The RoomWorld structure of the quay (0 when seeded or generated and not yet stamped).</summary>
    public int Structure;
    /// <summary>The first quay cell in (y, x) order, region metres: the cell whose deed holder takes the customs.</summary>
    public int QuayX, QuayY;
    public List<Mooring> Moorings = [];
    public bool Crane;
    /// <summary>P8-LW-5b: the economy's store that is this harbour's warehouse (0: the row keeps its own, saved in the row); a registered store is saved with the economy, so its goods are not saved twice.</summary>
    public EntityId WarehouseOwner;
    /// <summary>The warehouse's goods: good id and quantity. A seeded harbour keeps an abstract store (no room).</summary>
    public Store? Warehouse;
    /// <summary>The business that works it (a <see cref="EntityId"/> value, 0 none).</summary>
    public ulong Business;
    public int CallsIn, CallsOut;
    /// <summary>The customs the holder took this season (mites), for the Ledger's Fief and Businesses lines.</summary>
    public long DutySeason;
    /// <summary>The quay's holder: a purse owner (kind, id); null falls back to the lord of the settlement.</summary>
    public EntityId Holder; public PurseKind HolderKind;
    /// <summary>Hauling carry (grams x 1000), kept so a save resumes mid-haul.</summary>
    public long CarryG;
    /// <summary>The warehouse's goods as read from a save ((good, quantity) pairs), put into the warehouse store when the live harbour is built.</summary>
    public long[]? PendingStock;
    /// <summary>The live harbour built from the row (not saved).</summary>
    public Harbour? Live;
}

/// <summary>The harbours of a world, by id (the naval book's key 6), and the counter for the built ones (key 8).</summary>
public sealed class HarbourBook
{
    public const long FirstBuilt = 1_000_000;
    public SortedDictionary<long, HarbourRow> Rows { get; } = [];
    public long NextHarbour = FirstBuilt;
    public bool IsEmpty => Rows.Count == 0 && NextHarbour == FirstBuilt;

    /// <summary>The stable id of a generated or seeded harbour: <c>1 + settlement x 8</c>.</summary>
    public static long SettlementId(int settlement) => 1 + (long)settlement * 8;

    /// <summary>The moorings of a quay room (3.1): <c>min(mooring posts / 2, water-edge cells / 24)</c>.</summary>
    public static int MooringCount(RoomV2 room) => Math.Min(room.Tags.GetValueOrDefault("mooring_post") / 2, room.Shape.WaterEdge / 24);

    /// <summary>
    /// The mooring points of a recognised harbour room (3.1): the quay-front cells with water outside, sorted along the edge (the axis the quay is longer on, then the other), laid in lengths of 24; each mooring's point is
    /// the water cell 4 m off the middle of its length, in millimetres (the middle of the cell).
    /// </summary>
    public static List<(int XMm, int YMm)> MooringPoints(RoomWorld w, RoomV2 room)
    {
        var edge = new List<(int X, int Y, int Dx, int Dy)>();
        foreach (var (x, y) in room.Cells)
        {
            if (w.PieceAt(x, y, room.Z) is not { } p || Array.IndexOf(p.Tags, "quay_edge") < 0) continue;
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                if (!room.Contains(x + dx, y + dy) && w.WaterAt?.Invoke(x + dx, y + dy) == true) { edge.Add((x, y, dx, dy)); break; }
        }
        bool alongX = room.Shape.Length > 0 && (room.Cells.Max(c => c.X) - room.Cells.Min(c => c.X)) >= (room.Cells.Max(c => c.Y) - room.Cells.Min(c => c.Y));
        edge = alongX ? [.. edge.OrderBy(e => e.X).ThenBy(e => e.Y)] : [.. edge.OrderBy(e => e.Y).ThenBy(e => e.X)];
        var pts = new List<(int, int)>();
        int n = MooringCount(room);
        for (int k = 0; k < n && k * 24 + 12 < edge.Count; k++)
        {
            var e = edge[k * 24 + 12];
            pts.Add(((e.X + 4 * e.Dx) * 1000 + 500, (e.Y + 4 * e.Dy) * 1000 + 500));
        }
        return pts;
    }

    /// <summary>
    /// Makes the row of a harbour from a recognised <c>harbour</c> room (3.3): its moorings, the crane if the room holds one, the first quay cell in (y, x) order. The row is added with a built id and returned; a quay
    /// that already has a row (same structure) returns that one.
    /// </summary>
    public HarbourRow? FromRoom(RoomWorld w, RoomV2 room, int settlement)
    {
        if (room.Primary?.Id != "harbour") return null;
        var existing = Rows.Values.FirstOrDefault(r => r.Structure != 0 && r.Structure == w.StructureAt(room.Origin.X, room.Origin.Y, room.Z));
        if (existing != null) return existing;
        var row = new HarbourRow { Id = NextHarbour++, Settlement = settlement, Source = HarbourSource.Built, Structure = w.StructureAt(room.Origin.X, room.Origin.Y, room.Z), Crane = room.Tags.GetValueOrDefault("crane") > 0 };
        var first = room.Cells.OrderBy(c => c.Y).ThenBy(c => c.X).First();
        row.QuayX = first.X; row.QuayY = first.Y;
        foreach (var (x, y) in MooringPoints(w, room)) row.Moorings.Add(new Mooring { XMm = x, YMm = y });
        Rows[row.Id] = row;
        return row;
    }

    /// <summary>The warehouse of a built harbour (3.3): the first <c>warehouse</c> room (by cell key) whose nearest cell lies within 60 m of a quay cell; null when none.</summary>
    public static RoomV2? WarehouseNear(RoomWorld w, RoomV2 quay)
    {
        foreach (var r in w.Rooms)
        {
            if (r.Primary?.Id != "warehouse") continue;
            foreach (var (x, y) in r.Cells)
                foreach (var (qx, qy) in quay.Cells)
                {
                    long dx = x - qx, dy = y - qy;
                    if (dx * dx + dy * dy <= 60L * 60) return r;
                }
        }
        return null;
    }

    /// <summary>The runtime harbour of a row: its moorings, crane and warehouse (the caller gives the store; a row keeps it so goods in it survive).</summary>
    public Harbour Build(HarbourRow row, Store warehouse, GoodCatalog goods, SeaRules rules)
    {
        row.Warehouse ??= warehouse;
        if (row.WarehouseOwner.Value != 0) row.PendingStock = null;                                  // P8-LW-5b: a store of the economy was saved with the economy
        if (row.PendingStock is { } ps)
        {
            var g = new ushort[ps.Length / 2]; var q = new long[ps.Length / 2];
            for (int i = 0; i < g.Length; i++) { g[i] = (ushort)ps[2 * i]; q[i] = ps[2 * i + 1]; }
            row.Warehouse.LoadRows(g, q); row.PendingStock = null;
        }
        var h = new Harbour(row.Settlement, row.Warehouse, goods, rules) { Crane = row.Crane, Row = row, CarryG = row.CarryG };
        foreach (var m in row.Moorings) h.Moorings.Add(m);
        row.Live = h;
        return h;
    }

    /// <summary>FNV-1a over the rows in id order (the harbours' share of the <c>NavalHash</c>).</summary>
    public ulong Hash(ulong h)
    {
        void M(long v) { for (int i = 0; i < 8; i++) { h ^= (byte)(v >> (8 * i)); h *= 1099511628211UL; } }
        M(-7); M(NextHarbour);
        foreach (var r in Rows.Values)
        {
            M(r.Id); M(r.Settlement); M((long)r.Source); M(r.Structure); M(r.QuayX); M(r.QuayY); M(r.Crane ? 1 : 0); if (r.WarehouseOwner.Value != 0) M((long)r.WarehouseOwner.Value); M((long)r.Business); M(r.CallsIn); M(r.CallsOut); M(r.DutySeason); M((long)r.Holder.Value); M((long)r.HolderKind); M(r.Live?.CarryG ?? r.CarryG);
            M(r.Moorings.Count); foreach (var m in r.Moorings) { M(m.XMm); M(m.YMm); M((long)m.Ship.Value); }
            if (r.Warehouse != null) { M(r.Warehouse.RowCount); foreach (var (g, q) in r.Warehouse.Rows().OrderBy(x => x.Good)) { M(g); M(q); } }
        }
        return h;
    }
}

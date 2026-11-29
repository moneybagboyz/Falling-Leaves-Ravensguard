using Ravensguard.Content;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Production;
using Ravensguard.Sim.Travel;
using Ravensguard.Sim.WorldGen;
using Ravensguard.Sim.WorldGen.Region;

namespace Ravensguard.Sim.Live;

/// <summary>What a live animal is (P8-LV-1). Deer, boar, sheep and cattle are counted in the books; wolves and bears follow the game; the rest are the yard and the sky of a village.</summary>
public enum BeastKind : byte { Deer, Boar, Wolf, Bear, Sheep, Cattle, Pig, Poultry, Dog, Cat, Bird }

/// <summary>What a live animal is doing. Graze and Rest are the daily rhythm (a pure function of the game second); Flee, Hunt and Stalk are the live reactions; Fold is the byre or the coop.</summary>
public enum BeastMode : byte { Graze, Rest, Flee, Hunt, Stalk, Fold }

/// <summary>Which book an animal's herd comes from. <see cref="Game"/> is the tile's game stock and <see cref="Farm"/> is farming's livestock row: both are canonical, a live animal is only their cache. <see cref="Pack"/>, <see cref="Yard"/> and <see cref="Road"/> are not books: a wolf pack follows the game, the yard animals follow the household count, and a road beast is an encounter's.</summary>
public enum HerdSource : byte { Game = 1, Farm = 2, Pack = 3, Yard = 4, Road = 5 }

/// <summary>One settlement as the wildlife bridge reads it: where it is (region metres), its households, and the head counts of farming's livestock row (sheep, and oxen plus cows as cattle).</summary>
public readonly record struct WildSettlement(int Index, int CenterXM, int CenterYM, int Households, int Sheep, int Cattle);

/// <summary>What the bridge reads of one resident region: the resource layer (the game stock), the biome of a tile, the settlements and the livestock, and where the region sits on the continent.</summary>
public sealed record WildlifeRecords(int RegionId, long OriginXM, long OriginYM, ulong Seed, ResourceLayer Layer, Func<int, Biome> BiomeOf, IReadOnlyList<WildSettlement> Settlements);

/// <summary>A herd derived from the records for the bubble: its stable id, kind, head count, and where it lives (continent millimetres) and how far it ranges.</summary>
public sealed record HerdRecord(ulong Id, HerdSource Source, BeastKind Kind, string Species, int Heads, long HomeXMm, long HomeYMm, int RangeM, int Cell, int Tile, int RegionId, long OriginXM, long OriginYM);

/// <summary>
/// The records side of the wildlife LODBridge (P8-LV-1): which herds the bubbles hold. Nothing here is saved and nothing is random in a way that depends on order: a herd is a pure
/// function of the books (the tile's game stock, farming's livestock, the household count), the seed and the year or season.
/// </summary>
public static class WildlifeRecordsDerive
{
    /// <summary>A game cell is 8 x 8 tiles (512 m); one cell is one herd.</summary>
    public const int CellTiles = 8, CellsPerRow = (RegionSettings.Tiles + CellTiles - 1) / CellTiles, CellM = CellTiles * RegionSettings.TileM;
    /// <summary>One animal in the stock book is <see cref="MicroPerKg"/> micro-animals a kilogram: 1,000,000 per 80 kg (<see cref="TravelState.MicroPerG"/> over <see cref="TravelState.MicroDiv"/>).</summary>
    public const long MicroPerKg = 12_500;
    public const int MaxGameHeads = 12, MaxPack = 6, ShownSheep = 40, ShownCattle = 24, ShownPigs = 12, ShownPoultry = 24, ShownDogs = 10, ShownCats = 10, ShownBirds = 12;

    /// <summary>The wild herd species, ascending id: the game species with weight and a body of 25 kg or more (the hares and foxes are not herds).</summary>
    public static List<GameSpeciesDef> HerdSpecies(ContentDatabase db) => [.. db.All<GameSpeciesDef>().Where(d => d.WeightPm > 0 && d.MassKg >= 25).OrderBy(d => d.Id, StringComparer.Ordinal)];

    public static ulong IdOf(int region, HerdSource source, int index) => ((ulong)(uint)region << 40) | ((ulong)source << 32) | (uint)index;
    public static ulong AnimalId(ulong herd, int member) => herd * 256 + (ulong)(member & 255);

    public static BeastKind KindOfSpecies(string id) => id == "boar" ? BeastKind.Boar : BeastKind.Deer;

    /// <summary>The game stock of a cell (micro-animals) and the tile with the most of it, over the cell's 64 tiles.</summary>
    public static (long Stock, int Tile) CellStock(ResourceLayer layer, int cx, int cy)
    {
        long sum = 0; int best = -1; long bestStock = -1;
        for (int dy = 0; dy < CellTiles; dy++)
            for (int dx = 0; dx < CellTiles; dx++)
            {
                int x = cx * CellTiles + dx, y = cy * CellTiles + dy; if (x >= RegionSettings.Tiles || y >= RegionSettings.Tiles) continue;
                int tile = y * RegionSettings.Tiles + x, row = layer.Find(tile, ResourceKind.Game); if (row < 0) continue;
                long s = layer.StockG(row); sum += s; if (s > bestStock) { bestStock = s; best = tile; }
            }
        return (sum, best);
    }

    /// <summary>Takes <paramref name="micro"/> micro-animals off a cell's game stock (the richest tiles first, ascending tile on a tie); returns what was taken.</summary>
    public static long TakeFromCell(ResourceLayer layer, int cx, int cy, long micro, int day)
    {
        long left = micro;
        for (int dy = 0; dy < CellTiles && left > 0; dy++)
            for (int dx = 0; dx < CellTiles && left > 0; dx++)
            {
                int x = cx * CellTiles + dx, y = cy * CellTiles + dy; if (x >= RegionSettings.Tiles || y >= RegionSettings.Tiles) continue;
                int row = layer.Find(y * RegionSettings.Tiles + x, ResourceKind.Game); if (row < 0 || layer.StockG(row) <= 0) continue;
                left -= layer.Take(row, left, day);
            }
        return micro - left;
    }

    /// <summary>The herd species of a cell for a season of a year (stream 0x8C0, key the cell and the season-year), by the game table's weights and biomes; null when the biome offers no herd.</summary>
    public static GameSpeciesDef? SpeciesOf(IReadOnlyList<GameSpeciesDef> table, ulong seed, int cell, int seasonYear, Season season, Biome biome)
    {
        var l = table.Where(d => d.Biomes.Contains(biome.ToString()) && (d.Seasons.Count == 0 || d.Seasons.Contains(season.ToString()))).ToList();
        if (l.Count == 0) return null;
        int total = l.Sum(d => d.WeightPm), pick = DetRng.Range(seed, seasonYear, (ulong)cell, RngStreams.WildHerdSpecies, 0, 0, total);
        foreach (var d in l) { if (pick < d.WeightPm) return d; pick -= d.WeightPm; }
        return l[^1];
    }

    /// <summary>
    /// The herds the bubbles hold, ascending id. <paramref name="centres"/> are continent millimetres. A game cell whose centre is within the promote distance (and half a cell) of a centre
    /// gives a herd of <c>stock / (species kilograms x 12,500)</c> heads, at most 12; a cell with prey in it and a draw of one in six also holds a wolf pack of three to six (stream 0x8C1, key
    /// the cell and the year); a settlement gives its sheep and cattle one for one (shown up to 40 and 24; the rest are out of sight on the common), and a yard of pigs, hens, dogs, cats and
    /// birds from its households.
    /// </summary>
    public static List<HerdRecord> Derive(IReadOnlyList<WildlifeRecords> regions, ContentDatabase db, (long X, long Y)[] centres, Season season, int year)
    {
        var res = new List<HerdRecord>(); var table = HerdSpecies(db);
        long reach = (Bubble.PromoteM + CellM / 2) * 1000L; long reach2 = reach * reach;
        int seasonYear = year * 4 + (int)season;
        foreach (var rec in regions.OrderBy(r => r.RegionId))
        {
            bool Near(long xm, long ym, long extraMm = 0)
            {
                long x = (rec.OriginXM + xm) * 1000, y = (rec.OriginYM + ym) * 1000;
                for (int i = 0; i < Math.Min(Bubble.MaxBubbles, centres.Length); i++)
                {
                    long dx = centres[i].X - x, dy = centres[i].Y - y, r = reach + extraMm;
                    if (dx * dx + dy * dy <= r * r) return true;
                }
                return false;
            }
            // the game cells whose centre is near some bubble centre
            var cells = new SortedSet<int>();
            for (int i = 0; i < Math.Min(Bubble.MaxBubbles, centres.Length); i++)
            {
                long mx = centres[i].X / 1000 - rec.OriginXM, my = centres[i].Y / 1000 - rec.OriginYM;
                int c0x = (int)Math.Clamp((mx - Bubble.PromoteM - CellM) / CellM, 0, CellsPerRow - 1), c1x = (int)Math.Clamp((mx + Bubble.PromoteM + CellM) / CellM, 0, CellsPerRow - 1);
                int c0y = (int)Math.Clamp((my - Bubble.PromoteM - CellM) / CellM, 0, CellsPerRow - 1), c1y = (int)Math.Clamp((my + Bubble.PromoteM + CellM) / CellM, 0, CellsPerRow - 1);
                for (int cy = c0y; cy <= c1y; cy++) for (int cx = c0x; cx <= c1x; cx++) cells.Add(cy * CellsPerRow + cx);
            }
            foreach (int cell in cells)
            {
                int cx = cell % CellsPerRow, cy = cell / CellsPerRow;
                long hx = cx * (long)CellM + CellM / 2, hy = cy * (long)CellM + CellM / 2;
                if (!Near(hx, hy)) continue;
                var (stock, tile) = CellStock(rec.Layer, cx, cy); if (tile < 0) continue;
                var sp = SpeciesOf(table, rec.Seed, cell, seasonYear, season, rec.BiomeOf(tile));
                int heads = 0;
                if (sp != null)
                {
                    heads = (int)Math.Min(MaxGameHeads, stock / (sp.MassKg * MicroPerKg));
                    if (heads > 0)
                        res.Add(new HerdRecord(IdOf(rec.RegionId, HerdSource.Game, cell), HerdSource.Game, KindOfSpecies(sp.Id), sp.Id, heads, (rec.OriginXM + hx) * 1000, (rec.OriginYM + hy) * 1000, 120, cell, tile, rec.RegionId, rec.OriginXM, rec.OriginYM));
                }
                // a pack follows the prey: at least two deer-equivalents (80 kg) in the cell, one cell in six
                if (stock >= 2_000_000 && DetRng.Range(rec.Seed, year, (ulong)cell, RngStreams.WildWolfPack, 0, 0, 6) == 0)
                {
                    int n = DetRng.Range(rec.Seed, year, (ulong)cell, RngStreams.WildWolfPack, 1, 3, MaxPack + 1);
                    res.Add(new HerdRecord(IdOf(rec.RegionId, HerdSource.Pack, cell), HerdSource.Pack, BeastKind.Wolf, "wolf", n, (rec.OriginXM + hx) * 1000, (rec.OriginYM + hy) * 1000, 250, cell, tile, rec.RegionId, rec.OriginXM, rec.OriginYM));
                }
            }
            foreach (var s in rec.Settlements.OrderBy(s => s.Index))
            {
                if (!Near(s.CenterXM, s.CenterYM, 100_000)) continue;
                long hx = (rec.OriginXM + s.CenterXM) * 1000, hy = (rec.OriginYM + s.CenterYM) * 1000;
                HerdRecord Yard(int slot, BeastKind k, string sp, int n, int range, HerdSource src = HerdSource.Yard)
                    => new(IdOf(rec.RegionId, src, s.Index * 8 + slot), src, k, sp, n, hx, hy, range, -1, -1, rec.RegionId, rec.OriginXM, rec.OriginYM);
                if (s.Sheep > 0) res.Add(Yard(0, BeastKind.Sheep, "sheep", Math.Min(s.Sheep, ShownSheep), 150, HerdSource.Farm));
                if (s.Cattle > 0) res.Add(Yard(1, BeastKind.Cattle, "cattle", Math.Min(s.Cattle, ShownCattle), 120, HerdSource.Farm));
                int hh = s.Households;
                if (hh >= 3) res.Add(Yard(2, BeastKind.Pig, "pig", Math.Min(ShownPigs, hh / 3), 40));
                if (hh >= 1) res.Add(Yard(3, BeastKind.Poultry, "hen", Math.Min(ShownPoultry, hh * 4), 14));
                if (hh >= 4) res.Add(Yard(4, BeastKind.Dog, "dog", Math.Min(ShownDogs, hh / 4), 30));
                if (hh >= 3) res.Add(Yard(5, BeastKind.Cat, "cat", Math.Min(ShownCats, hh / 3), 16));
                if (hh >= 1) res.Add(Yard(6, BeastKind.Bird, "bird", Math.Min(ShownBirds, (season == Season.Winter ? 1 : 3) + hh / 4), 70));
            }
        }
        res.Sort((a, b) => a.Id.CompareTo(b.Id));
        return res;
    }
}

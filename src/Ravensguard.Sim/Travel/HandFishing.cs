using Ravensguard.Content;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Crafting;
using Ravensguard.Sim.Goods;
using Ravensguard.Sim.Production;
using Ravensguard.Sim.Trade;
using Ravensguard.Sim.Weather;
using RegionData = Ravensguard.Sim.WorldGen.Region.Region;

namespace Ravensguard.Sim.Travel;

/// <summary>What the hero fishes with (P8-LV-2, docs/specs/phase8/22-fishing-by-hand.md section 2). The first four are an hour of work; the last three are built pieces emptied on a visit.</summary>
public enum FishGear : byte { HandLine = 1, Rod = 2, Net = 3, Boat = 4, FishTrap = 5, EelTrap = 6, Weir = 7 }

/// <summary>The kind of water a fish row is, from its cap (lake 150 kg, river 40 kg, sea 200 kg an acre).</summary>
public enum WaterKind : byte { Lake = 0, River = 1, Sea = 2 }

/// <summary>What a cast or an emptying gave: grams (already off the water's stock and in the store), why not, the gear, the task difficulty for the skill use and what the row holds now.</summary>
public sealed record FishResult(long Grams, string Why, FishGear Gear, int Difficulty, long StockLeftG, WaterKind Water);

/// <summary>
/// P8-LV-2, fishing by hand (docs/specs/phase8/22-fishing-by-hand.md). One book, as hunting has: the catch is taken off the water's <see cref="ResourceKind.Fish"/> row and made as fresh fish; what the pack has
/// no room for goes back. The rate is the fisheries' own extraction row, so the hero is one more shore worker (skill factor, season row, weather block and the 30 percent floor all read from content).
/// Built pieces (a fish trap, an eel trap, the weir) keep no clock: what they caught is worked out from the game seconds since they were last emptied.
/// </summary>
public sealed partial class TravelState
{
    /// <summary>The game second each built fishing piece (by its cell key) was last emptied; a piece never emptied counts from the moment it was built. Saved (travel keys 37 and 38).</summary>
    public readonly SortedDictionary<long, long> FishEmptied = [];

    /// <summary>The tiles around the hero that count as "at the water": his own and the eight about it.</summary>
    public const int FishReachTiles = 1;

    public static bool IsFishPiece(string piece) => piece is "fish_trap" or "eel_trap" or "fish_weir";
    public static FishGear GearOfPiece(string piece) => piece switch { "eel_trap" => FishGear.EelTrap, "fish_weir" => FishGear.Weir, _ => FishGear.FishTrap };

    private ExtractionDef? _fishRow;
    private ExtractionDef FishRowDef() => _fishRow ??= Content.All<ExtractionDef>().First(e => e.Id == Cfg.FishExtraction);

    /// <summary>The water's kind from its row's cap: 200 kg and over sea, 100 kg and over lake, else river.</summary>
    public static WaterKind WaterOf(long capG) => capG >= 200_000 ? WaterKind.Sea : capG >= 100_000 ? WaterKind.Lake : WaterKind.River;

    /// <summary>The fish row the hero fishes: his own tile's, else the first of the eight about it (row order); -1 when no water is within a tile.</summary>
    public int FishRow(ResourceLayer layer, int tile)
    {
        int tx = tile % RegionData.Size, ty = tile / RegionData.Size;
        int own = layer.Find(tile, ResourceKind.Fish); if (own >= 0 && layer.CapG(own) > 0) return own;
        for (int dy = -FishReachTiles; dy <= FishReachTiles; dy++)
            for (int dx = -FishReachTiles; dx <= FishReachTiles; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                int x = tx + dx, y = ty + dy; if (!RegionData.InBounds(x, y)) continue;
                int r = layer.Find(RegionData.Index(x, y), ResourceKind.Fish); if (r >= 0 && layer.CapG(r) > 0) return r;
            }
        return -1;
    }

    private static int Pm(List<int> t, WaterKind k) => (int)k < t.Count ? t[(int)k] : 1000;

    private int WaterPm(FishGear gear, WaterKind k) => gear switch
    {
        FishGear.FishTrap => Pm(Cfg.FishWaterTrapPm, k), FishGear.EelTrap => Pm(Cfg.FishWaterEelPm, k), FishGear.Weir => Pm(Cfg.FishWaterWeirPm, k), _ => Pm(Cfg.FishWaterLinePm, k),
    };

    /// <summary>Permille of the shore rate an hour with this gear gives (the boat's is its own rate).</summary>
    public int GearPm(FishGear g) => g switch { FishGear.HandLine => Cfg.FishHandLinePm, FishGear.Rod => Cfg.FishRodPm, FishGear.Net => Cfg.FishNetPm, _ => 1000 };

    /// <summary>1000, the rain's cut in heavy rain and thunder, 0 where the extraction row blocks the work (a blizzard).</summary>
    public int FishWeatherPm(WeatherState w) => FishRowDef().WeatherBlock.Contains(w.ToString()) ? 0 : w is WeatherState.HeavyRain or WeatherState.Thunderstorm ? Cfg.FishRainPm : 1000;

    /// <summary>The best gear in the pack: a net, else a rod, else a hand line (a line and a hook of the hero's own).</summary>
    public FishGear BestGear(Store? pack)
    {
        if (pack == null || Goods == null) return FishGear.HandLine;
        if (Goods.TryIdOf("fishing_net", out var n) && pack.Qty(n) > 0) return FishGear.Net;
        if (Goods.TryIdOf("fishing_rod", out var r) && pack.Qty(r) > 0) return FishGear.Rod;
        return FishGear.HandLine;
    }

    public int TaskDifficulty(FishGear g) => (int)g - 1 < Cfg.FishTaskDifficulty.Count ? Cfg.FishTaskDifficulty[(int)g - 1] : 30;

    /// <summary>The use that trains Fishing (spec 4): once an hour fished or a piece emptied.</summary>
    public SkillUse FishUse => new("fish_hour", Ravensguard.Sim.People.Skill.Fishing, Cfg.FishUseDx100, Cfg.FishUseCap);

    /// <summary>Practises Fishing for one use of this gear (the book is the hero's skill book; the caller runs it at the barrier).</summary>
    public (UseOutcome Outcome, long GainMicro) Practise(SkillBook book, EntityId hero, FishGear gear, long sec) => Progress.Use(book, hero, FishUse, TaskDifficulty(gear), sec);

    /// <summary>
    /// Grams one hour of work takes: the shore rate by the hour, then the gear, the season row, the weather, the skill, the stock and the water (floor at each step, as <c>Extraction.GramsPerWorkerHour</c>), times
    /// the luck of the cast. <paramref name="boatCrewDayG"/> is the boat's own rate a crew member a day (the vessel tuning's 12 kg) and replaces the shore rate for <see cref="FishGear.Boat"/>.
    /// </summary>
    public long CastGrams(FishGear gear, Season season, WeatherState weather, int skill, long stockG, long capG, WaterKind water, int luckPm, int crew = 1, long boatCrewDayG = 12_000)
    {
        var d = FishRowDef();
        long v = (gear == FishGear.Boat ? boatCrewDayG * Math.Max(1, crew) : d.RateGPerWorkerDay) / Math.Max(1, Cfg.FishWorkdayHours);
        v = v * GearPm(gear) / 1000;
        v = v * d.SeasonMultPermille[(int)season] / 1000;
        v = v * FishWeatherPm(weather) / 1000;
        v = v * Extraction.SkillMult(skill) / 1000;
        v = v * Extraction.StockFactor(stockG, capG, d.StockFloorPct) / 1000;
        v = v * WaterPm(gear, water) / 1000;
        return v * luckPm / 1000;
    }

    private int Luck(ulong key, long hour, uint stream, FishGear gear)
    {
        int lo = Math.Min(Cfg.FishLuckMinPm, Cfg.FishLuckMaxPm), hi = Math.Max(Cfg.FishLuckMinPm, Cfg.FishLuckMaxPm);
        return DetRng.Range(Seed, hour, key, stream, (uint)gear, lo, hi + 1);
    }

    /// <summary>
    /// One hour fished at a tile with a hand line, a rod, a net or from a boat: the grams come off the water's row (the stock stays the one book) and into <paramref name="into"/> as fresh fish (the pack, or the boat's
    /// well); what does not fit goes back. Returns why nothing came: <c>nowater</c> (no fish row within a tile), <c>weather</c> (a blizzard), <c>full</c> (no room) or <c>empty</c> (the water is fished out).
    /// </summary>
    public FishResult Fish(ResourceLayer layer, int tile, FishGear gear, Season season, WeatherState weather, int skill, long sec, Store into, int crew = 1, long boatCrewDayG = 12_000)
    {
        int diff = TaskDifficulty(gear);
        int row = FishRow(layer, tile);
        if (row < 0 || Goods == null) return new(0, "nowater", gear, diff, 0, WaterKind.Lake);
        long stock = layer.StockG(row), cap = layer.CapG(row); var water = WaterOf(cap);
        if (FishWeatherPm(weather) == 0) return new(0, "weather", gear, diff, stock, water);
        long hour = sec / TimeConst.SecondsPerHour;
        long want = CastGrams(gear, season, weather, skill, stock, cap, water, Luck((ulong)layer.TileOf(row), hour, RngStreams.FishCast, gear), crew, boatCrewDayG);
        if (want <= 0) return new(0, "empty", gear, diff, stock, water);
        return Land(layer, row, want, sec, into, gear, diff, water);
    }

    private FishResult Land(ResourceLayer layer, int row, long want, long sec, Store into, FishGear gear, int diff, WaterKind water)
    {
        long took = layer.Take(row, want, (int)(sec / TimeConst.SecondsPerDay));
        long made = took > 0 ? into.CreateUpTo(Goods!.IdOf("fish_fresh"), took, CreateReason.Caught) : 0;
        if (made < took) layer.Add(row, took - made);                    // no room: it stays in the water
        return new(made, made > 0 ? "ok" : took > 0 ? "full" : "empty", gear, diff, layer.StockG(row), water);
    }

    private long PieceHours(string piece, long cellKey, long builtSec, long sec)
    {
        long since = FishEmptied.TryGetValue(cellKey, out var last) ? last : builtSec;
        long hours = Math.Max(0, (sec - since) / TimeConst.SecondsPerHour);
        return Math.Min(hours, piece == "fish_weir" ? Cfg.FishWeirHoldHours : Cfg.FishTrapHoldHours);
    }

    private long PieceGrams(FishGear gear, long hours, Season season, long stockG, long capG, WaterKind water, int luckPm)
    {
        var d = FishRowDef();
        long perDay = gear switch { FishGear.EelTrap => Cfg.FishEelGPerDay, FishGear.Weir => Cfg.FishWeirGPerDay, _ => Cfg.FishTrapGPerDay };
        int seasonPm = gear == FishGear.EelTrap ? season switch { Season.Autumn => Cfg.FishEelAutumnPm, Season.Winter => Cfg.FishEelWinterPm, _ => 1000 } : d.SeasonMultPermille[(int)season];
        long v = perDay * hours / 24;
        v = v * seasonPm / 1000;
        v = v * Extraction.StockFactor(stockG, capG, d.StockFloorPct) / 1000;
        v = v * WaterPm(gear, water) / 1000;
        return v * luckPm / 1000;
    }

    /// <summary>The grams a piece holds at a game second without emptying it (the hold hours, the rate, the season, the stock and the water; luck left out): what the hero's toast can say before he goes.</summary>
    public long PieceHolds(ResourceLayer layer, string piece, long cellKey, int tile, long builtSec, Season season, long sec)
    {
        int row = FishRow(layer, tile); if (row < 0) return 0;
        return PieceGrams(GearOfPiece(piece), PieceHours(piece, cellKey, builtSec, sec), season, layer.StockG(row), layer.CapG(row), WaterOf(layer.CapG(row)), 1000);
    }

    /// <summary>
    /// Empties a built trap or the weir: the hours since it was last emptied (at most its hold; the fish past that left the trap and were never taken off the stock), at the piece's rate, off the water's row and into
    /// <paramref name="into"/>. The piece's clock restarts when it is emptied. <c>nowater</c> when no fish row lies within a tile (nothing changes), <c>wait</c> under an hour since the last time, <c>full</c> when the pack
    /// held none of it (the clock stays), <c>empty</c> when the water has nothing to give.
    /// </summary>
    public FishResult EmptyPiece(ResourceLayer layer, string piece, long cellKey, int tile, long builtSec, Season season, long sec, Store into)
    {
        var gear = GearOfPiece(piece); int diff = TaskDifficulty(gear);
        int row = FishRow(layer, tile);
        if (row < 0 || Goods == null) return new(0, "nowater", gear, diff, 0, WaterKind.Lake);
        long stock = layer.StockG(row), cap = layer.CapG(row); var water = WaterOf(cap);
        long since = FishEmptied.TryGetValue(cellKey, out var last) ? last : builtSec;
        if (sec - since < TimeConst.SecondsPerHour) return new(0, "wait", gear, diff, stock, water);
        long hour = sec / TimeConst.SecondsPerHour;
        long want = PieceGrams(gear, PieceHours(piece, cellKey, builtSec, sec), season, stock, cap, water, Luck((ulong)cellKey, hour, RngStreams.FishTrapLuck, gear));
        if (want <= 0) { FishEmptied[cellKey] = sec; return new(0, "empty", gear, diff, stock, water); }
        var r = Land(layer, row, want, sec, into, gear, diff, water);
        if (r.Why != "full") FishEmptied[cellKey] = sec;
        return r;
    }
}

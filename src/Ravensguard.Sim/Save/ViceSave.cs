using MessagePack;
using Ravensguard.Sim.Vice;

namespace Ravensguard.Sim.Save;

/// <summary>
/// The optional "vice" section (P8-LV-3, gambling and the stews; no format bump, absent while the book holds nothing, so a world that never had a gaming house, a pool or a lord's order keeps its bytes): the houses with
/// their licences, raids and takings, the lords' own laws, the betting pools with their stakes, the pits and the hero's counters. The law of a place is derived from the cultures and never saved.
/// </summary>
[MessagePackObject]
public sealed class ViceSave
{
    public const string SectionName = "vice";

    /// <summary>Per house: business, kind, settlement, licence season, raids, sick, sick since, takings this season, takings in all, opened day, hero's.</summary>
    [Key(0)] public long[][] Houses { get; set; } = [];
    /// <summary>Per order: fief, kind, stance.</summary>
    [Key(1)] public long[][] Stances { get; set; } = [];
    /// <summary>Per pool: id, kind, ref, round, slot, settlement, side a, side b, rating a, rating b, purse, opened day, settled, then (a contest's pool only) each entrant's odds in permille.</summary>
    [Key(2)] public long[][] Pools { get; set; } = [];
    /// <summary>Per stake: pool, purse kind, bettor, side, mites.</summary>
    [Key(3)] public long[][] Stakes { get; set; } = [];
    /// <summary>Per pit: id, settlement, day, pool, strength a, strength b, done, winner.</summary>
    [Key(4)] public long[][] Pits { get; set; } = [];
    /// <summary>Next pool, next pit, hero games, cheats, caught, won, lost, rake, licences, last day.</summary>
    [Key(5)] public long[] Counters { get; set; } = [];

    public static ViceSave Capture(ViceBook b) => new()
    {
        Houses = [.. b.Houses.Values.Select(h => new long[] { (long)h.Business, (long)h.Kind, h.Settlement, h.LicenceSeason, h.Raids, h.Sick, h.SickSince, h.TakingsSeason, h.TakingsTotal, h.OpenedDay, h.Hero ? 1 : 0 })],
        Stances = [.. b.Stances.Select(kv => new long[] { kv.Key.Fief, kv.Key.Kind, kv.Value })],
        Pools = [.. b.Pools.Values.Select(p => (long[])[p.Id, (long)p.Kind, p.Ref, p.Round, p.Slot, p.Settlement, (long)p.SideA, (long)p.SideB, p.RatingA, p.RatingB, p.PurseIndex, p.OpenedDay, p.Settled ? 1 : 0, .. p.Odds.Select(o => (long)o)])],
        Stakes = [.. b.Pools.Values.SelectMany(p => p.Stakes.Select(s => new long[] { p.Id, s.PurseKind, (long)s.Bettor, s.Side, s.Mites }))],
        Pits = [.. b.Pits.Values.Select(p => new long[] { p.Id, p.Settlement, p.Day, p.PoolId, p.StrengthA, p.StrengthB, p.Done ? 1 : 0, p.Winner })],
        Counters = [b.NextPool, b.NextPit, b.HeroGames, b.HeroCheats, b.HeroCaught, b.HeroWon, b.HeroLost, b.RakeTotal, b.LicenceTotal, b.LastDay],
    };

    public ViceBook Restore()
    {
        if (Counters.Length < 10) throw new SaveException("Corrupt 'vice' section in save.");
        var b = new ViceBook { NextPool = (int)Counters[0], NextPit = (int)Counters[1], HeroGames = (int)Counters[2], HeroCheats = (int)Counters[3], HeroCaught = (int)Counters[4], HeroWon = Counters[5], HeroLost = Counters[6], RakeTotal = Counters[7], LicenceTotal = Counters[8], LastDay = (int)Counters[9] };
        foreach (var v in Houses)
        {
            if (v.Length < 11) throw new SaveException("Corrupt house in save.");
            b.Houses[(ulong)v[0]] = new HouseRow { Business = (ulong)v[0], Kind = (ViceKind)v[1], Settlement = (int)v[2], LicenceSeason = (int)v[3], Raids = (int)v[4], Sick = (int)v[5], SickSince = (int)v[6], TakingsSeason = v[7], TakingsTotal = v[8], OpenedDay = (int)v[9], Hero = v[10] != 0 };
        }
        foreach (var v in Stances) { if (v.Length < 3) throw new SaveException("Corrupt law in save."); b.Stances[((int)v[0], (byte)v[1])] = (byte)v[2]; }
        foreach (var v in Pools)
        {
            if (v.Length < 13) throw new SaveException("Corrupt pool in save.");
            b.Pools[(int)v[0]] = new Pool { Id = (int)v[0], Kind = (PoolKind)v[1], Ref = (int)v[2], Round = (int)v[3], Slot = (int)v[4], Settlement = (int)v[5], SideA = (ulong)v[6], SideB = (ulong)v[7], RatingA = (int)v[8], RatingB = (int)v[9], PurseIndex = (int)v[10], OpenedDay = (int)v[11], Settled = v[12] != 0, Odds = [.. v.Skip(13).Select(o => (int)o)] };
        }
        foreach (var v in Stakes)
        {
            if (v.Length < 5 || !b.Pools.TryGetValue((int)v[0], out var p)) throw new SaveException("Corrupt stake in save.");
            p.Stakes.Add(new Stake((byte)v[1], (ulong)v[2], (byte)v[3], v[4]));
        }
        foreach (var v in Pits)
        {
            if (v.Length < 8) throw new SaveException("Corrupt pit in save.");
            b.Pits[(int)v[0]] = new Pit { Id = (int)v[0], Settlement = (int)v[1], Day = (int)v[2], PoolId = (int)v[3], StrengthA = (int)v[4], StrengthB = (int)v[5], Done = v[6] != 0, Winner = (int)v[7] };
        }
        return b;
    }
}

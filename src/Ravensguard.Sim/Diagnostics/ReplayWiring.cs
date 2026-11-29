using Ravensguard.Sim.Battle;
using Ravensguard.Sim.Combat.Melee2;
using Ravensguard.Sim.Combat.Wounds;
using Ravensguard.Sim.Live;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Sites;
using Ravensguard.Sim.Trade;
using Ravensguard.Sim.Worlds;

namespace Ravensguard.Sim.Diagnostics;

/// <summary>
/// P8-PF-3 (PF-9, PF-10; phase-4 S10, S11): what a replay sets on the live world so that every live thing in the window rebuilds. The factories read the recorder's starts (<see cref="ReplayStarts"/>); a start whose id repeats
/// (an old trace, from before bout serials) is taken in the order it was recorded.
/// </summary>
public static class ReplayWiring
{
    /// <summary>Sets <see cref="LiveWorld.FightFactory"/>, <see cref="LiveWorld.BattleFactory"/> and <see cref="LiveWorld.SiteFactory"/> from <paramref name="starts"/>.</summary>
    public static void Wire(LiveWorld world, ReplayStarts starts, FightContent fc, SiteContent? sc, ulong seed, WoundLedger? ledger, Ravensguard.Sim.Animals.RideBook? rides = null)
    {
        var used = new Dictionary<(int, ulong), int>();
        StartRow? Take(int list, List<StartRow> rows, ulong id)
        {
            int n = used.GetValueOrDefault((list, id));
            var row = rows.Where(r => r.Id == id).Skip(n).FirstOrDefault() ?? rows.LastOrDefault(r => r.Id == id);
            used[(list, id)] = n + 1;
            return row;
        }
        world.FightFactory = id => Take(0, starts.Fights, (ulong)id) is { } r ? FightRecord.FromBytes(r.Bytes).Restore(fc, ledger) : null;
        world.BattleFactory = (id, fight) => Take(1, starts.Battles, (ulong)id) is { } r ? BattleBubble.Restore(fight, BattleRecord.FromBytes(r.Bytes), rides) : null;
        if (sc != null) world.SiteFactory = id =>
        {
            if (Take(2, starts.Sites, id) is not { } r) return null;
            var led = r.Wounds.Length > 0 ? SaveCodec.Deserialize<WoundSave>(r.Wounds).Restore() : ledger;       // the books the hero went in with
            if (led != null) world.AttachWounds(led);                                                              // the live tier steps the ledger, as the game's world does
            return CrawlOf(SaveCodec.Deserialize<SiteSave>(r.Bytes), id, sc, fc, led, seed);
        };
    }

    /// <summary>The crawl a "sites" section holds as active, built on its own site record (null when the section holds none of that site).</summary>
    public static SiteCrawl? CrawlOf(SiteSave save, ulong site, SiteContent sc, FightContent fc, WoundLedger? ledger, ulong seed)
    {
        if (save.Active is not { } cs || cs.Site != site) return null;
        var book = save.Restore();
        if (!book.Records.TryGetValue(site, out var rec) || rec.Map == null) return null;
        var crawl = SiteCrawl.Restore(cs, rec, sc, fc, ledger ?? new WoundLedger(seed, cs.GameSec), seed);
        crawl.OwnsFight = false; crawl.Sync = book.Sync;
        return crawl;
    }

    /// <summary>
    /// A bug save taken inside a crawl (phase-4 S11): the autosave T0 holds the crawl in the "sites" section (<see cref="SiteBook.ActiveCrawl"/>); the replay puts it back under the hero as the game's resume does. False when the save holds none.
    /// </summary>
    public static bool ResumeCrawl(LiveWorld world, WorldState st, SiteContent sc, FightContent fc)
        => st.Sites != null && ResumeCrawl(world, st.Sites, sc, fc, st.Wounds, st.Seed);

    /// <summary>The same on the book itself.</summary>
    public static bool ResumeCrawl(LiveWorld world, SiteBook book, SiteContent sc, FightContent fc, WoundLedger? ledger, ulong seed)
    {
        if (book.ActiveCrawl is not { } cs || !book.Records.TryGetValue(cs.Site, out var rec) || rec.Map == null) return false;
        var crawl = SiteCrawl.Restore(cs, rec, sc, fc, ledger ?? new WoundLedger(seed, cs.GameSec), seed);
        crawl.OwnsFight = false; crawl.Sync = book.Sync;
        if (ledger != null) world.AttachWounds(ledger);
        world.AttachSite(crawl);
        return true;
    }
}

/// <summary>
/// P8-PF-3 (phase-5 review S1): the tick worker's side of a replay. The live world runs without the worker, so the vehicle sites, commissions and voyages of the window were out of the trail; here a replay that holds the world's runtime
/// issues the recorded hero commands in full at their ticks (<see cref="ReplayOptions.OnRecordCommand"/>), steps the runtime the way the game's pump does (hour h once the clock has reached it), and compares the worker's hash of each
/// hour the recording holds (<see cref="WorkerTrail"/>, taken at the start of an hour, so it does not depend on which live tick a barrier fell at).
/// </summary>
public sealed class WorkerReplay
{
    private readonly WorldRuntime _rt;
    private readonly HeroWorld? _hero;
    private readonly ReplayStarts _starts;
    private readonly List<CommandRow> _cmds;
    private int _next;
    private bool _stopped;
    public WorkerTrail Replayed { get; } = new();
    /// <summary>The first recorded hour whose hash the replay did not reproduce: (hour, recorded, replayed), or null.</summary>
    public (long Hour, ulong Recorded, ulong Replayed)? Mismatch { get; private set; }
    /// <summary>How many recorded hours were compared.</summary>
    public int Compared { get; private set; }

    public WorkerReplay(WorldRuntime rt, HeroWorld? hero, ReplayStarts starts)
    {
        _rt = rt; _hero = hero; _starts = starts;
        _cmds = [.. starts.Commands.OrderBy(c => c.Tick)];
        Replayed.Attach(rt);
    }

    /// <summary>Hooks a replay's options: a recorded hero command is issued at its tick; after each step the runtime catches up with the clock.</summary>
    public ReplayOptions Options(LiveWorld world, long? until = null, bool verify = true) => new()
    {
        UntilTick = until, Verify = verify, OnRecordCommand = OnCommand, AfterStep = _ => { CatchUp(world); return true; },
    };

    /// <summary>A recorded record command came due (the replay runner calls this at its tick): a hero command is issued again, in full.</summary>
    public void OnCommand(ReplayCommand c)
    {
        if (c.Kind != ReplayKind.Hero) return;
        while (_next < _cmds.Count && _cmds[_next].Tick < c.Tick) _next++;     // a command the trace never saw (its row is older than this tick) is skipped
        if (_next < _cmds.Count && _cmds[_next].Tick == c.Tick && _cmds[_next].Cmd.Seq == (c.A >> 8) && _hero != null) _hero.Issue(_cmds[_next++].Cmd.Restore());
    }

    /// <summary>Steps the runtime up to the live clock's hour (call after each live step).</summary>
    public void CatchUp(LiveWorld world)
    {
        long hour = world.Clock.Now.TotalHours;
        if (_stopped || _rt.HourDone >= hour) return;
        try { _rt.AdvanceTo(Ravensguard.Sim.Core.GameTime.FromGameHours(hour)); }
        catch (InvalidOperationException) { _stopped = true; }          // a runtime whose worker is running is driven by the game's pump, not by the replay
    }

    /// <summary>After the run: compares every recorded hour the replay also reached.</summary>
    public void Finish()
    {
        var want = _starts.WorkerHours; var got = _starts.WorkerHashes;
        for (int i = 0; i < want.Length && i < got.Length; i++)
        {
            if (!Replayed.TryGet(want[i], out var h)) continue;
            Compared++;
            if (h != got[i] && Mismatch == null) Mismatch = (want[i], got[i], h);
        }
    }
}

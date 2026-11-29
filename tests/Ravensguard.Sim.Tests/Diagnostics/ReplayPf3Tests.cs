using Ravensguard.Sim.Combat.Melee2;
using Ravensguard.Sim.Combat.Wounds;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Diagnostics;
using Ravensguard.Sim.Lighting;
using Ravensguard.Sim.Live;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Sites;
using Ravensguard.Sim.Tests.Economy;
using Ravensguard.Sim.Tests.Sites;
using Ravensguard.Sim.World;

namespace Ravensguard.Sim.Tests.Diagnostics;

/// <summary>
/// P8-PF-3 (PF-9, PF-10, PF-11): two bouts never share a fight id and a replay rebuilds each; a crawl entered in the window, and a bug save taken inside a crawl, replay to the same hashes; a save's live sections agree with its
/// clock to the tick.
/// </summary>
[Collection("sites")]
public class ReplayPf3Tests(SiteFixture fx)
{
    private static readonly GameTime Noon = GameTime.FromCalendar(1, Season.Spring, 8, 12);

    private static LiveWorld Field()
    {
        var g = new LevelGrid(40, 20, 0, 1);
        g.FillRect(0, 0, 39, 19, 0, true);
        return new LiveWorld(g, new LightGrid(g), new Cell3(5, 5, 0), Noon);
    }

    private FighterKit Kit(string name, ulong person, int x) => FightSetup.Roll(fx.C, FightSetup.KitDef(fx.C, "guard", "guard"), 5, person, name, 0, x, 0, FightMath.One, 0) with { Person = person };

    // ------------------------------------------------------------------ PF-9

    [Fact]
    public void PF9_TwoBoutsInOneGameMinute_GetDifferentIds_ByASerialTheSaveKeeps_AndAReplayRebuildsEach()
    {
        // the old id was the yard and the five-minute slot of the clock: two bouts a minute apart shared it
        long sec = 8 * 3600;
        var old1 = FightSetup.Practice(fx.C, Kit("Hero", 7, 0), Kit("Sergeant", 8, 2000), 11, sec, 3);
        var old2 = FightSetup.Practice(fx.C, Kit("Hero", 7, 0), Kit("Sergeant", 8, 2000), 11, sec + 60, 3);
        Assert.Equal(old1.FightId, old2.FightId);                                           // the defect (serial 0 keeps the legacy id)
        // the serial comes from the world's id allocator, which a save keeps
        var ids = new IdAllocator();
        ulong s1 = FightSerials.Next(ids), s2 = FightSerials.Next(ids);
        var back = IdAllocator.FromState(ids.GetState());
        ulong s3 = FightSerials.Next(back);
        Assert.Equal(3, new[] { s1, s2, s3 }.Distinct().Count());
        var b1 = FightSetup.Practice(fx.C, Kit("Hero", 7, 0), Kit("Sergeant", 8, 2000), 11, sec, 3, s1);
        var b2 = FightSetup.Practice(fx.C, Kit("Hero", 7, 0), Kit("Sergeant", 8, 2000), 11, sec + 60, 3, s2);
        var t1 = FightSetup.Tournament(fx.C, Kit("Hero", 7, 0), Kit("Entrant", 9, 3000), 11, sec, 3, 4, s3);
        Assert.Equal(3, new[] { b1.FightId, b2.FightId, t1.FightId }.Distinct().Count());

        // the recorder keeps both starts, the second no longer replaces the first; a replay rebuilds each bout and matches every hash
        var live = Field(); var rec = new SessionRecorder(live);
        foreach (var (setup, n) in new[] { (b1, 0), (b2, 1) })
        {
            var w = setup.Start(fx.C, null); w.Fighters[0].Player = true;
            rec.StartFight(w, 0);
            for (int t = 0; t < 400; t++)
            {
                if (t % 31 == 3) rec.FightInput(new FightInput(FightInputKind.AttackDown, -1, -1, -1));
                if (t % 31 == 12) rec.FightInput(new FightInput(FightInputKind.AttackUp));
                if (t % 80 == 0) rec.FightInput(new FightInput(FightInputKind.Move, (t / 80 + n) % 64, 0));
                rec.Step();
            }
            rec.EndFight();
        }
        var starts = rec.ExportStarts()!;
        Assert.Equal(2, starts.Fights.Count);
        Assert.NotEqual(starts.Fights[0].Id, starts.Fights[1].Id);
        var (trace, csv) = rec.Export();
        var again = Field();
        ReplayWiring.Wire(again, ReplayStarts.FromBytes(starts.ToBytes()), fx.C, fx.S, 11, null);
        var res = ReplayRunner.Run(again, CommandLog.FromBytes(trace), StateHashTrail.FromCsv(csv));
        Assert.True(res.Matched, res.Describe());
        Assert.True(res.Completed);
    }

    // ------------------------------------------------------------------ PF-10

    private SiteCrawl NewCrawl(SiteBook book, out SiteMap map)
    {
        map = TestMaps.Corridor(30, 902);
        var rec = book.Record(map.SiteId);
        rec.Snapshot = SiteCodec.Encode(map); rec.Base = SiteCodec.Decode(rec.Snapshot); rec.Map = map;
        var c = TestMaps.Crawl(fx, map, sec: 9 * 3600, seed: 21);
        var h = c.Add(TestMaps.Member(7)); TestMaps.Place(h, map, 2, 2);
        c.Sync = book.Sync; c.OwnsFight = false; c.HeroAi = false;
        return c;
    }

    private static void Walk(SessionRecorder rec, int from, int to)
    {
        for (int t = from; t < to; t++)
        {
            if (t % 120 == 0) rec.SiteInput(new CrawlInput(CrawlInputKind.Move, (t / 120) % 2 == 0 ? 1 : 0, 0));
            rec.Step();
        }
    }

    [Fact]
    public void PF10_ACrawlEnteredInTheWindow_IsRebuiltByTheSiteFactory_ToTheSameHashes()
    {
        var book = new SiteBook();
        var crawl = NewCrawl(book, out var map);
        var live = Field(); live.AttachWounds(crawl.Ledger); var rec = new SessionRecorder(live); rec.SetSpeed(SimSpeed.X1);
        rec.EnterSite(crawl, book);
        Walk(rec, 0, 900);
        rec.LeaveSite();
        var starts = rec.ExportStarts()!;
        Assert.Single(starts.Sites);
        var (trace, csv) = rec.Export();
        Assert.Contains(rec.Commands.Items, c => c.Kind == ReplayKind.SiteStart);

        var again = Field();
        ReplayWiring.Wire(again, ReplayStarts.FromBytes(starts.ToBytes()), fx.C, fx.S, 21, null);
        var res = ReplayRunner.Run(again, CommandLog.FromBytes(trace), StateHashTrail.FromCsv(csv));
        Assert.True(res.Matched, res.Describe());
        Assert.True(res.Completed);
        // without the factory the replay cannot rebuild the crawl: it diverges at the first full hash
        var bare = Field();
        var no = ReplayRunner.Run(bare, CommandLog.FromBytes(trace), StateHashTrail.FromCsv(csv));
        Assert.NotNull(no.Divergence);
    }

    [Fact]
    public void PF10_ABugSaveTakenInsideACrawl_ResumesItAndReplaysToTheSameHashes()
    {
        var book = new SiteBook();
        var crawl = NewCrawl(book, out _);
        var live = Field(); live.AttachWounds(crawl.Ledger); var rec = new SessionRecorder(live); rec.SetSpeed(SimSpeed.X1);
        rec.EnterSite(crawl, book);
        Walk(rec, 0, 400);
        // the autosave T0: the "sites" section with the crawl in it, taken at this tick; the trace window restarts here
        var saved = SaveCodec.Serialize(SiteSave.Capture(book, crawl));
        var savedWounds = SaveCodec.Serialize(WoundSave.Capture(crawl.Ledger));                 // the "wounds" section of the same save
        rec.Rebase();
        Walk(rec, 400, 1300);
        var (trace, csv) = rec.Export();

        // a fresh world at the same moment of the clock, the crawl put back from the save, then the trace
        var again = Field();
        for (int t = 0; t < 400; t++) again.Step();
        var restored = SaveCodec.Deserialize<SiteSave>(saved).Restore();
        Assert.True(ReplayWiring.ResumeCrawl(again, restored, fx.S, fx.C, SaveCodec.Deserialize<WoundSave>(savedWounds).Restore(), 21));
        var res = ReplayRunner.Run(again, CommandLog.FromBytes(trace), StateHashTrail.FromCsv(csv));
        Assert.True(res.Matched, res.Describe());
        Assert.True(res.Completed);
        Assert.Equal(live.Site!.Hash(), again.Site!.Hash());
        // a save with no crawl in it resumes nothing
        Assert.False(ReplayWiring.ResumeCrawl(Field(), new SiteBook(), fx.S, fx.C, null, 21));
    }

    private static FightRecord FightOf(SaveFile f) => FightRecord.FromBytes(f.Sections[FightRecord.SectionName].ToArray());

    // ------------------------------------------------------------------ PF-11

    [Fact]
    public void PF11_ASavesLiveSections_AreTakenWithTheClock_NotAHourStepLaterOnTheWorker()
    {
        var st = EconFixture.WorldWith(null);
        var ledger = new WoundLedger(9, 8 * 3600);
        var fight = new FightWorld(fx.C, 9, 77, 8 * 3600, ledger);
        for (int i = 0; i < 3; i++) { fight.Add(Kit("A" + i, 0x1000 + (ulong)i, 0) with { Team = 0, Y = i * 1300 }); fight.Add(Kit("B" + i, 0x2000 + (ulong)i, 2600) with { Team = 1, Y = i * 1300, FaceX = -FightMath.One }); }
        st.Wounds = ledger;
        st.FightSource = () => FightRecord.Capture(fight, "", "pf11");
        for (int i = 0; i < 100; i++) { lock (ledger.Sync) { ledger.AdvanceTo(fight.GameSec); fight.StepShared(); } }
        var resume = Field().CaptureResume();
        int clockTick = fight.Tick;                                                             // the main thread takes the clock, and in the same breath the live tier
        var tier = WorldSave.CaptureLiveTier(st);
        for (int i = 0; i < 40; i++) { lock (ledger.Sync) { ledger.AdvanceTo(fight.GameSec); fight.StepShared(); } }       // the barrier arrives a moment later; the live step goes on
        var late = FightOf(WorldSave.SnapshotLive(st, resume, "h", "0").Encode());               // the old way: copied at the barrier
        var withClock = FightOf(WorldSave.SnapshotLive(st, resume, "h", "0", null, false, tier).Encode());
        Assert.Equal(clockTick + 40, late.Tick);                                                // ahead of the clock by 40 ticks
        Assert.Equal(clockTick, withClock.Tick);                                                // agrees with the clock to the tick
    }
}

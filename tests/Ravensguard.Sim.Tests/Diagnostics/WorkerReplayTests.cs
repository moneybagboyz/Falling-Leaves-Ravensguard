using Ravensguard.Content;
using Ravensguard.Sim.Carts;
using Ravensguard.Sim.Characters;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Diagnostics;
using Ravensguard.Sim.Goods;
using Ravensguard.Sim.People;
using Ravensguard.Sim.Lighting;
using Ravensguard.Sim.Live;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Tests.Seamless;
using Ravensguard.Sim.Trade;
using Ravensguard.Sim.World;
using Ravensguard.Sim.Worlds;
using Ravensguard.Sim.WorldGen.Region;
using Xunit.Abstractions;

namespace Ravensguard.Sim.Tests.Diagnostics;

/// <summary>
/// P8-PF-3 (phase-5 review S1, "a replay cannot rebuild the tick worker's side of a vehicle site, a commission or a voyage"): a barge sent on a shuttle voyage by a hero command is the tick worker's to move, an hour at a time. The recorder keeps
/// the command in full and the worker's hash at the start of each game hour; a replay from the same start state issues the command again, steps the runtime with the clock and reproduces every hour's hash. Without the command it does not.
/// </summary>
public class WorkerReplayTests(ITestOutputHelper output)
{
    private static (SeamWorld W, WorldState State) Game()
    {
        var w = SeamWorld.Get(1234);
        var home = w.BlockOrigin.Offset(1, 1);
        var dir = Ravensguard.Sim.WorldGen.ContinentSettings.FindBaseContent()!;
        var cs = Ravensguard.Sim.WorldGen.ContinentSettings.LoadDefaults(dir); cs.Seed = 1234;
        var hs = Ravensguard.Sim.WorldGen.History.HistorySettings.LoadDefaults(dir); hs.Seed = 1234;
        var region = RegionGenerator.Generate(w.Continent, w.History, home, w.Settings);
        LandmarkPlacer.Place(region, w.History, w.Content);
        var pop = Populator.Populate(region, w.History, w.Content);
        var h = HeroRecord.FromOrigin("Aldric Vane", false, w.Content.All<OriginDef>().OrderBy(o => o.Order).First());
        return (w, NewGameWorld.Create(w.Content, w.Continent, w.History, cs, hs, w.Settings, home.CellX, home.CellY, pop, h, null));
    }

    private static LiveWorld Field(long hour)
    {
        var g = new LevelGrid(20, 20, 0, 1);
        g.FillRect(0, 0, 19, 19, 0, true);
        return new LiveWorld(g, new LightGrid(g), new Cell3(5, 5, 0), GameTime.FromGameHours(hour));
    }

    /// <summary>The start state both runs share (an autosave's T0): a laden barge in the hero's ride book.</summary>
    private static (EntityId Barge, int River, long LengthMm) Setup(WorldRuntime rt, HeroWorld hw, ContentDatabase content)
    {
        var s = rt.State; var ctx = hw.Context();
        var book = VehicleDesk.BookOf(s, content);
        var river = s.Population.Region.Waterways.OrderByDescending(x => x.LengthM).ThenBy(x => x.Id).First();
        var barge = book.Vehicles.Create(book.Templates.Get("barge"), ctx.Party.Hero);
        barge.Cargo.Create(s.Economy!.Goods.IdOf("wheat"), 4_000_000, CreateReason.Import);
        return (barge.Id, river.Id, river.LengthM * 1000L);
    }

    private const int Hours = 10;

    [Fact]
    public void ABargeSentOnAVoyage_IsRebuiltByAReplayThatIssuesTheRecordedCommand_HourByHour()
    {
        // ---- the live run
        var (w, a) = Game();
        using var rtA = new WorldRuntime(a, w.Content, new MemoryRegionPager());
        var hwA = HeroWorld.Attach(rtA, w.Content)!;
        var (barge, river, len) = Setup(rtA, hwA, w.Content);
        long h0 = rtA.HourDone;
        var live = Field(h0); var rec = new SessionRecorder(live); rec.SetSpeed(SimSpeed.X8);
        hwA.Issued += c => rec.Hero(c);
        rec.Worker.Attach(rtA);
        int ticks = 0; bool sent = false;
        while (live.Clock.Now.TotalHours < h0 + Hours)
        {
            if (!sent && ticks == 500) { hwA.Issue(VehicleDesk.Voyage(barge, river, 0, len, live.Clock.Now.Seconds, shuttle: true)); sent = true; }
            rec.Step(); ticks++;
            if (rtA.HourDone < live.Clock.Now.TotalHours) rtA.AdvanceTo(GameTime.FromGameHours(live.Clock.Now.TotalHours));
        }
        var starts = rec.ExportStarts()!;
        var (trace, csv) = rec.Export();
        output.WriteLine($"{ticks} ticks, {starts.Commands.Count} command(s), {starts.WorkerHours.Length} worker hours");
        Assert.Single(starts.Commands);
        Assert.True(starts.WorkerHours.Length >= Hours - 1);
        Assert.True(starts.WorkerHashes.Distinct().Count() >= 3, "the voyage moved the barge: the hashes of the hours differ");
        string live1 = VehicleHash.Of(a.Mounts!);
        Assert.NotEmpty(a.Mounts!.Works.Voyages);

        // ---- the replay: the same start state, the trace and the starts
        var (w2, b) = Game();
        using var rtB = new WorldRuntime(b, w2.Content, new MemoryRegionPager());
        var hwB = HeroWorld.Attach(rtB, w2.Content)!;
        Setup(rtB, hwB, w2.Content);
        var again = Field(rtB.HourDone);
        var replay = new WorkerReplay(rtB, hwB, ReplayStarts.FromBytes(starts.ToBytes()));
        var res = ReplayRunner.Run(again, CommandLog.FromBytes(trace), StateHashTrail.FromCsv(csv), replay.Options(again));
        replay.Finish();
        Assert.True(res.Matched, res.Describe());
        Assert.True(replay.Compared >= Hours - 1, $"{replay.Compared} hours compared");
        Assert.Null(replay.Mismatch);
        Assert.Equal(live1, VehicleHash.Of(b.Mounts!));

        // ---- the same replay without the command (a trace from before this part): the worker's side does not match
        var (w3, c3) = Game();
        using var rtC = new WorldRuntime(c3, w3.Content, new MemoryRegionPager());
        var hwC = HeroWorld.Attach(rtC, w3.Content)!;
        Setup(rtC, hwC, w3.Content);
        var noCmd = ReplayStarts.FromBytes(starts.ToBytes()); noCmd.Commands.Clear();
        var bare = new WorkerReplay(rtC, hwC, noCmd);
        var again3 = Field(rtC.HourDone);
        ReplayRunner.Run(again3, CommandLog.FromBytes(trace), null, bare.Options(again3));
        bare.Finish();
        Assert.NotNull(bare.Mismatch);
    }
}

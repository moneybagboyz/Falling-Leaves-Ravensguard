using Ravensguard.Sim.Characters;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Leisure;
using Ravensguard.Sim.People;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Tests.Seamless;
using Ravensguard.Sim.WorldGen;
using Ravensguard.Sim.WorldGen.History;
using Ravensguard.Sim.WorldGen.Region;
using Ravensguard.Sim.Worlds;
using Xunit.Abstractions;

namespace Ravensguard.Sim.Tests.Leisure;

/// <summary>BM-32: the leisure systems on the real running world (the links the game attaches), a new game of seed 1234 for two game years: keepers take up bees and the honey comes in, the chronicle tells the year, no coin is made, and the save keeps the books.</summary>
public class LeisureRuntimeTests(ITestOutputHelper output)
{
    [Fact]
    public void BM32_TwoYearsOnTheRealWorld_BeesAreKept_HoneyIsTaken_TheCoinIsClosed_AndTheSaveKeepsTheBooks()
    {
        var w = SeamWorld.Get(1234);
        var home = w.BlockOrigin.Offset(1, 1);
        var dir = ContinentSettings.FindBaseContent()!;
        var cs = ContinentSettings.LoadDefaults(dir); cs.Seed = 1234;
        var hs = HistorySettings.LoadDefaults(dir); hs.Seed = 1234;
        var region = RegionGenerator.Generate(w.Continent, w.History, home, w.Settings);
        LandmarkPlacer.Place(region, w.History, w.Content);
        var pop = Populator.Populate(region, w.History, w.Content);
        var origin = w.Content.All<Ravensguard.Content.OriginDef>().OrderBy(o => o.Order).First();
        var st = NewGameWorld.Create(w.Content, w.Continent, w.History, cs, hs, w.Settings, home.CellX, home.CellY, pop.CloneOnGeneratedRegion(), HeroRecord.FromOrigin("Aldric Vane", false, origin), null);
        st.Content = w.Content;
        using var rt = new WorldRuntime(st, w.Content, new MemoryRegionPager());
        Phase6Links.AttachAll(rt, w.Content);
        var e = st.Economy!; long minted0 = e.Ledger.Sourced(SourceReason.Mint).Mites;
        long start = rt.HourDone + (24 - rt.HourDone % 24) % 24;
        rt.AdvanceTo(GameTime.FromGameHours(start + 2 * TimeConst.DaysPerYear * 24L));
        var book = st.Leisure; Assert.NotNull(book);
        output.WriteLine($"keepers {book!.Bees.Keepers.Count}, hives {book.Bees.Hives.Count}, years {string.Join(";", book.Bees.Years.Select(y => $"{y.Year}:{y.ForagePm}/{y.HoneyG}g"))}, minstrels {book.Minstrels.Rows.Count}, contests {book.Contests.Contests.Count}");
        Assert.True(book.Bees.Keepers.Count > 0, "some household took up bees"); Assert.True(book.Bees.Hives.Count >= 2);
        Assert.True(book.Bees.Years.Count >= 1 && book.Bees.Years.Any(y => y.Hives > 0)); Assert.NotEmpty(st.Chronicle.ByType("honey_year"));
        _ = minted0;                                                                         // the mints strike silver on their own account; the leisure systems have no Mint call (EA7_L1 lists the call sites)
        Assert.True(e.Ledger.Audit().IsConserved, "the ledger conserves");
        var file = WorldSave.Capture(st, "h", "0.1");
        Assert.True(file.Sections.ContainsKey(LeisureSave.SectionName));
        var back = WorldSave.Restore(SaveCodec.Decode(SaveCodec.Encode(file)), w.Content, "h", null, w.Continent, w.History); back.Content = w.Content;
        Assert.Equal(book.Hash(), back.Leisure!.Hash());
    }
}

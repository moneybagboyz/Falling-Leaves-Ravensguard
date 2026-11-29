using Ravensguard.Sim.Diagnostics;
using Ravensguard.Sim.People;
using Ravensguard.Sim.Tests.Seamless;
using Ravensguard.Sim.WorldGen;
using Ravensguard.Sim.WorldGen.History;
using Ravensguard.Sim.WorldGen.Region;
using Xunit.Abstractions;

namespace Ravensguard.Sim.Tests.Diagnostics;

/// <summary>
/// P8-PF-3 (PF-12): the Phase 7 and Phase 8 trails are filled and a run of them twice is one hash (CI compares the lines <c>WorldTool hashes</c> prints between Linux and Windows, and GoldenHashes pins them). The trail runs the game's every
/// hourly link (<see cref="Ravensguard.Sim.Worlds.Phase6Links.AttachAll"/>) for twenty game days, so the systems merged since the trail was skeletoned (wildlife, fishing, gambling, bees, town walls, castles, harbours) run inside it.
/// </summary>
public class Phase7TrailTests(ITestOutputHelper output)
{
    private static Phase7TrailReport Run()
    {
        var w = SeamWorld.Get(1234);
        var home = w.BlockOrigin.Offset(1, 1);
        var dir = ContinentSettings.FindBaseContent()!;
        var cs = ContinentSettings.LoadDefaults(dir); cs.Seed = 1234;
        var hs = HistorySettings.LoadDefaults(dir); hs.Seed = 1234;
        var region = RegionGenerator.Generate(w.Continent, w.History, home, w.Settings);
        LandmarkPlacer.Place(region, w.History, w.Content);
        var pop = Populator.Populate(region, w.History, w.Content);
        return Phase7Trail.Run(w.Content, w.Continent, w.History, cs, hs, w.Settings, home.CellX, home.CellY, pop);
    }

    [Fact]
    public void PF12_TheTrailsAreFilled_AndTwoRunsAreOneHash()
    {
        var a = Run();
        foreach (var p in a.Parts) output.WriteLine($"{p.Name} {p.Hash}");
        foreach (var s in a.Scenes) output.WriteLine(s);
        Assert.Equal(16, a.Hash.Length);
        Assert.Contains(a.Parts, p => p.Name == "Sections");
        Assert.Contains(a.Parts, p => p.Name == "SoldierHash" || p.Name == "IndustryHash" || p.Name == "WorksHash" || p.Name == "CoinHash");     // at least one Phase 7 book is filled
        Assert.All(a.Parts, p => Assert.NotEmpty(p.Hash));
        var p8 = Phase8Trail.Parts(a.State!);
        foreach (var p in p8) output.WriteLine($"{p.Name} {p.Hash}");
        Assert.Contains(p8, p => p.Name == "LairHash");
        Assert.Equal(16, Phase8Trail.Hash(a.State!).Length);

        var b = Run();
        Assert.Equal(a.Hash, b.Hash);
        Assert.Equal(a.Parts, b.Parts);
        Assert.Equal(Phase8Trail.Hash(a.State!), Phase8Trail.Hash(b.State!));
    }
}

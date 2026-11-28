using Ravensguard.Content;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.People;
using Ravensguard.Sim.Sites;
using Ravensguard.Sim.WorldGen;
using Ravensguard.Sim.WorldGen.Region;
using Ravensguard.Sim.Worlds;
using Xunit.Abstractions;

namespace Ravensguard.Sim.Tests.Landmarks;

/// <summary>
/// P8-LM-4 (docs/specs/phase8/03-landmarks-npcs-and-bestiary.md section 7), the world outside the home region: LM4-1 an NPC's domain is a pure function of the seed, LM4-2 the people of a region built later,
/// LM4-3 its lairs, LM4-8 any order of building regions gives the same content. Version 0 (an older world) places and resolves nothing outside the home region.
/// </summary>
public class OutsideRegionTests(ITestOutputHelper output)
{
    private static RegionManager Manager(TestWorld w, int version, IReadOnlySet<string>? claimed = null, string origin = "")
    {
        var rs = RegionSettings.LoadDefaults(w.ContentDir); rs.Seed = w.Seed; rs.OutsideContent = version;
        return new RegionManager(w.Continent, w.History, rs, w.Content) { Synchronous = true, Home = RegionCoord.Snap(w.Pick.CellX, w.Pick.CellY), HeroOrigin = origin, UniqueClaimed = claimed };
    }

    private static string Signature(GeneratedRegion g, SiteContent sc, TestWorld w)
    {
        var pt = g.Population.People;
        string people = string.Join(";", pt.Authored.OrderBy(k => k.Key).Select(a => $"{a.Key}:{a.Value.Id}@{a.Value.X},{a.Value.Y}:{pt.Given[a.Key]}:{a.Value.Heirloom}"));
        string lairs = string.Join(";", Lairs.Resolve(g.Region, sc, w.Seed, w.History).Select(l => $"{l.SiteId}:{l.Kind}:{l.Legend.Value}"));
        return $"{g.Region.ComputeHash()}|{LandmarkPlacer.ComputeHash(g.Region.Landmarks)}|{g.Population.ComputeHash()}|{people}|{lairs}";
    }

    /// <summary>The regions of a world worth building for these tests: the domains of the NPCs (distinct, up to four) and a plain neighbour of the home region.</summary>
    private static List<RegionCoord> Targets(TestWorld w)
    {
        var home = RegionCoord.Snap(w.Pick.CellX, w.Pick.CellY);
        var ids = new SortedSet<int>(UniqueNpcs.All(w.Content).Where(d => d.Place.Kind != "role").Select(d => UniqueNpcs.DomainOf(w.Continent, w.Seed, d.Id, home)).Where(i => i >= 0));
        var list = ids.Take(3).Select(RegionCoord.FromId).ToList();
        var near = home.Neighbours().FirstOrDefault(n => !list.Contains(n) && UniqueNpcs.DomainCandidates(w.Continent, home).Contains(n.Id));
        if (near.IsValid) list.Add(near);
        return list;
    }

    [Fact]
    public void LM4_1_TheDomainOfAnNpcIsPure_NeverTheHome_AndALandRegion()
    {
        foreach (ulong seed in new ulong[] { 1, 1234 })
        {
            var w = TestWorld.Get(seed);
            var home = RegionCoord.Snap(w.Pick.CellX, w.Pick.CellY);
            var cand = UniqueNpcs.DomainCandidates(w.Continent, home);
            Assert.DoesNotContain(home.Id, cand);
            Assert.Equal(cand.Order().ToList(), cand);                                          // in id order
            Assert.NotEmpty(cand);
            var all = UniqueNpcs.All(w.Content).Where(d => d.Place.Kind != "role").ToList();
            Assert.True(all.Count >= 22);
            var domains = all.Select(d => UniqueNpcs.DomainOf(w.Continent, w.Seed, d.Id, home)).ToList();
            Assert.Equal(domains, all.Select(d => UniqueNpcs.DomainOf(w.Continent, w.Seed, d.Id, home, cand)).ToList());   // the same with or without the candidate list
            Assert.All(domains, id => Assert.Contains(id, cand));
            Assert.True(domains.Distinct().Count() >= all.Count / 3, "the characters are spread over the continent");
            output.WriteLine($"seed {seed}: {domains.Distinct().Count()} domains for {all.Count} characters");
        }
        // another seed gives another spread
        var a = TestWorld.Get(1); var b = TestWorld.Get(1234);
        var ha = RegionCoord.Snap(a.Pick.CellX, a.Pick.CellY); var hb = RegionCoord.Snap(b.Pick.CellX, b.Pick.CellY);
        Assert.NotEqual(UniqueNpcs.All(a.Content).Select(d => UniqueNpcs.DomainOf(a.Continent, 1, d.Id, ha)), UniqueNpcs.All(b.Content).Select(d => UniqueNpcs.DomainOf(b.Continent, 1234, d.Id, hb)));
    }

    [Fact]
    public void LM4_2_And_8_RegionsBuiltInTwoOrders_GiveTheSameHashes_PeopleAndLairs_NoCharacterTwice()
    {
        int placedTotal = 0;
        foreach (ulong seed in new ulong[] { 1, 1234 })
        {
            var w = TestWorld.Get(seed);
            var sc = SiteWiring.ContentOf(w.Content);
            var targets = Targets(w);
            Assert.True(targets.Count >= 3);
            var m1 = Manager(w, 1); var m2 = Manager(w, 1);
            var first = targets.ToDictionary(t => t.Id, t => Signature(m1.GenerateNow(t), sc, w));
            var second = new Dictionary<int, string>();
            foreach (var t in Enumerable.Reverse(targets)) second[t.Id] = Signature(m2.GenerateNow(t), sc, w);
            foreach (var t in targets) Assert.Equal(first[t.Id], second[t.Id]);
            // a region built alone, with nothing else built, is the same too
            var m3 = Manager(w, 1);
            Assert.Equal(first[targets[1].Id], Signature(m3.GenerateNow(targets[1]), sc, w));
            // every character is in at most one region, and only in the region that is its domain
            var seen = new List<string>();
            foreach (var t in targets)
                foreach (var a in m1.TryGet(t)!.Population.People.Authored.Values)
                {
                    seen.Add(a.Id);
                    Assert.Equal(t.Id, UniqueNpcs.DomainOf(w.Continent, w.Seed, a.Id, RegionCoord.Snap(w.Pick.CellX, w.Pick.CellY)));
                }
            Assert.Equal(seen.Count, seen.Distinct().Count());
            placedTotal += seen.Count;
            output.WriteLine($"seed {seed}: {targets.Count} regions, {seen.Count} characters outside: {string.Join(", ", seen)}");
            // a character the home region took is not placed again
            if (seen.Count > 0)
            {
                var m4 = Manager(w, 1, new HashSet<string>(seen));
                foreach (var t in targets) Assert.Empty(m4.GenerateNow(t).Population.People.Authored);
            }
        }
        Assert.True(placedTotal > 0, "no character was placed outside the home region in either world");
    }

    [Fact]
    public void LM4_2_AnOlderWorld_VersionZero_PlacesNobodyOutsideTheHomeRegion()
    {
        var w = TestWorld.Get(1);
        var m = Manager(w, 0);
        foreach (var t in Targets(w)) Assert.Empty(m.GenerateNow(t).Population.People.Authored);
    }

    [Fact]
    public void LM4_3_TheLairsOfARegionBuiltLater_AreInTheBook_InAnyOrder_AndAnOlderBookKeepsItsOwn()
    {
        var w = TestWorld.Get(1);
        var sc = SiteWiring.ContentOf(w.Content);
        var m = Manager(w, 1);
        var targets = Targets(w);
        var regions = targets.Select(t => m.GenerateNow(t).Region).ToList();
        var a = new SiteBook { ContentVersion = 1 }; var b = new SiteBook { ContentVersion = 1 };
        foreach (var r in regions) a.EnsureLairs(r, sc, w.Seed, w.History);
        foreach (var r in Enumerable.Reverse(regions)) b.EnsureLairs(r, sc, w.Seed, w.History);
        a.EnsureLairs(regions[0], sc, w.Seed, w.History);                                        // again: nothing doubles, nothing is reset
        Assert.Equal(a.Lairs.Select(kv => (kv.Key, kv.Value.Kind, kv.Value.Legend)), b.Lairs.Select(kv => (kv.Key, kv.Value.Kind, kv.Value.Legend)));
        Assert.Equal(regions.Sum(r => r.Sites.Count(s => s.MonsterLair)), a.Lairs.Count);
        Assert.NotEmpty(a.Lairs);
        Assert.All(a.Lairs.Values, l => Assert.NotEqual(0UL, l.Legend));
        // the book of an older world (version 0) resolves once, as it did
        var old = new SiteBook();
        old.EnsureLairs(regions[0], sc, w.Seed, w.History); int n = old.Lairs.Count;
        old.EnsureLairs(regions[1], sc, w.Seed, w.History);
        Assert.Equal(n, old.Lairs.Count);
        // the met stage of a lair is kept when a later region is resolved
        ulong id = a.Lairs.Keys.First(); a.NoteMet(id, LairMet.Met);
        a.EnsureLairs(regions[^1], sc, w.Seed, w.History);
        Assert.Equal(LairMet.Met, a.LairOf(id)!.Met);
    }

    [Fact]
    public void TheWorldRuntime_ResolvesTheLairsOfARegionWhenItIsAttached_AndGivesTheManagerTheWorldFacts()
    {
        var st = NpcWorlds.NewGame(1);
        Assert.Equal(1, st.RegionSettings.OutsideContent);                                        // a new world is on content version 1
        using var rt = new WorldRuntime(st, st.Content!, null, trimTerrain: false);
        Assert.Equal(st.HomeRegion, rt.Manager.Home);
        Assert.Equal(UniqueNpcs.Present(st.Population.People), rt.Manager.UniqueClaimed);
        var w = TestWorld.Get(1);
        var t = Targets(w)[0];
        rt.Manager.GenerateNow(t);
        var region = rt.Manager.TryGet(t)!.Region;
        Assert.Equal(region.Sites.Count(s => s.MonsterLair), region.Sites.Count(s => s.MonsterLair && st.Sites!.LairOf(s.Id.Value) != null));
    }
}

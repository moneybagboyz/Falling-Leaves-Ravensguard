using Ravensguard.Content;
using Ravensguard.Sim.Construction;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Tests.Dialogue;
using Ravensguard.Sim.Tests.Economy;

namespace Ravensguard.Sim.Tests.Modding;

/// <summary>P8-MD-2 (S10, modding 3.3): a plan or a table that cannot be built says why (file, line, field, cause) instead of reading as "unknown plan" or vanishing.</summary>
public class NamedCauseTests
{
    private static string BaseDir => Path.Combine(TalkKit.Root(), "content", "base");

    private static ContentDatabase LoadWith(string file, string text)
    {
        string dir = Path.Combine(Path.GetTempPath(), "rv_md2c_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "mod.json"), "{ \"id\": \"cause_mod\", \"name\": \"c\", \"version\": \"1.0.0\", \"dependencies\": [\"base\"] }");
            File.WriteAllText(Path.Combine(dir, file), text);
            var r = new ModLoader(ContentTypeRegistry.Default).Load([BaseDir, dir]);
            Assert.True(r.Success, r.Report.ToString());
            return r.Database;
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    [Fact]
    public void MD8_ABrokenPlan_IsNotUnknown_ItsPlacementNamesTheFileLineFieldAndCause()
    {
        var db = LoadWith("bad.jsonc",
            "[ { \"type\": \"blueprint\", \"id\": \"player.badhut\", \"name\": \"Bad hut\", \"wealth\": \"poor\", \"cultures\": [\"any\"],\n" +
            "  \"legend\": { \"#\": \"wall_wattle\", \"+\": \"door_wood\", \"k\": \"floor_nowhere\" }, \"rooms\": { \"k\": \"hearth\" },\n" +
            "  \"rows\": [ \"#####\", \"#kkk#\", \"#kkk#\", \"##+##\" ] } ]");
        var lib = PlanLibrary.For(db);
        var why = lib.WhyNot("player.badhut");
        Assert.NotNull(why);
        Assert.Contains("bad.jsonc:2", why); Assert.Contains("legend", why); Assert.Contains("floor_nowhere", why);
        Assert.Null(lib.WhyNot("no_such_plan"));                                                  // a plan that is not there is still just unknown
        Assert.Null(lib.WhyNot("tannery"));

        var w = new ConstructionWorld(new ConstructionBook(), EconFixture.NewEconomy(goods: false), PieceCosts.Of(db)) { Pop = EconFixture.Pop, Content = db };
        var broken = w.PlacePlan(Ravensguard.Sim.Economy.EconomyState.HeroOwner, Ravensguard.Sim.Economy.PurseKind.Person, -1, "player.badhut", 700, 700, 0, false, Construction.ConstructionRig.Day10);
        Assert.False(broken.Ok); Assert.Equal("cn_plan_broken", broken.Key);
        Assert.Contains("bad.jsonc:2", broken.Args[1].ToString());
        var unknown = w.PlacePlan(Ravensguard.Sim.Economy.EconomyState.HeroOwner, Ravensguard.Sim.Economy.PurseKind.Person, -1, "no_such_plan", 700, 700, 0, false, Construction.ConstructionRig.Day10);
        Assert.Equal("cn_unknown_plan", unknown.Key);
    }

    [Fact]
    public void MD8_ATableThatFailsToBuild_StillSavesItsNames_AndTheReportNamesTheCause()
    {
        // a craft recipe with a category the crafting rules do not know loads (the schema takes any string) but the recipe database cannot be built from it
        var db = LoadWith("recipes.jsonc",
            "[ { \"type\": \"craft_recipe\", \"id\": \"zz_broken_recipe\", \"name\": \"Broken\", \"category\": \"no_such_category\", \"skill\": \"None\", \"difficulty\": 1, \"steps\": [ { \"id\": \"do\", \"minutes\": 5 } ] } ]");
        var t = IdTables.Of(db);
        Assert.NotEmpty(t.Failures);
        Assert.Contains("no_such_category", string.Join("\n", t.Failures));
        var names = t.Tables.Get(IdTables.CraftRecipes);
        Assert.NotNull(names);                                                                     // the name table is saved anyway
        Assert.Contains("zz_broken_recipe", names!);
        Assert.Equal(names, names.OrderBy(n => n, StringComparer.Ordinal).ToArray());
        // the healthy content has none
        Assert.Empty(IdTables.Of(EconFixture.Content).Failures);
    }
}

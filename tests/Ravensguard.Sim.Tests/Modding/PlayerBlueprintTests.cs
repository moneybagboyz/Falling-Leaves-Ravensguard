using Ravensguard.Content;
using Ravensguard.Sim.Building;
using Ravensguard.Sim.Construction;
using Ravensguard.Sim.Tests.Dialogue;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Tests.Economy;

namespace Ravensguard.Sim.Tests.Modding;

/// <summary>P8-MD-2 (modding 3.2, 3.3): MD-5 the player's blueprints are a mod loaded by the ModLoader, MD-6 the editor's checks, MD-7 a save without the folder, MD-8 a broken file is named.</summary>
public class PlayerBlueprintTests
{
    private static string BaseDir => Path.Combine(TalkKit.Root(), "content", "base");

    private sealed class Temp : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "rv_md2_" + Guid.NewGuid().ToString("N"));
        public Temp() => Directory.CreateDirectory(Path);
        public void Dispose() { try { Directory.Delete(Path, true); } catch (IOException) { } }
    }

    private static string Hut(string id, string legendExtra = "") =>
        "[ { \"type\": \"blueprint\", \"id\": \"" + id + "\", \"name\": \"Hut\", \"wealth\": \"poor\", \"cultures\": [\"any\"],\n" +
        "  \"legend\": { \"#\": \"wall_wattle\", \"+\": \"door_wood\", \"k\": \"floor_packed_earth\"" + legendExtra + " }, \"rooms\": { \"k\": \"hearth\" },\n" +
        "  \"rows\": [ \"#####\", \"#kkk#\", \"#kkk#\", \"##+##\" ] } ]";

    [Fact]
    public void MD5_ASavedBlueprint_IsInThePlayerModFolder_AndLoadedByTheModLoader()
    {
        using var t = new Temp();
        string mod = Path.Combine(t.Path, "player_blueprints");
        string file = PlayerBlueprintMod.Write(mod, "player.hut", Hut("player.hut"));
        Assert.Equal(Path.Combine(mod, "blueprints", "player.hut.jsonc"), file);
        Assert.Contains("\"id\": \"player_blueprints\"", File.ReadAllText(Path.Combine(mod, "mod.json")));

        var load = PlayerBlueprintMod.Load(BaseDir, mod);
        Assert.True(load.Success, load.Result.Report.ToString());
        Assert.Empty(load.Problems);
        Assert.Equal(["player.hut"], load.Loaded);
        Assert.Equal(PlayerBlueprintMod.ModId, load.Database.GetEntry("blueprint", "player.hut")!.Mod);          // it came through the loader, as a mod entry
        Assert.Contains(PlayerBlueprintMod.ModId, load.Result.LoadOrder);
        Assert.Equal("base", load.Result.LoadOrder[0]);                                                          // after the base game
        // the plan library lists it as the player's own
        var lib = PlanLibrary.For(load.Database);
        Assert.True(lib.Get("player.hut")!.Player);
        Assert.NotNull(lib.Grid("player.hut"));

        // the first-version folder moves in without overwriting
        string legacy = Path.Combine(t.Path, "legacy"); Directory.CreateDirectory(legacy);
        File.WriteAllText(Path.Combine(legacy, "player.shed.jsonc"), Hut("player.shed"));
        File.WriteAllText(Path.Combine(legacy, "player.hut.jsonc"), "old");
        Assert.Equal(1, PlayerBlueprintMod.MigrateLegacy(legacy, mod));
        Assert.Equal(["player.hut", "player.shed"], PlayerBlueprintMod.Load(BaseDir, mod).Loaded);
    }

    [Fact]
    public void MD5_TheGameDoesNotReadTheFolderItself()
    {
        string src = File.ReadAllText(Path.Combine(TalkKit.Root(), "src", "Ravensguard.Game", "World", "StreetView.BuildMode.cs"));
        int at = src.IndexOf("public static class PlayerDesigns", StringComparison.Ordinal);
        Assert.True(at > 0);
        string body = src[at..];
        Assert.DoesNotContain("GetFiles(", body);
        Assert.DoesNotContain("ReadAllText(", body);
        Assert.Contains("PlayerBlueprintMod", body);
    }

    [Fact]
    public void MD6_AnUnknownLegendId_AndAnUnreachableRoom_AreReportedWithLineAndField()
    {
        var lib = BuildingLibrary.FromDatabase(EconFixture.Content);
        var bad = Hut("player.bad", ", \"Z\": \"no_such_piece\"");
        var c = BlueprintEditorChecks.Check(bad, "player.bad.jsonc", lib);
        Assert.False(c.Ok);                                         // an id that is not a piece: the plan does not read as a building
        var legend = Assert.Single(c.Problems, p => p.Code == "legend.unknown_piece");
        Assert.Equal("legend", legend.Field); Assert.Equal("player.bad.jsonc", legend.File); Assert.Equal(2, legend.Line);
        Assert.Contains("no_such_piece", legend.Message);

        // a sealed room: walls all round with no door to it
        var sealedText =
            "[ { \"type\": \"blueprint\", \"id\": \"player.sealed\", \"name\": \"Sealed\", \"wealth\": \"poor\", \"cultures\": [\"any\"],\n" +
            "  \"legend\": { \"#\": \"wall_wattle\", \"+\": \"door_wood\", \"k\": \"floor_packed_earth\", \"s\": \"floor_packed_earth\" }, \"rooms\": { \"k\": \"hearth\" },\n" +
            "  \"rows\": [ \"###########\", \"#kkk##sss##\", \"#kkk##sss##\", \"##+########\" ] } ]";
        var d = BlueprintEditorChecks.Check(sealedText, "player.sealed.jsonc", lib);
        var room = Assert.Single(d.Problems, p => p.Code == "room.unreachable" && p.Message.Contains("(6,1)"));
        Assert.Equal("rows", room.Field); Assert.Equal(3, room.Line);

        // a broken text names its line
        var syntax = BlueprintEditorChecks.Check("[ { \"type\": \"blueprint\", \"id\": \"x\",\n  \"name\": \n", "x.jsonc", lib);
        Assert.False(syntax.Ok);
        Assert.All(syntax.Problems, p => Assert.True(p.Line > 0));
        // a clean text has none
        Assert.Empty(BlueprintEditorChecks.Check(Hut("player.fine"), "player.fine.jsonc", lib).Problems);
    }

    [Fact]
    public void MD7_ASaveWithAPlayerBlueprint_LoadsWithoutTheFolder_AndTheReportNamesWhatIsAffected()
    {
        var w = EconFixture.WorldWith(EconomyState.Create(EconFixture.Pop, EconFixture.Content, EconFixture.Seed));
        w.Designs = new DesignBook(); w.Designs.Put("player.hut", Hut("player.hut"));
        ModEntry[] with = [new("base", "0.1.0"), new(PlayerBlueprintMod.ModId, "0.1.0")], without = [new("base", "0.1.0")];
        var file = SaveCodec.Decode(SaveCodec.Encode(WorldSave.Capture(w, "h", "0.4.0", with)));
        Assert.Contains(file.Header.Mods, m => m.Id == PlayerBlueprintMod.ModId);
        var rep = WorldSave.Inspect(file, EconFixture.Content, "h", without);
        Assert.True(rep.CanLoad, rep.ToText());
        Assert.Equal(PlayerBlueprintMod.ModId, Assert.Single(rep.MissingMods).Id);
        Assert.Contains(rep.Changes, c => c.Contains(PlayerBlueprintMod.ModId) && c.Contains("The 1 plans"));
        var text = rep.ToText();
        Assert.Contains("Missing mod: player_blueprints", text); Assert.Contains("load from the save", text);
        var back = WorldSave.Restore(file, EconFixture.Content, "h", without);
        Assert.NotNull(back.Designs!.Text("player.hut"));                                             // the save's own copy of the plan is still there
    }

    [Fact]
    public void MD8_ABrokenPlanFile_GivesAReportRowWithItsFileLineAndMessage_AndTheOthersStillLoad()
    {
        using var t = new Temp();
        string mod = Path.Combine(t.Path, "player_blueprints");
        PlayerBlueprintMod.Write(mod, "player.good", Hut("player.good"));
        string unknown = PlayerBlueprintMod.Write(mod, "player.unknown", Hut("player.unknown").Replace("wall_wattle", "wall_unobtainium"));
        string syntax = PlayerBlueprintMod.Write(mod, "player.syntax", "[ { \"type\": \"blueprint\", \"id\": \"player.syntax\",\n  \"name\": ,\n");
        var load = PlayerBlueprintMod.Load(BaseDir, mod);
        Assert.True(load.Success, load.Result.Report.ToString());
        Assert.Equal(["player.good"], load.Loaded);

        var row = Assert.Single(load.Problems, p => p.Code == "legend.unknown_piece");
        Assert.True(row.Fatal); Assert.Equal(unknown, row.File); Assert.Equal(2, row.Line); Assert.Equal("legend", row.Field);
        Assert.Contains("wall_unobtainium", row.Message);
        var bad = Assert.Single(load.Problems, p => p.File == syntax);
        Assert.True(bad.Fatal); Assert.True(bad.Line > 0); Assert.NotEmpty(bad.Message);
        Assert.Contains(unknown + ":2", PlayerBlueprintMod.Describe(load.Problems));
    }
}

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Ravensguard.Content;
using Ravensguard.Sim.Building;
using Ravensguard.Sim.Construction;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Crafting;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Goods;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Tests.Dialogue;
using Ravensguard.Sim.Tests.Economy;
using Ravensguard.Sim.Tests.Save;
using Ravensguard.Sim.WorldGen.Chunks;
using Ravensguard.WorldTool;

namespace Ravensguard.Sim.Tests.Modding;

/// <summary>P8-MD-1 (modding 3.1, 5): MD-1 the example mod loads, MD-2 validate-mod, MD-3 the exported schemas, MD-4 the guide's examples.</summary>
public class ModdingGuideTests
{
    internal static string Root => TalkKit.Root();
    internal static string BaseDir => Path.Combine(Root, "content", "base");
    internal static string ExampleDir => Path.Combine(Root, "mods", "example_harvest_fair");
    internal static string GuideDir => Path.Combine(Root, "docs", "modding");
    private const string ModId = "example_harvest_fair";

    private static readonly Lazy<ModLoadResult> WithExample = new(() =>
    {
        var load = new ModLoader(ContentTypeRegistry.Default, BaseVocabulary.Create()).Load([BaseDir, ExampleDir]);
        Assert.True(load.Success, load.Report.ToString());
        return load;
    });

    // ---- MD-1 ----

    [Fact]
    public void MD1_TheExampleMod_LoadsCleanly_OverridesOneEntry_MigratesOneId_AndAddsItsFiveEntries()
    {
        var load = WithExample.Value;
        Assert.Equal(["base", ModId], load.LoadOrder);
        Assert.Empty(load.Report.Errors);
        // one warning, and it is the override
        var warn = Assert.Single(load.Report.Warnings);
        Assert.Contains("fair 'harvest_festival'", warn.Message); Assert.Contains("overrides definition from mod 'base'", warn.Message);
        Assert.Contains("travel/fairs.jsonc", warn.Location!.Value.File.Replace('\\', '/'));
        var db = load.Database;

        // the five new entries, each of the mod
        var added = db.Entries.Where(e => e.Mod == ModId && !db.Overrides.Any(o => o.Type == e.Type && o.Id == e.Id)).Select(e => $"{e.Type}:{e.Id}").Order(StringComparer.Ordinal).ToList();
        Assert.Equal(["blueprint:harvest_fair_booth", "craft_recipe:bake_harvest_loaf", "good:corn_dolly", "good:harvest_loaf", "landmark:harvest_home_field"], added);

        // the override: the mod's definition won, and the report names both mods
        var ov = Assert.Single(db.Overrides);
        Assert.Equal(("fair", "harvest_festival", "base", ModId), (ov.Type, ov.Id, ov.PreviousMod, ov.NewMod));
        Assert.Equal(3, db.Get<FairDef>("harvest_festival").Days);
        Assert.Equal(1300, db.Get<FairDef>("harvest_festival").DemandMultPm["harvest_loaf"]);
        Assert.Contains("'example_harvest_fair' overrides 'base'", db.ConflictReport());
        // the patch: one field changed, the rest kept
        var mid = db.Get<FairDef>("midsummer");
        Assert.Equal(1800, mid.GatheringMultPm); Assert.Equal(1, mid.Days); Assert.Equal("villages", mid.Holders);
        // the migration: the old id finds the new good
        Assert.Equal("harvest_loaf", db.Resolve("good", "fair_loaf"));
        Assert.True(db.TryGet<GoodDef>("fair_loaf", out var viaOld)); Assert.Equal("harvest_loaf", viaOld.Id);
    }

    [Fact]
    public void MD1_TheExampleMod_IsReadByTheGame_NotJustTheLoader()
    {
        var db = WithExample.Value.Database;
        // the goods catalogue lists both goods; the recipe's goods all exist
        var cat = new GoodCatalog(db);
        Assert.True(cat.TryIdOf("harvest_loaf", out _) && cat.TryIdOf("corn_dolly", out _));
        var recipe = RecipeUnifier.CraftDefs(db).Single(r => r.Id == "bake_harvest_loaf");
        foreach (var g in recipe.Components.SelectMany(c => c).Select(c => c.Good).Concat(recipe.Results.Select(r => r.Good)))
            Assert.True(cat.TryIdOf(g!, out _), $"the recipe names an unknown good '{g}'");
        // the blueprint is read as a building by the blueprint editor's own checks, with no problem
        var lib = BuildingLibrary.FromDatabase(db);
        var text = File.ReadAllText(Path.Combine(ExampleDir, "blueprints", "fair_booth.jsonc"));
        var check = BlueprintEditorChecks.Check(text, "fair_booth.jsonc", lib);
        Assert.True(check.Ok, string.Join("\n", check.Problems));
        Assert.Empty(check.Problems);
        Assert.NotNull(lib.Grid("harvest_fair_booth"));
        // every prop of the landmark is a real prop kind
        var lm = db.Get<LandmarkDef>("harvest_home_field");
        Assert.All(lm.Props, p => Assert.True(Enum.TryParse<PropKind>(p.Kind, true, out _), p.Kind));
        // the game does not load it by default: the base game alone does not have it
        var baseOnly = new ModLoader(ContentTypeRegistry.Default, BaseVocabulary.Create()).Load([BaseDir]);
        Assert.True(baseOnly.Success);
        Assert.False(baseOnly.Database.Contains("good", "harvest_loaf"));
        Assert.Equal(2, baseOnly.Database.Get<FairDef>("harvest_festival").Days);
    }

    [Fact]
    public void MD1_ASaveMadeWithTheExampleMod_LoadsWithoutIt_AndTheReportIsReadable()
    {
        var withDb = WithExample.Value.Database;
        var e = EconomyState.Create(EconFixture.Pop, withDb, EconFixture.Seed);
        ushort loaf = e.Goods.IdOf("harvest_loaf");
        var chestId = EntityId.Make(IdKind.Other, 7101);
        e.OpenStore(StoreKind.Chest, chestId, 0, 0, enforce: false).Create(loaf, 4000, CreateReason.Seed);
        var w = EconFixture.WorldWith(e);
        ModEntry[] with = [new("base", "0.1.0"), new(ModId, "1.0.0")], without = [new("base", "0.1.0")];
        var file = SaveCodec.Decode(SaveCodec.Encode(WorldSave.Capture(w, WithExampleHash(), "0.4.0", with)));
        Assert.Contains(file.Header.Mods, m => m.Id == ModId);

        // with the mod: nothing to report
        var same = WorldSave.Inspect(file, withDb, WithExampleHash(), with);
        Assert.True(same.CanLoad, same.ToText()); Assert.Empty(same.MissingMods);

        // without it: it loads, and the report names the mod and what is written off
        var rep = WorldSave.Inspect(file, EconFixture.Content, EconFixture.ContentHash, without);
        Assert.True(rep.CanLoad, rep.ToText());
        Assert.Equal(ModId, Assert.Single(rep.MissingMods).Id);
        var text = rep.ToText();
        Assert.Contains("Missing mod: " + ModId, text);
        Assert.Contains("harvest_loaf", string.Join("\n", rep.Changes)); // the good the mod made is written off, by name
        var back = WorldSave.Restore(file, EconFixture.Content, EconFixture.ContentHash, without);
        Assert.False(back.Economy!.Goods.TryIdOf("harvest_loaf", out _));
        Assert.True(back.Economy.MassAuditHolds()); Assert.True(back.Economy.Ledger.Audit().IsConserved);
        Assert.Contains(back.LoadNotes, n => n.Contains("harvest_loaf"));
    }

    private static string WithExampleHash() => WithExampleCached.Value;
    private static readonly Lazy<string> WithExampleCached = new(() =>
    {
        using var cache = new TempDir();
        var r = new ModLoader(ContentTypeRegistry.Default, BaseVocabulary.Create()).Load([BaseDir, ExampleDir], cache.Path);
        Assert.True(r.Success, r.Report.ToString());
        return r.Hash!;
    });

    // ---- MD-2 ----

    [Fact]
    public void MD2_ValidateMod_ExitsZeroOnTheExample_AndNonZeroWithFileLineAndFieldOnABrokenCopy()
    {
        var o = new StringWriter(); var e = new StringWriter();
        Assert.Equal(0, ModCommands.Run(["--validate-mod", ExampleDir], o, e));
        Assert.Contains("OK: mod 'example_harvest_fair' loads over the base game: 5 new, 1 overridden", o.ToString());
        Assert.Contains("fair 'harvest_festival': 'example_harvest_fair' overrides 'base'", o.ToString());
        Assert.Equal("", e.ToString());

        using var t = new TempDir();
        string copy = Path.Combine(t.Path, ModId);
        CopyDir(ExampleDir, copy);
        // a good that names a spoil class that does not exist, a recipe that names a good that does not exist, and a blueprint with a broken line
        string goods = Path.Combine(copy, "goods", "goods.jsonc");
        File.WriteAllText(goods, File.ReadAllText(goods).Replace("\"spoil_class\": \"bread\"", "\"spoil_class\": \"no_such_spoil\""));
        string fairs = Path.Combine(copy, "travel", "fairs.jsonc");
        File.WriteAllText(fairs, File.ReadAllText(fairs).Replace("\"days\": 3", "\"days\": \"three\""));
        string bp = Path.Combine(copy, "blueprints", "fair_booth.jsonc");
        File.WriteAllText(bp, "[\n  { \"type\": \"blueprint\", \"id\": \"x\",\n    \"name\": ,\n]");

        o = new StringWriter(); e = new StringWriter();
        Assert.NotEqual(0, ModCommands.Run(["validate-mod", copy], o, e));
        var err = e.ToString();
        Assert.Contains("FAILED: mod 'example_harvest_fair'", err);
        Assert.Contains(bp + ":3:", err);                                                                                                   // the syntax error: file, line
        Assert.Matches(new Regex(Regex.Escape(goods) + @":\d+:\d+: error: good 'harvest_loaf'\.spoil_class: unknown spoil_class id 'no_such_spoil'"), err);   // the cross-reference: file, line, field, cause
        Assert.Matches(new Regex(Regex.Escape(fairs) + @":\d+:\d+: error: fair 'harvest_festival'"), err);                                 // a value of the wrong type

        // a mod folder with no mod.json, and a missing folder, say so
        Assert.NotEqual(0, ModCommands.Run(["validate-mod", t.Path], new StringWriter(), e = new StringWriter()));
        Assert.Contains("mod.json not found", e.ToString());
        Assert.Equal(2, ModCommands.Run(["validate-mod"], new StringWriter(), new StringWriter()));
    }

    private static void CopyDir(string from, string to)
    {
        foreach (var d in Directory.GetDirectories(from, "*", SearchOption.AllDirectories)) Directory.CreateDirectory(d.Replace(from, to));
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from, "*", SearchOption.AllDirectories)) File.Copy(f, f.Replace(from, to), true);
    }

    // ---- MD-3 ----

    internal static JsonNode ParseFile(string path) =>
        JsonNode.Parse(File.ReadAllBytes(path), null, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })!;

    [Fact]
    public void MD3_TheExportedSchemas_ValidateEveryBaseContentFile_AndTheExample_AndRefuseAnError()
    {
        using var t = new TempDir();
        var files = SchemaExporter.Export(t.Path);
        Assert.Contains("content.schema.json", files); Assert.Contains("mod.schema.json", files);
        Assert.Equal(ContentTypeRegistry.Default.Names.Count() + 2 + 2, files.Count);                 // a schema per type, patch, migration, the whole-file schema and mod.json
        Assert.All(files, f => Assert.NotNull(JsonNode.Parse(File.ReadAllText(Path.Combine(t.Path, f)))));
        var content = (JsonObject)JsonNode.Parse(File.ReadAllText(Path.Combine(t.Path, "content.schema.json")))!;
        var modSchema = (JsonObject)JsonNode.Parse(File.ReadAllText(Path.Combine(t.Path, "mod.schema.json")))!;

        var all = Directory.EnumerateFiles(BaseDir, "*.json*", SearchOption.AllDirectories).Where(f => !f.EndsWith("mod.json")).Order(StringComparer.Ordinal).ToList();
        Assert.True(all.Count > 200, "the base game's content files");
        var bad = new List<string>();
        foreach (var f in all.Concat(Directory.EnumerateFiles(ExampleDir, "*.jsonc", SearchOption.AllDirectories)))
            foreach (var p in MiniSchema.Validate(ParseFile(f), content)) bad.Add($"{Path.GetRelativePath(Root, f)} {p}");
        Assert.True(bad.Count == 0, $"{bad.Count} schema problems:\n" + string.Join("\n", bad.Take(25)));
        Assert.Empty(MiniSchema.Validate(ParseFile(Path.Combine(BaseDir, "mod.json")), modSchema));
        Assert.Empty(MiniSchema.Validate(ParseFile(Path.Combine(ExampleDir, "mod.json")), modSchema));

        // the schema is a real check: a misspelt property, a wrong type, a missing required field and an unknown type are all refused
        var errs = MiniSchema.Validate(JsonNode.Parse("""
            [ { "type": "good", "id": "a", "name": "A", "class": "x", "base_price_mites_per_kg": "cheap", "spoil_class": "bread", "pricee": 1 },
              { "type": "good", "id": "b" },
              { "type": "no_such_type", "id": "c" },
              { "type": "fair", "id": "d", "name": "D", "feast": "F", "holders": "all", "days": 2.5 } ]
            """), content);
        Assert.Contains(errs, x => x.Contains("[0].base_price_mites_per_kg") && x.Contains("expected number"));
        Assert.Contains(errs, x => x.Contains("[0]") && x.Contains("unknown property \"pricee\""));
        Assert.Contains(errs, x => x.Contains("[1]") && x.Contains("missing \"name\""));
        Assert.Contains(errs, x => x.StartsWith("$[2]"));
        Assert.Contains(errs, x => x.Contains("[3].days"));
    }
}

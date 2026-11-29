using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Ravensguard.Content;
using Ravensguard.Sim.Tests.Save;

namespace Ravensguard.Sim.Tests.Modding;

/// <summary>
/// P8-MD-1 MD-4 (modding 5): every JSON snippet in <c>docs/modding/</c> parses and validates. A fence is one of: <c>jsonc</c> (a content file: checked against the exported schema and loaded over the base game),
/// <c>jsonc base</c> (definitions quoted from <c>content/base</c>: each must equal the base's own, word for word), <c>jsonc fragment</c> and <c>json fragment</c> (a piece, parsed only), <c>json mod.json</c> (a manifest: schema
/// and manifest checks) and <c>text</c> (output and commands, not checked). Any other fence fails, so a snippet cannot escape the check by being labelled differently.
/// </summary>
public class ModdingGuideSnippetTests
{
    private sealed record Fence(string Page, int Line, string Info, string Body);

    private static readonly Regex FenceRx = new(@"^```([^\r\n]*)\r?\n(.*?)\r?\n```[ \t]*$", RegexOptions.Multiline | RegexOptions.Singleline);

    private static List<Fence> Fences()
    {
        var res = new List<Fence>();
        foreach (var f in Directory.EnumerateFiles(ModdingGuideTests.GuideDir, "*.md").Order(StringComparer.Ordinal))
        {
            var text = File.ReadAllText(f);
            foreach (Match m in FenceRx.Matches(text))
                res.Add(new Fence(Path.GetFileName(f), text[..m.Index].Count(c => c == '\n') + 1, m.Groups[1].Value.Trim(), m.Groups[2].Value));
        }
        return res;
    }

    private static readonly string[] Known = ["jsonc", "jsonc base", "jsonc fragment", "json fragment", "json mod.json", "text"];

    private static JsonNode Parse(string text) =>
        JsonNode.Parse(text, null, new System.Text.Json.JsonDocumentOptions { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true })!;

    [Fact]
    public void MD4_TheGuideExists_AndEveryFenceIsOfAKnownKind()
    {
        var pages = Directory.EnumerateFiles(ModdingGuideTests.GuideDir, "*.md").Select(Path.GetFileName).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(["01-getting-started.md", "02-mod-folder.md", "03-load-order-and-overrides.md", "04-patches-and-migrations.md", "05-content-types.md", "06-phase8-systems.md",
            "07-conditions-and-effects.md", "08-blueprints.md", "09-text-and-localisation.md", "10-testing-and-saves.md", "11-not-moddable-yet.md", "README.md"], pages);
        var fences = Fences();
        Assert.True(fences.Count > 30, $"{fences.Count} fences");
        var odd = fences.Where(f => !Known.Contains(f.Info)).Select(f => $"{f.Page}:{f.Line} ```{f.Info}").ToList();
        Assert.True(odd.Count == 0, "fences of an unknown kind (label them jsonc, jsonc base, jsonc fragment, json fragment, json mod.json or text): " + string.Join("; ", odd));
        // pages link to each other: every relative link resolves, and the index lists every page
        foreach (var p in pages)
            foreach (Match m in Regex.Matches(File.ReadAllText(Path.Combine(ModdingGuideTests.GuideDir, p!)), @"\]\(([^)#:]+\.md)\)"))
                Assert.True(File.Exists(Path.Combine(ModdingGuideTests.GuideDir, m.Groups[1].Value)), $"{p} links to {m.Groups[1].Value}, which does not exist");
        var readme = File.ReadAllText(Path.Combine(ModdingGuideTests.GuideDir, "README.md"));
        foreach (var p in pages.Where(p => p != "README.md")) Assert.Contains("(" + p + ")", readme);
    }

    [Fact]
    public void MD4_EveryContentSnippet_ValidatesAgainstTheSchemas_AndLoadsOverTheBaseGame()
    {
        var fences = Fences();
        using var t = new TempDir();
        string schemaDir = Path.Combine(t.Path, "schemas");
        SchemaExporter.Export(schemaDir);
        var content = (JsonObject)Parse(File.ReadAllText(Path.Combine(schemaDir, "content.schema.json")));
        var modSchema = (JsonObject)Parse(File.ReadAllText(Path.Combine(schemaDir, "mod.schema.json")));

        // the base game's definitions by type and id, for the quoted ones
        var baseDefs = new Dictionary<(string, string), JsonNode>();
        foreach (var f in Directory.EnumerateFiles(ModdingGuideTests.BaseDir, "*.json*", SearchOption.AllDirectories).Where(f => !f.EndsWith("mod.json")))
            foreach (var d in Parse(File.ReadAllText(f)).AsArray())
                if (d is JsonObject o && o["type"] is JsonValue tv && o["id"] is JsonValue iv) baseDefs[(tv.GetValue<string>(), iv.GetValue<string>())] = o;

        var mod = Path.Combine(t.Path, "guide_examples"); Directory.CreateDirectory(mod);
        File.WriteAllText(Path.Combine(mod, "mod.json"), """{ "id": "guide_examples", "version": "1.0.0", "load_after": ["base"], "dependencies": ["base"] }""");
        int n = 0, quoted = 0, manifests = 0, fragments = 0, files = 0;
        var problems = new List<string>();
        foreach (var f in fences)
        {
            string at = $"{f.Page}:{f.Line}";
            switch (f.Info)
            {
                case "jsonc":
                case "jsonc base":
                {
                    JsonNode node;
                    try { node = Parse(f.Body); } catch (Exception ex) { problems.Add($"{at}: does not parse: {ex.Message}"); continue; }
                    foreach (var p in MiniSchema.Validate(node, content)) problems.Add($"{at}: {p}");
                    if (f.Info == "jsonc base")
                    {
                        quoted++;
                        foreach (var d in node.AsArray())
                        {
                            var o = d!.AsObject(); var key = (o["type"]!.GetValue<string>(), o["id"]!.GetValue<string>());
                            if (!baseDefs.TryGetValue(key, out var real)) problems.Add($"{at}: {key.Item1} '{key.Item2}' is not in content/base");
                            else if (!JsonNode.DeepEquals(real, o)) problems.Add($"{at}: {key.Item1} '{key.Item2}' differs from content/base");
                        }
                    }
                    else { File.WriteAllText(Path.Combine(mod, $"snippet_{n++:000}.jsonc"), f.Body); files++; }
                    break;
                }
                case "jsonc fragment":
                case "json fragment":
                    try { Parse(f.Body); fragments++; } catch (Exception ex) { problems.Add($"{at}: does not parse: {ex.Message}"); }
                    break;
                case "json mod.json":
                    try
                    {
                        var node = Parse(f.Body);
                        foreach (var p in MiniSchema.Validate(node, modSchema)) problems.Add($"{at}: {p}");
                        var dir = Path.Combine(t.Path, "manifest_" + manifests++); Directory.CreateDirectory(dir);
                        File.WriteAllText(Path.Combine(dir, "mod.json"), f.Body);
                        var rep = new ContentReport();
                        if (ModLoader.ReadManifest(dir, 0, rep) == null || rep.HasErrors) problems.Add($"{at}: the loader does not read it: {rep}");
                    }
                    catch (Exception ex) { problems.Add($"{at}: does not parse: {ex.Message}"); }
                    break;
            }
        }
        Assert.True(quoted >= 8, $"{quoted} snippets quoted from the base game");
        Assert.True(files >= 6 && fragments >= 3 && manifests >= 2, $"{files} files, {fragments} fragments, {manifests} manifests");

        // the content snippets, together as one mod over the base game, load with no error; the only warnings are overrides of the base game's own
        var load = new ModLoader(ContentTypeRegistry.Default, BaseVocabulary.Create()).Load([ModdingGuideTests.BaseDir, mod]);
        foreach (var e in load.Report.Errors) problems.Add("loading the guide's snippets: " + e);
        foreach (var w in load.Report.Warnings.Where(w => !w.Message.Contains("overrides definition from mod 'base'"))) problems.Add("loading the guide's snippets: " + w);
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    [Fact]
    public void MD4_TheGeneratedParts_MatchTheGame()
    {
        // the vocabulary page is the game's vocabulary, id for id
        var page = File.ReadAllText(Path.Combine(ModdingGuideTests.GuideDir, "07-conditions-and-effects.md"));
        var block = page.Split("<!-- vocabulary:begin -->")[1].Split("<!-- vocabulary:end -->")[0];
        Assert.Equal(VocabularyDoc.Markdown().Trim().ReplaceLineEndings("\n"), block.Trim().ReplaceLineEndings("\n"));
        foreach (var id in BaseVocabulary.Conditions.Concat(BaseVocabulary.Effects)) Assert.Contains($"`{id}`", page);

        // the content-type table is the registry's
        var types = File.ReadAllText(Path.Combine(ModdingGuideTests.GuideDir, "05-content-types.md"));
        var inTable = Regex.Matches(types, @"^\| `([a-z_0-9]+)` \|", RegexOptions.Multiline).Select(m => m.Groups[1].Value).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(ContentTypeRegistry.Default.Names.Order(StringComparer.Ordinal).ToList(), inTable);
        Assert.Contains($"The game has {inTable.Count} types", types);
        Assert.Contains($"All {inTable.Count} types", File.ReadAllText(Path.Combine(ModdingGuideTests.GuideDir, "README.md")));

        // the Phase 8 systems: each named type is a real type, and each id named for it is a real id
        var load = new ModLoader(ContentTypeRegistry.Default, BaseVocabulary.Create()).Load([ModdingGuideTests.BaseDir]);
        Assert.True(load.Success);
        var sys = File.ReadAllText(Path.Combine(ModdingGuideTests.GuideDir, "06-phase8-systems.md"));
        var rows = sys.Split('\n').Where(l => l.StartsWith("| ") && !l.StartsWith("| System") && !l.StartsWith("|---")).ToList();
        Assert.Equal(9, rows.Count);
        Assert.Equal(["Wildlife", "Fishing by hand", "Gambling and the stews", "Bees", "Fair contests", "Minstrels", "Town walls", "Castles", "Harbours"], rows.Select(r => r.Split('|')[1].Trim()).ToList());
        int checkedIds = 0;
        foreach (var r in rows)
        {
            var cell = r.Split('|')[2];
            foreach (Match m in Regex.Matches(cell, @"`([a-z_]+)`( \(([^)]*)\))?"))
            {
                Assert.True(ContentTypeRegistry.Default.TryGetType(m.Groups[1].Value, out _) || !m.Groups[2].Success || m.Groups[1].Value is "culture", $"{m.Groups[1].Value} is not a content type");
                if (!m.Groups[2].Success || !ContentTypeRegistry.Default.TryGetType(m.Groups[1].Value, out _)) continue;
                if (m.Groups[1].Value is "culture" or "doctrine" or "fair" or "worldgen_region" or "craft_tool") continue;      // their parentheses name properties, not ids
                foreach (Match idm in Regex.Matches(m.Groups[3].Value, @"`([a-z_]+)`"))
                {
                    Assert.True(load.Database.Contains(m.Groups[1].Value, idm.Groups[1].Value), $"06-phase8-systems.md: {m.Groups[1].Value} '{idm.Groups[1].Value}' is not in the base game");
                    checkedIds++;
                }
            }
        }
        Assert.True(checkedIds >= 35, $"{checkedIds} ids checked");
        // the example mod's files are the ones the guide names
        foreach (var f in new[] { "mod.json", "goods/goods.jsonc", "crafting/recipes.jsonc", "landmarks/landmarks.jsonc", "blueprints/fair_booth.jsonc", "travel/fairs.jsonc" })
            Assert.True(File.Exists(Path.Combine(ModdingGuideTests.ExampleDir, f)), f);
    }
}

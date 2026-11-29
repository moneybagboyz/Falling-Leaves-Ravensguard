using System.Text;
using Ravensguard.Content;
using Ravensguard.Sim.Building;

namespace Ravensguard.Sim.Construction;

/// <summary>One problem found in a player blueprint (the editor's list and the load report's rows): the file, line and field, a stable code, and the message that names the cause.</summary>
public sealed record BlueprintProblem(string File, int Line, int Column, string Field, string Code, string Message, bool Fatal)
{
    public override string ToString() => $"{File}{(Line > 0 ? ":" + Line : "")}: {Field}: {Message}";
}

/// <summary>What loading the player's blueprint mod gave: the content database with the mod in it (over the base game and the other mods), and a row for each file the loader could not take.</summary>
public sealed class PlayerModLoad
{
    public required ModLoadResult Result { get; init; }
    public required IReadOnlyList<BlueprintProblem> Problems { get; init; }
    /// <summary>The ids of the blueprints the player mod added, in id order.</summary>
    public required IReadOnlyList<string> Loaded { get; init; }
    public ContentDatabase Database => Result.Database;
    public bool Success => Result.Success;
}

/// <summary>
/// P8-MD-2 (modding 3.2): the player's blueprints are a mod, <c>user://mods/player_blueprints/</c>, with a generated <c>mod.json</c>, loaded by the <see cref="ModLoader"/> after the base game and the enabled mods
/// (S13: they used to be read straight off the disk). One blueprint, one file, <c>blueprints/&lt;id&gt;.jsonc</c>. A file the loader cannot take, or that does not parse into a building, is left out and named
/// (file, line, field, cause) in <see cref="PlayerModLoad.Problems"/> instead of failing the whole load. Pure file work: no Godot.
/// </summary>
public static class PlayerBlueprintMod
{
    public const string ModId = "player_blueprints";
    public const string ManifestText = "{ \"id\": \"" + ModId + "\", \"name\": \"The player's blueprints\", \"version\": \"0.1.0\", \"dependencies\": [\"base\"] }\n";

    public static string FileOf(string modDir, string id) => Path.Combine(modDir, "blueprints", id + ".jsonc");

    /// <summary>Writes a blueprint's text into the mod folder (and the manifest the first time); returns the file's path.</summary>
    public static string Write(string modDir, string id, string text)
    {
        Directory.CreateDirectory(Path.Combine(modDir, "blueprints"));
        string manifest = Path.Combine(modDir, "mod.json");
        if (!File.Exists(manifest)) File.WriteAllText(manifest, ManifestText);
        string file = FileOf(modDir, id);
        File.WriteAllText(file, text);
        return file;
    }

    public static bool Exists(string modDir) => File.Exists(Path.Combine(modDir, "mod.json"));

    /// <summary>The first-version folder (<c>user://blueprints/player</c>, read off the disk) moved into the mod folder: files not there yet are copied, the old ones left alone. Returns how many were copied.</summary>
    public static int MigrateLegacy(string legacyDir, string modDir)
    {
        if (!Directory.Exists(legacyDir)) return 0;
        int n = 0;
        foreach (var f in Directory.GetFiles(legacyDir, "*.jsonc").OrderBy(f => f, StringComparer.Ordinal))
        {
            string id = Path.GetFileNameWithoutExtension(f);
            if (File.Exists(FileOf(modDir, id))) continue;
            Write(modDir, id, File.ReadAllText(f));
            n++;
        }
        return n;
    }

    /// <summary>
    /// The base game, the other mods, then the player's mod, through the mod loader. A player file that the loader names an error on, or whose blueprint does not parse into a building, is dropped and listed in
    /// <see cref="PlayerModLoad.Problems"/> (a plan that merely warns, an unreachable room say, stays in with its warning). When the failure is not in a player file the result is not a success and says why.
    /// </summary>
    public static PlayerModLoad Load(string baseDir, string modDir, IEnumerable<string>? otherMods = null, ContentVocabulary? vocabulary = null)
    {
        var folders = new List<string> { baseDir };
        if (otherMods != null) folders.AddRange(otherMods);
        if (Exists(modDir)) folders.Add(modDir);
        var fatal = new List<BlueprintProblem>();
        var warns = new List<BlueprintProblem>();
        var skip = new HashSet<string>(StringComparer.Ordinal);
        string root = Path.GetFullPath(modDir) + Path.DirectorySeparatorChar;
        ModLoadResult result = null!;
        for (int pass = 0; pass < 4; pass++)
        {
            result = new ModLoader(ContentTypeRegistry.Default, vocabulary) { SkipFiles = skip.Count == 0 ? null : skip }.Load(folders);
            warns.Clear();
            var found = new List<(string File, BlueprintProblem P)>();
            if (!result.Success)
            {
                foreach (var e in result.Report.Errors)
                {
                    if (e.Location is not { } l || l.File.Length == 0 || !Path.GetFullPath(l.File).StartsWith(root, StringComparison.Ordinal)) continue;
                    found.Add((Path.GetFullPath(l.File), new BlueprintProblem(l.File, l.Line, l.Column, FieldOf(e.Message), "load", e.Message, true)));
                }
            }
            else
            {
                var lib = BuildingLibrary.FromDatabase(result.Database);
                foreach (var entry in lib.Blueprints.Where(b => b.Def.Kind == BlueprintKind.Building && result.Database.GetEntry("blueprint", b.Def.Id)?.Mod == ModId))
                {
                    var issues = new List<BlueprintIssue>();
                    bool parses = lib.Parse(entry, issues) != null;
                    if (parses) issues = BlueprintValidator.Validate(entry, lib);
                    foreach (var i in issues)
                    {
                        var p = Problem(entry, i, fatal: !parses);
                        if (!parses) found.Add((Path.GetFullPath(entry.Location?.File ?? ""), p)); else warns.Add(p);
                    }
                }
            }
            if (found.Count == 0) break;
            foreach (var (f, p) in found) { skip.Add(f); fatal.Add(p); }
        }
        var loaded = result.Success ? [.. result.Database.Entries.Where(e => e.Type == "blueprint" && e.Mod == ModId).Select(e => e.Id).OrderBy(i => i, StringComparer.Ordinal)] : new List<string>();
        return new PlayerModLoad { Result = result, Problems = [.. fatal, .. warns], Loaded = loaded };
    }

    private static BlueprintProblem Problem(BlueprintEntry entry, BlueprintIssue i, bool fatal)
    {
        var loc = i.Location ?? entry.Location ?? new SourceLocation("", 0, 0);
        return new BlueprintProblem(loc.File, loc.Line, loc.Column, FieldOfCode(i.Code, entry, loc), i.Code, i.Message, fatal);
    }

    /// <summary>The blueprint field a checker code speaks of ("legend.unknown_piece" is the legend; "room.unreachable" is the rows).</summary>
    public static string FieldOfCode(string code, BlueprintEntry? entry = null, SourceLocation? at = null)
    {
        string head = code.Split('.')[0];
        switch (head)
        {
            case "legend": return "legend";
            case "rooms": return "rooms";
            case "room": return code == "room.unreachable" ? "rows" : "rooms";
            case "support": case "stairs": return "levels";
            case "rows": case "exterior": return "rows";
        }
        if (entry != null && at is { } l)
            foreach (var (k, v) in entry.Props) if (v.Line == l.Line) return k;
        return head;
    }

    private static string FieldOf(string message)
    {
        foreach (var f in new[] { "legend", "rows", "rooms", "levels", "fixtures", "id", "name", "type" })
            if (message.Contains("\"" + f + "\"", StringComparison.Ordinal) || message.Contains("'" + f + "'", StringComparison.Ordinal)) return f;
        return "";
    }

    /// <summary>The problems as lines of the load report ("file:line: field: cause").</summary>
    public static string Describe(IEnumerable<BlueprintProblem> problems)
    {
        var sb = new StringBuilder();
        foreach (var p in problems) sb.AppendLine(p.ToString());
        return sb.ToString().TrimEnd();
    }
}

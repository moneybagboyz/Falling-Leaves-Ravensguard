using System.Text;

namespace Ravensguard.Content;

/// <summary>What <see cref="ModValidator.Validate"/> found for one mod over the base game.</summary>
public sealed class ModValidation
{
    public required ModLoadResult Load { get; init; }
    public required string ModId { get; init; }
    /// <summary>Definitions the mod made that no earlier mod had.</summary>
    public int Added { get; init; }
    /// <summary>Definitions the mod replaced by id.</summary>
    public int Overrides { get; init; }
    public bool Ok => Load.Success;

    /// <summary>The readable report: every error and warning with file, line and column, the conflict list, then one summary line.</summary>
    public string ToText()
    {
        var sb = new StringBuilder();
        foreach (var i in Load.Report.Issues.OrderByDescending(i => i.Severity)) sb.AppendLine(i.ToString());
        var conflicts = Load.Database.ConflictReport();
        if (conflicts.Length > 0) { sb.AppendLine("Overrides (the later mod wins):"); sb.AppendLine(conflicts); }
        sb.Append(Ok
            ? $"OK: mod '{ModId}' loads over the base game: {Added} new, {Overrides} overridden, {Load.Report.Warnings.Count()} warning(s)."
            : $"FAILED: mod '{ModId}' has {Load.Report.Errors.Count()} error(s) ({Load.Report.Warnings.Count()} warning(s)).");
        return sb.ToString();
    }
}

/// <summary>P8-MD-1 (modding 3.1, <c>--validate-mod</c>): the loader and every content check on one mod folder, over the base game and any other mods it names.</summary>
public static class ModValidator
{
    /// <param name="baseDir">content/base.</param>
    /// <param name="modDir">The mod folder to check; it is loaded last.</param>
    /// <param name="otherMods">Mods loaded between the base game and this one (its dependencies).</param>
    public static ModValidation Validate(string baseDir, string modDir, IEnumerable<string>? otherMods = null, ContentVocabulary? vocabulary = null)
    {
        var folders = new List<string> { baseDir };
        if (otherMods != null) folders.AddRange(otherMods);
        folders.Add(modDir);
        var load = new ModLoader(ContentTypeRegistry.Default, vocabulary ?? BaseVocabulary.Create()).Load(folders); // no cache: a cached load has no warnings to show
        string id = load.Manifests.LastOrDefault()?.Id ?? "";
        if (id.Length == 0) id = Path.GetFileName(Path.TrimEndingDirectorySeparator(modDir));
        var db = load.Database;
        int overrides = db.Overrides.Count(o => o.NewMod == id);
        int added = db.Entries.Count(e => e.Mod == id) - overrides;
        return new ModValidation { Load = load, ModId = id, Added = Math.Max(0, added), Overrides = overrides };
    }
}

/// <summary>The condition and effect vocabulary as Markdown, made from <see cref="BaseVocabulary"/> so the guide cannot drift from it.</summary>
public static class VocabularyDoc
{
    public static string Markdown()
    {
        var sb = new StringBuilder();
        sb.AppendLine("Conditions (`{ \"id\": ... }` in a `conditions` list):").AppendLine();
        foreach (var c in BaseVocabulary.Conditions) sb.AppendLine($"- `{c}`");
        sb.AppendLine().AppendLine("Effects (`{ \"id\": ..., \"args\": { ... } }` in an `effects` list):").AppendLine();
        foreach (var e in BaseVocabulary.Effects) sb.AppendLine($"- `{e}`");
        sb.AppendLine().AppendLine("Closed argument values:").AppendLine();
        sb.AppendLine($"- `start_contract` argument `kind`: {string.Join(", ", BaseVocabulary.ContractKinds.Select(k => $"`{k}`"))}");
        return sb.ToString();
    }
}

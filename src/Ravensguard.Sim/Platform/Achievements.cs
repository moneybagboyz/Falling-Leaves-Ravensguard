using System.Text.Json;
using Ravensguard.Content;
using Ravensguard.Sim.Characters;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Endings;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Sites;

namespace Ravensguard.Sim.Platform;

/// <summary>
/// What the world shows that an achievement can ask about (release spec 3.2). A plain snapshot taken by <see cref="AchievementWatch.Take"/>: counts and id sets only, no engine types, nothing the
/// sim wrote after the fact. The chronicle counts hold only the types some achievement names.
/// </summary>
public sealed class AchievementFacts
{
    public int StepsDone { get; set; }
    public HashSet<string> AmbitionsDone { get; } = new(StringComparer.Ordinal);
    public int GreatDone { get; set; }
    public string EndingId { get; set; } = "";
    public Dictionary<string, int> Slain { get; } = new(StringComparer.Ordinal);
    public int SlainTotal { get; set; }
    public Dictionary<string, int> ChronicleCounts { get; } = new(StringComparer.Ordinal);
    /// <summary>The hero's ambition facts (coin, rank, battles won ...) for <c>condition</c> triggers; null when the caller has none (such an achievement then simply does not unlock yet).</summary>
    public AmbitionFacts? Ambition { get; set; }
}

/// <summary>
/// Reads the world for the achievements (release spec 3.2, D10). <b>Read only</b>: it never writes to the world, draws no number from any stream and takes no clock, so a run with achievements and a run
/// without are the same run (the golden hashes do not move). Like <see cref="Ravensguard.Sim.Codex.ManualWatch"/>, the game calls it now and then (a game day is plenty) at a barrier.
/// </summary>
public static class AchievementWatch
{
    /// <summary>The chronicle types the definitions ask about.</summary>
    public static HashSet<string> ChronicleTypesOf(IEnumerable<AchievementDef> defs)
    {
        var s = new HashSet<string>(StringComparer.Ordinal);
        foreach (var d in defs) if (d.Trigger.Kind == "chronicle" && d.Trigger.Id.Length > 0) s.Add(d.Trigger.Id);
        return s;
    }

    public static AchievementFacts Take(WorldState w, IReadOnlyCollection<AchievementDef> defs, AmbitionTree? tree, AmbitionFacts? ambition = null)
        => Take(defs, w.Hero, w.Chronicle, w.Ending, w.Sites, tree, ambition);

    public static AchievementFacts Take(IReadOnlyCollection<AchievementDef> defs, HeroRecord? hero, Chronicle? chronicle, EndingBook? ending, SiteBook? sites, AmbitionTree? tree, AmbitionFacts? ambition = null)
    {
        var f = new AchievementFacts { Ambition = ambition };
        if (hero != null)
        {
            foreach (var (id, _) in hero.AmbitionsDone) f.AmbitionsDone.Add(id);
            int steps = 0;
            foreach (var (id, _) in hero.AmbitionsDone) steps += tree?.Get(id)?.Steps.Count ?? 0;
            if (hero.AmbitionId.Length > 0 && !hero.IsDone(hero.AmbitionId)) steps += Math.Max(0, hero.Milestone);
            f.StepsDone = steps;
            if (hero.EndedAt != null && ending != null) f.EndingId = ending.EndingId;
        }
        if (ending != null && f.EndingId.Length == 0) f.EndingId = ending.EndingId;
        var types = ChronicleTypesOf(defs);
        if (chronicle != null)
        {
            // one pass: the entries are in append order, so the counts are the same however often this is called
            foreach (var e in chronicle.All)
            {
                if (types.Contains(e.TypeId)) f.ChronicleCounts[e.TypeId] = f.ChronicleCounts.GetValueOrDefault(e.TypeId) + 1;
                if (e.TypeId is "ambition_done" or "great_ambition_done" && e.Data.TryGetValue("ambition", out var amb) && amb.Length > 0) f.AmbitionsDone.Add(amb);
                if (e.TypeId == "great_ambition_done") f.GreatDone++;
                if (e.TypeId == "ending_taken" && f.EndingId.Length == 0 && e.Data.TryGetValue("ending", out var en)) f.EndingId = en;
            }
        }
        if (sites != null)
            lock (sites.Sync)
                foreach (var l in sites.Lairs.Values)
                    if (l.Met == LairMet.Slain) { f.Slain[l.Kind] = f.Slain.GetValueOrDefault(l.Kind) + 1; f.SlainTotal++; }
        return f;
    }
}

/// <summary>The rule of each trigger kind (release spec 3.2). Pure: the same facts give the same answer.</summary>
public static class AchievementRules
{
    public static bool Holds(AchievementDef d, AchievementFacts f)
    {
        var t = d.Trigger;
        int n = Math.Max(1, t.Count);
        switch (t.Kind)
        {
            case "ambition_steps": return f.StepsDone >= n;
            case "ambition_done": return f.AmbitionsDone.Contains(t.Id);
            case "ambitions_done": return f.AmbitionsDone.Count >= n;
            case "great_done": return f.GreatDone >= n;
            case "ending": return f.EndingId == t.Id;
            case "monster_slain": return f.Slain.GetValueOrDefault(t.Id) >= 1;
            case "monsters_slain": return f.SlainTotal >= n;
            case "chronicle": return f.ChronicleCounts.GetValueOrDefault(t.Id) >= n;
            case "condition": return f.Ambition != null && t.Conditions.Count > 0 && AmbitionRules.AllHold(t.Conditions, f.Ambition);
            default: return false;
        }
    }

    /// <summary>The ids the facts earn, in id order (the order an unlock list is shown and the order the platform is told).</summary>
    public static List<string> Earned(IEnumerable<AchievementDef> defs, AchievementFacts f)
        => defs.Where(d => Holds(d, f)).Select(d => d.Id).OrderBy(i => i, StringComparer.Ordinal).ToList();

    /// <summary>Everything wrong with the definitions (empty when sound): a kind not in the list, a missing id or an unknown condition, a category outside the list, a duplicate platform id.</summary>
    public static List<string> Problems(IEnumerable<AchievementDef> defs)
    {
        var bad = new List<string>();
        var platform = new HashSet<string>(StringComparer.Ordinal);
        foreach (var d in defs)
        {
            var t = d.Trigger;
            if (!d.Id.StartsWith("ach.", StringComparison.Ordinal)) bad.Add($"{d.Id}: an achievement id starts with 'ach.'");
            if (!AchievementKinds.Categories.Contains(d.Category)) bad.Add($"{d.Id}: category '{d.Category}' is not one of {string.Join(", ", AchievementKinds.Categories)}");
            if (!AchievementKinds.All.Contains(t.Kind)) { bad.Add($"{d.Id}: trigger kind '{t.Kind}' is unknown"); continue; }
            if (t.Kind is "ambition_done" or "ending" or "monster_slain" or "chronicle" && t.Id.Length == 0) bad.Add($"{d.Id}: trigger '{t.Kind}' needs an id");
            if (t.Kind == "ending" && !AmbitionTree.Endings.Contains(t.Id)) bad.Add($"{d.Id}: '{t.Id}' is not an ending");
            if (t.Kind == "condition")
            {
                if (t.Conditions.Count == 0) bad.Add($"{d.Id}: a condition trigger has no conditions");
                foreach (var c in t.Conditions) if (!AmbitionRules.Ruled.Contains(c.Id)) bad.Add($"{d.Id}: condition '{c.Id}' has no progress rule");
            }
            if (!platform.Add(d.PlatformName())) bad.Add($"{d.Id}: platform id {d.PlatformName()} is used twice");
        }
        return bad;
    }
}

/// <summary>One unlock: the game day it was earned on and whether the run was Ironman (a mark in the list, nothing more).</summary>
public sealed record AchievementUnlock(int Day, bool Ironman);

/// <summary>
/// The profile's earned achievements (release spec 3.2): sticky, kept across runs, in id order. They are derived from the world, so a save carries nothing of them and stays v8; this book is the profile's file
/// <c>achievements.json</c>.
/// </summary>
public sealed class AchievementBook
{
    private readonly SortedDictionary<string, AchievementUnlock> _rows = new(StringComparer.Ordinal);
    public IReadOnlyDictionary<string, AchievementUnlock> Rows => _rows;
    public int Count => _rows.Count;
    public bool Has(string id) => _rows.ContainsKey(id);

    /// <summary>Records the ids not yet earned; returns those, in id order (the new unlocks to announce and to tell the platform).</summary>
    public List<string> Apply(IEnumerable<string> earned, int day, bool ironman)
    {
        var fresh = new List<string>();
        foreach (var id in earned.OrderBy(i => i, StringComparer.Ordinal))
            if (_rows.TryAdd(id, new AchievementUnlock(day, ironman))) fresh.Add(id);
        return fresh;
    }

    public void Set(string id, AchievementUnlock u) => _rows[id] = u;
}

/// <summary>Reads and writes <c>profile/achievements.json</c>. A missing or damaged file is an empty book; a write goes to a temporary file first.</summary>
public sealed class AchievementStore(string profileDir)
{
    public const string FileName = "achievements.json";
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
    private sealed record Row(string Id, int Day, bool Ironman);
    private sealed record Doc(int Version, List<Row> Unlocked);

    private string FilePath => Path.Combine(profileDir, FileName);

    public AchievementBook Load()
    {
        var b = new AchievementBook();
        try
        {
            if (!File.Exists(FilePath)) return b;
            var doc = JsonSerializer.Deserialize<Doc>(File.ReadAllText(FilePath), Json);
            if (doc?.Unlocked != null) foreach (var r in doc.Unlocked) if (!string.IsNullOrEmpty(r.Id)) b.Set(r.Id, new AchievementUnlock(r.Day, r.Ironman));
        }
        catch (Exception) { /* a damaged file is an empty book: the world still earns them again */ }
        return b;
    }

    public void Save(AchievementBook book)
    {
        Directory.CreateDirectory(profileDir);
        var doc = new Doc(1, [.. book.Rows.Select(kv => new Row(kv.Key, kv.Value.Day, kv.Value.Ironman))]);
        string tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(doc, Json));
        File.Move(tmp, FilePath, true);
    }
}

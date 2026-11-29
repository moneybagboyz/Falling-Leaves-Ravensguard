using Ravensguard.Content;
using Ravensguard.Sim.Core;

namespace Ravensguard.Sim.Onboarding;

/// <summary>One link of a defeat's chain: a chronicle entry, the kind of cause behind it, the lesson line for that kind and the manual page the line links to.</summary>
public sealed record DefeatLink(EntityId Entry, string TypeId, CauseKind? Cause, string LessonKey, string CodexId);

/// <summary>
/// P8-CX-2 (codex spec 3.4, failure teaches v2): the cause chain a defeat screen shows. It starts at the newest chronicle entry that names the hero (or his household: <c>mine</c>), follows the first cause that
/// names an entry back, step by step, and keeps at most six links. A chain that is short is made up to three from the earlier entries that name the hero, newest first, so a defeat always has something to show.
/// Each link carries the lesson line of its cause kind (<c>content/base/codex/lessons.jsonc</c>) and the manual page the line links to. The result reads oldest first, the defeat last. Pure and integer: no
/// randomness, and the same chronicle gives the same chain.
/// </summary>
public static class DefeatChain
{
    public const int MinLinks = 3, MaxLinks = 6;
    /// <summary>The lesson row of a link whose entry has no cause, and of a cause kind a mod added with no row.</summary>
    public const string GeneralLesson = "Unknown";

    /// <summary>The lesson rows of a content database, by cause-kind name.</summary>
    public static IReadOnlyDictionary<string, DefeatLessonDef> Lessons(ContentDatabase db) => db.All<DefeatLessonDef>().ToDictionary(l => l.Cause, StringComparer.Ordinal);

    public static IReadOnlyList<DefeatLink> Build(Chronicle chronicle, IReadOnlySet<ulong> mine, IReadOnlyDictionary<string, DefeatLessonDef> lessons)
    {
        var all = chronicle.All;
        ChronicleEntry? start = null;
        for (int i = all.Count - 1; i >= 0; i--) { if (all[i].Subjects.Any(s => mine.Contains(s.Value))) { start = all[i]; break; } }
        if (start == null) return [];
        var chain = new List<ChronicleEntry> { start };
        var seen = new HashSet<ulong> { start.Id.Value };
        var cur = start;
        while (chain.Count < MaxLinks)
        {
            var up = cur.Causes.Where(c => c.EventId is { } id && id.Value != 0).Select(c => chronicle.Get(c.EventId!.Value)).FirstOrDefault(e => e != null && !seen.Contains(e.Id.Value));
            if (up == null) break;
            chain.Add(up); seen.Add(up.Id.Value); cur = up;
        }
        if (chain.Count < MinLinks)
        {
            // the hero's own earlier entries, newest first, until there are three
            for (int i = all.Count - 1; i >= 0 && chain.Count < MinLinks; i--)
            {
                var e = all[i];
                if (seen.Contains(e.Id.Value) || !e.Subjects.Any(s => mine.Contains(s.Value))) continue;
                chain.Add(e); seen.Add(e.Id.Value);
            }
        }
        var links = new List<DefeatLink>();
        for (int i = chain.Count - 1; i >= 0; i--)           // oldest first: the defeat is the last link
        {
            var e = chain[i];
            CauseKind? kind = e.Causes.Count > 0 ? e.Causes[0].Kind : null;                      // an entry with no cause gets the general line (the row of the kind no one wrote)
            var row = (kind is { } k ? lessons.GetValueOrDefault(k.ToString()) : null) ?? lessons.GetValueOrDefault(GeneralLesson);
            links.Add(new DefeatLink(e.Id, e.TypeId, kind, row?.TextKey() ?? "", row?.Codex ?? ""));
        }
        return links;
    }
}

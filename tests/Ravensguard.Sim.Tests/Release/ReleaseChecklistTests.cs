using System.Text.RegularExpressions;

namespace Ravensguard.Sim.Tests.Release;

/// <summary>
/// Phase 8 P8-RL-2 (spec 16): the checks of RL-7 (licences), RL-8 (requirements) and RL-10 (checklist) that a test can make.
/// RL-9 (a release-candidate save loads in 1.0 and re-saves byte-identical) needs the candidate and is done by hand (checklist 7.2).
/// </summary>
public class ReleaseChecklistTests
{
    /// <summary>Documents the RL-1 helper or the PF-1 run write; the checklist may name them before they exist. Empty this at the 1.0 tag.</summary>
    private static readonly HashSet<string> NotYetWritten = new(StringComparer.Ordinal)
    {
        "docs/release/builds.md",      // P8-RL-1
        "docs/perf/reference-pc.md",   // P8-PF-1, on the user's machine
    };

    private static string Root()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !Directory.Exists(Path.Combine(d.FullName, "src", "Ravensguard.Sim"))) d = d.Parent;
        return d?.FullName ?? throw new InvalidOperationException("repository root not found");
    }

    private static string Read(string rel) => File.ReadAllText(Path.Combine(Root(), rel.Replace('/', Path.DirectorySeparatorChar)));

    private static IEnumerable<string> NamedPaths(string text) =>
        Regex.Matches(text, "`((?:docs|src|tests|tools|art|mods|content)/[A-Za-z0-9_./\\-]+\\.[A-Za-z0-9]+|THIRD_PARTY\\.md)`")
            .Select(m => m.Groups[1].Value).Distinct();

    [Fact]
    public void Checklist_EveryDocItNamesExists()
    {
        string text = Read("docs/release/checklist.md");
        var named = NamedPaths(text).ToList();
        Assert.Contains("docs/release/store-page.md", named);
        Assert.Contains("docs/release/requirements.md", named);
        Assert.Contains("docs/release/assets.md", named);
        Assert.Contains("docs/release/builds.md", named);
        Assert.Contains("THIRD_PARTY.md", named);
        var missing = named.Where(p => !NotYetWritten.Contains(p) && !File.Exists(Path.Combine(Root(), p))).ToList();
        Assert.True(missing.Count == 0, "the checklist names files that do not exist: " + string.Join(", ", missing));
        // Every other release doc names only files that exist or are pending.
        foreach (var doc in new[] { "store-page.md", "requirements.md", "assets.md" })
        {
            var gone = NamedPaths(Read("docs/release/" + doc)).Where(p => !NotYetWritten.Contains(p) && !File.Exists(Path.Combine(Root(), p))).ToList();
            Assert.True(gone.Count == 0, doc + " names files that do not exist: " + string.Join(", ", gone));
        }
    }

    [Fact]
    public void Checklist_NamesEveryGateItem_RL1ToRL10()
    {
        string text = Read("docs/release/checklist.md");
        for (int i = 1; i <= 10; i++)
            Assert.True(Regex.IsMatch(text, $@"\| RL-{i} \|"), $"the gate map has no row for RL-{i}");
        // Also the four things the page rules ask for.
        foreach (var must in new[] { "OV-1 to OV-9", "string freeze", "THIRD_PARTY.md", "coming soon", "Steam Cloud", "always send", "SaveMigrator", "Controller and Steam Deck", "C# script mods" })
            Assert.Contains(must, text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Checklist_RL10_EveryTickedItemHasItsDate_AndNoUntickedAtATag()
    {
        string text = Read("docs/release/checklist.md");
        var items = Regex.Matches(text, @"^- \[(?<t>[ x])\] (?<id>R\d+\.\d+) (?<rest>.*)$", RegexOptions.Multiline).ToList();
        Assert.True(items.Count >= 60, "the checklist lost items: " + items.Count);
        var ids = items.Select(m => m.Groups["id"].Value).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        foreach (var m in items.Where(m => m.Groups["t"].Value == "x"))
            Assert.True(Regex.IsMatch(m.Groups["rest"].Value, @"\(\d{4}-\d{2}-\d{2}\)\s*$"), m.Groups["id"].Value + " is ticked without a date");
        // At the tag (the environment names it) nothing may stay unticked unless struck through with a reason.
        if (Environment.GetEnvironmentVariable("FL_RELEASE_TAG") == "1")
        {
            var open = items.Where(m => m.Groups["t"].Value == " " && !m.Groups["rest"].Value.StartsWith("~~")).Select(m => m.Groups["id"].Value).ToList();
            Assert.True(open.Count == 0, "unticked at the tag: " + string.Join(", ", open));
            Assert.True(NotYetWritten.All(p => File.Exists(Path.Combine(Root(), p))), "documents still pending at the tag");
        }
    }

    [Fact]
    public void Licences_RL7_EveryBundledFontPackageAndArtFileHasARow()
    {
        string root = Root();
        string tp = Read("THIRD_PARTY.md");
        var tbd = tp.Split('\n').Where(l => l.StartsWith("|") && l.Contains("TBD")).ToList(); // the Steamworks row is the one named gap until P8-RL-1 chooses the binding
        Assert.True(tbd.Count == 0 || (tbd.Count == 1 && tbd[0].Contains("Steamworks")), "rows still TBD: " + string.Join(" / ", tbd));
        foreach (var f in Directory.EnumerateFiles(Path.Combine(root, "src", "Ravensguard.Game", "assets", "fonts"), "*.*").Where(f => !f.EndsWith(".import")))
        {
            string rel = "src/Ravensguard.Game/assets/fonts/" + Path.GetFileName(f);
            Assert.True(tp.Contains("`" + rel + "`"), "no THIRD_PARTY.md row for " + rel);
        }
        foreach (var proj in new[] { "src/Ravensguard.Game/Ravensguard.Game.csproj", "src/Ravensguard.Sim/Ravensguard.Sim.csproj", "src/Ravensguard.Content/Ravensguard.Content.csproj" })
            foreach (Match m in Regex.Matches(Read(proj), "<PackageReference Include=\"([^\"]+)\""))
                Assert.True(tp.Contains("`" + m.Groups[1].Value + "`"), "no THIRD_PARTY.md row for package " + m.Groups[1].Value);
        foreach (var f in Directory.EnumerateFiles(Path.Combine(root, "src", "Ravensguard.Game", "assets"), "*.png", SearchOption.AllDirectories))
        {
            string stem = Path.GetFileNameWithoutExtension(f).Split('_')[0];
            Assert.True(tp.Contains(stem), "no THIRD_PARTY.md row for art file " + Path.GetFileName(f));
        }
        // Audio files carry their own table (AU-8); THIRD_PARTY.md must point at it.
        Assert.Contains("THIRD_PARTY_AUDIO.md", tp);
        string audioDir = Path.Combine(root, "src", "Ravensguard.Game", "assets", "audio");
        string audioList = File.ReadAllText(Path.Combine(audioDir, "THIRD_PARTY_AUDIO.md"));
        foreach (var f in Directory.EnumerateFiles(audioDir, "*.*", SearchOption.AllDirectories).Where(f => f.EndsWith(".ogg") || f.EndsWith(".wav") || f.EndsWith(".mp3")))
            Assert.True(audioList.Contains(Path.GetRelativePath(audioDir, f).Replace('\\', '/')), "no audio row for " + f);
    }

    [Fact]
    public void Requirements_RL8_NoNumberIsCalledMeasuredBeforeTheReferenceFileExists()
    {
        string req = Read("docs/release/requirements.md");
        foreach (var row in new[] { "OS", "CPU", "Memory", "Graphics", "Storage", "Input" })
            Assert.Contains("| " + row + " |", req);
        bool measuredClaimed = Regex.IsMatch(req, @"\|\s*measured\b[^|]*\|", RegexOptions.IgnoreCase);
        bool refExists = File.Exists(Path.Combine(Root(), "docs", "perf", "reference-pc.md"));
        Assert.True(!measuredClaimed || refExists, "a requirements row says measured but docs/perf/reference-pc.md does not exist");
        // The recommended line is the plan's reference PC.
        Assert.Contains("RTX 3060", req);
        Assert.Contains("16 GB", req);
        Assert.Contains("6 cores", req);
    }
}

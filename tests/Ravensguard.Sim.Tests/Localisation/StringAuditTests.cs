using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Dialogue;
using Ravensguard.Sim.Endings;
using Ravensguard.Sim.Tests.Dialogue;
using Ravensguard.Sim.Trade;
using Xunit;
using Xunit.Abstractions;

namespace Ravensguard.Sim.Tests.Localisation;

/// <summary>
/// The text the audit reads: en.csv in file order, the families table, and every source file of the game, the sim and the content, with whole-line comments taken out (a key that is only named in a comment is not used).
/// </summary>
internal static class StringCorpus
{
    public static readonly string Root = TalkKit.Root();
    public static readonly string Loc = Path.Combine(Root, "src", "Ravensguard.Game", "localization");
    public static readonly string Audit = Path.Combine(Loc, "audit");

    public static readonly string EnText = File.ReadAllText(Path.Combine(Loc, "en.csv"), Encoding.UTF8);
    public static readonly List<List<string>> RawRows = [.. EnCsv.Rows(EnText)];
    public static readonly List<(string Key, string Text)> Rows = [.. RawRows.Skip(1).Where(r => r.Count >= 2).Select(r => (r[0], r[1]))];
    public static readonly Dictionary<string, string> En = Rows.GroupBy(r => r.Key).ToDictionary(g => g.Key, g => g.First().Text, StringComparer.Ordinal);
    public static readonly List<StringFamily> Families = StringFamilies.Parse(File.ReadAllText(Path.Combine(Audit, "families.csv"), Encoding.UTF8));

    static readonly Regex LineComment = new(@"(?m)^\s*//.*$", RegexOptions.Compiled);
    static IEnumerable<string> Under(string rel, string pattern) =>
        Directory.EnumerateFiles(Path.Combine(Root, rel), pattern, SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar) && !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && !f.Contains(Path.DirectorySeparatorChar + ".godot" + Path.DirectorySeparatorChar));

    /// <summary>Every .cs file of the game, the sim and the content library: path relative to the repository (forward slashes) and its text without whole-line comments.</summary>
    public static readonly List<(string Path, string Text)> Code = [.. new[] { "Game", "Sim", "Content" }
        .SelectMany(p => Under(Path.Combine("src", "Ravensguard." + p), "*.cs"))
        .Select(f => (Path.GetRelativePath(Root, f).Replace('\\', '/'), LineComment.Replace(File.ReadAllText(f, Encoding.UTF8), "")))];

    /// <summary>The content library (jsonc), the scenes and the scripts of the game.</summary>
    public static readonly List<(string Path, string Text)> Data = [.. Under("content", "*.json*").Concat(Under(Path.Combine("src", "Ravensguard.Game"), "*.tscn")).Concat(Under(Path.Combine("src", "Ravensguard.Game"), "*.gd"))
        .Select(f => (Path.GetRelativePath(Root, f).Replace('\\', '/'), LineComment.Replace(File.ReadAllText(f, Encoding.UTF8), "")))];

    static readonly Regex Word = new(@"[A-Za-z0-9_]+", RegexOptions.Compiled);
    public static readonly HashSet<string> Tokens = BuildTokens();
    /// <summary>Every identifier or word of the sources, lower-case with the underscores out ("GuardingTired", "guarding_tired" and "guardingtired" are one).</summary>
    public static readonly HashSet<string> Norm = [.. Tokens.Select(t => t.ToLowerInvariant().Replace("_", ""))];
    static HashSet<string> BuildTokens()
    {
        var h = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (_, t) in Code) foreach (Match m in Word.Matches(t)) h.Add(m.Value);
        foreach (var (_, t) in Data) foreach (Match m in Word.Matches(t)) h.Add(m.Value);
        return h;
    }

    static readonly Regex[] DynamicForms =
    [
        new("\"([A-Za-z0-9_]{2,}_)(?:\"|\\{)", RegexOptions.Compiled),            // "wm_why_" and $"wm_why_{x}"
        new("\"([A-Za-z0-9_]{2,}_?)\" ?\\+", RegexOptions.Compiled),               // "wm_why_" + x
        new("\\$\"([A-Za-z0-9_]{2,})\\{", RegexOptions.Compiled),                  // $"ex_{x}"
    ];

    /// <summary>The literal beginnings of keys the code builds at run time (a literal that ends in an underscore and is followed by a variable).</summary>
    public static readonly HashSet<string> DynamicPrefixes = BuildDynamic();
    static HashSet<string> BuildDynamic()
    {
        var h = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (_, t) in Code.Concat(Data)) foreach (var re in DynamicForms) foreach (Match m in re.Matches(t)) h.Add(m.Groups[1].Value);
        return h;
    }

    /// <summary>Visible length of a row's longest line, a placeholder counted as six characters.</summary>
    public static int VisibleLen(string text) => Regex.Replace(text, @"\{[^{}]*\}", "123456").Split('\n').Max(l => l.Length);
    public static int LongestWord(string text) => Regex.Replace(text, @"\{[^{}]*\}", "123456").Split([' ', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(w => w.Length).DefaultIfEmpty(0).Max();
}

/// <summary>
/// P8-LC-1 (localisation 3.1, 5): the string audit and freeze. LC-1 no unkeyed player-facing string outside an allowed list; LC-2 every family within its budget or with a logged reason; LC-3 the pseudo-locale (the
/// game's own pass runs it at 960 x 540: <c>-- --smoke --locale xx</c>); LC-4 every row has a translator note and a pixel limit; and the freeze rule (a changed row needs a logged reason).
/// </summary>
public class StringAuditTests(ITestOutputHelper output)
{
    static readonly string[] AllowedEmpty = ["ENC_TRADE_OPEN", "ENC_TALK_OPEN"];

    // ------------------------------------------------------------------ the table itself

    [Fact]
    public void Csv_TwoFieldsEachRow_NoDuplicateKeys_AllKeysBeforeTheFlBlock()
    {
        var raw = StringCorpus.RawRows;
        Assert.Equal(["keys", "en"], raw[0]);
        var wrong = raw.Select((r, i) => (r, i)).Where(x => x.r.Count != 2).Select(x => $"row {x.i + 1} ({(x.r.Count > 0 ? x.r[0] : "")}) has {x.r.Count} fields (an unquoted comma?)").ToList();
        Assert.True(wrong.Count == 0, string.Join("; ", wrong.Take(5)));
        var dup = StringCorpus.Rows.GroupBy(r => r.Key, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.True(dup.Count == 0, "keys twice: " + string.Join(", ", dup.Take(8)));
        var fold = StringCorpus.Rows.GroupBy(r => r.Key, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => string.Join("/", g.Select(x => x.Key))).ToList();
        Assert.True(fold.Count == 0, "keys that differ only in case: " + string.Join(", ", fold.Take(8)));
        // the fl_ block (the flavour rows, generated) is last: a new key goes before its first line
        int firstFl = StringCorpus.Rows.FindIndex(r => r.Key.StartsWith("fl_", StringComparison.Ordinal));
        var late = StringCorpus.Rows.Skip(firstFl).Where(r => !r.Key.StartsWith("fl_", StringComparison.Ordinal)).Select(r => r.Key).ToList();
        Assert.True(late.Count == 0, "keys after the first fl_ line (they go before it): " + string.Join(", ", late.Take(8)));
        var empty = StringCorpus.Rows.Where(r => r.Text.Trim().Length == 0 && !AllowedEmpty.Contains(r.Key)).Select(r => r.Key).ToList();
        Assert.True(empty.Count == 0, "empty rows: " + string.Join(", ", empty.Take(8)));
        var ctl = StringCorpus.Rows.Where(r => r.Text.Any(c => c < ' ' && c != '\n')).Select(r => r.Key).ToList();
        Assert.True(ctl.Count == 0, "control characters in: " + string.Join(", ", ctl.Take(8)));
        var braces = StringCorpus.Rows.Where(r => !StringTokens.Balanced(r.Text)).Select(r => r.Key).ToList();
        Assert.True(braces.Count == 0, "unbalanced braces in: " + string.Join(", ", braces.Take(8)));
        var mixed = StringCorpus.Rows.Where(r => StringTokens.ArgCount(r.Text) > 0 && StringTokens.Names(r.Text).Count > 0).Select(r => r.Key).ToList();
        Assert.True(mixed.Count == 0, "rows that mix {0} and {name} placeholders: " + string.Join(", ", mixed.Take(8)));
    }

    // ------------------------------------------------------------------ LC-1: no key missing, none unused, no English at the sinks

    /// <summary>Event and type ids that begin like a family's keys but are not keys (the code names them as ids).</summary>
    static readonly HashSet<string> NotKeys = new(StringComparer.Ordinal)
    {
        "bees_seen", "contest_announced", "contest_seen", "contest_won", "defeat_lesson", "in_combat", "in_fight", "plague_begins", "plague_ends", "plague_quarantine", "plague_seen", "plague_settlement", "plague_spreads",
        "ru_term_contested", "ru_term_fee", "ru_term_none", "ru_term_opinion", "ru_term_other_realm", "ru_term_standing", "ui_accept", "ui_down", "ui_left", "ui_right", "ui_up",
    };

    [Fact]
    public void LC1_EveryKeyTheCodeAndTheContentNameIsInEnCsv()
    {
        var en = StringCorpus.En;
        var missing = new SortedDictionary<string, string>(StringComparer.Ordinal);
        // (a) the keys a screen asks for by name
        var call = new Regex(@"\b(?:L\.T|L\.F|HeroText\.Of)\(\s*""([A-Za-z][A-Za-z0-9_]*)""", RegexOptions.Compiled);
        foreach (var (path, text) in StringCorpus.Code)
            foreach (Match m in call.Matches(text)) if (!en.ContainsKey(m.Groups[1].Value) && !m.Groups[1].Value.EndsWith('_')) missing[m.Groups[1].Value] = path;
        // (b) any literal that begins like a family's keys (the sim names its keys in strings: chronicle rows, desk lines, notes)
        var lit = new Regex(@"""([A-Za-z][A-Za-z0-9_]*)""", RegexOptions.Compiled);
        foreach (var (path, text) in StringCorpus.Code)
        {
            if (path.Contains("/Debug/") || path.EndsWith("SelfTest.cs", StringComparison.Ordinal)) continue;
            foreach (Match m in lit.Matches(text))
            {
                string s = m.Groups[1].Value;
                if (s.EndsWith('_') || en.ContainsKey(s) || NotKeys.Contains(s)) continue;
                if (StringCorpus.Families.Any(f => s.StartsWith(f.Prefix, StringComparison.Ordinal))) missing.TryAdd(s, path);
            }
        }
        // (c) the content: the fields that hold a key
        var field = new Regex(@"""(?:text_key|note_key|key|text|slain_key|caption)""\s*:\s*""([^""]+)""", RegexOptions.Compiled);
        var arr = new Regex(@"""note_keys""\s*:\s*\[([^\]]*)\]", RegexOptions.Compiled);
        foreach (var (path, text) in StringCorpus.Data.Where(d => d.Path.Contains(".json", StringComparison.Ordinal)))
        {
            foreach (Match m in field.Matches(text)) if (!en.ContainsKey(m.Groups[1].Value)) missing.TryAdd(m.Groups[1].Value, path);
            foreach (Match a in arr.Matches(text)) foreach (Match q in Regex.Matches(a.Groups[1].Value, "\"([^\"]+)\"")) if (!en.ContainsKey(q.Groups[1].Value)) missing.TryAdd(q.Groups[1].Value, path);
        }
        Assert.True(missing.Count == 0, "keys named in code or content with no row in en.csv: " + string.Join(", ", missing.Take(12).Select(kv => kv.Key + " (" + kv.Value + ")")));
    }

    /// <summary>Rows whose key the code builds from a compass word or an id it spells out in pieces, or whose producer is still to come. Each has its reason.</summary>
    static readonly Dictionary<string, string> BuiltInPieces = new(StringComparer.Ordinal)
    {
        ["ct_dir_north-east"] = "the compass word is built as \"north\" + \"-\" + \"east\"", ["ct_dir_north-west"] = "same", ["ct_dir_south-east"] = "same", ["ct_dir_south-west"] = "same",
        ["REPORT_CAT_I_DID_NOT_UNDERSTAND_WHY"] = "the category id \"I did not understand why\" is upper-cased with its spaces made underscores",
        ["chl_v_about_a_failed_harvest"] = "the data word \"a failed harvest\" of a word_reached entry is made a row key by ChronicleLegacyText.Slug (spaces become underscores)",
        ["chl_v_about_grain_at_famine_prices"] = "the data word \"grain at famine prices\" of a word_reached entry is made a row key by ChronicleLegacyText.Slug (spaces become underscores)",
        ["chl_v_about_a_lost_caravan"] = "the data word \"a lost caravan\" of a word_reached entry is made a row key by ChronicleLegacyText.Slug (spaces become underscores)",
        ["ru_occasion_knighting"] = "one of the overlord's three occasions (RuleDues.CallAid); no screen offers it yet",
    };

    static bool CodeNames(string key)
    {
        if (StringCorpus.Tokens.Contains(key)) return true;
        // a key the code builds: a literal start ("wm_why_") followed by a variable, and the rest of the key is a word the sources know (an enum member, an id, a kind)
        string? best = null;
        foreach (var p in StringCorpus.DynamicPrefixes) if (key.StartsWith(p, StringComparison.Ordinal) && (best == null || p.Length > best.Length)) best = p;
        if (best == null) return false;
        var segs = key[best.Length..].Split('_');
        for (int drop = 0; drop <= 2 && drop < segs.Length; drop++)
            if (StringCorpus.Norm.Contains(string.Concat(segs.Skip(drop)).ToLowerInvariant())) return true;
        return false;
    }

    static readonly Lazy<HashSet<string>> FlavourKeys = new(() =>
    {
        // the flavour rows are generated from the ids of content/base/combat/flavour: fl_<id with dots as underscores>
        var h = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (path, text) in StringCorpus.Data.Where(d => d.Path.StartsWith("content/base/combat/flavour/", StringComparison.Ordinal)))
            foreach (Match m in Regex.Matches(text, "\"id\"\\s*:\\s*\"([^\"]+)\"")) h.Add("fl_" + m.Groups[1].Value.Replace('.', '_'));
        return h;
    });

    [Fact]
    public void LC1_NoRowIsUnused()
    {
        var unused = StringCorpus.Rows.Select(r => r.Key).Where(k => !CodeNames(k) && !FlavourKeys.Value.Contains(k) && !BuiltInPieces.ContainsKey(k)).ToList();
        Assert.True(unused.Count == 0, unused.Count + " rows no code or content names (delete them, or name how the code builds them): " + string.Join(", ", unused.Take(20)));
        // the allowed list is not stale: each entry is a row
        foreach (var k in BuiltInPieces.Keys) Assert.True(StringCorpus.En.ContainsKey(k), k + " is on the allowed list but is not a row");
    }

    /// <summary>Keys the code builds from an enum member (prefix + the member's name): each member has its row. A member with no row shows the key itself on the screen.</summary>
    [Theory]
    [InlineData("CONTEXT_", "InputContext", "upper")]
    [InlineData("SLOT_", "EquipSlot", "upper")]
    [InlineData("SURFACE_", "Surface", "upper")]
    [InlineData("SEASON_", "Season", "upper")]
    [InlineData("wm_why_", "WatchReason", "snake")]
    public void LC1_EveryMemberOfAnEnumTheCodeKeysHasARow(string prefix, string enumName, string style)
    {
        var m = StringCorpus.Code.Select(c => Regex.Match(c.Text, @"enum\s+" + enumName + @"\b[^{]*\{([^}]*)\}")).First(x => x.Success);
        var members = Regex.Replace(m.Groups[1].Value, @"/\*.*?\*/", "", RegexOptions.Singleline).Split(',').Select(s => s.Trim().Split('=')[0].Trim()).Where(s => s.Length > 0 && !(prefix == "wm_why_" && s == "None")).ToList();       // the hud shows no why-line for None
        Assert.True(members.Count > 3, enumName);
        var missing = members.Select(s => prefix + (style == "upper" ? s.ToUpperInvariant() : Regex.Replace(s, "(?<=[a-z0-9])(?=[A-Z])", "_").ToLowerInvariant())).Where(k => !StringCorpus.En.ContainsKey(k)).ToList();
        Assert.True(missing.Count == 0, enumName + " members with no row: " + string.Join(", ", missing));
    }

    /// <summary>Where English may be written in a Game file: developer tools and fixtures, which a debug build alone reaches or which are not shown to a player.</summary>
    static bool DevOnly(string path) =>
        path.Contains("/Debug/") || path.Contains("/Spikes/") || path.Contains("/Tools/BlueprintEditor/") || path.EndsWith("Demo.cs", StringComparison.Ordinal) || path.EndsWith("CrowdBench.cs", StringComparison.Ordinal)
        || path.EndsWith("SimInspector.cs", StringComparison.Ordinal) || path.Contains(".Debug.cs") || path.EndsWith("DevConsole.cs", StringComparison.Ordinal);

    [Fact]
    public void LC1_NoHardCodedEnglishAtAScreenSink()
    {
        // a literal given straight to a control's text, a toast, a title or a list, with an English word in it; and a capitalised word returned from a switch arm (the mouse button names once were)
        var sink = new Regex(@"(?:\bText|\bTooltipText|\bPlaceholderText|\bTitle|\bShowToast|\bToast|\bAddItem|\bShowModal|\bSay)\s*(?:=|\()\s*\$?""((?:[^""\\]|\\.)*)""", RegexOptions.Compiled);
        var arm = new Regex(@"=>\s*""([A-Z][a-z]{2,}(?: [A-Za-z]+)*)""", RegexOptions.Compiled);
        var bad = new List<string>();
        foreach (var (path, text) in StringCorpus.Code.Where(c => c.Path.StartsWith("src/Ravensguard.Game/", StringComparison.Ordinal) && !DevOnly(c.Path)))
        {
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                foreach (Match m in sink.Matches(lines[i]))
                {
                    string s = m.Groups[1].Value;
                    if (s.Count(c => c == '{') != s.Count(c => c == '}')) continue;                  // an interpolation with a quote inside: not read here
                    string body = Regex.Replace(s, @"\{[^{}]*\}", "");
                    if (Regex.IsMatch(body, @"^[a-z0-9_.]+$") || !Regex.IsMatch(body, @"[A-Za-z]{3,}")) continue;   // an id, a symbol, a number
                    if (Regex.IsMatch(body, @"[A-Za-z]{3,} [A-Za-z]{2,}") || Regex.IsMatch(body, @"^[A-Z][a-z]{3,}")) bad.Add($"{path}:{i + 1} \"{s}\"");
                }
                foreach (Match m in arm.Matches(lines[i])) bad.Add($"{path}:{i + 1} => \"{m.Groups[1].Value}\"");
            }
        }
        Assert.True(bad.Count == 0, "English written in code where the player reads it (make it a row):\n" + string.Join("\n", bad.Take(15)));
    }

    // ------------------------------------------------------------------ LC-1: placeholders match their callers

    [Fact]
    public void LC1_PlaceholdersMatchTheCallsThatFillThem()
    {
        var en = StringCorpus.En;
        var bad = new List<string>();
        // a row read plain (L.T) with a numbered placeholder shows "{0}" to the player; two sites format by hand
        var plain = new Regex(@"\bL\.T\(\s*""([A-Za-z][A-Za-z0-9_]*)""\s*\)", RegexOptions.Compiled);
        var handFormatted = new HashSet<string> { "bcmd_ov_captain_on", "STREET_HINTS" };
        foreach (var (path, text) in StringCorpus.Code.Where(c => c.Path.StartsWith("src/Ravensguard.Game/", StringComparison.Ordinal)))
            foreach (Match m in plain.Matches(text))
                if (en.TryGetValue(m.Groups[1].Value, out var row) && StringTokens.ArgCount(row) > 0 && !handFormatted.Contains(m.Groups[1].Value)) bad.Add($"{path}: L.T(\"{m.Groups[1].Value}\") shows {{0}} unfilled");
        // L.F with fewer arguments than the row has placeholders throws at run time
        var call = new Regex(@"\bL\.F\(\s*""([A-Za-z][A-Za-z0-9_]*)""", RegexOptions.Compiled);
        foreach (var (path, text) in StringCorpus.Code.Where(c => c.Path.StartsWith("src/Ravensguard.Game/", StringComparison.Ordinal)))
            foreach (Match m in call.Matches(text))
            {
                if (!en.TryGetValue(m.Groups[1].Value, out var row)) continue;
                int? n = ArgsAfter(text, m.Index + m.Length);
                if (n is { } given && given < StringTokens.ArgCount(row)) bad.Add($"{path}: L.F(\"{m.Groups[1].Value}\") has {given} arguments for {StringTokens.ArgCount(row)} placeholders");
            }
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(15)));
    }

    /// <summary>The number of arguments after the key of a call (the text starts just after the key's closing quote); null when a spread or an array makes it unknowable.</summary>
    static int? ArgsAfter(string s, int i)
    {
        int depth = 0, args = 0; bool any = false, str = false, verb = false, esc = false;
        for (; i < s.Length; i++)
        {
            char c = s[i];
            if (str)
            {
                if (verb) { if (c == '"') { if (i + 1 < s.Length && s[i + 1] == '"') i++; else str = false; } }
                else if (esc) esc = false; else if (c == '\\') esc = true; else if (c == '"') str = false;
                continue;
            }
            if (c == '"') { str = true; verb = i > 0 && s[i - 1] == '@'; any = true; continue; }
            if (c == '\'') { i = s.IndexOf('\'', i + (s[i + 1] == '\\' ? 3 : 2)); any = true; if (i < 0) return null; continue; }
            if (c is '(' or '[' or '{') { depth++; any = true; continue; }
            if (c is ')' or ']' or '}')
            {
                if (depth == 0) return any ? args + 1 : args;
                depth--; continue;
            }
            if (c == ',' && depth == 0) { args++; any = false; continue; }
            if (!char.IsWhiteSpace(c)) any = true;
            if (depth == 0 && any && (s.AsSpan(i).StartsWith("..") || s.AsSpan(i).StartsWith("params"))) return null;
        }
        return null;
    }

    // ------------------------------------------------------------------ LC-2: families and budgets

    [Fact]
    public void LC2_EveryRowIsInAFamily_WithinItsBudget()
    {
        var fams = StringCorpus.Families;
        Assert.Equal(fams.Count, fams.Select(f => f.Prefix).Distinct().Count());
        foreach (var f in fams)
        {
            Assert.True(StringFamilies.KindLimits.TryGetValue(f.Kind, out var lim), f.Prefix + ": unknown kind " + f.Kind);
            Assert.True(f.MaxPx == lim, f.Prefix + ": max_px " + f.MaxPx + " is not the " + f.Kind + " limit " + lim);
            Assert.False(string.IsNullOrWhiteSpace(f.Where), f.Prefix + " says nothing of where it shows");
        }
        var count = new Dictionary<string, int>(StringComparer.Ordinal);
        var orphans = new List<string>();
        foreach (var (key, _) in StringCorpus.Rows)
        {
            var f = StringFamilies.Match(fams, key);
            if (f == null) { orphans.Add(key); continue; }
            count[f.Prefix] = count.GetValueOrDefault(f.Prefix) + 1;
        }
        Assert.True(orphans.Count == 0, "rows in no family (add the prefix to localization/audit/families.csv): " + string.Join(", ", orphans.Take(8)));
        var over = new List<string>(); var slack = new List<string>(); var empty = new List<string>();
        foreach (var f in fams)
        {
            int n = count.GetValueOrDefault(f.Prefix);
            if (n == 0) empty.Add(f.Prefix);
            if (n > f.Budget) over.Add($"{f.Prefix} holds {n} rows, budget {f.Budget}");
            if (f.Budget - n > Math.Max(3, f.Budget / 33)) slack.Add($"{f.Prefix} budget {f.Budget} for {n} rows");
        }
        Assert.True(over.Count == 0, "over budget (raise the budget in families.csv with a reason in its reason column): " + string.Join("; ", over));
        Assert.True(slack.Count == 0, "budget well above the rows (lower it, so rows cannot creep in): " + string.Join("; ", slack));
        Assert.True(empty.Count == 0, "families with no rows: " + string.Join(", ", empty));
    }

    [Fact]
    public void LC2_TheWatchFamilyIsCutToFortyOrKeepsALoggedReason()
    {
        var wm = StringCorpus.Families.Single(f => f.Prefix == "wm_");
        Assert.True(wm.Budget <= 40 || wm.Reason.Length >= 40, "wm_ is over 40 rows with no reason");
        int n = StringCorpus.Rows.Count(r => r.Key.StartsWith("wm_", StringComparison.Ordinal));
        output.WriteLine($"wm_: {n} rows (budget {wm.Budget}; was about 95 at the audit's start): {wm.Reason}");
        Assert.True(n < 95, "the watch family is still the 95 rows it started with");
    }

    // ------------------------------------------------------------------ LC-4: a translator note and a pixel limit for every row

    /// <summary>The translator's note of a row: where it shows, its tokens, and its limit.</summary>
    public static string Note(string key, string text)
    {
        var f = StringFamilies.Match(StringCorpus.Families, key)!;
        string tokens = StringTokens.Note(text);
        string limit = StringFamilies.IsOneLine(f.Kind) ? $"one line, at most {f.MaxPx} px" : $"wraps in {f.MaxPx} px";
        return f.Where + (tokens.Length > 0 ? " Tokens: " + tokens + "." : "") + " " + limit + " at 1x.";
    }

    [Fact]
    public void LC4_EveryRowHasANoteAndAPixelLimit_AndFitsIt()
    {
        var bad = new List<string>(); int oneLine = 0, wrapping = 0;
        foreach (var (key, text) in StringCorpus.Rows)
        {
            var f = StringFamilies.Match(StringCorpus.Families, key);
            if (f == null) { bad.Add(key + ": no family"); continue; }
            Assert.True(Note(key, text).Length > 20 && f.MaxPx > 0);
            if (StringFamilies.IsOneLine(f.Kind))
            {
                oneLine++;
                if (StringCorpus.VisibleLen(text) * StringFamilies.PxPerChar > f.MaxPx) bad.Add($"{key}: about {StringCorpus.VisibleLen(text) * StringFamilies.PxPerChar} px for a {f.Kind} of {f.MaxPx}");
            }
            else
            {
                wrapping++;
                if (StringCorpus.LongestWord(text) * StringFamilies.PxPerChar > f.MaxPx) bad.Add($"{key}: a word wider than the {f.MaxPx} px column");
            }
        }
        output.WriteLine($"{StringCorpus.Rows.Count} rows: {oneLine} on one line, {wrapping} wrapping; example: {Note("wm_odds", StringCorpus.En["wm_odds"])}");
        Assert.True(bad.Count == 0, bad.Count + " rows outside their family's limit (shorten, or move the family to a wider kind with a reason): " + string.Join(" | ", bad.Take(10)));
    }

    // ------------------------------------------------------------------ LC-3: the pseudo-locale

    [Fact]
    public void LC3_Pseudo_EveryRowExpandsAndStillFills()
    {
        var bad = new List<string>(); long english = 0, pseudo = 0;
        foreach (var (key, text) in StringCorpus.Rows)
        {
            string p = PseudoLocale.Expand(text);
            if (p == text) { if (Regex.IsMatch(PseudoLocale.Visible(text), "[A-Za-z]")) bad.Add(key + ": not changed"); continue; }
            // the same placeholders, selects, escapes and tags, in the same order
            if (!PseudoLocale.Spans(p).SequenceEqual(PseudoLocale.Spans(text))) { bad.Add(key + ": placeholders differ"); continue; }
            // no ASCII letter left outside them (a letter left is English a translator would be asked to read)
            if (Regex.IsMatch(PseudoLocale.Visible(p).Replace("~", ""), "[A-Za-z]")) bad.Add(key + ": ASCII letters left");
            if (p[0] != PseudoLocale.Open || p[^1] != PseudoLocale.Close) bad.Add(key + ": no guillemets");
            // 35% longer (counted outside the placeholders)
            int e = PseudoLocale.Visible(text).Length, x = PseudoLocale.Visible(p).Length - 2;
            english += e; pseudo += x;
            if (x * 100 < e * 135) bad.Add($"{key}: {e} -> {x} characters is not 35% longer");
            // a numbered template still fills
            int n = StringTokens.ArgCount(text);
            if (n > 0 && n < 12)
                try { string filled = string.Format(MoneyFormat.Default, p, Enumerable.Range(0, n).Select(i => (object)(long)(i + 7)).ToArray()); if (filled.Contains('{')) bad.Add(key + ": brace left after filling"); }
                catch (FormatException) { bad.Add(key + ": does not fill"); }
        }
        output.WriteLine($"pseudo-locale: {StringCorpus.Rows.Count} rows, {english} letters of English became {pseudo}");
        Assert.True(bad.Count == 0, bad.Count + " rows: " + string.Join(" | ", bad.Take(10)));
    }

    [Fact]
    public void LC3_Pseudo_UsesOnlyGlyphsTheBundledFontHas()
    {
        var cover = FontCoverage.Load(Path.Combine(StringCorpus.Root, "src", "Ravensguard.Game", "assets", "fonts", "PixelifySans.ttf"));
        var need = new HashSet<char>(PseudoLocale.To) { PseudoLocale.Open, PseudoLocale.Close, '~', ' ' };
        var lacking = need.Where(c => !cover.Contains(c)).ToList();
        Assert.True(lacking.Count == 0, "the pseudo-locale uses glyphs the font lacks: " + string.Join(" ", lacking));
        Assert.Equal(52, PseudoLocale.To.Length);
    }

    [Fact]
    public void LC3_Pseudo_ProtectsPlaceholdersSelectsAndTags()
    {
        Assert.Equal("«Śáŭé ţřéé~~~~»", PseudoLocale.Expand("Save tree"));
        Assert.Contains("{0:money}", PseudoLocale.Expand("Pay {0:money} now"));
        Assert.Contains("{days.plural|one:", PseudoLocale.Expand("{days} {days.plural|one:day|other:days}"));
        Assert.Contains("[color=#ffd966]", PseudoLocale.Expand("[color=#ffd966]Gold[/color]"));
        Assert.Contains("{{", PseudoLocale.Expand("a {{ brace"));
        Assert.Equal("12", PseudoLocale.Expand("12"));                              // no letter: left as it is
        Assert.Equal("{0}", PseudoLocale.Expand("{0}"));
    }

    // ------------------------------------------------------------------ the freeze

    /// <summary>The hash of each family today.</summary>
    static SortedDictionary<string, string> Today() => StringFreeze.Hashes(StringCorpus.Families, StringCorpus.En);

    static List<List<string>> ReadAuditCsv(string name) => [.. EnCsv.Rows(File.ReadAllText(Path.Combine(StringCorpus.Audit, name), Encoding.UTF8)).Skip(1).Where(r => r.Count > 0 && r[0].Length > 0)];

    [Fact]
    public void Freeze_EveryChangedFamilyHasALoggedReason()
    {
        var baseline = ReadAuditCsv("freeze.csv").ToDictionary(r => r[0], r => r[1], StringComparer.Ordinal);
        var log = ReadAuditCsv("freeze_log.csv");
        foreach (var r in log) { Assert.True(r.Count == 4 && r[2].Trim().Length >= 8 && r[3].Trim().Length > 0, "a freeze_log row needs a family, the new hash, a reason and the part: " + string.Join(",", r)); }
        var expect = new Dictionary<string, string>(baseline, StringComparer.Ordinal);
        foreach (var r in log) expect[r[0]] = r[1];                                  // the last logged hash of a family is the one it must have
        var today = Today();
        var diff = new List<string>();
        foreach (var (fam, hash) in today)
        {
            if (!expect.TryGetValue(fam, out var want)) diff.Add($"{fam},{hash},<reason: a new family>,<part>");
            else if (want != hash) diff.Add($"{fam},{hash},<reason for the changed row(s)>,<part>");
        }
        foreach (var fam in expect.Keys.Where(f => !today.ContainsKey(f))) diff.Add(fam + " is frozen but has no rows now (log it: the family, 0000000000000000, the reason, the part)");
        Assert.True(diff.Count == 0, "rows changed since the freeze. Append a line to localization/audit/freeze_log.csv (family,hash,reason,part) for each:\n" + string.Join("\n", diff));
    }

    /// <summary>Prints the baseline lines of freeze.csv from the rows as they are (run once at the freeze: <c>dotnet test --filter Freeze_PrintBaseline -l "console;verbosity=detailed"</c>).</summary>
    [Fact]
    public void Freeze_PrintBaseline()
    {
        var sb = new StringBuilder();
        foreach (var (fam, hash) in Today()) sb.Append(fam).Append(',').Append(hash).Append('\n');
        output.WriteLine(sb.ToString());
    }
}

/// <summary>The code points a TrueType font has (cmap formats 4 and 12), read from the file: the check that the pseudo-locale draws with the bundled font and needs no fallback.</summary>
internal static class FontCoverage
{
    public static HashSet<char> Load(string path)
    {
        var d = File.ReadAllBytes(path);
        ushort U16(int o) => (ushort)(d[o] << 8 | d[o + 1]);
        uint U32(int o) => (uint)(d[o] << 24 | d[o + 1] << 16 | d[o + 2] << 8 | d[o + 3]);
        int tables = U16(4), cmap = -1;
        for (int i = 0; i < tables; i++) if (Encoding.ASCII.GetString(d, 12 + 16 * i, 4) == "cmap") cmap = (int)U32(12 + 16 * i + 8);
        var have = new HashSet<char>();
        int n = U16(cmap + 2);
        for (int i = 0; i < n; i++)
        {
            int sub = cmap + (int)U32(cmap + 4 + 8 * i + 4), fmt = U16(sub);
            if (fmt == 4)
            {
                int seg = U16(sub + 6) / 2, ends = sub + 14, starts = ends + 2 * seg + 2;
                for (int s = 0; s < seg; s++) for (int c = U16(starts + 2 * s); c <= U16(ends + 2 * s) && c < 0xFFFF; c++) have.Add((char)c);
            }
            else if (fmt == 12)
            {
                uint groups = U32(sub + 12);
                for (uint g = 0; g < groups; g++) { uint s = U32(sub + 16 + 12 * (int)g), e = U32(sub + 20 + 12 * (int)g); for (uint c = s; c <= e && c < 0xFFFF; c++) have.Add((char)c); }
            }
        }
        return have;
    }
}

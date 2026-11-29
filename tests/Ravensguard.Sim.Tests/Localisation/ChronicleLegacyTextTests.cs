using System.Text.RegularExpressions;
using Ravensguard.Game.Presentation;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.WorldGen;
using Ravensguard.Sim.WorldGen.History;
using Xunit;

namespace Ravensguard.Sim.Tests.Localisation;

/// <summary>
/// P8-CL-3 (localisation LC-1): the chronicle types that still write no text key (<c>"legacy": true</c> in content/base/chronicle/types.jsonc) are drawn from <c>chl_&lt;type&gt;</c> rows of en.csv, filled
/// from the entry's subjects, its data and the numbers of its stored sentence. Nothing here changes what the sim writes, so no golden hash moves.
/// </summary>
public class ChronicleLegacyTextTests
{
    /// <summary>
    /// The legacy types that keep showing what they showed before (the stored sentence, else the heading with who it concerned), and why. This list may only shrink: a type with a row comes off it, and a type is never added.
    /// </summary>
    static readonly Dictionary<string, string> Fallback = new(StringComparer.Ordinal)
    {
        ["autopilot_arrived"] = "its only content is the sentence the autopilot composed (\"Arrived at X\"): the place is in no field of the entry",
        ["autopilot_attacked"] = "its only content is the sentence the autopilot composed (who and what attacked): no field of the entry holds it",
        ["autopilot_bigchoice"] = "its only content is the sentence the autopilot composed (the choice put to the player): no field of the entry holds it",
        ["autopilot_injured"] = "its only content is a one-word state the autopilot composed (\"Hurt\", \"Bleeding\"): no field of the entry holds it",
    };

    static readonly string Root = StringCorpus.Root;

    static List<string> LegacyIds()
    {
        string text = File.ReadAllText(Path.Combine(Root, "content", "base", "chronicle", "types.jsonc"));
        var ids = new List<string>();
        foreach (Match m in Regex.Matches(text, "\"id\"\\s*:\\s*\"([^\"]+)\"[^\\n]*\"legacy\"\\s*:\\s*true")) ids.Add(m.Groups[1].Value);
        return ids;
    }

    [Fact]
    public void CL3_Every_legacy_chronicle_type_has_a_template_row_or_is_on_the_short_fallback_list()
    {
        var ids = LegacyIds();
        Assert.True(ids.Count >= 150, "the legacy rows were not found: " + ids.Count);
        var noRow = ids.Where(t => !StringCorpus.En.ContainsKey(ChronicleLegacyText.KeyOf(t)) && !Fallback.ContainsKey(t)).ToList();
        Assert.True(noRow.Count == 0, "legacy chronicle types with no chl_ row and not on the fallback list: " + string.Join(", ", noRow));
        // the list only shrinks: nothing on it has a row (it would be taken off), every type on it is a legacy type, and it never grows past what it was
        foreach (var (t, why) in Fallback)
        {
            Assert.Contains(t, ids);
            Assert.False(StringCorpus.En.ContainsKey(ChronicleLegacyText.KeyOf(t)), t + " has a row now: take it off the fallback list");
            Assert.True(why.Length > 20, t + " needs its reason");
        }
        Assert.True(Fallback.Count <= 4, "the fallback list may only shrink");
        // no row is for a type that does not exist
        var known = new HashSet<string>(ids.Select(t => t.Replace('.', '_')), StringComparer.Ordinal);
        foreach (var key in StringCorpus.En.Keys.Where(k => k.StartsWith("chl_", StringComparison.Ordinal) && !k.StartsWith("chl_v_", StringComparison.Ordinal)))
        {
            string id = key[4..];
            string baseId = Regex.Replace(id, "_[a-d]$", "");
            Assert.True(known.Contains(id) || known.Contains(baseId), key + " names no legacy chronicle type");
        }
    }

    [Fact]
    public void CL3_The_rows_use_only_tokens_the_reader_fills_and_no_money_word()
    {
        var bad = new List<string>();
        foreach (var (key, text) in StringCorpus.Rows.Where(r => r.Key.StartsWith("chl_", StringComparison.Ordinal)))
        {
            foreach (Match m in Regex.Matches(text, @"\{([^{}]*)\}"))
            {
                string t = m.Groups[1].Value;
                if (!Regex.IsMatch(t, "^[a-z][a-z0-9_]*$")) bad.Add(key + ": token {" + t + "}");
                else if (ChronicleLegacyText.IsPositional(t)) continue;
                else if (t is "s7" or "s8" or "s9" or "n5" or "n6") bad.Add(key + ": token {" + t + "} is not filled");
            }
            if (Regex.IsMatch(text, @"\b(gold|silver|copper|coins?|pence|penny|pennies|groats?|marks?|shillings?|crowns? of silver|gp|sp|cp)\b", RegexOptions.IgnoreCase)) bad.Add(key + ": a money word");
        }
        Assert.True(bad.Count == 0, string.Join("; ", bad.Take(12)));
    }

    [Fact]
    public void CL3_A_template_fills_from_the_subjects_the_data_and_the_numbers_and_falls_back_when_one_is_missing()
    {
        var rows = new Dictionary<string, string>
        {
            ["chl_t1"] = "{s1} lies at {place}: {n1} and {nl}.", ["chl_t2_a"] = "{s1} owes {owed}.", ["chl_t2"] = "Someone owes.", ["chl_t3"] = "{s2} is named.",
            ["chl_v_kind_hurt"] = "wounded", ["chl_t4"] = "{kind} at {s1}.", ["chl_t5"] = "{s1}.",
        };
        string Tr(string k) => rows.TryGetValue(k, out var v) ? v : k;
        string Name(ulong id) => id switch { 1 => "Aldric", 2 => "Sigiton 12", _ => "" };
        ChronicleEntry E(string type, string[] subj, Dictionary<string, string> data) => new(new EntityId(9), new GameTime(0), type, subj.Select(s => new EntityId(ulong.Parse(s))).ToList(), [], data);
        // numbers of the stored sentence, with the subjects' names (and the digits in them) taken out
        var e1 = E("t1", ["1", "2"], new() { ["place"] = "Sigiton", ["text"] = "Aldric of Sigiton 12 loses 1,200 of 3,400" });
        Assert.Equal("Aldric lies at Sigiton: 1,200 and 3,400.", ChronicleLegacyText.Line(e1, Name, Tr));
        // a fuller variant wins when it fills, the plain row otherwise
        Assert.StartsWith("Aldric owes ", ChronicleLegacyText.Line(E("t2", ["1"], new() { ["owed"] = "7" }), Name, Tr));   // an amount goes through the money words
        Assert.Equal("Someone owes.", ChronicleLegacyText.Line(E("t2", ["1"], new()), Name, Tr));
        // a token that does not resolve: the whole row falls back (null), and so does a type with no row
        Assert.Null(ChronicleLegacyText.Line(E("t3", ["1"], new()), Name, Tr));
        Assert.Null(ChronicleLegacyText.Line(E("nothing", ["1"], new()), Name, Tr));
        Assert.Null(ChronicleLegacyText.Line(E("t5", ["3"], new()), Name, Tr));
        // a data word goes through its value row when there is one
        Assert.Equal("wounded at Aldric.", ChronicleLegacyText.Line(E("t4", ["1"], new() { ["kind"] = "Hurt" }), Name, Tr));
        Assert.Equal("hale at Aldric.", ChronicleLegacyText.Line(E("t4", ["1"], new() { ["kind"] = "hale" }), Name, Tr));
        // a keyed entry is never drawn here
        var keyed = new ChronicleEntry(new EntityId(9), new GameTime(0), "t5", [new EntityId(1)], [], new Dictionary<string, string>(), "ch_x");
        Assert.Null(ChronicleLegacyText.Line(keyed, Name, Tr));
    }

    static Dictionary<string, string> English => StringCorpus.En;

    /// <summary>Every legacy entry the frozen history (v0) and the Phase 6 history (v1) write is rebuilt from its template: the row fills, and every number of the stored sentence is in the line.</summary>
    [Theory]
    [InlineData(0, 1UL)]
    [InlineData(0, 1234UL)]
    [InlineData(1, 1UL)]
    [InlineData(1, 1234UL)]
    [InlineData(0, 77UL)]
    [InlineData(0, 5UL)]
    [InlineData(0, 2024UL)]
    [InlineData(1, 77UL)]
    [InlineData(1, 5UL)]
    [InlineData(1, 2024UL)]
    public void CL3_The_history_entries_are_rebuilt_from_their_rows_with_every_number_of_the_stored_sentence(int rules, ulong seed)
    {
        var dir = ContinentSettings.FindBaseContent()!;
        var cs = ContinentSettings.LoadDefaults(dir); var hs = HistorySettings.LoadDefaults(dir);
        cs.Seed = hs.Seed = seed;
        if (rules >= 1) hs.UseRulesV1(dir);
        var h = HistoryGenerator.Generate(ContinentGenerator.Generate(cs), hs);
        string Name(ulong v) { var id = new EntityId(v); return h.GetNotable(id)?.Full ?? h.GetSettlement(id)?.Name ?? h.GetDynasty(id)?.Name ?? h.GetArtefact(id)?.Name ?? h.Realms.FirstOrDefault(r => r.Id == id)?.Name ?? ""; }
        string Tr(string k) => English.TryGetValue(k, out var v) ? v : k;
        // the war's name carries its own number ("(8)"): for these the last number is the one the row reads
        var lastOnly = new HashSet<string>(StringComparer.Ordinal) { "peace_signed" };
        var seen = new HashSet<string>(StringComparer.Ordinal); var problems = new List<string>();
        foreach (var e in h.Chronicle.All.Where(e => e.TextKey.Length == 0))
        {
            seen.Add(e.TypeId);
            string? line = ChronicleLegacyText.Line(e, Name, Tr);
            if (line == null) { problems.Add($"{e.TypeId} #{e.Id.Counter}: no row fills (subjects {e.Subjects.Count}; \"{e.Data.GetValueOrDefault("text")}\")"); continue; }
            var nums = ChronicleLegacyText.NumbersOf(e, Name);
            foreach (var n in lastOnly.Contains(e.TypeId) ? nums.TakeLast(1) : nums)
                if (!line.Contains(n, StringComparison.Ordinal)) problems.Add($"{e.TypeId} #{e.Id.Counter}: {n} is in \"{e.Data.GetValueOrDefault("text")}\" but not in \"{line}\"");
        }
        Assert.True(seen.Count > 30, "few legacy types in this history: " + seen.Count);
        Assert.True(problems.Count == 0, problems.Count + " problems, one of each type and kind:\n" + string.Join("\n", problems.GroupBy(p => p.Split(' ')[0] + (p.Contains("no row fills") ? "!" : "")).Select(g => g.First())));
    }
}

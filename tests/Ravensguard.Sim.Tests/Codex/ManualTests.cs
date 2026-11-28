using System.Text;
using System.Text.RegularExpressions;
using Ravensguard.Content;
using Ravensguard.Sim.Characters;
using Ravensguard.Sim.Codex;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Dialogue;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Siege;
using Ravensguard.Sim.Sites;
using Ravensguard.Sim.Tests.Landmarks;
using TempDir = Ravensguard.Sim.Tests.Save.TempDir;
using Xunit.Abstractions;

namespace Ravensguard.Sim.Tests.Codex;

/// <summary>P8-CX-1 (phase-8 codex spec, gates CX-1 to CX-6): the manual as content, its live numbers, its unlocks, its monster pages, its search and its save.</summary>
public class ManualTests(ITestOutputHelper output)
{
    private static ContentDatabase Db => TestWorld.Content_.Db;
    private static readonly Dictionary<string, string> En = Dialogue.TalkKit.EnCsv().ToDictionary(kv => kv.Key, kv => kv.Value);
    private static ITextSource English => new DictText(En);

    /// <summary>A pseudo-locale (the localisation spec's xx): every letter outside a token becomes an accented one, tokens and select categories stay, so a rendered page holds no English letter.</summary>
    private sealed class PseudoText : ITextSource
    {
        const string From = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ", To = "àƀçðèƒğħìĵķłɱñòþɋřšţùṽŵẋÿžÀßÇÐÈƑĞĦÌĴĶŁṀÑÒÞɊŘŠŢÙṼŴẊŸŽ";
        public bool Has(string key) => En.ContainsKey(key);
        public string T(string key) => En.TryGetValue(key, out var s) ? Pseudo(s) : key;
        public static string Pseudo(string s)
        {
            var sb = new StringBuilder(); int depth = 0; bool branchText = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '{') { depth++; branchText = false; sb.Append(c); continue; }
                if (c == '}') { depth--; branchText = false; sb.Append(c); continue; }
                if (depth > 0)
                {
                    if (c == ':' && i > 0 && s[i - 1] != '@') { branchText = true; sb.Append(c); continue; }   // after "one:" the words are text
                    if (c == '|') { branchText = false; sb.Append(c); continue; }
                    sb.Append(branchText ? Map(c) : c); continue;
                }
                sb.Append(Map(c));
            }
            return sb.ToString();
        }
        static char Map(char c) { int i = From.IndexOf(c); return i >= 0 ? To[i] : c; }
    }

    private static CodexBook Book(ITextSource? text = null, ContentDatabase? db = null)
    {
        var w = TestWorld.Get(1);
        var b = CodexBook.Build(w.History, w.Region);
        b.AddManual(db ?? Db, text ?? English);
        return b;
    }

    // ------------------------------------------------------------------ CX-1

    [Fact]
    public void CX1_EntriesLoad_AboutAHundredAndTwentyPages_EveryLinkAndEveryKeyResolves()
    {
        var rows = Db.All<CodexEntryDef>().OrderBy(d => d.Id, StringComparer.Ordinal).ToList();
        output.WriteLine($"{rows.Count} manual pages, {rows.Sum(d => En[d.Monster.Length > 0 ? d.BodyKey(1) : d.BodyKey()].Split(' ').Length)} words in the first bodies");
        Assert.InRange(rows.Count, 110, 140);
        Assert.Equal(rows.Count, rows.Select(d => d.Id).Distinct().Count());
        Assert.All(rows, d => Assert.StartsWith("man.", d.Id));
        var ids = rows.Select(d => d.Id).ToHashSet();
        var bad = new List<string>();
        foreach (var g in CodexGroups.All.Where(g => g != "controls")) if (!rows.Any(d => d.Category == g)) bad.Add("no page in the group " + g);
        foreach (var d in rows)
        {
            if (!CodexGroups.All.Contains(d.Category)) bad.Add($"{d.Id}: unknown group {d.Category}");
            if (!CodexGroups.UnlockKinds.Contains(d.Unlock.Kind)) bad.Add($"{d.Id}: unknown unlock {d.Unlock.Kind}");
            foreach (var l in d.Links) if (!ids.Contains(l)) bad.Add($"{d.Id}: link {l} resolves to nothing");
            foreach (var l in d.Rules) if (!l.StartsWith("rule.", StringComparison.Ordinal) || !CodexBook.RulePageIds.Contains(l[5..])) bad.Add($"{d.Id}: rule page {l} resolves to nothing");
            if (d.Links.Contains(d.Id)) bad.Add(d.Id + " links to itself");
            var stages = d.Monster.Length > 0 ? new[] { 1, 2, 3 } : new[] { 0 };
            if ((d.Unlock.Kind == "monster") != (d.Monster.Length > 0)) bad.Add(d.Id + ": monster unlock and monster id disagree");
            foreach (var st in stages)
            {
                foreach (var key in new[] { d.TitleKey(st), d.BodyKey(st) }) if (!En.ContainsKey(key)) bad.Add($"{d.Id}: {key} is not in en.csv");
                if (!En.TryGetValue(d.BodyKey(st), out var body)) continue;
                int words = body.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
                if (words < 35 || words > 150) bad.Add($"{d.Id} stage {st}: {words} words");
                foreach (var err in ChronGrammar.English.Check(body.Replace("{@", "{x@"), [.. d.Params.Keys, "x@"])) { if (!err.Contains("x@")) bad.Add($"{d.Id}: {err}"); }
            }
        }
        Assert.Empty(bad);
    }

    [Fact]
    public void CX1_TheManualTextIsLocalisable_KeysBeforeTheFlBlock_NoDuplicates_NoMoneyWords_NoBareEnglishInCode()
    {
        var lines = File.ReadAllLines(Path.Combine(Dialogue.TalkKit.Root(), "src", "Ravensguard.Game", "localization", "en.csv"));
        int fl = Array.FindIndex(lines, l => l.StartsWith("fl_", StringComparison.Ordinal)), first = Array.FindIndex(lines, l => l.StartsWith("cx_", StringComparison.Ordinal));
        Assert.True(first > 0 && first < fl, "the cx_ keys go before the fl_ block");
        Assert.DoesNotContain(lines.Skip(fl), l => l.Length > 0 && !l.StartsWith("fl_", StringComparison.Ordinal));
        var keys = lines.Select(l => l.Split(',')[0]).Where(k => k.Length > 0 && !k.Contains(' ')).ToList();
        var dup = keys.GroupBy(k => k).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.Empty(dup);
        var money = new Regex(@"\b(mites|crowns?|cr|pence|gp)\b", RegexOptions.IgnoreCase);
        var bad = En.Where(kv => kv.Key.StartsWith("cx_", StringComparison.Ordinal) && money.IsMatch(kv.Value)).Select(kv => kv.Key).ToList();
        Assert.Empty(bad);
        // every cx_ key is a page's title or body, or a group's name
        var used = new HashSet<string>(CodexGroups.All.Select(g => "cx_group_" + g));
        foreach (var d in Db.All<CodexEntryDef>()) foreach (var st in d.Monster.Length > 0 ? new[] { 1, 2, 3 } : new[] { 0 }) { used.Add(d.TitleKey(st)); used.Add(d.BodyKey(st)); }
        Assert.DoesNotContain(En.Keys, k => k.StartsWith("cx_", StringComparison.Ordinal) && !used.Contains(k));
        // the pseudo-locale renders every page with nothing English left
        var book = Book(new PseudoText());
        var letters = new Regex("[A-Za-z]");
        foreach (var e in book.Manual)
        {
            Assert.DoesNotMatch(letters, Regex.Replace(e.Title, @"\{@[a-z_.]+\}", ""));
            Assert.DoesNotMatch(letters, Regex.Replace(e.Text, @"\{@[a-z_.]+\}", "").Replace("sp", "").Replace("cp", "").Replace("gp", ""));
        }
    }

    // ------------------------------------------------------------------ CX-2

    [Fact]
    public void CX2_LiveNumbers_EveryParamBinds_AModThatSetsTheArrearsDaysTo12ShowsTwelve()
    {
        var bad = new List<string>();
        foreach (var d in Db.All<CodexEntryDef>())
        {
            foreach (var (n, p) in d.Params) if (!ManualBinder.TryRead(Db, p.Path, out _)) bad.Add($"{d.Id}: {n} -> {p.Path} does not bind");
            foreach (var st in d.Monster.Length > 0 ? new[] { 1, 2, 3 } : new[] { 0 })
            {
                var r = ManualBinder.Render(d, st, Db, English);
                if (r.Unbound.Count > 0) bad.Add($"{d.Id} stage {st}: unbound {string.Join(",", r.Unbound)}");
                if (Regex.IsMatch(r.Body, @"\{[a-z]")) bad.Add($"{d.Id}: a token is left in '{r.Body}'");
                if (!Regex.IsMatch(r.Body, @"\{@") && r.Body.Contains('|')) bad.Add($"{d.Id}: a select is left");
            }
            foreach (var p in d.Params.Values) Assert.Contains(p.Format, ManualBinder.Formats);
        }
        Assert.Empty(bad);
        // the same pages bind under the pseudo-locale
        foreach (var d in Db.All<CodexEntryDef>()) Assert.Empty(ManualBinder.Render(d, d.Monster.Length > 0 ? 2 : 0, Db, new PseudoText()).Unbound);

        var wages = Db.Get<CodexEntryDef>("man.wages");
        Assert.Contains("20 days", ManualBinder.Render(wages, 0, Db, English).Body);
        using var mod = new TempDir(); using var cache = new TempDir();
        File.WriteAllText(Path.Combine(mod.Path, "mod.json"), """{ "id": "cx2_mod", "name": "cx2", "version": "1.0.0", "load_after": ["base"], "dependencies": ["base"] }""");
        File.WriteAllText(Path.Combine(mod.Path, "p.jsonc"), """[ { "type": "patch", "target_type": "army_rules", "target_id": "army_rules", "set": { "dismiss_arrears_days": 12 } } ]""");
        var load = new ModLoader(ContentTypeRegistry.Default, BaseVocabulary.Create()).Load([TestWorld.Content_.Dir, mod.Path], cache.Path);
        Assert.True(load.Success, load.Report.ToString());
        var book = Book(db: load.Database);
        var page = book.Get("man.wages")!;
        Assert.Contains("12 days", page.Text); Assert.DoesNotContain("20 days", page.Text);
        // a refresh reads the content again (the open Codex)
        var plain = Book(); Assert.Contains("20 days", plain.Get("man.wages")!.Text);
        plain.RefreshManual(db: load.Database); Assert.Contains("12 days", plain.Get("man.wages")!.Text);
        // the plural follows the number: one is a day, many are days (the select is the language's, not the code's)
        string sel = "{n.plural|one:day|other:days}";
        Assert.Equal("day", ChronGrammar.Select(sel, h => ChronGrammar.English.Plural(1)));
        Assert.Equal("days", ChronGrammar.Select(sel, h => ChronGrammar.English.Plural(12)));
        Assert.Equal("dni", ChronGrammar.Select("{n.plural|one:dzien|few:dni|many:dni|other:dni}", h => ChronGrammar.Test.Plural(3)));
    }

    [Theory]
    [InlineData(9000, "milli", "9")] [InlineData(1500, "milli", "1.5")] [InlineData(0, "milli", "0")] [InlineData(-2500, "milli", "-2.5")] [InlineData(50, "pct", "5")] [InlineData(125, "pct", "12.5")] [InlineData(7000, "x100", "70")] [InlineData(12, "int", "12")]
    public void CX2_Formats_UseIntegerMathOnly(long v, string fmt, string shown) => Assert.Equal(shown, ManualBinder.Format(v, fmt).Shown);

    // ------------------------------------------------------------------ CX-3

    [Fact]
    public void CX3_Unlocks_TheFirstSiegeSeenOpensTheSiegePages_AndAPageIsNotShownBeforeItsUnlock()
    {
        var book = Book();
        var sieges = book.Manual.Where(e => e.Group == "sieges").ToList();
        Assert.NotEmpty(sieges);
        Assert.Contains(sieges, e => !e.Unlocked);
        Assert.DoesNotContain(book.Search("siege"), e => e.Category == CodexCategory.Manual && e.Group == "sieges");       // locked pages are not found
        Assert.Empty(book.RaiseManual("need_above", "thirst", 900));                                                     // a kind no page names opens nothing
        var opened = book.RaiseManual("siege_seen");
        Assert.NotEmpty(opened);
        Assert.Contains(opened, e => e.Id == "man.siege_basics");
        Assert.All(opened, e => Assert.True(e.Unlocked));
        Assert.Empty(book.RaiseManual("siege_seen"));                                                                    // once
        Assert.Contains(book.Search("siege"), e => e.Id == "man.siege_basics");
        // an event with a value: the weight page opens only from 500 permille
        Assert.Empty(book.RaiseManual("inventory_over", "", 400));
        Assert.Contains(book.RaiseManual("inventory_over", "", 500), e => e.Id == "man.encumbrance");
        // the always pages are open from the start and every other kind of page is not
        Assert.All(book.Manual.Where(e => e.Def!.Unlock.Kind == "always"), e => Assert.True(e.Unlocked));
        Assert.All(book.Manual.Where(e => e.Def!.Unlock.Kind != "always" && e.Id != "man.encumbrance" && !opened.Contains(e)), e => Assert.False(e.Unlocked, e.Id));
        // the world's state opens them too: an open siege in the book
        var st = NpcWorlds.NewGame(1);
        Assert.DoesNotContain("siege_seen", ManualWatch.Seen(st));
        st.Sieges = new SiegeBook(); st.Sieges.Sieges[1] = new SiegeRow { Id = 1, State = SiegeState.Investing };
        Assert.Contains("siege_seen", ManualWatch.Seen(st));
        var fresh = Book();
        Assert.Contains(ManualWatch.Poll(st, fresh), e => e.Id == "man.siege_basics");
        // every event a page names is one the game raises: the hint engine's, the watch's or the skill gain
        var known = Db.All<HintDef>().Select(h => h.Trigger.Event).Concat(CodexBook.WatchEvents).Append("skill_gained").ToHashSet();
        Assert.Empty(Db.All<CodexEntryDef>().Where(d => d.Unlock.Kind == "event" && !known.Contains(d.Unlock.Event)).Select(d => d.Id + " " + d.Unlock.Event));
        output.WriteLine($"{book.Manual.Count()} pages; open at the start: {book.Manual.Count(e => e.Unlocked)}");
    }

    // ------------------------------------------------------------------ CX-4

    [Fact]
    public void CX4_MonsterStages_ARumourShowsTheRumouredPage_ASightingTheMetPage_AKillTheSlainPage()
    {
        var book = Book();
        foreach (var kind in new[] { "draugr", "cave_beast", "bog_thing", "barghest", "lindworm", "mountain_troll" })
        {
            var page = book.Manual.Single(e => e.Def!.Monster == kind);
            Assert.False(page.Unlocked); Assert.Equal(0, page.Stage);
            var d = page.Def!;
            Assert.NotNull(book.NoteMonster(kind, LairMet.Rumoured));
            Assert.True(page.Unlocked); Assert.Equal(1, page.Stage);
            Assert.Equal(En[d.TitleKey(1)], page.Title);
            Assert.Null(book.NoteMonster(kind, LairMet.Rumoured));                                       // the same stage again changes nothing
            Assert.NotNull(book.NoteMonster(kind, LairMet.Met));
            Assert.Equal(En[d.TitleKey(2)], page.Title); Assert.Equal(2, page.Stage);
            Assert.DoesNotContain("{", page.Text);
            Assert.NotNull(book.NoteMonster(kind, LairMet.Slain));
            Assert.Equal(En[d.TitleKey(3)], page.Title); Assert.Equal(3, page.Stage);
            Assert.Null(book.NoteMonster(kind, LairMet.Met));                                            // the stage only moves on
            Assert.Equal(3, page.Stage);
            Assert.NotEqual(En[d.BodyKey(1)], En[d.BodyKey(2)]);
        }
        // the rumoured page does not give the creature away and the met page holds live numbers
        var dr = book.Get("man.draugr")!;
        Assert.Equal("The draugr, laid again", dr.Title);
        var fresh = Book(); var sites = new SiteBook();
        sites.Lairs[11] = new LairRecord { Kind = "bog_thing", Met = LairMet.Rumoured };
        sites.Lairs[12] = new LairRecord { Kind = "lindworm", Met = LairMet.None };
        sites.Lairs[13] = new LairRecord { Kind = "barghest", Met = LairMet.Met };
        Assert.Equal(2, fresh.SyncMonsters(sites).Count);
        Assert.Equal(1, fresh.Get("man.bog_thing")!.Stage); Assert.Equal(2, fresh.Get("man.barghest")!.Stage); Assert.False(fresh.Get("man.lindworm")!.Unlocked);
        Assert.Contains("9", fresh.Get("man.barghest")!.Text);                                          // the barghest's rush: 9 metres a second, from content
        Assert.Empty(fresh.SyncMonsters(sites));
    }

    // ------------------------------------------------------------------ CX-5

    [Fact]
    public void CX5_Search_LevyFindsTheLevyTheMusterAndPurveyance_NotLockedPagesAndSurvivesALanguageSwitch()
    {
        var book = Book();
        Assert.DoesNotContain(book.Search("levy"), e => e.Category == CodexCategory.Manual);
        book.RaiseManual("army_seen");
        var found = book.Search("levy").Where(e => e.Category == CodexCategory.Manual).Select(e => e.Id).ToList();
        Assert.Contains("man.levy", found); Assert.Contains("man.muster", found); Assert.Contains("man.purveyance", found);
        Assert.Equal(found.Order(StringComparer.Ordinal), found.Order(StringComparer.Ordinal));
        Assert.Contains(book.Search("LEVY").Select(e => e.Id), id => id == "man.levy");                  // case-folded
        Assert.Empty(book.Search("zxqv"));
        // the pseudo-locale has its own words: the English search finds nothing, and its own words find the page
        book.RefreshManual(new PseudoText());
        Assert.DoesNotContain(book.Search("levy"), e => e.Category == CodexCategory.Manual);
        Assert.Contains(book.Search(PseudoText.Pseudo("levy")).Select(e => e.Id), id => id == "man.levy");
        book.RefreshManual(English);
        Assert.Contains(book.Search("levy").Select(e => e.Id), id => id == "man.levy");
    }

    // ------------------------------------------------------------------ CX-6

    [Fact]
    public void CX6_Save_FortyPagesAndStagesRoundTrip_AnOldSaveOpensWithLegendsOnly_TheGeneratedHashIsUnmoved()
    {
        var w = TestWorld.Get(1);
        var plain = CodexBook.Build(w.History, w.Region);
        string hash = plain.ComputeHash();
        var book = Book();
        Assert.Equal(hash, book.ComputeHash());                                                          // the manual is not the world's: the book's hash is as it was
        foreach (var ev in new[] { "army_seen", "siege_seen", "battle_seen", "in_fight", "wounded", "sick_seen", "crime_seen", "church_seen", "dialogue_opened", "job_done", "rumour_heard", "ship_seen", "fire_seen", "plague_seen",
            "trade_opened", "job_taken", "job_board_seen", "skill_gained", "path_long", "camp_possible", "forage_ground", "recruitable_nearby", "cart_stuck", "follower_joined" }) book.RaiseManual(ev, "", 2000);
        foreach (var (kind, met) in new[] { ("draugr", LairMet.Rumoured), ("bog_thing", LairMet.Met), ("lindworm", LairMet.Slain) }) book.NoteMonster(kind, met);
        book.Unlock("legend." + book.In(CodexCategory.Legend).First().Id.Split('.')[1]);
        var p = book.ToProgress();
        int manual = p.Manual.Count;
        output.WriteLine($"{manual} manual pages saved");
        Assert.InRange(manual, 30, 130);
        var bytes = SaveCodec.Serialize(CodexSave.From(p));
        var back = SaveCodec.Deserialize<CodexSave>(bytes).ToProgress();
        Assert.Equal(p.Manual, back.Manual); Assert.Equal(p.Unlocked, back.Unlocked);
        Assert.Equal(3, back.Manual["man.lindworm"]); Assert.Equal(2, back.Manual["man.bog_thing"]);

        var again = Book(); again.Apply(back);                                                           // a world loaded: the saved pages come back, with their stages and words
        Assert.Equal(book.Manual.Where(e => e.Unlocked).Select(e => e.Id), again.Manual.Where(e => e.Unlocked).Select(e => e.Id));
        Assert.Equal(3, again.Get("man.lindworm")!.Stage); Assert.Equal(book.Get("man.lindworm")!.Title, again.Get("man.lindworm")!.Title);
        Assert.Equal(book.Get("man.bog_thing")!.Text, again.Get("man.bog_thing")!.Text);
        Assert.True(again.Entries.Where(e => e.Category != CodexCategory.Manual).All(e => e.Unlocked == book.Get(e.Id)!.Unlocked));

        // applied before the manual is added (the live world builds in that order): the pages wait and are found
        var early = CodexBook.Build(w.History, w.Region); early.Apply(back); early.AddManual(Db, English);
        Assert.Equal(again.Manual.Count(e => e.Unlocked), early.Manual.Count(e => e.Unlocked));
        Assert.Equal(3, early.Get("man.lindworm")!.Stage);

        // an old save (no manual key): legends only, the always pages are open and nothing else
        var old = new CodexSave { Unlocked = p.Unlocked.ToArray() }; Assert.Null(old.Manual);
        var oldBook = Book(); oldBook.Apply(SaveCodec.Deserialize<CodexSave>(SaveCodec.Serialize(old)).ToProgress());
        Assert.All(oldBook.Manual.Where(e => e.Unlocked), e => Assert.Equal("always", e.Def!.Unlock.Kind));
        Assert.Equal(p.Unlocked, oldBook.ToProgress().Unlocked);
        // nothing opened: the section carries no manual key
        Assert.Null(CodexSave.From(Book().ToProgress()).Manual);
        // an id the content no longer has is kept for a later load, not an error
        var odd = new CodexProgress(); odd.Manual["man.gone"] = 0; var ob = Book(); ob.Apply(odd);
        Assert.Contains("man.gone", ob.ToProgress().Manual.Keys);
    }
}

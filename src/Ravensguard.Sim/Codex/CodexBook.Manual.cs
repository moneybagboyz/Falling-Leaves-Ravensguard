using System.Globalization;
using Ravensguard.Content;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Dialogue;
using Ravensguard.Sim.Sites;

namespace Ravensguard.Sim.Codex;

/// <summary>
/// P8-CX-1, the manual layer of the Codex (phase-8 codex spec 3.1): pages from content (<c>content/base/codex</c>) with live numbers, opened by events, and a monster's page in three stages. The
/// pages are added by <see cref="AddManual"/> after <see cref="Build"/>, so the hash of the generated Codex (<see cref="ComputeHash"/>) is the one it always was: the generated book holds legends, places,
/// people and landmarks of the world, the manual holds the rules of the game, and the same for every world. The language and the content are the caller's: <see cref="RefreshManual"/> renders every page again
/// (at open, after a rebind of the language, after a mod change).
/// </summary>
public sealed partial class CodexBook
{
    /// <summary>The rule pages the game authors outside the content (a hint's "learn more" and the controls pages): the manual's links may name these.</summary>
    public static readonly string[] RulePageIds =
        ["talk", "jobs", "weight", "hunger", "cold", "horses", "sleep", "saving", "reporting", "rumours", "trade", "inventory", "crafting", "light", "travel", "camp", "forage", "carts", "squad"];

    /// <summary>The events that open a page besides the hint engine's (spec 3.1): the world's state read by <see cref="ManualWatch"/>, and the fight and battle.</summary>
    public static readonly string[] WatchEvents = ["siege_seen", "army_seen", "ship_seen", "battle_seen", "in_fight", "wounded", "plague_seen", "sick_seen", "crime_seen", "fire_seen", "church_seen",
         "gaming_seen", "stews_seen", "bees_seen", "contest_seen", "minstrel_seen", "walls_seen", "harbour_seen"];

    /// <summary>
    /// P8-CX-2 (codex spec 3.2): the events the game raises from its own screens and the player's own acts, besides the hint engine's old list and <see cref="WatchEvents"/>: the contexts that get a first-use hint
    /// (the tactical overlay, the order wheel, the Armoury, the helm, the Journal's ambitions tab, the epilogue) and the acts of the newer systems (living wildlife, fishing by hand).
    /// </summary>
    public static readonly string[] ContextEvents = ["tactical_opened", "orderwheel_opened", "armoury_opened", "helm_taken", "ambitions_opened", "epilogue_shown", "wildlife_seen", "fish_water"];

    /// <summary>The events the hint engine (the 40 of onboarding spec 3.1) raised before Phase 8: the closed list a page may wait for besides <see cref="WatchEvents"/> and <see cref="ContextEvents"/>.</summary>
    public static readonly string[] HintEvents =
    [
        "time_in_control", "time_idle", "near_object", "job_board_seen", "inventory_over", "need_above", "time_idle_real", "zoom_needed", "dialogue_opened", "trade_opened", "rumour_heard", "job_taken", "job_done",
        "weather_changed", "item_acquired", "interrupt", "path_long", "dusk_on_road", "camp_possible", "forage_ground", "mounted", "cart_ratio", "cart_stuck", "recruitable_nearby", "follower_joined", "wage_day", "skill_gained",
    ];

    /// <summary>Every event a page or a hint may name.</summary>
    public static bool IsKnownEvent(string ev) => Array.IndexOf(HintEvents, ev) >= 0 || Array.IndexOf(WatchEvents, ev) >= 0 || Array.IndexOf(ContextEvents, ev) >= 0;

    private ContentDatabase? _db;
    private ITextSource? _text;
    private ChronGrammar _grammar = ChronGrammar.English;
    private HashSet<string>? _waiting;      // the events a locked page still waits for (null: not known; rebuilt when a page opens)
    private readonly SortedDictionary<string, int> _pendingManual = new(StringComparer.Ordinal);

    /// <summary>The manual pages, in book order.</summary>
    public IEnumerable<CodexEntry> Manual => _entries.Where(e => e.Category == CodexCategory.Manual);

    /// <summary>Adds the manual of the loaded content (every <c>codex_entry</c> row, mods applied) and renders it in the language of <paramref name="text"/>. Pages whose unlock is <c>always</c> open at once, the saved ones come back.</summary>
    public void AddManual(ContentDatabase db, ITextSource text, ChronGrammar? grammar = null)
    {
        _db = db; _text = text; _grammar = grammar ?? ChronGrammar.English;
        foreach (var d in db.All<CodexEntryDef>().OrderBy(d => d.Id, StringComparer.Ordinal))
        {
            if (_byId.ContainsKey(d.Id)) continue;
            var r = ManualBinder.Render(d, d.Monster.Length > 0 ? 1 : 0, db, text, _grammar);
            var e = new CodexEntry { Id = d.Id, Category = CodexCategory.Manual, Title = r.Title, Text = r.Body, Group = d.Category, Def = d };
            Add(e, d.Unlock.Kind == "always" || d.ManualOnly);
        }
        _entries.Sort(Order); _waiting = null;
        foreach (var (id, st) in _pendingManual.ToArray()) if (_byId.ContainsKey(id)) { ApplyManual(id, st); _pendingManual.Remove(id); }
    }

    /// <summary>Renders every manual page again: the numbers from the content as it is now, the words in the language of <paramref name="text"/> (or the one given before).</summary>
    public void RefreshManual(ITextSource? text = null, ContentDatabase? db = null, ChronGrammar? grammar = null)
    {
        if (text != null) _text = text;
        if (db != null) _db = db;
        if (grammar != null) _grammar = grammar;
        if (_db == null || _text == null) return;
        foreach (var e in _entries) if (e.Def != null) Render(e);
    }

    private void Render(CodexEntry e)
    {
        var d = e.Def!;
        var r = ManualBinder.Render(d, d.Monster.Length > 0 ? Math.Max(1, e.Stage) : 0, _db!, _text!, _grammar);
        e.Title = r.Title; e.Text = r.Body;
    }

    /// <summary>The page of a manual id as it reads in a stage the caller names (a monster page in each of its three), for the tests and the pseudo-locale check.</summary>
    public ManualText? RenderStage(string id, int stage) => _byId.TryGetValue(id, out var e) && e.Def != null && _db != null && _text != null ? ManualBinder.Render(e.Def, stage, _db, _text, _grammar) : null;

    /// <summary>A saved page id: opens it and sets a monster page's stage; the id of a page not yet added waits for <see cref="AddManual"/>.</summary>
    private void ApplyManual(string id, int stage)
    {
        if (!_byId.TryGetValue(id, out var e) || e.Def == null) { _pendingManual[id] = stage; return; }
        e.Unlocked = true; _waiting = null;
        if (e.Def.Monster.Length > 0 && stage > e.Stage) e.Stage = Math.Clamp(stage, 1, 3);
        if (_db != null && _text != null) Render(e);
    }

    /// <summary>
    /// Something happened (the hint engine's event names, and <see cref="WatchEvents"/>): every locked page whose unlock names the event, with the same <c>kind</c> and a value of at least its <c>min</c>, opens.
    /// Returns the pages opened now, in book order.
    /// </summary>
    public IReadOnlyList<CodexEntry> RaiseManual(string ev, string kind = "", long value = 0)
    {
        _waiting ??= [.. _entries.Where(e => e.Def is { Unlock.Kind: "event" } && !e.Unlocked).Select(e => e.Def!.Unlock.Event)];
        if (!_waiting.Contains(ev)) return [];                                                          // cheap for the events nothing waits on: the game raises them every few frames
        List<CodexEntry>? opened = null;
        foreach (var e in _entries)
        {
            if (e.Def is not { } d || e.Unlocked || d.Unlock.Kind != "event" || d.Unlock.Event != ev) continue;
            if (d.Unlock.Args.TryGetValue("kind", out var k) && k.Length > 0 && k != kind) continue;
            if (d.Unlock.Args.TryGetValue("min", out var m) && long.TryParse(m, NumberStyles.Integer, CultureInfo.InvariantCulture, out var min) && value < min) continue;
            e.Unlocked = true;
            (opened ??= []).Add(e);
        }
        if (opened != null) _waiting = null;
        return opened ?? (IReadOnlyList<CodexEntry>)[];
    }

    /// <summary>A lair's monster is rumoured, met or slain (<see cref="LairMet"/>): the page of the kind opens at the stage, which only ever moves on, and is rendered again. Returns the page when it opened or moved on.</summary>
    public CodexEntry? NoteMonster(string kind, LairMet met)
    {
        if (met == LairMet.None) return null;
        CodexEntry? changed = null;
        foreach (var e in _entries)
        {
            if (e.Def is not { } d || d.Monster != kind || (e.Unlocked && e.Stage >= (int)met)) continue;
            e.Unlocked = true; e.Stage = (int)met;
            if (_db != null && _text != null) Render(e);
            changed ??= e;
        }
        return changed;
    }

    /// <summary>Reads the lairs of the world's sites and moves each monster's page to its stage (what <see cref="NoteMonster"/> does for one). Returns the pages that opened or moved on.</summary>
    public IReadOnlyList<CodexEntry> SyncMonsters(SiteBook sites)
    {
        List<CodexEntry>? changed = null;
        List<(string Kind, LairMet Met)> lairs;
        lock (sites.Sync) lairs = [.. sites.Lairs.Values.Select(l => (l.Kind, l.Met))];
        foreach (var (kind, met) in lairs) if (NoteMonster(kind, met) is { } e && !(changed?.Contains(e) ?? false)) (changed ??= []).Add(e);
        return changed ?? (IReadOnlyList<CodexEntry>)[];
    }

    /// <summary>Opens a page by id (a hint's "learn more", a link); true when it was locked.</summary>
    public bool UnlockManual(string id) { _waiting = null; return Unlock(id); }
}

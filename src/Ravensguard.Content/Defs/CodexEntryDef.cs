namespace Ravensguard.Content;

/// <summary>
/// When a manual page opens (codex spec 3.1): <c>always</c> (the basics and the controls), <c>event</c> (the first time the named event of the closed list happens, with the hint engine's
/// matching: an optional <c>kind</c> and a smallest <c>min</c> value in <see cref="Args"/>) or <c>monster</c> (the page of a lair's monster, in three stages; see <see cref="CodexEntryDef.Monster"/>).
/// </summary>
public sealed record CodexUnlockDef
{
    public string Kind { get; init; } = "always";
    public string Event { get; init; } = "";
    public Dictionary<string, string> Args { get; init; } = [];
}

/// <summary>
/// A live number of a page: <see cref="Path"/> is <c>type:id:property.path</c> into the loaded content (mods applied), for example <c>army_rules:army_rules:dismiss_arrears_days</c>, and
/// <see cref="Format"/> says how it reads: <c>int</c>, <c>pct</c> (a permille shown as a percent), <c>milli</c> (thousandths shown with up to one decimal), <c>money</c> (mites through the money display).
/// </summary>
public sealed record CodexParamDef
{
    public required string Path { get; init; }
    public string Format { get; init; } = "int";
}

/// <summary>
/// One page of the manual (phase-8 codex spec 3.1, <c>content/base/codex/*.jsonc</c>). The title and the body are localisation keys derived from the id (<c>man.levy</c> reads <c>cx_levy_t</c> and
/// <c>cx_levy_b</c>; a monster page has a title and a body per stage: <c>cx_bog_thing_t1</c> to <c>_b3</c>). A body holds <c>{param}</c> tokens bound to content by <see cref="Params"/>, plural selects
/// (<c>{n.plural|one:day|other:days}</c>) and key tokens (<c>{@action.id}</c>, resolved by the game from the live bindings).
/// </summary>
[ContentType("codex_entry")]
public sealed record CodexEntryDef : ContentDef
{
    /// <summary>One of the manual's groups (<c>CodexGroups.All</c>): people, body, combat, mounted, armies, sieges, ships, economy, industry, building, crafting, law, faith, family, world, monsters, controls.</summary>
    public required string Category { get; init; }
    public CodexUnlockDef Unlock { get; init; } = new();
    /// <summary>"Learn more": other manual pages.</summary>
    [ContentRef(typeof(CodexEntryDef))] public List<string> Links { get; init; } = [];
    /// <summary>The game's own rule pages the page leads to ("rule.hunger"; the controls and the hints' pages, authored in the game): ids of <c>CodexBook.RulePageIds</c> with their <c>rule.</c> prefix.</summary>
    public List<string> Rules { get; init; } = [];
    public Dictionary<string, CodexParamDef> Params { get; init; } = [];
    /// <summary>For a monster page: the <c>site_monster</c> id whose lair's stage (rumoured, met, slain) the page follows.</summary>
    [ContentRef(typeof(SiteMonsterDef))] public string Monster { get; init; } = "";
    /// <summary>The page has no trigger of its own: it is open from the start of a run, as reference.</summary>
    public bool ManualOnly { get; init; }

    /// <summary>The key stem: the id without its <c>man.</c> prefix, dots as underscores.</summary>
    public string Stem() => (Id.StartsWith("man.", StringComparison.Ordinal) ? Id[4..] : Id).Replace('.', '_');
    public string TitleKey(int stage = 0) => $"cx_{Stem()}_t" + (stage > 0 ? stage.ToString() : "");
    public string BodyKey(int stage = 0) => $"cx_{Stem()}_b" + (stage > 0 ? stage.ToString() : "");
}

/// <summary>The groups of the manual, in the order the Codex lists them (spec 3.1).</summary>
public static class CodexGroups
{
    public static readonly string[] All =
    [
        "people", "body", "combat", "mounted", "armies", "sieges", "ships", "economy", "industry", "building", "crafting", "law", "faith", "family", "world", "monsters", "controls",
    ];
    public static readonly string[] UnlockKinds = ["always", "event", "monster"];
}

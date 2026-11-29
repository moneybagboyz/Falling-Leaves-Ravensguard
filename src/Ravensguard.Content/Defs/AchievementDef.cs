namespace Ravensguard.Content;

/// <summary>
/// What earns an achievement (release spec 3.2, P8-RL-1). One of <see cref="AchievementKinds.All"/>. The kinds read the chronicle, the hero's ambition record, the ending and the lairs
/// (a legend slain); <c>condition</c> reads the small condition vocabulary the ambitions use. A trigger only reads the world: it never writes to it.
/// </summary>
public sealed record AchievementTriggerDef
{
    /// <summary><c>ambition_steps</c> (steps done in all, at least <see cref="Count"/>), <c>ambition_done</c> (the ambition <see cref="Id"/> is finished), <c>ambitions_done</c> (at least <see cref="Count"/> finished),
    /// <c>great_done</c> (at least <see cref="Count"/> great ambitions finished), <c>ending</c> (the ending <see cref="Id"/> was taken), <c>monster_slain</c> (the lair monster <see cref="Id"/> is slain),
    /// <c>monsters_slain</c> (at least <see cref="Count"/> lairs slain), <c>chronicle</c> (at least <see cref="Count"/> entries of the chronicle type <see cref="Id"/>) or <c>condition</c> (every one of <see cref="Conditions"/> holds).</summary>
    public required string Kind { get; init; }
    public string Id { get; init; } = "";
    public int Count { get; init; } = 1;
    public List<ConditionRefDef> Conditions { get; init; } = [];
}

/// <summary>The kinds of <see cref="AchievementTriggerDef.Kind"/> and the groups the list shows.</summary>
public static class AchievementKinds
{
    public static readonly string[] All = ["ambition_steps", "ambition_done", "ambitions_done", "great_done", "ending", "monster_slain", "monsters_slain", "chronicle", "condition"];
    public static readonly string[] Categories = ["ambition", "ending", "legend", "war", "fortune"];
}

/// <summary>
/// One achievement (release spec 3.2, decision D10). Data, in <c>content/base/achievements</c>: it unlocks, deterministically, from the world's own record (the chronicle, the ambition history, the
/// ending, the lairs) and is shown in the game with or without Steam. The name and the text are localisation keys derived from the id: <c>ach.first_step</c> reads <c>ach_t_first_step</c> and <c>ach_d_first_step</c>.
/// </summary>
[ContentType("achievement")]
public sealed record AchievementDef : ContentDef
{
    /// <summary>One of <see cref="AchievementKinds.Categories"/>.</summary>
    public required string Category { get; init; }
    public required AchievementTriggerDef Trigger { get; init; }
    /// <summary>The text stays hidden until it is earned (a surprise: an ending, a legend).</summary>
    public bool Hidden { get; init; }
    /// <summary>The id the platform (Steam) knows it by. Empty: the id with its dots as underscores, upper case (<c>ACH_FIRST_STEP</c>).</summary>
    public string PlatformId { get; init; } = "";

    /// <summary>The key stem: the id without its <c>ach.</c> prefix, dots as underscores.</summary>
    public string Stem() => (Id.StartsWith("ach.", StringComparison.Ordinal) ? Id[4..] : Id).Replace('.', '_');
    public string NameKey() => $"ach_t_{Stem()}";
    public string TextKey() => $"ach_d_{Stem()}";
    public string PlatformName() => PlatformId.Length > 0 ? PlatformId : "ACH_" + Stem().ToUpperInvariant();
}

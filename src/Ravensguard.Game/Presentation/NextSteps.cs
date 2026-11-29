using System.Collections.Generic;

namespace Ravensguard.Game.Presentation;

/// <summary>One thing the after-fight report offers to do next: its words, whether it can be done now, and the words for why not.</summary>
public readonly record struct NextStep(string Id, string TextKey, bool Enabled, string WhyNotKey);

/// <summary>
/// The next-step buttons of the after-fight report (P8-PP-2, presentation polish 2.2: treat wounds, loot, take prisoners, leave). A step that cannot be done now stays on the row, greyed, with its reason as a tooltip,
/// so the row has the same four buttons after every fight and the player learns where they are. Plain C# for the tests.
/// </summary>
public static class NextSteps
{
    public static readonly string[] Ids = ["treat", "loot", "prisoners", "leave"];

    /// <param name="wounds">wounds of the hero worth a line (the report's list) plus the minor ones</param>
    /// <param name="bleeding">wounds still bleeding</param>
    /// <param name="spoils">items on the ground and arrows to gather</param>
    /// <param name="yielded">the foes who yielded</param>
    public static IReadOnlyList<NextStep> Plan(int wounds, int bleeding, int spoils, int yielded)
    {
        return
        [
            new("treat", "pp_next_treat", wounds > 0 || bleeding > 0, "pp_next_why_treat"),
            new("loot", "pp_next_loot", spoils > 0, "pp_next_why_loot"),
            new("prisoners", "pp_next_prisoners", yielded > 0, "pp_next_why_prisoners"),
            new("leave", "pp_next_leave", true, ""),
        ];
    }
}

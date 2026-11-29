using Ravensguard.Content;
using Ravensguard.Sim.Autopilot;

namespace Ravensguard.Sim.Characters;

/// <summary>One step of the Journal's Ambitions tab: done, the one being worked on (with its progress and the condition that holds it back) or still to come.</summary>
public sealed record AmbitionStepRow(string Id, string Name, string Description, int ProgressPm, AmbitionStepState State, string LimitingCondition, bool NeedsYou);

public enum AmbitionStepState : byte { Done, Current, Later }

/// <summary>
/// P8-CX-2 (the Journal's Ambitions tab, ambitions spec 3.2 and 5): what the tab shows of the hero's ambition, read from the hero's record, the ambition tree and the facts the progress rules read. Pure and stateless.
/// A step's limiting condition is the one with the lowest progress; <c>NeedsYou</c> is true when the means table has no way the autopilot could move that condition (a <c>none</c> row, or no row), so the tab can
/// say "it needs you" before the autopilot gets stuck on it (<c>rules_realm</c> and <c>founded_faction</c> are such conditions).
/// </summary>
public sealed record AmbitionTabView(bool HasAmbition, string Id, string Name, string Description, string Tier, IReadOnlyList<AmbitionStepRow> Steps, IReadOnlyList<(string Id, string Name)> Offered, IReadOnlyList<(string Id, string Name)> Done, IReadOnlyDictionary<string, string>? OfferedText = null)
{
    public static AmbitionTabView Of(HeroRecord hero, AmbitionTree tree, AmbitionFacts facts, IReadOnlyList<MeansDef> means)
    {
        var offered = hero.Offered.Select(id => (id, tree.Get(id)?.Name ?? id)).ToList();
        var text = hero.Offered.ToDictionary(id => id, id => tree.Get(id)?.Description ?? "");
        var done = hero.AmbitionsDone.Select(d => (d.Id, tree.Get(d.Id)?.Name ?? d.Id)).ToList();
        var amb = hero.AmbitionId.Length > 0 ? tree.Get(hero.AmbitionId) : null;
        if (amb == null) return new AmbitionTabView(false, "", "", "", "", [], offered, done, text);
        var rows = new List<AmbitionStepRow>();
        for (int i = 0; i < amb.Steps.Count; i++)
        {
            var s = amb.Steps[i];
            if (i < hero.Milestone || hero.IsDone(amb.Id)) { rows.Add(new AmbitionStepRow(s.Id, s.Name, s.Description, AmbitionRules.Full, AmbitionStepState.Done, "", false)); continue; }
            if (i > hero.Milestone) { rows.Add(new AmbitionStepRow(s.Id, s.Name, s.Description, 0, AmbitionStepState.Later, "", false)); continue; }
            var lim = AmbitionPlanner.Limiting(s, facts);
            bool needs = lim != null && !means.Any(m => m.Condition == lim.Id && m.Directive != "none");
            rows.Add(new AmbitionStepRow(s.Id, s.Name, s.Description, AmbitionRules.StepProgress(s, facts), AmbitionStepState.Current, lim?.Id ?? "", needs));
        }
        return new AmbitionTabView(true, amb.Id, amb.Name, amb.Description, amb.Tier, rows, offered, done, text);
    }
}

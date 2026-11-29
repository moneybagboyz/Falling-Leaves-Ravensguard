using Ravensguard.Sim.Armies;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.WarSupply;

namespace Ravensguard.Sim.Siege;

public sealed partial class SiegeWorld
{
    // ------------------------------------------------------------------ the hero's siege (P8-CL-5, town walls 9b)

    /// <summary>What the hero's order answers with: whether it was done, the text key of the answer, the place of the siege and a number of days where the answer has one.</summary>
    public readonly record struct HeroAnswer(bool Ok, string Key, int Place = -1, int Days = 0);

    /// <summary>The open siege a host lays, if any.</summary>
    public SiegeRow? OpenOf(int hostId) => Peek?.OfHost(hostId);

    /// <summary>
    /// The hero's own day at a siege (the AI's <c>Choose</c> without its storm): the camp's carpenters lay and finish the engines, the quartermaster keeps the shot and the timber stocked, men who left are replaced at the benches. The hero storms when he orders it
    /// (<see cref="HeroStorm"/>), never of the camp's own accord, and he is offered no terms (his is the choice).
    /// </summary>
    private void HeroDay(ArmyEnv e, SiegeRow s, ArmyHost host, List<ulong> men)
    {
        var walls = WallsOf?.Invoke(s.Place);
        if (walls != null) { PlanEngines(e, s, host, walls); Refill(s, men); Provision(s, (int)e.Day); }
    }

    /// <summary>
    /// The hero lifts the siege his host lays: <c>siege_abandoned</c> on the chain of the siege (the cause: his order), the blockade off, the host camped where it stands and no longer on a campaign. The siege book keeps the row; a host that
    /// lays no siege answers with its reason.
    /// </summary>
    public HeroAnswer HeroLift(ArmyEnv e, int hostId)
    {
        _lastHour = e.Hour; _env = e;
        if (OpenOf(hostId) is not { } s) return new(false, "ars_no_siege");
        if (s.State == SiegeState.Assault) return new(false, "ars_assault_on", s.Place);
        Lift(e, s, "ch_note_sg_ordered");
        if (Armies.Book.Hosts.TryGetValue(hostId, out var host)) Armies.StandDown(host);
        return new(true, "ars_lifted", s.Place);
    }

    /// <summary>
    /// The hero orders the storm now: the same assault the besiegers' brain makes (the live bubble when the hero is near, else the abstract rule), after the lines are up and the cooldown of the last assault. The outcome, the dead, the prisoners and the
    /// place's fall are the existing rules' (<see cref="Assault"/> and <c>Finish</c>), on the siege's chain; the hero's host does not sack unbidden.
    /// </summary>
    public HeroAnswer HeroStorm(ArmyEnv e, int hostId)
    {
        _lastHour = e.Hour; _env = e;
        if (OpenOf(hostId) is not { } s || !Armies.Book.Hosts.TryGetValue(hostId, out var host)) return new(false, "ars_no_siege");
        if (s.State == SiegeState.Assault) return new(false, "ars_assault_on", s.Place);
        if (s.State == SiegeState.Investing) return new(false, "ars_lines", s.Place);
        int day = (int)e.Day;
        if (s.AssaultDay >= 0 && day - s.AssaultDay < SiegeConfig.AssaultCooldown) return new(false, "ars_rest", s.Place, SiegeConfig.AssaultCooldown - (day - s.AssaultDay));
        var men = Besiegers(s); if (men.Count == 0) return new(false, "ars_no_men", s.Place);
        var garrison = Garrison(s.Place); bool breach = IsBreachOpen(s);
        Assault(e, s, host, men, garrison, breach, walled: WallsOf?.Invoke(s.Place) != null);
        return new(true, "ars_storm", s.Place);
    }
}

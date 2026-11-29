using Ravensguard.Sim.Core;
using Ravensguard.Sim.Save;

namespace Ravensguard.Sim.Combat.Melee2;

/// <summary>
/// P8-PF-3 (PF-9, phase-4 S10): the saved serial of bout fight ids. It is the world's own id allocator (saved in the meta section with every other counter, so no new save key), kind <see cref="IdKind.Other"/>: each bout takes the next
/// one, two bouts never share it, and a load carries on from where the save left off. Call at a barrier (the allocator is the sim's).
/// </summary>
public static class FightSerials
{
    /// <summary>The next bout serial of the world (1 or more).</summary>
    public static ulong Next(WorldState st) => st.Ids.Allocate(IdKind.Other).Counter;
}

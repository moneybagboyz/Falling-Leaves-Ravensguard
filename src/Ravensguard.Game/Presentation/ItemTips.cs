using System.Globalization;
using Ravensguard.Sim.Goods;

namespace Ravensguard.Game.Presentation;

/// <summary>
/// The numbers of the item tooltips (P8-PP-2, presentation polish 2.2): "Edge 82%" is a weapon's edge against the same weapon new (the condition factor, 400 + 600 x condition, so a piece at 700 permille is 82%) and
/// "Protection x1.4" is an armour's tier against the base for its slot (a plain piece is x1). Plain C# for the tests.
/// </summary>
public static class ItemTips
{
    /// <summary>The edge as a whole percent of the weapon new.</summary>
    public static int EdgePct(int conditionPm) => QualityTiers.ConditionFactorPm(conditionPm) / 10;

    /// <summary>The protection multiplier of a tier against the base for its slot, to at most two decimals ("1.4", "1.0", "1.25").</summary>
    public static string ProtectionX(int combatPm) => (combatPm / 1000.0).ToString("0.0#", CultureInfo.InvariantCulture);
}

namespace Ravensguard.Game.Presentation;

/// <summary>The station filter of the craft screen (P8-PP-2: Q on a station opens it filtered). Plain C# for the tests.</summary>
public static class CraftFilter
{
    /// <summary>True when a recipe needing <paramref name="workstation"/> (null: none) is left out for the filter. An empty filter hides nothing; a station filter shows the recipes that need that station.</summary>
    public static bool Hides(string stationFilter, string? workstation) => stationFilter.Length > 0 && workstation != stationFilter;
}

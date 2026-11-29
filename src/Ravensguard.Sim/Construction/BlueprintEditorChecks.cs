using Ravensguard.Content;
using Ravensguard.Sim.Building;

namespace Ravensguard.Sim.Construction;

/// <summary>What the player's blueprint editor knows about the text on screen: the problems (file, line, field, cause), and the parsed entry and grid when it reads as a building.</summary>
public sealed record EditorCheck(IReadOnlyList<BlueprintProblem> Problems, BlueprintEntry? Entry, BuildingGrid? Grid)
{
    public bool Ok => Problems.All(p => !p.Fatal);
}

/// <summary>
/// P8-MD-2 (modding 3.2, MD-6): the checks the player's editor makes on each change to a blueprint's text. The text is read by the mod loader's own reader (a syntax error or an unknown field names its line), then the
/// CI blueprint checks run on it: legend ids resolve, rows are rectangular, every room is reachable from an outside door, every declared purpose can be satisfied and <see cref="RoomDetector"/> agrees. Each problem
/// carries the file, the line and the field of the property it speaks of. Pure: the same text gives the same list.
/// </summary>
public static class BlueprintEditorChecks
{
    public static EditorCheck Check(string text, string file, BuildingLibrary lib)
    {
        var report = new ContentReport();
        var problems = new List<BlueprintProblem>();
        var defs = new ModLoader().ReadText<BlueprintDef>(text, file, report);
        foreach (var e in report.Errors)
            problems.Add(new BlueprintProblem(e.Location?.File ?? file, e.Location?.Line ?? 0, e.Location?.Column ?? 0, FieldOf(e.Message), "text", e.Message, true));
        if (report.HasErrors || defs.Count == 0)
        {
            if (problems.Count == 0) problems.Add(new BlueprintProblem(file, 1, 1, "", "text", "the text holds no blueprint entry", true));
            return new EditorCheck(problems, null, null);
        }
        if (defs.Count > 1) problems.Add(new BlueprintProblem(file, defs[1].Location.Line, defs[1].Location.Column, "id", "text", "a blueprint file holds one blueprint; the second starts here", true));
        var (def, loc, props) = defs[0];
        var entry = new BlueprintEntry(def, loc, props);
        var issues = new List<BlueprintIssue>();
        var grid = lib.Parse(entry, issues);
        if (grid != null) issues = BlueprintValidator.Validate(entry, lib);
        foreach (var i in issues)
        {
            var at = i.Location ?? loc;
            problems.Add(new BlueprintProblem(at.File, at.Line, at.Column, PlayerBlueprintMod.FieldOfCode(i.Code, entry, at), i.Code, i.Message, grid == null));
        }
        problems.Sort((a, b) => a.Line != b.Line ? a.Line.CompareTo(b.Line) : string.CompareOrdinal(a.Code, b.Code));
        return new EditorCheck(problems, entry, grid);
    }

    private static string FieldOf(string message)
    {
        foreach (var f in new[] { "legend", "rows", "rooms", "levels", "fixtures", "cultures", "wealth", "id", "name", "type" })
            if (message.Contains("\"" + f + "\"", StringComparison.Ordinal) || message.Contains("'" + f + "'", StringComparison.Ordinal) || message.Contains("$." + f, StringComparison.Ordinal)) return f;
        return "";
    }
}

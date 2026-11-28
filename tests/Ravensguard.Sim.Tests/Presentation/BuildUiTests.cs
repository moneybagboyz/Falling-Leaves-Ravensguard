using Ravensguard.Game.Presentation;
using Ravensguard.Sim.Tests.Combat.Flavour;

namespace Ravensguard.Sim.Tests.Presentation;

/// <summary>The crafting and build mode items of P8-PP-2 that are plain rules: the station filter, build mode's verbs, the part grid, the survey text and the walkers' step.</summary>
public class BuildUiTests(FlavourFixture fx) : IClassFixture<FlavourFixture>
{
    [Fact]
    public void CraftFilter_AStationShowsWhatItMakes()
    {
        Assert.False(CraftFilter.Hides("", "forge")); Assert.False(CraftFilter.Hides("", null));
        Assert.False(CraftFilter.Hides("forge", "forge"));
        Assert.True(CraftFilter.Hides("forge", "loom")); Assert.True(CraftFilter.Hides("forge", null));
    }

    [Fact]
    public void BuildVerbs_QAndE_AreBuildActions_ShownOnTheOverlay_WithTheWorldKeysKept()
    {
        var root = Dialogue.TalkKit.Root();
        var defs = File.ReadAllText(Path.Combine(root, "src", "Ravensguard.Game", "Input", "InputDefs.cs"));
        Assert.Contains("A(B, \"verbs\", K(Key.Q))", defs); Assert.Contains("A(B, \"act\", K(Key.E))", defs);
        Assert.True(fx.En.ContainsKey("ACTION_BUILD_VERBS") && fx.En.ContainsKey("ACTION_BUILD_ACT"));
        var overlay = File.ReadAllText(Path.Combine(root, "src", "Ravensguard.Game", "UI", "ControlsOverlay.cs"));
        Assert.Contains("[.. Of(InputContext.Build), .. BuildWorldKept]", overlay);
        // the World keys the overlay lists are the ones the key map keeps in build mode
        var keymap = File.ReadAllText(Path.Combine(root, "src", "Ravensguard.Game", "Input", "KeyMap.cs"));
        var kept = System.Text.RegularExpressions.Regex.Match(keymap, "BuildKeptWorld = new HashSet<string>\\s*\\{(?<b>.*?)\\};", System.Text.RegularExpressions.RegexOptions.Singleline).Groups["b"].Value;
        var keptNames = System.Text.RegularExpressions.Regex.Matches(kept, "\"([a-z_0-9]+)\"").Select(m => m.Groups[1].Value).ToList();
        var listed = System.Text.RegularExpressions.Regex.Match(overlay, "BuildWorldKept = \\[\\.\\. new\\[\\] \\{(?<b>.*?)\\}", System.Text.RegularExpressions.RegexOptions.Singleline).Groups["b"].Value;
        var listedNames = System.Text.RegularExpressions.Regex.Matches(listed, "\"([a-z_0-9]+)\"").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(keptNames.Order(StringComparer.Ordinal), listedNames.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void PartGrid_FoldsPartsToCells_TheWorstOneShows_EachStateHasItsOwnMark()
    {
        var cells = PartCells.Fold([new(0, 0, 0, 2, 1000), new(0, 0, 0, 3, 0), new(1, 0, 0, 2, 600), new(0, 1, 0, 0, 0), new(2, 1, 1, 1, 0)]);
        Assert.Equal(4, cells.Count);
        Assert.Equal(CellState.Broken, cells.First(c => c.X == 0 && c.Y == 0).State); Assert.Equal(2, cells.First(c => c.X == 0 && c.Y == 0).Parts);
        Assert.Equal(CellState.Worn, cells.First(c => c.X == 1).State);
        Assert.Equal(CellState.ToFit, cells.First(c => c.Y == 1 && c.Deck == 0).State);
        Assert.Equal(CellState.Fitting, cells.First(c => c.Deck == 1).State);
        Assert.Equal(5, Enum.GetValues<CellState>().Select(PartCells.Mark).Distinct().Count());
        Assert.True(fx.En.ContainsKey("pp_veh_legend") && fx.En.ContainsKey("pp_veh_deck"));
    }

    [Fact]
    public void SurveyCopy_IsInOrder_AndBounded()
    {
        var t = SurveyCopy.Text("Survey", [new(9, 2, "c"), new(3, 5, "b"), new(3, 1, "a")]);
        Assert.Equal("Survey\na\nb\nc\n", t);
        var many = Enumerable.Range(0, SurveyCopy.MaxLines + 50).Select(i => new SurveyCopy.Line(i, 0, "x"));
        Assert.Equal(SurveyCopy.MaxLines + 1, SurveyCopy.Text("h", many).Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Fact]
    public void Walkers_WalkAtTheBridgePace_ArriveAndStop_AndATeleportIsSetDown()
    {
        float x = 0, y = 0;
        Assert.True(WalkerStep.Move(ref x, ref y, 320, 0, 0.5f, out var dx, out _));
        Assert.Equal(WalkerStep.SpeedPx * 0.5f, x, 0.01); Assert.True(dx > 0);
        Assert.True(WalkerStep.Move(ref x, ref y, 320, 0, 2f, out _, out _)); Assert.Equal(320f, x);       // the last step lands on it, still walking that step
        Assert.False(WalkerStep.Move(ref x, ref y, 320, 0, 1f, out _, out _));
        float fx = 0, fy = 0;
        Assert.False(WalkerStep.Move(ref fx, ref fy, WalkerStep.TeleportPx + 10, 0, 0.05f, out _, out _)); Assert.Equal(WalkerStep.TeleportPx + 10, fx);
        var root = Dialogue.TalkKit.Root();
        var street = File.ReadAllText(Path.Combine(root, "src", "Ravensguard.Game", "World", "StreetView.Build.cs"));
        Assert.Contains("_walkers?.SetWants(", street);
        Assert.DoesNotContain("person.peasant_hat", street);               // the standing cut-outs are gone: the crew is walkers now
    }
}

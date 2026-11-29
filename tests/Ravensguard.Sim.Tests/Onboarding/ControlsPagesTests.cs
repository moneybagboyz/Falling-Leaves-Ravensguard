using System.Text.RegularExpressions;
using Ravensguard.Sim.Tests.Dialogue;

namespace Ravensguard.Sim.Tests.Onboarding;

/// <summary>
/// P8-CX-2, CX-12 (the source half; the Game's self-test runs the other half against the live key map): the controls overlay has a page for every <c>InputContext</c> that <c>InputDefs</c> uses,
/// every page reads its keys from the key map (never from a table of its own), and every page's title is a string.
/// </summary>
public class ControlsPagesTests
{
    static string Game(params string[] p) => File.ReadAllText(Path.Combine([TalkKit.Root(), "src", "Ravensguard.Game", .. p]));

    [Fact]
    public void CX12_The_overlay_has_a_page_for_every_context_InputDefs_uses_and_reads_the_bound_keys()
    {
        string enumSrc = Game("Input", "InputAction.cs"), defs = Game("Input", "InputDefs.cs"), overlay = Game("UI", "ControlsOverlay.cs");
        var body = Regex.Match(enumSrc, @"enum InputContext\s*\{(?<b>.*?)\}", RegexOptions.Singleline).Groups["b"].Value;
        var contexts = Regex.Matches(Regex.Replace(body, @"///[^\n]*", ""), @"\b([A-Z][A-Za-z]+)\b").Select(m => m.Groups[1].Value).Distinct().ToList();
        Assert.True(contexts.Count >= 18, string.Join(",", contexts));
        var used = Regex.Matches(defs, @"InputContext\.([A-Za-z]+)").Select(m => m.Groups[1].Value).Where(contexts.Contains).Distinct().ToList();
        Assert.Equal(contexts.OrderBy(x => x).ToList(), used.OrderBy(x => x).ToList());           // InputDefs uses every context there is
        var views = overlay[overlay.IndexOf("Views() =>", StringComparison.Ordinal)..overlay.IndexOf("public static OverlayView View(", StringComparison.Ordinal)];
        var paged = Regex.Matches(views, @", InputContext\.([A-Za-z]+)\)").Select(m => m.Groups[1].Value).Distinct().ToList();
        Assert.True(contexts.All(paged.Contains), "no overlay page for: " + string.Join(", ", contexts.Except(paged)));
        // the rows come from the key map in force now, so a rebind shows; a page names its title as a string
        Assert.Contains("InputBootstrap.Map", overlay);
        Assert.Contains("map.Get(id)", overlay);
        var en = TalkKit.EnCsv();
        foreach (Match m in Regex.Matches(views, @"new\(""([a-z_]+)"","))
            Assert.True(en.ContainsKey("OVERLAY_" + m.Groups[1].Value.ToUpperInvariant()), "no title string for the page " + m.Groups[1].Value);
    }
}

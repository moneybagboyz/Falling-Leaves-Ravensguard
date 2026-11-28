using System.Text.RegularExpressions;

namespace Ravensguard.Sim.Tests.Presentation;

/// <summary>
/// PP-9 (P8-PP-2, the G5 threading pass): no UI property is set off the main thread. The check reads the Game source: the body of every <c>ContinueWith(...)</c>, <c>Task.Run(...)</c>, <c>new Thread(...)</c>
/// and <c>ThreadPool</c> call is a pool-thread body, and one that touches a node (sets a UI property, adds or frees a child, refreshes a panel, shows a toast) must hand the touch to the main thread with
/// <c>CallDeferred</c> inside it. Plain data (a field of numbers or lists, a queue the main thread polls) may be set there; the sites that do are listed with the reason, so a new one is looked at.
/// </summary>
public class ThreadingTests
{
    static readonly Regex Starts = new(@"\.ContinueWith\(|Task\.Run\(|new Thread\(|ThreadPool\.QueueUserWorkItem\(", RegexOptions.Compiled);
    // a statement that touches a node or a control
    static readonly Regex Touch = new(@"\.(Text|Visible|Texture|Modulate|Disabled|TooltipText|Position|Size|Color|Name|ButtonPressed|Value|MaxValue)\s*=[^=]|\bAddChild\(|\bRemoveChild\(|\bQueueFree\(|\.Refresh\(|ShowToast\(|ShowModal\(|\.Push\(|\.Pop\(|\.Replace\(|GetNode", RegexOptions.Compiled);

    static string Root() => Dialogue.TalkKit.Root();

    /// <summary>The text of the call's argument list, from the opening parenthesis to its match (strings and comments are not special-cased: good enough to find the body).</summary>
    static string Args(string src, int open)
    {
        int depth = 0;
        for (int i = open; i < src.Length; i++)
        {
            if (src[i] == '(') depth++;
            else if (src[i] == ')' && --depth == 0) return src.Substring(open, i - open + 1);
        }
        return src.Substring(open);
    }

    [Fact]
    public void PP9_NoPoolThreadBodyTouchesTheUiWithoutCallDeferred()
    {
        var game = Path.Combine(Root(), "src", "Ravensguard.Game");
        var bad = new List<string>(); int sites = 0;
        foreach (var f in Directory.EnumerateFiles(game, "*.cs", SearchOption.AllDirectories))
        {
            if (f.Contains(Path.DirectorySeparatorChar + ".godot" + Path.DirectorySeparatorChar)) continue;
            string src = File.ReadAllText(f);
            foreach (Match m in Starts.Matches(src))
            {
                sites++;
                string body = Args(src, m.Index + m.Length - 1);
                if (body.Contains("CallDeferred")) { var stripped = Regex.Replace(body, @"Callable\.From\(.*?\)\.CallDeferred\(\)", "", RegexOptions.Singleline); if (!Touch.IsMatch(stripped)) continue; }
                else if (!Touch.IsMatch(body)) continue;
                int line = src.Substring(0, m.Index).Count(c => c == '\n') + 1;
                bad.Add(Path.GetRelativePath(game, f) + ":" + line);
            }
        }
        Assert.True(sites > 5, "the scan found the pool calls (" + sites + ")");
        Assert.True(bad.Count == 0, "pool-thread bodies that touch the UI off the main thread: " + string.Join(", ", bad));
    }

    [Fact]
    public void PP9_TheTwoFoundInThePassGoThroughCallDeferred()
    {
        var game = Path.Combine(Root(), "src", "Ravensguard.Game", "World");
        Assert.Contains("Callable.From(() => { _bDesigns = made; }).CallDeferred()", File.ReadAllText(Path.Combine(game, "StreetView.BuildMode.cs")));
        Assert.Contains("Callable.From(() => _talk.Refresh()).CallDeferred()", File.ReadAllText(Path.Combine(game, "StreetView.Talk.cs")));
    }
}

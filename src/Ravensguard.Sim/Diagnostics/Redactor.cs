using System.Text.RegularExpressions;

namespace Ravensguard.Sim.Diagnostics;

/// <summary>
/// Strips the tester's identity out of text (testers spec 3.2, 4.6): the home folder and the user name in any path become <c>~</c>.
/// Machine names and environment variables are never written in the first place. <see cref="RedactReport"/> goes further for a report that may be sent (release spec 3.3).
/// </summary>
public sealed class Redactor
{
    private readonly string[] _homes;
    private readonly string[] _userData;
    private readonly string? _user;
    private readonly string[] _extra = [];
    private static readonly Regex HomePath = new(@"(?:/home/|/Users/|[A-Za-z]:[\\/]+Users[\\/]+)[^/\\\s""':;,|]+", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // a directory path on this machine: a drive or ~, then folders and slashes (the file name after it stays: "Foo.cs:line 5" is what a developer reads)
    private static readonly Regex WinDirs = new(@"(?:\b[A-Za-z]:|~)[\\/]+(?:[^\\/\s""'<>|:;,*?()\[\]{}]+[\\/]+)*", RegexOptions.Compiled);
    private static readonly Regex UnixDirs = new(@"(?<![\w:/.~<>\\])/(?:[^/\s""'<>|:;,()\[\]{}\\]+/)+", RegexOptions.Compiled);

    /// <summary>A redactor for a given home folder and user name (tests pass a fake pair). <paramref name="userDataDir"/> is where <c>user://</c> is on this disk: it is written as <c>user://</c>.</summary>
    public Redactor(string? home, string? userName, string? userDataDir = null)
    {
        _homes = Variants(home);
        _userData = Variants(userDataDir);
        _user = string.IsNullOrWhiteSpace(userName) || userName.Length < 3 ? null : userName;
    }

    private static string[] Variants(string? dir)
    {
        if (string.IsNullOrWhiteSpace(dir)) return [];
        string h = dir.TrimEnd('/', '\\');
        if (h.Length <= 1) return [];
        return new[] { h, h.Replace('\\', '/'), h.Replace('/', '\\') }.Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(x => x.Length).ToArray();
    }

    /// <summary>The same redactor that also replaces these names (the store account's display name, a name typed into a report) by <c>~</c>. Names under three letters are ignored, as the user name is.</summary>
    public Redactor WithNames(params string[] names)
    {
        var extra = names.Where(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length >= 3).Select(n => n.Trim());
        return new Redactor(_homes, _userData, _user, [.. _extra, .. extra]);
    }

    private Redactor(string[] homes, string[] userData, string? user, string[] extra) { _homes = homes; _userData = userData; _user = user; _extra = extra; }

    public static Redactor ForCurrentUser() => new(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.UserName);

    /// <summary>The text with every home path and user name replaced by <c>~</c>.</summary>
    public string Redact(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        foreach (var d in _userData) text = text.Replace(d, "user:/", StringComparison.OrdinalIgnoreCase);     // where user:// is on this disk is said by its engine name
        foreach (var h in _homes) text = text.Replace(h, "~", StringComparison.OrdinalIgnoreCase);
        text = HomePath.Replace(text, "~");
        if (_user != null) text = Regex.Replace(text, @"(?<![A-Za-z0-9])" + Regex.Escape(_user) + @"(?![A-Za-z0-9])", "~", RegexOptions.IgnoreCase);
        foreach (var n in _extra) text = Regex.Replace(text, @"(?<![A-Za-z0-9])" + Regex.Escape(n) + @"(?![A-Za-z0-9])", "~", RegexOptions.IgnoreCase);
        return text;
    }

    /// <summary>
    /// The text for a report that may leave the machine: <see cref="Redact"/>, then every folder path on this computer (a drive path, <c>~/...</c>, an absolute Unix path) reduced to
    /// <c>&lt;path&gt;/</c> and its file name. Only <c>user://</c> and <c>res://</c> (the game's own folders, by their engine names) stay. Release spec 3.3, RL-6.
    /// </summary>
    public string RedactReport(string text)
    {
        text = Redact(text);
        if (string.IsNullOrEmpty(text)) return text;
        text = WinDirs.Replace(text, "<path>/");
        text = UnixDirs.Replace(text, "<path>/");
        return text;
    }
}

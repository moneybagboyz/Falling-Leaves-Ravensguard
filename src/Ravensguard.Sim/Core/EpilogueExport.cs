using System.Text;
using System.Text.RegularExpressions;
using Ravensguard.Sim.Worlds;

namespace Ravensguard.Sim.Endings;

/// <summary>
/// The epilogue's text export (endings spec 5, P8-EN-2, gate EN-10): the same paragraphs the screen shows, a title and a subtitle above them, one blank line between. The game writes it to
/// <c>user://epilogues/&lt;world&gt;-&lt;hero&gt;.txt</c>; building it here keeps the screen and the file from ever telling two stories.
/// </summary>
public static class EpilogueExport
{
    /// <summary>The file's text: title, subtitle, then each paragraph, separated by blank lines and ended by a newline.</summary>
    public static string Text(string title, string subtitle, IEnumerable<string> paragraphs) =>
        title + "\n" + subtitle + "\n\n" + string.Join("\n\n", paragraphs) + "\n";

    /// <summary>The paragraphs back out of a file made by <see cref="Text"/> (the check that file and screen agree).</summary>
    public static List<string> ParagraphsOf(string text)
    {
        var parts = text.TrimEnd('\n').Split("\n\n");
        return parts.Length <= 1 ? [] : [.. parts.Skip(1)];
    }

    /// <summary>The file's name, <c>&lt;world&gt;-&lt;hero&gt;.txt</c>, each part reduced to lower-case letters and digits.</summary>
    public static string FileName(string worldId, string heroName) => WorldLibrary.Slug(worldId) + "-" + WorldLibrary.Slug(heroName) + ".txt";
}

/// <summary>
/// A stand-in for a translation (the pseudo-locale of the localisation spec, 3.2, in the small): every Latin letter of a template becomes an accented one, and the placeholders, the plural and
/// gender categories stay as they are, so a template still fills. A paragraph written through it that still shows an ASCII letter has a string that never went through the language table.
/// </summary>
public static class PseudoLocale
{
    private const string From = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private const string To = "áƀćđéƒĝħíĵķłṁñóþǫŕśţúṽŵẋýžÁßĆĐÉƑĜĦÍĴĶĿṀŃÓÞǪŔŚŢÚṼŴẊÝŽ";
    private static readonly Regex Protected = new(@"\{[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z]+)?|\|[a-z]+(?=:)", RegexOptions.Compiled);

    /// <summary>The pseudo form of a template: letters accented outside <c>{name</c>, <c>{name.form</c> and <c>|category:</c>.</summary>
    public static string Wrap(string s)
    {
        var sb = new StringBuilder(s.Length);
        int at = 0;
        foreach (Match m in Protected.Matches(s))
        {
            Map(sb, s, at, m.Index); sb.Append(m.Value); at = m.Index + m.Length;
        }
        Map(sb, s, at, s.Length);
        return sb.ToString();
    }

    private static void Map(StringBuilder sb, string s, int from, int to)
    {
        for (int i = from; i < to; i++) { int k = From.IndexOf(s[i]); sb.Append(k >= 0 ? To[k] : s[i]); }
    }
}

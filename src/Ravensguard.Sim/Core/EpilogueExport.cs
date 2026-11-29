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
/// A stand-in for a translation (the pseudo-locale of the localisation spec, 3.2): every Latin letter of a template becomes an accented one drawn from Latin-1 and Latin Extended-A (what the bundled pixel font has),
/// and the placeholders, the plural and gender categories and the BBCode tags stay as they are, so a template still fills. <see cref="Expand"/> also puts guillemets at both ends and makes the text 35% longer.
/// A paragraph written through it that still shows an ASCII letter has a string that never went through the language table.
/// </summary>
public static class PseudoLocale
{
    private const string From = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";
    /// <summary>The accented stand-in of each letter of <see cref="From"/>, in the same order (every one is in the bundled font: LC-3 checks it).</summary>
    public const string To = "áþćđéƒĝħíĵķłŋñóŗœřśţúŭŵźýžÁÞĆĐÉŦĜĦÍĴĶŁŊÑÓŖŒŘŚŢÚŬŴŹÝŽ";
    public const char Open = '\u00AB', Close = '\u00BB';
    private static readonly Regex Protected = new(
        @"\{\{|\}\}|\{\d+(?:[,:][^{}]*)?\}|\{[A-Za-z_][A-Za-z0-9_]*(?:\.[A-Za-z_]+)?(?::[^{}|]*)?\}|\{[A-Za-z_][A-Za-z0-9_]*(?:\.[A-Za-z_]+)?(?=\|)|\|[a-z_]+(?=:)|\\[nt\\""]|"
        + @"\[/?(?:b|i|u|s|color|font_size|url|center|right|indent|code|table|cell|img|hint|wave|shake|fade|bgcolor|fgcolor|lb|rb|outline_size|outline_color|font|ul|ol|p|char|pulse|tornado|rainbow)(?:[= ][^\]]*)?\]",
        RegexOptions.Compiled);

    /// <summary>The pseudo form of a template: letters accented outside <c>{name</c>, <c>{name.form</c>, <c>{0:money}</c>, <c>|category:</c> and BBCode tags.</summary>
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

    /// <summary>
    /// The pseudo-locale row of the spec: <see cref="Wrap"/>, guillemets at both ends, and 35% more characters (counted outside the placeholders) added as groups of tildes before the closing one, so a layout that would
    /// clip a longer language clips here. A text with no letter outside its placeholders (a number, a bare token) is left as it is.
    /// </summary>
    public static string Expand(string s)
    {
        int visible = 0, letters = 0, at = 0;
        foreach (Match m in Protected.Matches(s)) { Count(s, at, m.Index, ref visible, ref letters); at = m.Index + m.Length; }
        Count(s, at, s.Length, ref visible, ref letters);
        if (letters == 0) return s;
        int pad = (visible * 35 + 99) / 100;
        var sb = new StringBuilder(s.Length + pad + 4);
        sb.Append(Open).Append(Wrap(s));
        // tilde groups of four, a space between: a long row still wraps where a paragraph would
        for (int i = 0; i < pad; i++) sb.Append(i % 5 == 4 ? ' ' : '~');
        sb.Append(Close);
        return sb.ToString();
    }

    /// <summary>The placeholders, selects' category words, escapes and BBCode tags of a text, in order: what a language file must keep as it is.</summary>
    public static List<string> Spans(string s) => [.. Protected.Matches(s).Select(m => m.Value)];

    /// <summary>The text with those spans taken out: what a translator actually translates (and what is left to check for English).</summary>
    public static string Visible(string s) => Protected.Replace(s, "");

    private static void Count(string s, int from, int to, ref int visible, ref int letters)
    {
        for (int i = from; i < to; i++) { visible++; if (From.Contains(s[i])) letters++; }
    }

    private static void Map(StringBuilder sb, string s, int from, int to)
    {
        for (int i = from; i < to; i++) { int k = From.IndexOf(s[i]); sb.Append(k >= 0 ? To[k] : s[i]); }
    }
}

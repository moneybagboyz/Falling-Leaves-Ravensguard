using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Ravensguard.Content;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Dialogue;

namespace Ravensguard.Sim.Codex;

/// <summary>A manual page as shown: its title and body in the language of the text source, with every live number bound.</summary>
public sealed record ManualText(string Title, string Body, IReadOnlyList<string> Unbound);

/// <summary>
/// The binder and the renderer of the manual (phase-8 codex spec 3.1 and 3.5). A param's path <c>type:id:property.path</c> is read from the loaded content (so a mod's change shows), formatted in
/// the content's units with integer maths only, and put into the page's localised body at its <c>{param}</c> token; <c>{param.plural|one:..|other:..}</c> selects follow the language's plural rule on the
/// number shown. Key tokens (<c>{@action.id}</c>) are left for the game. Nothing here draws from the sim and nothing is built from English fragments.
/// </summary>
public static class ManualBinder
{
    static readonly Regex Token = new(@"\{([a-z][a-z0-9_]*)\}", RegexOptions.Compiled);
    static readonly Regex Head = new(@"\{([a-z][a-z0-9_]*)(?:\.|\})", RegexOptions.Compiled);

    /// <summary>Every <c>{name}</c> or <c>{name.form|...}</c> a template names (key tokens <c>{@..}</c> excluded).</summary>
    public static IReadOnlyList<string> NamesIn(string template)
    {
        var l = new List<string>();
        foreach (Match m in Head.Matches(template)) if (!l.Contains(m.Groups[1].Value)) l.Add(m.Groups[1].Value);
        return l;
    }

    /// <summary>Reads a content path; false when the type, the id or a property does not exist or is not a whole number.</summary>
    public static bool TryRead(ContentDatabase db, string path, out long value)
    {
        value = 0;
        var parts = path.Split(':');
        if (parts.Length != 3) return false;
        object? cur = db.GetEntry(parts[0], parts[1])?.Value;
        if (cur == null) return false;
        foreach (var seg in parts[2].Split('.'))
        {
            if (cur == null) return false;
            var t = cur.GetType();
            string want = seg.Replace("_", "");
            PropertyInfo? p = null;
            foreach (var pr in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var jn = pr.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name;
                if (jn != null ? jn == seg : string.Equals(pr.Name, want, StringComparison.OrdinalIgnoreCase)) { p = pr; break; }
            }
            if (p == null) return false;
            cur = p.GetValue(cur);
        }
        switch (cur)
        {
            case int i: value = i; return true;
            case long l: value = l; return true;
            case short s: value = s; return true;
            case byte b: value = b; return true;
            case bool bo: value = bo ? 1 : 0; return true;
            default: return false;
        }
    }

    /// <summary>A whole number over <paramref name="div"/> with at most one decimal (truncated), the decimal point a full stop, as the content's own units are written.</summary>
    public static string Fixed(long v, long div)
    {
        long a = v < 0 ? -v : v, whole = a / div, tenth = a % div * 10 / div;
        string s = tenth == 0 ? whole.ToString(CultureInfo.InvariantCulture) : whole.ToString(CultureInfo.InvariantCulture) + "." + tenth.ToString(CultureInfo.InvariantCulture);
        return v < 0 ? "-" + s : s;
    }

    /// <summary>The number as the page shows it, and the whole number the plural rule reads.</summary>
    public static (string Shown, long Whole) Format(long v, string fmt) => fmt switch
    {
        "pct" => (Fixed(v, 10), v / 10),
        "milli" => (Fixed(v, 1000), v / 1000),
        "x100" => (Fixed(v, 100), v / 100),
        "money" => (MoneyText.Format(v), v),
        _ => (v.ToString(CultureInfo.InvariantCulture), v),
    };

    public static readonly string[] Formats = ["int", "pct", "milli", "x100", "money"];

    /// <summary>Renders one page for a stage (0: not a monster; 1 to 3: rumoured, met, slain) in the text source's language.</summary>
    public static ManualText Render(CodexEntryDef d, int stage, ContentDatabase db, ITextSource text, ChronGrammar? grammar = null)
    {
        grammar ??= ChronGrammar.English;
        string title = text.T(d.TitleKey(stage)), body = text.T(d.BodyKey(stage));
        var shown = new Dictionary<string, string>(StringComparer.Ordinal);
        var whole = new Dictionary<string, long>(StringComparer.Ordinal);
        var unbound = new List<string>();
        foreach (var (name, p) in d.Params)
        {
            if (!TryRead(db, p.Path, out long v)) { unbound.Add(name); continue; }
            var (s, w) = Format(v, p.Format);
            shown[name] = s; whole[name] = w;
        }
        foreach (var n in NamesIn(body)) if (!shown.ContainsKey(n) && !unbound.Contains(n)) unbound.Add(n);
        body = ChronGrammar.Select(body, head =>
        {
            int dot = head.IndexOf('.');
            if (dot < 0 || head[(dot + 1)..] != "plural") return null;
            return whole.TryGetValue(head[..dot], out var w) ? grammar.Plural(w) : null;
        });
        body = Token.Replace(body, m => shown.TryGetValue(m.Groups[1].Value, out var s) ? s : m.Value);
        return new ManualText(title, body, unbound);
    }
}

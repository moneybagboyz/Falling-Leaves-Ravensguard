using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Ravensguard.Sim.Trade;

namespace Ravensguard.Sim.Core;

/// <summary>
/// P8-LC-1 (localisation 3.1): the string families of <c>localization/families.csv</c>. A family is a key prefix (<c>wm_</c>, <c>ACTION_</c>; a longer prefix wins) with the screen or system that shows it, a kind that
/// says how it sits on screen (and so its pixel limit at 1x), and a budget: the number of rows the family may hold. A new row in a full family needs a raised budget and a reason in the same commit. The same table is the
/// translators' context: where a row shows, how wide it may be, and (from the row's own text) what its tokens are.
/// </summary>
public sealed record StringFamily(string Prefix, string Kind, int MaxPx, int Budget, string Where, string Reason);

public static class StringFamilies
{
    /// <summary>The kinds and the pixel limit each gives at 1x (the 16 px text step): one line, or a wrapping column (the limit is its width; a word wider than the column is an error).</summary>
    public static readonly IReadOnlyDictionary<string, int> KindLimits = new Dictionary<string, int>
    {
        ["button"] = 220, ["label"] = 440, ["title"] = 640, ["line"] = 800, ["wrap"] = 560, ["template"] = 560,
    };

    /// <summary>True for a kind that sits on one line (its text may not be longer than the limit); a wrapping kind only needs each word to fit.</summary>
    public static bool IsOneLine(string kind) => kind is "button" or "label" or "title" or "line";

    /// <summary>The average advance of the bundled pixel font at 16 px, in pixels per character (measured over the English rows: the estimate the static check uses; the real measure is the pseudo-locale pass in the game).</summary>
    public const int PxPerChar = 8;

    public static List<StringFamily> Parse(string csv)
    {
        var list = new List<StringFamily>();
        foreach (var row in EnCsv.Rows(csv).Skip(1))
        {
            if (row.Count == 0 || row[0].Length == 0) continue;
            if (row.Count != 6) throw new FormatException("families.csv row " + row[0] + " has " + row.Count + " fields, not 6");
            list.Add(new StringFamily(row[0], row[1], int.Parse(row[2], CultureInfo.InvariantCulture), int.Parse(row[3], CultureInfo.InvariantCulture), row[4], row[5]));
        }
        return list;
    }

    /// <summary>The family of a key: the longest prefix that begins it, or null.</summary>
    public static StringFamily? Match(IReadOnlyList<StringFamily> families, string key)
    {
        StringFamily? best = null;
        foreach (var f in families)
            if (key.StartsWith(f.Prefix, StringComparison.Ordinal) && (best == null || f.Prefix.Length > best.Prefix.Length)) best = f;
        return best;
    }
}

/// <summary>The placeholders of a row: numbered (<c>{0}</c>, <c>{0:money}</c>), named (<c>{place}</c>, <c>{person.gen}</c>) and selects (<c>{days.plural|one:..|other:..}</c>).</summary>
public static class StringTokens
{
    private static readonly Regex Numbered = new(@"\{(\d+)(?:[,:][^{}]*)?\}", RegexOptions.Compiled);
    private static readonly Regex Named = new(@"\{([A-Za-z_][A-Za-z0-9_]*(?:\.[A-Za-z_]+)?)(?=[}|:])", RegexOptions.Compiled);

    /// <summary>The highest numbered placeholder plus one (0 when there is none).</summary>
    public static int ArgCount(string text)
    {
        int n = 0;
        foreach (Match m in Numbered.Matches(text)) n = Math.Max(n, int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) + 1);
        return n;
    }

    /// <summary>The distinct named tokens (a form or a select is listed by its head: <c>days.plural</c>), in order.</summary>
    public static List<string> Names(string text) => [.. Named.Matches(text).Select(m => m.Groups[1].Value).Distinct()];

    /// <summary>The note a translator gets for the tokens of a row: "{0} {1}" or "{place} {days.plural}", empty when there are none.</summary>
    public static string Note(string text)
    {
        var parts = new List<string>();
        int n = ArgCount(text);
        for (int i = 0; i < n; i++) parts.Add("{" + i + "}");
        parts.AddRange(Names(text).Select(t => "{" + t + "}"));
        return string.Join(" ", parts);
    }

    /// <summary>True when the braces of the text pair up (an escaped <c>{{</c> counts as none; a select's branches may hold <c>{n}</c>).</summary>
    public static bool Balanced(string text)
    {
        int depth = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if ((c == '{' || c == '}') && i + 1 < text.Length && text[i + 1] == c) { i++; continue; }
            if (c == '{') depth++;
            else if (c == '}' && --depth < 0) return false;
        }
        return depth == 0;
    }
}

/// <summary>
/// The freeze (localisation 3.1): a family's hash is the FNV-1a 64 of its rows (key, a zero, text, a newline), taken in key order. <c>localization/freeze.csv</c> holds each family's hash at the freeze; a row that changes
/// afterwards moves its family's hash and needs an entry in <c>localization/freeze_log.csv</c> (family, new hash, reason, part): the rule that lets UX-1 and the close-out change a string, with a reason.
/// </summary>
public static class StringFreeze
{
    public static string Hash(IEnumerable<KeyValuePair<string, string>> rows)
    {
        ulong h = 14695981039346656037UL;
        foreach (var r in rows.OrderBy(r => r.Key, StringComparer.Ordinal))
        {
            foreach (byte b in Encoding.UTF8.GetBytes(r.Key)) { h ^= b; h *= 1099511628211UL; }
            h ^= 0; h *= 1099511628211UL;
            foreach (byte b in Encoding.UTF8.GetBytes(r.Value)) { h ^= b; h *= 1099511628211UL; }
            h ^= (byte)'\n'; h *= 1099511628211UL;
        }
        return h.ToString("x16", CultureInfo.InvariantCulture);
    }

    /// <summary>The family prefix of each key (the longest family that begins it) with the hash of its rows.</summary>
    public static SortedDictionary<string, string> Hashes(IReadOnlyList<StringFamily> families, IReadOnlyDictionary<string, string> rows)
    {
        var by = new Dictionary<string, List<KeyValuePair<string, string>>>(StringComparer.Ordinal);
        foreach (var r in rows)
        {
            var f = StringFamilies.Match(families, r.Key);
            if (f == null) continue;
            if (!by.TryGetValue(f.Prefix, out var l)) by[f.Prefix] = l = [];
            l.Add(r);
        }
        var res = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (p, l) in by) res[p] = Hash(l);
        return res;
    }
}

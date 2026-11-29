using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Ravensguard.Sim.Core;

namespace Ravensguard.Game.Presentation;

/// <summary>
/// The words of a legacy chronicle entry (P8-CL-3, localisation LC-1): an entry whose writer still passes no text key (it carries ids in its subjects and plain values in its data, and some an English sentence in
/// <c>text</c>) is drawn from the template row <c>chl_&lt;type&gt;</c> of en.csv, filled from what the entry holds. The sim's records are not touched (no golden hash moves): this only reads them.
/// <para>
/// Tokens of a row: <c>{s1}</c> to <c>{s6}</c> the name of the entry's first to sixth subject; <c>{n1}</c> to <c>{n4}</c> and <c>{nl}</c> the numbers of the stored sentence (digits are the same in every language; the
/// names of the subjects are taken out first, so a place called "Sigiton 12" adds none); any other <c>{key}</c> the entry's data value of that key (a money key through the money words, a word through a
/// <c>chl_v_&lt;key&gt;_&lt;word&gt;</c> row when there is one). A row whose every token resolves wins; the variants <c>chl_&lt;type&gt;_a</c> to <c>_d</c> are tried first (the fuller sentences), the plain row last. A type with no row,
/// or with no row that fills, returns null and the caller shows what it showed before (the stored sentence, else the heading with who it concerned).
/// </para>
/// Plain C# (no Godot types): the tests compile it from here.
/// </summary>
public static class ChronicleLegacyText
{
    /// <summary>The data keys that hold an amount in mites; they are written through the game's money words.</summary>
    public static readonly HashSet<string> MoneyKeys = new(StringComparer.Ordinal)
    {
        "paid", "owed", "rent", "price", "licence", "fee", "wage", "wages", "total", "mites", "pay", "claimed", "distraint", "capital",      // data keys, not shown text
    };

    static readonly string[] Variants = ["_a", "_b", "_c", "_d", ""];
    static readonly Regex Token = new(@"\{([a-z][a-z0-9_]*)\}", RegexOptions.Compiled);
    static readonly Regex Number = new(@"\d[\d,]*\d|\d", RegexOptions.Compiled);

    /// <summary>The key of the row for a type id (a dot of a type id becomes an underscore).</summary>
    public static string KeyOf(string typeId) => "chl_" + typeId.Replace('.', '_');

    /// <summary>The tokens a row may use besides a data key: s1..s6, n1..n4, nl.</summary>
    public static bool IsPositional(string token) =>
        token == "nl" || token.Length == 2 && (token[0] == 'n' && token[1] is >= '1' and <= '4' || token[0] == 's' && token[1] is >= '1' and <= '6');

    /// <summary>The entry's line from its template row, or null when it has none that fills (or the entry is a keyed one).</summary>
    public static string? Line(ChronicleEntry e, Func<ulong, string> nameOf, Func<string, string> tr)
    {
        if (e.TextKey.Length > 0) return null;
        string baseKey = KeyOf(e.TypeId);
        foreach (var v in Variants)
        {
            string key = baseKey + v, row = tr(key);
            if (row.Length == 0 || row == key) continue;
            if (Fill(row, e, nameOf, tr) is { } line) return line;
        }
        return null;
    }

    /// <summary>The same through a chronicle view (the Chronicle screen and the defeat screen's why).</summary>
    public static string? Line(ChronicleEntry e, ChronicleView view, Func<string, string> tr) => Line(e, view.NameOf, tr);

    /// <summary>The number groups of a stored sentence, in order, with the subjects' names taken out first.</summary>
    public static List<string> NumbersOf(ChronicleEntry e, Func<ulong, string> nameOf)
    {
        var res = new List<string>();
        if (!e.Data.TryGetValue("text", out var text) || text.Length == 0) return res;
        foreach (var n in e.Subjects.Select(s => nameOf(s.Value)).Where(n => n.Length > 0).OrderByDescending(n => n.Length)) text = text.Replace(n, " ");
        foreach (Match m in Number.Matches(text)) res.Add(m.Value);
        return res;
    }

    static string? Fill(string row, ChronicleEntry e, Func<ulong, string> nameOf, Func<string, string> tr)
    {
        List<string>? nums = null;
        bool ok = true;
        string result = Token.Replace(row, m =>
        {
            if (!ok) return "";
            string v = Value(m.Groups[1].Value, e, nameOf, tr, ref nums);
            if (v.Length == 0) ok = false;
            return v;
        });
        return ok ? result : null;
    }

    static string Value(string t, ChronicleEntry e, Func<ulong, string> nameOf, Func<string, string> tr, ref List<string>? nums)
    {
        if (t.Length == 2 && t[0] == 's' && t[1] is >= '1' and <= '6')
        {
            int i = t[1] - '1';
            return i < e.Subjects.Count ? nameOf(e.Subjects[i].Value) : "";
        }
        if (IsPositional(t))
        {
            nums ??= NumbersOf(e, nameOf);
            if (t == "nl") return nums.Count > 0 ? nums[^1] : "";
            int k = t[1] - '1';
            return k < nums.Count ? nums[k] : "";
        }
        if (!e.Data.TryGetValue(t, out var raw) || raw.Length == 0) return "";
        if (MoneyKeys.Contains(t) && long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out long mites))
            return MoneyText.Format(mites, MoneyStyle.Amount, MoneyText.Words(tr));
        string vk = "chl_v_" + t + "_" + Slug(raw), word = tr(vk);
        return word.Length > 0 && word != vk ? word : raw;
    }

    /// <summary>A data word as the tail of a value row's key: lower case letters and digits, the rest an underscore.</summary>
    public static string Slug(string s)
    {
        var sb = new System.Text.StringBuilder();
        foreach (char c in s.ToLowerInvariant()) sb.Append(char.IsLetterOrDigit(c) ? c : '_');
        return sb.ToString().Trim('_');
    }
}

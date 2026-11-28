using System;
using System.Collections.Generic;
using System.Linq;

namespace Ravensguard.Game.Audio.Engine;

/// <summary>
/// The check CI runs on <c>THIRD_PARTY_AUDIO.md</c> (audio spec 3.6, AU-8): every audio file has a row with a source, an author and an allowed licence (CC0, royalty-free or commissioned; a
/// commissioned row also names the file of its terms). Rows are table lines: <c>| file | source | author | licence | terms |</c>. A row whose fields are <c>TBD</c> is a licence left to fill in:
/// it is reported, and the files that lack one are listed.
/// </summary>
public static class LicenceManifest
{
    public static readonly string[] Allowed = ["CC0", "royalty-free", "commissioned"];
    public static readonly string[] AudioExtensions = [".ogg", ".wav", ".mp3", ".flac", ".opus"];

    public sealed record Row(string File, string Source, string Author, string Licence, string Terms);

    public static List<Row> Parse(string text)
    {
        var rows = new List<Row>();
        foreach (var raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (!line.StartsWith('|')) continue;
            var c = line.Trim('|').Split('|').Select(x => x.Trim()).ToArray();
            if (c.Length < 4 || c[0].Length == 0 || c[0].Equals("file", StringComparison.OrdinalIgnoreCase) || c[0].All(ch => ch is '-' or ':' or ' ')) continue;
            rows.Add(new Row(c[0].Trim('`'), c[1], c[2], c[3], c.Length > 4 ? c[4] : ""));
        }
        return rows;
    }

    public static bool IsAudio(string path) => AudioExtensions.Contains(System.IO.Path.GetExtension(path).ToLowerInvariant());

    /// <summary>The problems found; empty when every file has a complete row with an allowed licence. <paramref name="files"/> are paths relative to <c>assets/audio</c>, forward slashes.</summary>
    public static List<string> Validate(IEnumerable<string> files, string manifest)
    {
        var problems = new List<string>();
        var rows = Parse(manifest);
        var byFile = new Dictionary<string, Row>(StringComparer.Ordinal);
        foreach (var r in rows)
        {
            if (!byFile.TryAdd(r.File, r)) problems.Add($"{r.File}: listed twice");
            if (r.Source.Length == 0 || r.Source.Equals("TBD", StringComparison.OrdinalIgnoreCase)) problems.Add($"{r.File}: no source");
            if (r.Author.Length == 0 || r.Author.Equals("TBD", StringComparison.OrdinalIgnoreCase)) problems.Add($"{r.File}: no author");
            if (!Allowed.Contains(r.Licence, StringComparer.OrdinalIgnoreCase)) problems.Add($"{r.File}: licence '{r.Licence}' is not one of {string.Join(", ", Allowed)}");
            else if (r.Licence.Equals("commissioned", StringComparison.OrdinalIgnoreCase) && (r.Terms.Length == 0 || r.Terms.Equals("TBD", StringComparison.OrdinalIgnoreCase))) problems.Add($"{r.File}: commissioned with no terms on file");
        }
        foreach (var f in files.Where(IsAudio)) if (!byFile.ContainsKey(f.Replace('\\', '/'))) problems.Add($"{f}: no row in THIRD_PARTY_AUDIO.md");
        return problems;
    }
}

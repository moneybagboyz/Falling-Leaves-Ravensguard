using System;
using System.Collections.Generic;
using System.Linq;
using Ravensguard.Content;

namespace Ravensguard.Game.Audio.Engine;

/// <summary>
/// Ambience by place, weather and hour band (audio spec 3.4): a row holds 1 or 2 loops; a missing cell falls back to the place in clear weather by day; a change crossfades in 3 s.
/// </summary>
public sealed class AmbienceMixer
{
    public const int FadeMs = 3000;
    public static readonly string[] Places = ["town", "village", "road", "forest", "marsh", "coast", "deck", "underground", "battle_camp"];
    public static readonly string[] Weathers = ["clear", "rain", "storm", "snow", "fog"];
    public static readonly string[] Hours = ["dawn", "day", "dusk", "night"];

    readonly Dictionary<(string, string, string), AmbienceDef> _rows = new();
    readonly Fader _fader = new();
    public string Current { get; private set; } = "";
    public IReadOnlyDictionary<string, float> Levels => _fader.Levels;

    public AmbienceMixer(IEnumerable<AmbienceDef> rows)
    {
        foreach (var r in rows.OrderBy(r => r.Id, StringComparer.Ordinal)) _rows.TryAdd((r.Place, r.Weather, r.Hour), r);
    }

    /// <summary>The hour band of a game hour 0 to 23: dawn 5 to 7, day 8 to 17, dusk 18 to 20, night 21 to 4.</summary>
    public static string HourBand(int hour) => hour switch { >= 5 and <= 7 => "dawn", >= 8 and <= 17 => "day", >= 18 and <= 20 => "dusk", _ => "night" };

    public AmbienceDef? Select(string place, string weather, string hourBand)
        => _rows.TryGetValue((place, weather, hourBand), out var r) ? r : _rows.GetValueOrDefault((place, "clear", "day"));

    public string FileOf(string loop)
    {
        foreach (var r in _rows.Values)
        {
            int i = r.Loops.IndexOf(loop);
            if (i >= 0) return i < r.Files.Count ? r.Files[i] : "";
        }
        return "";
    }

    public void Update(int dtMs, string place, string weather, string hourBand)
    {
        var row = Select(place, weather, hourBand);
        Current = row?.Id ?? "";
        _fader.SetTargets(row == null || row.Silent ? [] : row.Loops.Take(2).Select((l, i) => (l, i == 0 ? 1f : 0.7f)));
        _fader.Step(dtMs, FadeMs);
    }
}

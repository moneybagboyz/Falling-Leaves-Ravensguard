using System.Globalization;
using System.Text.Json;
using Ravensguard.Sim.Access;

namespace Ravensguard.Sim.Platform;

/// <summary>
/// Cloud sync of the settings and nothing else (release spec 3.2, D10): saves stay on the disk they were made on. One small file, <see cref="FileName"/>, holds the portable settings and the time they were
/// last changed; the newer side wins on start, and a change is pushed after it is saved. The display section (window mode, size, scale, frame cap, vsync) belongs to the machine and is never sent,
/// and neither are the profile's consent files or any path.
/// </summary>
public static class SettingsCloud
{
    public const string FileName = "settings.json";
    public const int Version = 1;
    /// <summary>The machine-bound keys: left alone in both directions.</summary>
    public static readonly string[] MachineBoundPrefixes = ["display/"];

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false, PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
    private sealed record Doc(int Version, long Stamp, SortedDictionary<string, string> Pairs);

    public static bool Portable(string key) => !MachineBoundPrefixes.Any(p => key.StartsWith(p, StringComparison.Ordinal));

    /// <summary>The cloud file for these settings, stamped (seconds since 1970 UTC, supplied by the caller: nothing here reads a clock).</summary>
    public static string Pack(PlayerSettings s, long stamp)
    {
        var pairs = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (k, v) in s.ToPairs()) if (Portable(k)) pairs[k] = v;
        return JsonSerializer.Serialize(new Doc(Version, stamp, pairs), Json);
    }

    /// <summary>Reads a cloud file; null when it is damaged or from a newer format.</summary>
    public static (long Stamp, IReadOnlyDictionary<string, string> Pairs)? Unpack(string text)
    {
        try
        {
            var d = JsonSerializer.Deserialize<Doc>(text, Json);
            if (d == null || d.Version != Version || d.Pairs == null) return null;
            return (d.Stamp, d.Pairs.Where(kv => Portable(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal));
        }
        catch (Exception) { return null; }
    }

    /// <summary>The settings with the cloud's portable values laid over them (every machine-bound value is the local one).</summary>
    public static PlayerSettings Apply(PlayerSettings local, IReadOnlyDictionary<string, string> remote)
    {
        var merged = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (k, v) in local.ToPairs()) merged[k] = v;
        foreach (var (k, v) in remote) if (Portable(k) && merged.ContainsKey(k)) merged[k] = v;
        return PlayerSettings.FromPairs(merged);
    }

    /// <summary>
    /// The start-up exchange: with the cloud on, a newer cloud file is applied (the returned settings, <c>Pulled</c>) and an older or missing one is replaced by the local settings (<c>Pushed</c>).
    /// <paramref name="localStamp"/> is when the local settings last changed (0: never recorded, so the cloud wins). Nothing is sent when the cloud is off.
    /// </summary>
    public static SyncResult Reconcile(IPlatform platform, PlayerSettings local, long localStamp)
    {
        if (!platform.IsAvailable || !platform.CloudEnabled) return new SyncResult(local, localStamp, false, false);
        if (platform.CloudRead(FileName, out var text) && Unpack(text) is { } remote)
        {
            if (remote.Stamp > localStamp) return new SyncResult(Apply(local, remote.Pairs), remote.Stamp, Pulled: true, Pushed: false);
            if (remote.Stamp == localStamp) return new SyncResult(local, localStamp, false, false);
        }
        bool sent = platform.CloudWrite(FileName, Pack(local, localStamp));
        return new SyncResult(local, localStamp, false, sent);
    }

    /// <summary>Pushes the settings after a change; false when the cloud is off or the write failed.</summary>
    public static bool Push(IPlatform platform, PlayerSettings local, long stamp)
        => platform.IsAvailable && platform.CloudEnabled && platform.CloudWrite(FileName, Pack(local, stamp));

    public readonly record struct SyncResult(PlayerSettings Settings, long Stamp, bool Pulled, bool Pushed);

    public static string StampText(long stamp) => stamp.ToString(CultureInfo.InvariantCulture);
}

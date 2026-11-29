namespace Ravensguard.Sim.Platform;

/// <summary>
/// What the game asks of the store it runs under (release spec 3.2, D10): the player's display name, achievements, the cloud for settings, the overlay's state and the Deck's resume signal.
/// <see cref="NoPlatform"/> is the backend for tests, builds outside Steam and a machine where Steam is not running; the game plays the same on it. A backend never throws to the caller:
/// a call that cannot be done returns false.
/// </summary>
public interface IPlatform : IDisposable
{
    /// <summary><c>none</c> or <c>steam</c>.</summary>
    string Name { get; }
    /// <summary>True when a real store backend is running (false on <see cref="NoPlatform"/>).</summary>
    bool IsAvailable { get; }
    /// <summary>The player's name at the store, or empty. For the screen only: it is never written to a log, a save or a report.</summary>
    string UserName { get; }
    /// <summary>The store's overlay is drawn over the game (the game pauses its own input then).</summary>
    bool OverlayActive { get; }
    /// <summary>Raised when the overlay opens or closes (<c>true</c> = open) and when the Deck wakes from suspend (<see cref="SuspendResumed"/>). Always on the thread that calls <see cref="Pump"/>.</summary>
    event Action<bool>? OverlayChanged;
    event Action? SuspendResumed;

    /// <summary>Tells the store an achievement is earned (by its platform id). True when the store took it; unlocking twice is fine.</summary>
    bool UnlockAchievement(string platformId);
    /// <summary>True when the store already shows the achievement as earned.</summary>
    bool IsAchievementUnlocked(string platformId);

    /// <summary>True when cloud files can be read and written (the account has it on).</summary>
    bool CloudEnabled { get; }
    bool CloudRead(string name, out string text);
    bool CloudWrite(string name, string text);

    /// <summary>Called once a frame on the main thread: lets the store deliver its callbacks.</summary>
    void Pump();
}

/// <summary>The platform that does nothing (tests, a build outside Steam, Steam not running). Every call says no; the game keeps its own achievements and settings.</summary>
public sealed class NoPlatform : IPlatform
{
    public static readonly NoPlatform Instance = new();
    public string Name => "none";
    public bool IsAvailable => false;
    public string UserName => "";
    public bool OverlayActive => false;
#pragma warning disable CS0067 // never raised: there is no overlay and no suspend here
    public event Action<bool>? OverlayChanged;
    public event Action? SuspendResumed;
#pragma warning restore CS0067
    public bool UnlockAchievement(string platformId) => false;
    public bool IsAchievementUnlocked(string platformId) => false;
    public bool CloudEnabled => false;
    public bool CloudRead(string name, out string text) { text = ""; return false; }
    public bool CloudWrite(string name, string text) => false;
    public void Pump() { }
    public void Dispose() { }
}

/// <summary>
/// A platform that keeps everything in memory (the tests' fake store: it records what the game told it, and it can be told the account has cloud on or off). It makes no call outside the process.
/// </summary>
public sealed class MemoryPlatform(string userName = "Player One", bool cloud = true) : IPlatform
{
    public string Name => "memory";
    public bool IsAvailable => true;
    public string UserName => userName;
    public bool OverlayActive { get; private set; }
    public event Action<bool>? OverlayChanged;
    public event Action? SuspendResumed;
    public SortedSet<string> Unlocked { get; } = new(StringComparer.Ordinal);
    public SortedDictionary<string, string> Files { get; } = new(StringComparer.Ordinal);
    public int Pumps { get; private set; }
    public bool UnlockAchievement(string platformId) { Unlocked.Add(platformId); return true; }
    public bool IsAchievementUnlocked(string platformId) => Unlocked.Contains(platformId);
    public bool CloudEnabled { get; set; } = cloud;
    public bool CloudRead(string name, out string text) { if (CloudEnabled && Files.TryGetValue(name, out var t)) { text = t; return true; } text = ""; return false; }
    public bool CloudWrite(string name, string text) { if (!CloudEnabled) return false; Files[name] = text; return true; }
    public void Pump() => Pumps++;
    public void SetOverlay(bool on) { OverlayActive = on; OverlayChanged?.Invoke(on); }
    public void Resume() => SuspendResumed?.Invoke();
    public void Dispose() { }
}

/// <summary>Picks the backend: the store's when it starts, otherwise <see cref="NoPlatform"/>. A backend that throws while starting is not an error: the game runs without it.</summary>
public static class PlatformChooser
{
    public static IPlatform Choose(Func<IPlatform?>? store, Action<string>? log = null)
    {
        if (store == null) return NoPlatform.Instance;
        try
        {
            var p = store();
            if (p is { IsAvailable: true }) { log?.Invoke("platform: " + p.Name); return p; }
            p?.Dispose();
        }
        catch (Exception ex) { log?.Invoke("platform: the store backend did not start (" + ex.GetType().Name + "); running without it"); }
        return NoPlatform.Instance;
    }
}

/// <summary>
/// Hands what the player earned to the platform (release spec 3.2). The game's own list is the truth: on start and after every unlock the platform is told each earned id (the store ignores one it
/// already has), so an offline spell or a first Steam launch catches up.
/// </summary>
public static class AchievementSync
{
    /// <summary>Tells the platform every achievement of the book; returns how many the platform took now (not counting those it already had).</summary>
    public static int Push(IPlatform platform, AchievementBook book, IReadOnlyDictionary<string, string> platformIds)
    {
        int taken = 0;
        if (!platform.IsAvailable) return 0;
        foreach (var id in book.Rows.Keys)
        {
            if (!platformIds.TryGetValue(id, out var pid)) continue;
            if (platform.IsAchievementUnlocked(pid)) continue;
            if (platform.UnlockAchievement(pid)) taken++;
        }
        return taken;
    }
}

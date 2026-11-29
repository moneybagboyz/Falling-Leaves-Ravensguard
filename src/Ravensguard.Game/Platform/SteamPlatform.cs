using System;
using System.Text;
using Ravensguard.Sim.Platform;
using Steamworks;

namespace Ravensguard.Game.Platform;

/// <summary>
/// The Steam backend of <see cref="IPlatform"/> (release spec 3.2, D10), over Steamworks.NET (MIT, from NuGet). It is only started when the build names a Steam app id (<c>ravensguard/steam_app_id</c> in the
/// project file, 0 until the store page exists) and Steam is running with the native library next to the game; in every other case <see cref="TryStart"/> returns null and the game runs on
/// <see cref="NoPlatform"/>. It cannot be exercised without a Steam client and an app id, so it has been compiled and read, not run: the integration steps are in <c>docs/release/builds.md</c>.
/// </summary>
public sealed class SteamPlatform : IPlatform
{
    Callback<GameOverlayActivated_t>? _overlay;
    Callback<AppResumingFromSuspend_t>? _resume;

    public string Name => "steam";
    public bool IsAvailable { get; private set; }
    public string UserName { get { try { return SteamFriends.GetPersonaName() ?? ""; } catch (Exception) { return ""; } } }
    public bool OverlayActive { get; private set; }
    public event Action<bool>? OverlayChanged;
    public event Action? SuspendResumed;

    SteamPlatform() { }

    /// <summary>Starts Steam for the app id. Null when the id is 0, the native library is missing, Steam is not running or the game was not started through Steam; <paramref name="relaunching"/> is true when Steam asked for the game to be started again through itself (the caller quits).</summary>
    public static SteamPlatform? TryStart(uint appId, out bool relaunching)
    {
        relaunching = false;
        if (appId == 0) return null;
        try
        {
            if (SteamAPI.RestartAppIfNecessary(new AppId_t(appId))) { relaunching = true; return null; }
            if (!SteamAPI.Init()) return null;
        }
        catch (DllNotFoundException) { return null; }
        catch (EntryPointNotFoundException) { return null; }
        catch (BadImageFormatException) { return null; }
        var p = new SteamPlatform { IsAvailable = true };
        p._overlay = Callback<GameOverlayActivated_t>.Create(c => { p.OverlayActive = c.m_bActive != 0; p.OverlayChanged?.Invoke(p.OverlayActive); });
        p._resume = Callback<AppResumingFromSuspend_t>.Create(_ => p.SuspendResumed?.Invoke());
        SteamUserStats.RequestCurrentStats();
        return p;
    }

    public bool UnlockAchievement(string platformId)
    {
        if (!IsAvailable) return false;
        try { return SteamUserStats.SetAchievement(platformId) && SteamUserStats.StoreStats(); }
        catch (Exception) { return false; }
    }

    public bool IsAchievementUnlocked(string platformId)
    {
        if (!IsAvailable) return false;
        try { return SteamUserStats.GetAchievement(platformId, out bool got) && got; }
        catch (Exception) { return false; }
    }

    public bool CloudEnabled
    {
        get { try { return IsAvailable && SteamRemoteStorage.IsCloudEnabledForAccount() && SteamRemoteStorage.IsCloudEnabledForApp(); } catch (Exception) { return false; } }
    }

    public bool CloudRead(string name, out string text)
    {
        text = "";
        try
        {
            if (!CloudEnabled || !SteamRemoteStorage.FileExists(name)) return false;
            int n = SteamRemoteStorage.GetFileSize(name);
            if (n <= 0 || n > 1 << 20) return false;                        // settings are a few hundred bytes: a bigger file is not ours
            var buf = new byte[n];
            if (SteamRemoteStorage.FileRead(name, buf, n) != n) return false;
            text = Encoding.UTF8.GetString(buf);
            return true;
        }
        catch (Exception) { return false; }
    }

    public bool CloudWrite(string name, string text)
    {
        try
        {
            if (!CloudEnabled) return false;
            var b = Encoding.UTF8.GetBytes(text);
            return b.Length <= 1 << 20 && SteamRemoteStorage.FileWrite(name, b, b.Length);
        }
        catch (Exception) { return false; }
    }

    public void Pump()
    {
        if (!IsAvailable) return;
        try { SteamAPI.RunCallbacks(); } catch (Exception) { /* a callback fault is the store's: the game goes on */ }
    }

    public void Dispose()
    {
        if (!IsAvailable) return;
        IsAvailable = false;
        _overlay?.Dispose(); _resume?.Dispose();
        try { SteamAPI.Shutdown(); } catch (Exception) { }
    }
}

using System;
using System.Linq;
using Godot;
using Ravensguard.Game.Diagnostics;
using Ravensguard.Sim.Platform;

namespace Ravensguard.Game.Platform;

/// <summary>
/// The platform the game runs under (release spec 3.2). <see cref="Current"/> is Steam when the build names an app id and Steam runs, otherwise <see cref="NoPlatform"/>; the game plays the same either way.
/// <c>--no-platform</c> forces <see cref="NoPlatform"/> (the smoke and the self-test pass it implicitly: they never reach the store).
/// </summary>
public static class PlatformHost
{
    public static IPlatform Current { get; private set; } = NoPlatform.Instance;

    /// <summary>The app id the build runs as (<c>ravensguard/steam_app_id</c> in the project file; 0 until the store page exists).</summary>
    public static uint SteamAppId => (uint)Math.Max(0, ProjectSettings.GetSetting("ravensguard/steam_app_id", 0).AsInt32());

    /// <summary>Picks the backend. Returns false when Steam asked for the game to be started again through itself (the caller quits).</summary>
    public static bool Init(string[] args)
    {
        bool relaunch = false;
        bool skip = args.Contains("--no-platform") || args.Contains("--smoke") || args.Contains("--selftest");
        Current = skip ? NoPlatform.Instance : PlatformChooser.Choose(() => SteamPlatform.TryStart(SteamAppId, out relaunch), m => GameDiagnostics.Info("platform", m));
        if (relaunch) return false;
        if (Current.IsAvailable)
        {
            if (Current.UserName.Length > 0) GameDiagnostics.AddRedactedNames(Current.UserName);      // the account name never reaches a report
            GameDiagnostics.Info("platform", "running under " + Current.Name);
        }
        else GameDiagnostics.Info("platform", "no store backend: running on the null platform");
        return true;
    }

    /// <summary>Once a frame, on the main thread.</summary>
    public static void Pump() => Current.Pump();

    public static void Shutdown() { try { Current.Dispose(); } catch (Exception) { } Current = NoPlatform.Instance; }

    /// <summary>For the self-test: puts a platform in place of the chosen one.</summary>
    internal static void Use(IPlatform p) => Current = p;
}

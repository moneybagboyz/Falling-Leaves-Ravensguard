using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Ravensguard.Content;
using Ravensguard.Game.Diagnostics;
using Ravensguard.Game.UI;
using Ravensguard.Game.UI.NewGame;
using Ravensguard.Sim.Platform;

namespace Ravensguard.Game.Platform;

/// <summary>
/// The game's achievements (release spec 3.2, D10): the definitions from the content, the profile's book (<c>user://profile/achievements.json</c>) and the unlock toast. They show in the game with or without Steam; when a
/// store backend runs, each unlock is also told to it (<see cref="AchievementSync"/>). The world is only ever read (<see cref="AchievementWatch"/>): an unlock changes nothing in a run.
/// </summary>
public static class AchievementService
{
    static IReadOnlyList<AchievementDef>? _defs;
    static AchievementBook? _book;
    static AchievementStore? _store;

    static string ProfileDir => ProjectSettings.GlobalizePath("user://profile");
    static AchievementStore Store => _store ??= new AchievementStore(ProfileDir);

    /// <summary>The definitions of the loaded content (mods included), in id order. Empty when the content could not be read.</summary>
    public static IReadOnlyList<AchievementDef> Defs
    {
        get
        {
            if (_defs != null) return _defs;
            try { _defs = NewGameServices.Content().Db.All<AchievementDef>().OrderBy(d => d.Id, StringComparer.Ordinal).ToList(); }
            catch (Exception ex) { GameDiagnostics.Warn("achievements", "the content could not be read: " + ex.Message); _defs = []; }
            return _defs;
        }
    }

    /// <summary>The profile's earned achievements.</summary>
    public static AchievementBook Book => _book ??= Store.Load();

    public static void Reset() { _defs = null; _book = null; _store = null; }

    public static IReadOnlyDictionary<string, string> PlatformIds() => Defs.ToDictionary(d => d.Id, d => d.PlatformName(), StringComparer.Ordinal);

    /// <summary>Tells the platform everything already earned (a first Steam start catches up with the profile).</summary>
    public static void SyncPlatform()
    {
        try { int n = AchievementSync.Push(PlatformHost.Current, Book, PlatformIds()); if (n > 0) GameDiagnostics.Info("achievements", $"{n} told to {PlatformHost.Current.Name}"); }
        catch (Exception ex) { GameDiagnostics.Warn("achievements", "the platform sync failed: " + ex.GetType().Name); }
    }

    /// <summary>Records what a look at the world found earned; announces and tells the platform of the new ones. Returns the new ids.</summary>
    public static IReadOnlyList<string> Apply(IReadOnlyList<string> earned, int day, bool ironman, ScreenRouter? router)
    {
        var fresh = Book.Apply(earned, day, ironman);
        if (fresh.Count == 0) return fresh;
        try { Store.Save(Book); } catch (Exception ex) { GameDiagnostics.Warn("achievements", "the book could not be saved: " + ex.Message); }
        var byId = Defs.ToDictionary(d => d.Id, StringComparer.Ordinal);
        var ids = PlatformIds();
        foreach (var id in fresh)
        {
            GameDiagnostics.Info("achievements", "earned " + id, "day=" + day);
            if (ids.TryGetValue(id, out var pid)) PlatformHost.Current.UnlockAchievement(pid);
            if (router != null && byId.TryGetValue(id, out var d)) router.ShowToast(L.F("ach_ui_toast", L.T(d.NameKey())), 5f);
        }
        return fresh;
    }
}

using System.Collections.Generic;
using Godot;
using Ravensguard.Sim.Access;

namespace Ravensguard.Game;

/// <summary>
/// The profile's settings, stored in user://settings.cfg and never in a save (accessibility 3.1; the parry assist is the one run setting and lives in the header's difficulty array). The values are one
/// <see cref="PlayerSettings"/> (plain, tested in the sim project); this class is the file, the engine side of applying them (window, scale, frame cap, text size) and the old property names the rest of
/// the game reads. A change applies at once through <see cref="Changed"/> except the window mode and size, which wait for Apply (<see cref="ApplyWindow"/>) and its 15 s revert.
/// </summary>
public static class Settings
{
    public const string Path = "user://settings.cfg";
    public static PlayerSettings Data { get; set; } = new();

    /// <summary>Raised after any value changes (the theme, the facades and the open screens refresh from it).</summary>
    public static event System.Action? Changed;

    /// <summary>What this profile has been taught and the hint setting (onboarding spec 3.1): kept in the profile's settings file, not in a world save, so a new world does not re-teach what the player knows.</summary>
    public static Ravensguard.Sim.Onboarding.HintProfile Hints { get; set; } = new();

    // ---- the old names (Phase 4 and 7 code reads these) over the one record
    /// <summary>0 = Auto (the whole-number fit, or the exact fit with smooth scaling), otherwise 1..3.</summary>
    public static int UiScale { get => Data.UiScale; set => Data.UiScale = Mathf.Clamp(value, 0, 3); }
    public static bool ScreenShake { get => Data.Shake != ShakeLevel.Off; set => Data.Shake = value ? ShakeLevel.On : ShakeLevel.Off; }
    public static bool Flashes { get => Data.Flashes; set => Data.Flashes = value; }
    public static bool SlowMotion { get => Data.SlowMotion; set => Data.SlowMotion = value; }
    public static bool Captions { get => Data.Captions != CaptionMode.Off; set => Data.Captions = value ? (Data.Captions == CaptionMode.Off ? CaptionMode.Important : Data.Captions) : CaptionMode.Off; }
    public static bool ReduceBlood { get => Data.ReduceBlood; set => Data.ReduceBlood = value; }
    public static int LogTextSize { get => Data.LogTextSize; set => Data.LogTextSize = Mathf.Clamp(value, 1, 3); }
    public static string LogFilter { get => Data.LogFilter; set => Data.LogFilter = value ?? ""; }
    public static bool NameplatesAlways => Data.NameplatesAlways;
    public static bool PauseOnAnyInterrupt => Data.PauseOnAnyInterrupt;

    /// <summary>Tells every listener a value changed: call after setting a field of <see cref="Data"/>.</summary>
    public static void Raise() => Changed?.Invoke();

    public static void Load()
    {
        var cfg = new ConfigFile();
        var pairs = new Dictionary<string, string>(System.StringComparer.Ordinal);
        if (cfg.Load(Path) == Error.Ok)
        {
            foreach (var section in cfg.GetSections())
                foreach (var key in cfg.GetSectionKeys(section))
                {
                    var v = cfg.GetValue(section, key);
                    pairs[section + "/" + key] = v.VariantType switch { Variant.Type.Bool => v.AsBool() ? "true" : "false", Variant.Type.Int => v.AsInt64().ToString(System.Globalization.CultureInfo.InvariantCulture), Variant.Type.String => v.AsString(), _ => "" };
                }
        }
        Data = PlayerSettings.FromPairs(pairs);
        var h = cfg.GetValue("hints", "profile", "");
        Hints = Ravensguard.Sim.Onboarding.HintProfile.FromJson(h.VariantType == Variant.Type.String ? h.AsString() : "");
        Changed?.Invoke();
    }

    /// <summary>Saves the file, stamps the change and, when a store with its cloud on is running, puts the portable settings there (settings only: release spec 3.2, D10).</summary>
    public static void Save()
    {
        WriteFile();
        long now = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        WriteStamp(now);
        if (Platform.PlatformHost.Current.IsAvailable) Ravensguard.Sim.Platform.SettingsCloud.Push(Platform.PlatformHost.Current, Data, now);
    }

    static string StampPath => ProjectSettings.GlobalizePath("user://profile/settings_stamp.txt");
    static long ReadStamp() { try { return System.IO.File.Exists(StampPath) && long.TryParse(System.IO.File.ReadAllText(StampPath).Trim(), out var n) ? n : 0; } catch (System.IO.IOException) { return 0; } }
    static void WriteStamp(long n) { try { System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(StampPath)!); System.IO.File.WriteAllText(StampPath, n.ToString(System.Globalization.CultureInfo.InvariantCulture)); } catch (System.IO.IOException) { } }

    /// <summary>
    /// At start, after the platform is chosen: the newer of the local and the cloud settings wins (the display section never travels). With no store or its cloud off this does nothing.
    /// A first start with settings that were never stamped counts the file's own age.
    /// </summary>
    public static void CloudReconcile()
    {
        var p = Platform.PlatformHost.Current;
        if (!p.IsAvailable) return;
        long local = ReadStamp();
        var r = Ravensguard.Sim.Platform.SettingsCloud.Reconcile(p, Data, local);
        if (r.Pulled) { Data = r.Settings; WriteFile(); WriteStamp(r.Stamp); Changed?.Invoke(); GD.Print("[platform] settings taken from the cloud"); }
        else if (local == 0) WriteStamp(System.DateTimeOffset.UtcNow.ToUnixTimeSeconds());
    }

    static void WriteFile()
    {
        var cfg = new ConfigFile();
        foreach (var (key, value) in Data.ToPairs())
        {
            int slash = key.IndexOf('/');
            string section = key[..slash], name = key[(slash + 1)..];
            if (value == "true" || value == "false") cfg.SetValue(section, name, value == "true");
            else if (int.TryParse(value, out var n)) cfg.SetValue(section, name, n);
            else cfg.SetValue(section, name, value);
        }
        cfg.SetValue("hints", "profile", Hints.ToJson());
        var err = cfg.Save(Path);
        if (err != Error.Ok) GD.PushWarning($"Could not save {Path}: {err}");
    }

    /// <summary>Applies a change at once: saves it, refreshes the facades and the open screens, and re-applies what the engine holds (scale, frame cap, text size).</summary>
    public static void Commit(Window? window = null)
    {
        Save();
        if (window != null) ApplyLive(window);
        Changed?.Invoke();
    }

    // ---- scale

    /// <summary>The whole-number fit (kept for the self test and the old callers): the largest whole factor at which 960 x 540 fits.</summary>
    public static int AutoScale(int width, int height) => DisplayMath.WholeScale(width, height);

    /// <summary>The UI scale as the engine takes it: a whole 1 to 3, or with smooth scaling on Auto the exact fit (1.0 to 4.0).</summary>
    public static float EffectiveScaleF(Window window) => DisplayMath.ScaleMilli(window.Size.X, window.Size.Y, Data.UiScale, Data.SmoothScaling) / 1000f;

    public static int EffectiveScale(Window window) => Mathf.Max(1, Mathf.RoundToInt(EffectiveScaleF(window)));

    public static void ApplyScale(Window window) => window.ContentScaleFactor = EffectiveScaleF(window);

    // ---- the engine side

    /// <summary>What applies at once: scale, frame cap, vsync, the text size (the router rebuilds its theme from <see cref="Changed"/>).</summary>
    public static void ApplyLive(Window window)
    {
        ApplyScale(window);
        Engine.MaxFps = Data.FrameCap;
        if (DisplayServer.GetName() != "headless") DisplayServer.WindowSetVsyncMode(Data.VSync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        Audio.AudioMix.Apply();
    }

    /// <summary>Applies the window mode and size (the settings screen asks first and reverts after 15 s unless kept). Any size works: the scale follows it.</summary>
    public static void ApplyWindow(Window window)
    {
        if (DisplayServer.GetName() == "headless") return;
        switch (Data.WindowMode)
        {
            case WindowMode.Fullscreen: window.Mode = Window.ModeEnum.ExclusiveFullscreen; break;
            case WindowMode.Borderless: window.Mode = Window.ModeEnum.Windowed; window.Borderless = true; window.Size = DisplayServer.ScreenGetSize(window.CurrentScreen); window.Position = DisplayServer.ScreenGetPosition(window.CurrentScreen); break;
            default:
                window.Mode = Window.ModeEnum.Windowed; window.Borderless = false;
                if (Data.ResolutionW >= 640 && Data.ResolutionH >= 360) window.Size = new Vector2I(Data.ResolutionW, Data.ResolutionH);
                break;
        }
        ApplyScale(window);
    }

    /// <summary>The window values as they are now, to put back when a changed window mode is not kept.</summary>
    public static (WindowMode Mode, int W, int H) WindowNow(Window window) =>
        (window.Mode is Window.ModeEnum.ExclusiveFullscreen or Window.ModeEnum.Fullscreen ? WindowMode.Fullscreen : window.Borderless ? WindowMode.Borderless : WindowMode.Windowed, window.Size.X, window.Size.Y);
}

/// <summary>
/// Read-side of the accessibility toggles. Screen shake, flashes (white flashes, strobing, hit-flash) and slow motion (hit-stop, time dilation) code must ask here before doing anything:
/// Accessibility.ShakeScale(1f) etc. The numbers behind them are <see cref="MotionPolicy"/> and <see cref="CaptionRules"/> in the sim project, where the tests are.
/// </summary>
public static class Accessibility
{
    public static bool ScreenShakeEnabled => Settings.Data.Shake != ShakeLevel.Off;
    public static bool FlashesEnabled => Settings.Data.Flashes;
    public static bool SlowMotionEnabled => Settings.Data.SlowMotion;
    public static bool CaptionsEnabled => Settings.Data.Captions != CaptionMode.Off;
    public static CaptionMode CaptionMode => Settings.Data.Captions;
    /// <summary>The caption text size step, 1 to 3.</summary>
    public static int CaptionSize => Settings.Data.CaptionSize;
    public static bool ReduceBloodEnabled => Settings.Data.ReduceBlood;
    /// <summary>The combat log's text size step, 1 to 3.</summary>
    public static int LogTextSize => Settings.Data.LogTextSize;

    /// <summary>Scales a shake amplitude: 0 when screen shake is off, 40% on low.</summary>
    public static float ShakeScale(float amplitude) => amplitude * MotionPolicy.ShakePermille(Settings.Data.Shake) / 1000f;
    /// <summary>Returns a flash intensity of 0 when flashes are off.</summary>
    public static float FlashScale(float intensity) => FlashesEnabled ? intensity : 0f;
    /// <summary>Time scale to use for dramatic slow motion: 1 (normal speed) when slow motion is off.</summary>
    public static float TimeScale(float slowMotionScale) => SlowMotionEnabled ? slowMotionScale : 1f;
}

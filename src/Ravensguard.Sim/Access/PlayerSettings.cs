using System.Globalization;

namespace Ravensguard.Sim.Access;

public enum WindowMode { Windowed, Fullscreen, Borderless }
public enum ShakeLevel { On, Low, Off }
public enum HoldMode { Hold, Toggle }
public enum CaptionMode { Off, Important, All }

/// <summary>
/// Everything the settings screen sets (accessibility-and-settings 3.1), as plain values with a text form: the profile's <c>user://settings.cfg</c>, never a save. The game keeps one of these and
/// reads it through its facades; the sim never sees it, except the parry assist, which is a run setting saved in the header's difficulty array (<c>Difficulty.ParryAssistPm</c>). Every reader clamps, so
/// a hand-edited or old file cannot give a value the screen cannot show. Keyboard and mouse only (D5): the pad settings of the spec wait for after 1.0.
/// </summary>
public sealed record PlayerSettings
{
    // ---- Display
    public WindowMode WindowMode { get; set; } = WindowMode.Windowed;
    /// <summary>The window size in pixels when windowed; 0 x 0 keeps the size the window has (any size, not only whole multiples of 960 x 540).</summary>
    public int ResolutionW { get; set; }
    public int ResolutionH { get; set; }
    /// <summary>0 = Auto, else 1 to 3.</summary>
    public int UiScale { get; set; }
    /// <summary>Auto scale fits the window with a fractional factor (plan 2.7: an optional smooth mode) instead of the largest whole one.</summary>
    public bool SmoothScaling { get; set; }
    /// <summary>0 = no cap, else 30, 60 or 120.</summary>
    public int FrameCap { get; set; } = 60;
    public bool VSync { get; set; } = true;

    // ---- Text
    /// <summary>0 normal, 1 large, 2 largest (<see cref="DisplayMath.FontSize"/>).</summary>
    public int TextSize { get; set; }
    public bool NameplatesAlways { get; set; }
    /// <summary>Extra space between combat log lines: 0, 1 or 2 steps of 2 px.</summary>
    public int LogLineSpacing { get; set; }
    /// <summary>The combat log's text size step, 1 to 3 (the log panel's own A- and A+).</summary>
    public int LogTextSize { get; set; } = 1;
    public string LogFilter { get; set; } = "";

    // ---- Motion
    public ShakeLevel Shake { get; set; } = ShakeLevel.On;
    public bool Flashes { get; set; } = true;
    public bool SlowMotion { get; set; } = true;
    public bool ReduceBlood { get; set; }
    /// <summary>1 slow, 2 normal, 3 fast: how quickly the camera follows the hero.</summary>
    public int CameraFollow { get; set; } = 2;

    // ---- Audio (the five buses of audio 3.1, 0 to 100)
    public int VolMaster { get; set; } = 100;
    public int VolMusic { get; set; } = 100;
    public int VolAmbience { get; set; } = 100;
    public int VolEffects { get; set; } = 100;
    public int VolInterface { get; set; } = 100;
    /// <summary>Per-bus mute (P8-AU-1), same bus order as the volumes.</summary>
    public bool MuteMaster { get; set; }
    public bool MuteMusic { get; set; }
    public bool MuteAmbience { get; set; }
    public bool MuteEffects { get; set; }
    public bool MuteInterface { get; set; }
    public bool Mono { get; set; }
    public CaptionMode Captions { get; set; } = CaptionMode.Off;
    /// <summary>Caption text size step, 1 to 3.</summary>
    public int CaptionSize { get; set; } = 1;

    // ---- Controls
    public HoldMode Sprint { get; set; } = HoldMode.Hold;
    public HoldMode Block { get; set; } = HoldMode.Hold;
    public HoldMode OrderWheel { get; set; } = HoldMode.Hold;
    /// <summary>Percent of the base aim speed, 50 to 200.</summary>
    public int MouseSensitivity { get; set; } = 100;

    // ---- Assists that change only the game (3.2), not the sim
    /// <summary>Any interrupt, whatever its own policy, pauses the clock.</summary>
    public bool PauseOnAnyInterrupt { get; set; }
    /// <summary>The fastest speed outside a watched fight: 0 none, else 1, 2, 4 or 8.</summary>
    public int SpeedCap { get; set; }

    // ---- Watch (phase-4's rows): the profile's wishes, read when a watched fight opens
    public bool WatchTakeBack { get; set; } = true;
    /// <summary>The fastest speed while watching, 1, 2, 4 or 8 (the plan's default is 4).</summary>
    public int WatchSpeedCap { get; set; } = 4;
    /// <summary>Which watch interrupts pause: the bits of <see cref="WatchKinds"/>.</summary>
    public int WatchPauseMask { get; set; } = WatchKinds.DefaultMask;

    public static readonly int[] FrameCaps = [0, 30, 60, 120];
    public static readonly int[] SpeedCaps = [0, 1, 2, 4, 8];
    public static readonly int[] WatchCaps = [1, 2, 4, 8];

    /// <summary>Every value as <c>section/key</c> and text, in a fixed order, for the file.</summary>
    public IReadOnlyList<(string Key, string Value)> ToPairs() =>
    [
        ("display/window_mode", I((int)WindowMode)), ("display/resolution_w", I(ResolutionW)), ("display/resolution_h", I(ResolutionH)),
        ("display/ui_scale", I(UiScale)), ("display/smooth_scaling", B(SmoothScaling)), ("display/frame_cap", I(FrameCap)), ("display/vsync", B(VSync)),
        ("text/size", I(TextSize)), ("text/nameplates_always", B(NameplatesAlways)), ("text/log_line_spacing", I(LogLineSpacing)),
        ("accessibility/log_text_size", I(LogTextSize)), ("combat/log_filter", LogFilter),
        ("accessibility/shake", I((int)Shake)), ("accessibility/flashes", B(Flashes)), ("accessibility/slow_motion", B(SlowMotion)),
        ("accessibility/reduce_blood", B(ReduceBlood)), ("accessibility/camera_follow", I(CameraFollow)),
        ("audio/master_volume", I(VolMaster)), ("audio/music_volume", I(VolMusic)), ("audio/ambience_volume", I(VolAmbience)), ("audio/effects_volume", I(VolEffects)), ("audio/interface_volume", I(VolInterface)),
        ("audio/master_mute", B(MuteMaster)), ("audio/music_mute", B(MuteMusic)), ("audio/ambience_mute", B(MuteAmbience)), ("audio/effects_mute", B(MuteEffects)), ("audio/interface_mute", B(MuteInterface)),
        ("audio/mono", B(Mono)), ("accessibility/captions_mode", I((int)Captions)), ("accessibility/caption_size", I(CaptionSize)),
        ("controls/sprint", I((int)Sprint)), ("controls/block", I((int)Block)), ("controls/order_wheel", I((int)OrderWheel)), ("controls/mouse_sensitivity", I(MouseSensitivity)),
        ("assists/pause_on_any_interrupt", B(PauseOnAnyInterrupt)), ("assists/speed_cap", I(SpeedCap)),
        ("watch/take_back", B(WatchTakeBack)), ("watch/speed_cap", I(WatchSpeedCap)), ("watch/pause_mask", I(WatchPauseMask)),
    ];

    /// <summary>Reads a file's values: a missing key keeps the default, a value that does not parse or is out of range is snapped to a legal one. The old boolean keys of Phase 4 (<c>screen_shake</c>, <c>captions</c>) still read.</summary>
    public static PlayerSettings FromPairs(IReadOnlyDictionary<string, string> v)
    {
        int Int(string k, int def, int lo, int hi) => v.TryGetValue(k, out var s) && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? Math.Clamp(n, lo, hi) : def;
        bool Bool(string k, bool def) => v.TryGetValue(k, out var s) ? s.Equals("true", StringComparison.OrdinalIgnoreCase) || s == "1" ? true : s.Equals("false", StringComparison.OrdinalIgnoreCase) || s == "0" ? false : def : def;
        int Pick(string k, int def, int[] allowed) { int n = Int(k, def, int.MinValue, int.MaxValue); return allowed.Contains(n) ? n : def; }
        // the bus volume keys are <bus>_volume (what P8-AU-1 wrote); the bare <bus> key of an early draft still reads
        int Vol(string bus) => Int("audio/" + bus + "_volume", Int("audio/" + bus, 100, 0, 100), 0, 100);
        // the Phase 4 file had shake and captions as booleans under the old keys; the new keys win when present
        var shake = v.ContainsKey("accessibility/shake") ? (ShakeLevel)Int("accessibility/shake", 0, 0, 2) : Bool("accessibility/screen_shake", true) ? ShakeLevel.On : ShakeLevel.Off;
        var captions = v.ContainsKey("accessibility/captions_mode") ? (CaptionMode)Int("accessibility/captions_mode", 0, 0, 2) : Bool("accessibility/captions", false) ? CaptionMode.Important : CaptionMode.Off;
        return new PlayerSettings
        {
            WindowMode = (WindowMode)Int("display/window_mode", 0, 0, 2), ResolutionW = Int("display/resolution_w", 0, 0, 16384), ResolutionH = Int("display/resolution_h", 0, 0, 16384),
            UiScale = Int("display/ui_scale", 0, 0, 3), SmoothScaling = Bool("display/smooth_scaling", false), FrameCap = Pick("display/frame_cap", 60, FrameCaps), VSync = Bool("display/vsync", true),
            TextSize = Int("text/size", 0, 0, 2), NameplatesAlways = Bool("text/nameplates_always", false), LogLineSpacing = Int("text/log_line_spacing", 0, 0, 2),
            LogTextSize = Int("accessibility/log_text_size", 1, 1, 3), LogFilter = v.TryGetValue("combat/log_filter", out var lf) ? lf : "",
            Shake = shake, Flashes = Bool("accessibility/flashes", true), SlowMotion = Bool("accessibility/slow_motion", true),
            ReduceBlood = Bool("accessibility/reduce_blood", false), CameraFollow = Int("accessibility/camera_follow", 2, 1, 3),
            VolMaster = Vol("master"), VolMusic = Vol("music"), VolAmbience = Vol("ambience"), VolEffects = Vol("effects"), VolInterface = Vol("interface"),
            MuteMaster = Bool("audio/master_mute", false), MuteMusic = Bool("audio/music_mute", false), MuteAmbience = Bool("audio/ambience_mute", false), MuteEffects = Bool("audio/effects_mute", false), MuteInterface = Bool("audio/interface_mute", false),
            Mono = Bool("audio/mono", false), Captions = captions, CaptionSize = Int("accessibility/caption_size", 1, 1, 3),
            Sprint = (HoldMode)Int("controls/sprint", 0, 0, 1), Block = (HoldMode)Int("controls/block", 0, 0, 1), OrderWheel = (HoldMode)Int("controls/order_wheel", 0, 0, 1),
            MouseSensitivity = Int("controls/mouse_sensitivity", 100, 50, 200),
            PauseOnAnyInterrupt = Bool("assists/pause_on_any_interrupt", false), SpeedCap = Pick("assists/speed_cap", 0, SpeedCaps),
            WatchTakeBack = Bool("watch/take_back", true), WatchSpeedCap = Pick("watch/speed_cap", 4, WatchCaps), WatchPauseMask = Int("watch/pause_mask", WatchKinds.DefaultMask, 0, WatchKinds.AllMask),
        };
    }

    /// <summary>The file text (one <c>section/key=value</c> per line) and its reader: the form the tests round trip; the game stores the same pairs in its config file.</summary>
    public string ToText() => string.Join('\n', ToPairs().Select(p => p.Key + "=" + p.Value.Replace("\\", "\\\\").Replace("\n", "\\n")));

    public static PlayerSettings FromText(string? text)
    {
        var d = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in (text ?? "").Split('\n'))
        {
            int eq = line.IndexOf('=');
            if (eq > 0) d[line[..eq].Trim()] = line[(eq + 1)..].Replace("\\n", "\n").Replace("\\\\", "\\");
        }
        return FromPairs(d);
    }

    static string I(int n) => n.ToString(CultureInfo.InvariantCulture);
    static string B(bool b) => b ? "true" : "false";
}

/// <summary>The four watch signals a profile can choose to pause on (<c>InterruptKind.WatchDanger, WatchOver, WatchLosing, WatchAmmoOut</c>), as bits.</summary>
public static class WatchKinds
{
    public const int Danger = 1, Over = 2, Losing = 4, AmmoOut = 8, AllMask = 15;
    /// <summary>The calibrated policies (watch-mode 3.2): danger and over pause, losing and ammunition out notify.</summary>
    public const int DefaultMask = Danger | Over;
}

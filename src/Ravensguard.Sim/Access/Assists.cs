namespace Ravensguard.Sim.Access;

/// <summary>
/// Hold-or-toggle for a held action (sprint, block, the order wheel; accessibility 3.1, AX-5). Feed it the raw key state each frame (or each press and release event): in Hold the action is on while the key is
/// down; in Toggle each press flips it and the key being up changes nothing. Pure and tiny: the game owns one per action and reads <see cref="Active"/>.
/// </summary>
public sealed class HoldToggle(HoldMode mode)
{
    bool _down, _on;
    public HoldMode Mode { get; set; } = mode;

    /// <summary>True while the action is on: the key is down (Hold) or the last press switched it on (Toggle).</summary>
    public bool Active => Mode == HoldMode.Hold ? _down : _on;

    /// <summary>The key's state now. A press (up to down) flips a toggle; holding it down or letting go does nothing more. Returns <see cref="Active"/>.</summary>
    public bool Feed(bool down)
    {
        if (down && !_down) _on = !_on;
        _down = down;
        return Active;
    }

    /// <summary>Ends a toggled action (a fight ends, a screen opens) and forgets the key; a held key must be released and pressed again.</summary>
    public void Reset() { _on = false; _down = false; }

    /// <summary>Changing the mode drops whatever was on, so a switch never leaves sprint or block stuck.</summary>
    public void SetMode(HoldMode m) { if (m != Mode) { Mode = m; Reset(); } }
}

/// <summary>Motion toggles as numbers (AX-4): a shake amplitude scaled by the level, flashes and slow motion as on or off. The game's facade is one line each over these.</summary>
public static class MotionPolicy
{
    /// <summary>Permille of a shake amplitude that reaches the screen: on 1,000, low 400, off 0.</summary>
    public static int ShakePermille(ShakeLevel l) => l switch { ShakeLevel.On => 1000, ShakeLevel.Low => 400, _ => 0 };

    public static int ShakePx(int px, ShakeLevel l) => px * ShakePermille(l) / 1000;
}

/// <summary>Speed caps as the clock steps (1, 2, 4, 8): the cap outside a fight and the watch cap, and the interrupt rule of the assists.</summary>
public static class SpeedAssist
{
    /// <summary>The speed to run at: the wanted one, held down to the profile's cap (0 = none). A paused clock stays paused (speed 0).</summary>
    public static int Capped(int wanted, int cap) => wanted <= 0 ? wanted : cap <= 0 ? wanted : Math.Min(wanted, cap);

    /// <summary>The watch cap: the run's own watch cap, never raised by the profile, lowered by it.</summary>
    public static int WatchCap(int bookCap, int profileCap) => Math.Max(1, Math.Min(bookCap <= 0 ? 8 : bookCap, profileCap <= 0 ? 8 : profileCap));

    /// <summary>Whether an interrupt pauses: its own policy says pause, or the profile pauses on any.</summary>
    public static bool Pauses(bool policyPauses, bool pauseOnAny) => policyPauses || pauseOnAny;

    /// <summary>Whether a watch signal (a bit of <see cref="WatchKinds"/>) pauses under the profile's mask.</summary>
    public static bool WatchPauses(int mask, int kindBit) => (mask & kindBit) != 0;
}

/// <summary>Window and text arithmetic: what the UI scale is for a window, and the font size steps. Integer, so the same window gives the same layout on every machine.</summary>
public static class DisplayMath
{
    public const int BaseW = 960, BaseH = 540;
    /// <summary>The pixel font's size for a text step: 16 normal, 20 large, 24 largest (125% and 150%).</summary>
    public static int FontSize(int step) => step switch { >= 2 => 24, 1 => 20, _ => 16 };
    /// <summary>The title size (32 at normal) at a step.</summary>
    public static int TitleSize(int step) => FontSize(step) * 2;
    /// <summary>Pixels added between combat log lines at a spacing step.</summary>
    public static int LogSpacingPx(int step) => Math.Clamp(step, 0, 2) * 2;

    /// <summary>The whole scale: the largest whole factor at which a 960 x 540 layout fits, 1 to 3.</summary>
    public static int WholeScale(int w, int h) => Math.Clamp(Math.Min(h / BaseH, w / BaseW), 1, 3);

    /// <summary>
    /// The content scale in thousandths for a window: a fixed 1x to 3x as chosen; Auto the whole fit, or, with smooth scaling, the exact fit <c>min(h / 540, w / 960)</c> (any window size, such as 1366 x 768 or 2560 x 1080)
    /// clamped to 1 to 4 so a tiny window still draws the layout and a huge one stays sharp.
    /// </summary>
    public static int ScaleMilli(int w, int h, int uiScale, bool smooth)
    {
        if (uiScale > 0) return Math.Clamp(uiScale, 1, 3) * 1000;
        if (!smooth) return WholeScale(w, h) * 1000;
        return Math.Clamp((int)Math.Min((long)h * 1000 / BaseH, (long)w * 1000 / BaseW), 1000, 4000);
    }
}

/// <summary>Captions of important sounds (accessibility 3.4): which sounds show for a caption mode, and where an off-screen one points.</summary>
public static class CaptionRules
{
    /// <summary>Whether a sound's caption shows: not in Off, an important one in Important, any in All.</summary>
    public static bool Shows(CaptionMode mode, bool important) => mode == CaptionMode.All || mode == CaptionMode.Important && important;

    public enum Edge { None, Left, Right, Up, Down }

    /// <summary>
    /// The screen edge an arrow points to for a sound at (<paramref name="dx"/>, <paramref name="dy"/>) from the screen centre, in pixels, on a screen of half-size (<paramref name="halfW"/>, <paramref name="halfH"/>): none while the sound is
    /// on screen, else the edge it lies beyond (the larger overshoot wins).
    /// </summary>
    public static Edge ArrowFor(int dx, int dy, int halfW, int halfH)
    {
        int ox = Math.Abs(dx) - halfW, oy = Math.Abs(dy) - halfH;
        if (ox <= 0 && oy <= 0) return Edge.None;
        return ox >= oy ? (dx < 0 ? Edge.Left : Edge.Right) : (dy < 0 ? Edge.Up : Edge.Down);
    }

    /// <summary>The arrow text for an edge, in plain characters the pixel font draws.</summary>
    public static string Glyph(Edge e) => e switch { Edge.Left => "<", Edge.Right => ">", Edge.Up => "^", Edge.Down => "v", _ => "" };
}

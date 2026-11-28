using Ravensguard.Sim.Core;

namespace Ravensguard.Sim.Naval;

/// <summary>The helm's keys (leftovers 3.8): A and D turn the rudder, W sets and S strikes sail, R puts the oars out or in. Append only.</summary>
public enum HelmKey : byte { Port, Starboard, Amidships, SailUp, SailDown, Oars }

/// <summary>
/// P8-LW-5 (leftovers 3.8): the hero sails a sea ship he drives. It holds what the helm changes (the rudder, the sail set, the oars, the rowers' stamina and the slip carry) and steps <see cref="Sailing.Tick"/> each fixed tick
/// (20 a second) with the live weather's wind; the rudder turns at the ship's own rate (3 deg/s a rudder, 6 a steering oar, at 3 m/s). W and S set or strike 10 m2 of sail (one <c>sail_square_sea</c>) up to the design's
/// area; R puts the oars out or in (only where rowers are manned). <see cref="View"/> is what the HUD shows: <see cref="HelmView.Of"/> over the ship's own frame and state, nothing else. The state saves as optional naval key 9
/// (<see cref="Capture"/>) beside the frame, so a save at sea resumes to the same position. Integer only.
/// </summary>
public sealed class HeroHelm
{
    /// <summary>A sail of the design's kind is set or struck by this many m2 a key press (one square sail).</summary>
    public const int SailStepM2 = 10;

    public SeaShip Ship { get; }
    public SeaCrewState Crew { get; }
    public ShipFrame Frame { get; }
    /// <summary>-1 port, 0 amidships, +1 starboard.</summary>
    public int Helm { get; private set; }
    private SlipAcc _slip;

    public HeroHelm(SeaShip ship, ShipFrame frame, SeaCrewState? crew = null) { Ship = ship; Frame = frame; Crew = crew ?? new SeaCrewState(); }

    /// <summary>One key of the helm: the rudder to port or starboard (held until amidships), sail up or down by 10 m2 within 0 and the design's area, the oars out or in (refused with no rowers manned).</summary>
    public void Press(HelmKey key)
    {
        switch (key)
        {
            case HelmKey.Port: Helm = -1; break;
            case HelmKey.Starboard: Helm = 1; break;
            case HelmKey.Amidships: Helm = 0; break;
            case HelmKey.SailUp: Ship.SailM2 = Math.Min(Ship.Stats.SailM2, Ship.SailM2 + SailStepM2); break;
            case HelmKey.SailDown: Ship.SailM2 = Math.Max(0, Ship.SailM2 - SailStepM2); break;
            case HelmKey.Oars: if (Crew.OarsOut) Crew.OarsOut = false; else if (Crew.Manned(Ship) > 0) Crew.OarsOut = true; break;
        }
    }

    /// <summary>One fixed tick with the weather's wind (from, compass degrees, and m/s); rowers tire or rest once a second.</summary>
    public SailReading Tick(int windFromDeg, int windMps, long tick = 0)
    {
        var r = Sailing.Tick(Ship, Crew, Frame, Sailing.WindToQ24(windFromDeg), windMps, Helm, ref _slip);
        if (tick % 20 == 0) Crew.Tire(Ship.Rules, 1);
        return r;
    }

    /// <summary>What the HUD draws: the figures of the ship's own frame and state (the sea state's waves and the water in the hull are the caller's).</summary>
    public HelmView View(int windFromDeg, int windMps, int waveMm, long waterL, bool grapplesReady = false, bool boarding = false)
        => HelmView.Of(Frame, Ship, Crew, windFromDeg, windMps, waveMm, waterL, grapplesReady, boarding);

    /// <summary>The helm's saved state (naval key 9): rudder, sail, oars out, hard, stamina, and the slip carry; the frame itself is saved with the ships' frames.</summary>
    public long[] Capture() { var (sx, sy) = _slip.Carry; return [Helm, Ship.SailM2, Crew.OarsOut ? 1 : 0, Crew.Hard ? 1 : 0, Crew.StaminaPm, sx, sy]; }

    public void Restore(long[] s)
    {
        if (s.Length < 7) return;
        Helm = (int)s[0]; Ship.SailM2 = (int)s[1]; Crew.OarsOut = s[2] != 0; Crew.Hard = s[3] != 0; Crew.StaminaPm = (int)s[4]; _slip.Load(s[5], s[6]);
    }
}

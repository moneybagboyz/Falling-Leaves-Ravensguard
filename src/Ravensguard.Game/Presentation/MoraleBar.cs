namespace Ravensguard.Game.Presentation;

public enum MoraleStep : byte { Steady, Wavering, Breaking }

public enum MoraleShape : byte { Square, Triangle, Cross }

/// <summary>What the morale bar under a fighter's nameplate shows (P8-PP-2, presentation polish 2.2): a 3-step colour plus a shape, so it reads without colour (the shape and the bar's length carry the step).</summary>
public readonly record struct MoraleRead(MoraleStep Step, MoraleShape Shape, byte R, byte G, byte B, int FillPm);

/// <summary>
/// The morale bar's rules, plain C# for the tests. Steps follow the morale model (morale 0..100): steady from 35, wavering from 20, breaking below 20 (the rout line), and a fighter already routing is breaking.
/// The three colours are the blue, yellow and vermillion of the Okabe-Ito set, which stay apart under the common kinds of colour blindness; each step has its own shape (square, triangle, cross).
/// </summary>
public static class MoraleBar
{
    public const int WaverBelow = 35, RoutBelow = 20;

    public static MoraleRead Read(int morale, bool routing)
    {
        int m = System.Math.Clamp(morale, 0, 100);
        int fill = m * 10;
        if (routing || m < RoutBelow) return new(MoraleStep.Breaking, MoraleShape.Cross, 213, 94, 0, fill);
        if (m < WaverBelow) return new(MoraleStep.Wavering, MoraleShape.Triangle, 240, 228, 66, fill);
        return new(MoraleStep.Steady, MoraleShape.Square, 0, 114, 178, fill);
    }
}

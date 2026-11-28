namespace Ravensguard.Sim.Access;

public enum Cvd { Normal, Protanopia, Deuteranopia, Tritanopia }

/// <summary>
/// The colour-blind check of accessibility 3.3: simulates the three dichromacies on an sRGB colour (Machado, Oliveira and Fernandes 2009, severity 1, in linear light) and measures the CIELAB distance
/// between two colours with CIEDE2000. It is a tool and a test, never part of the sim: floats are used here and nothing saved or simulated reads them.
/// </summary>
public static class ColourVision
{
    static readonly double[][] Protan = [[0.152286, 1.052583, -0.204868], [0.114503, 0.786281, 0.099216], [-0.003882, -0.048116, 1.051998]];
    static readonly double[][] Deutan = [[0.367322, 0.860646, -0.227968], [0.280085, 0.672501, 0.047413], [-0.011820, 0.042940, 0.968881]];
    static readonly double[][] Tritan = [[1.255528, -0.076749, -0.178779], [-0.078411, 0.930809, 0.147602], [0.004733, 0.691367, 0.303900]];

    public static readonly Cvd[] Views = [Cvd.Normal, Cvd.Protanopia, Cvd.Deuteranopia, Cvd.Tritanopia];

    static double Lin(int c) { double x = c / 255.0; return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
    static double Delin(double x) { x = Math.Clamp(x, 0, 1); return x <= 0.0031308 ? x * 12.92 : 1.055 * Math.Pow(x, 1 / 2.4) - 0.055; }

    /// <summary>The colour as a person with that dichromacy sees it (the same RGB for <see cref="Cvd.Normal"/>).</summary>
    public static (double R, double G, double B) Simulate(uint rgb, Cvd v)
    {
        double r = Lin((int)(rgb >> 16) & 255), g = Lin((int)(rgb >> 8) & 255), b = Lin((int)rgb & 255);
        var m = v switch { Cvd.Protanopia => Protan, Cvd.Deuteranopia => Deutan, Cvd.Tritanopia => Tritan, _ => null };
        if (m != null) (r, g, b) = (m[0][0] * r + m[0][1] * g + m[0][2] * b, m[1][0] * r + m[1][1] * g + m[1][2] * b, m[2][0] * r + m[2][1] * g + m[2][2] * b);
        return (Delin(r) * 255, Delin(g) * 255, Delin(b) * 255);
    }

    /// <summary>CIELAB (D65) of a colour as seen with <paramref name="v"/>.</summary>
    public static (double L, double A, double B) Lab(uint rgb, Cvd v)
    {
        var (sr, sg, sb) = Simulate(rgb, v);
        double r = Lin((int)Math.Round(sr)), g = Lin((int)Math.Round(sg)), b = Lin((int)Math.Round(sb));
        double x = (0.4124564 * r + 0.3575761 * g + 0.1804375 * b) / 0.95047, y = 0.2126729 * r + 0.7151522 * g + 0.0721750 * b, z = (0.0193339 * r + 0.1191920 * g + 0.9503041 * b) / 1.08883;
        static double F(double t) => t > 216.0 / 24389 ? Math.Cbrt(t) : (24389.0 / 27 * t + 16) / 116;
        double fx = F(x), fy = F(y), fz = F(z);
        return (116 * fy - 16, 500 * (fx - fy), 200 * (fy - fz));
    }

    /// <summary>CIEDE2000 between two Lab colours (Sharma, Wu and Dalal 2005).</summary>
    public static double DeltaE2000((double L, double A, double B) p, (double L, double A, double B) q)
    {
        static double Rad(double d) => d * Math.PI / 180;
        static double Deg(double r) => r * 180 / Math.PI;
        double c1 = Math.Sqrt(p.A * p.A + p.B * p.B), c2 = Math.Sqrt(q.A * q.A + q.B * q.B), cb = (c1 + c2) / 2;
        double g = 0.5 * (1 - Math.Sqrt(Math.Pow(cb, 7) / (Math.Pow(cb, 7) + Math.Pow(25, 7))));
        double a1 = (1 + g) * p.A, a2 = (1 + g) * q.A;
        double c1p = Math.Sqrt(a1 * a1 + p.B * p.B), c2p = Math.Sqrt(a2 * a2 + q.B * q.B);
        double h1 = c1p == 0 ? 0 : (Deg(Math.Atan2(p.B, a1)) + 360) % 360, h2 = c2p == 0 ? 0 : (Deg(Math.Atan2(q.B, a2)) + 360) % 360;
        double dl = q.L - p.L, dc = c2p - c1p, dh = 0;
        if (c1p * c2p != 0) { dh = h2 - h1; if (dh > 180) dh -= 360; else if (dh < -180) dh += 360; }
        double dH = 2 * Math.Sqrt(c1p * c2p) * Math.Sin(Rad(dh / 2));
        double lb = (p.L + q.L) / 2, cbp = (c1p + c2p) / 2, hb;
        if (c1p * c2p == 0) hb = h1 + h2;
        else { hb = (h1 + h2) / 2; if (Math.Abs(h1 - h2) > 180) hb += h1 + h2 < 360 ? 180 : -180; }
        double t = 1 - 0.17 * Math.Cos(Rad(hb - 30)) + 0.24 * Math.Cos(Rad(2 * hb)) + 0.32 * Math.Cos(Rad(3 * hb + 6)) - 0.20 * Math.Cos(Rad(4 * hb - 63));
        double dth = 30 * Math.Exp(-Math.Pow((hb - 275) / 25, 2));
        double rc = 2 * Math.Sqrt(Math.Pow(cbp, 7) / (Math.Pow(cbp, 7) + Math.Pow(25, 7)));
        double sl = 1 + 0.015 * Math.Pow(lb - 50, 2) / Math.Sqrt(20 + Math.Pow(lb - 50, 2)), sc = 1 + 0.045 * cbp, sh = 1 + 0.015 * cbp * t;
        double rt = -Math.Sin(Rad(2 * dth)) * rc;
        return Math.Sqrt(Math.Pow(dl / sl, 2) + Math.Pow(dc / sc, 2) + Math.Pow(dH / sh, 2) + rt * (dc / sc) * (dH / sh));
    }

    /// <summary>The distance between two colours as seen with one vision.</summary>
    public static double Distance(uint a, uint b, Cvd v) => DeltaE2000(Lab(a, v), Lab(b, v));

    /// <summary>The smallest distance of the pair over normal vision and the three dichromacies.</summary>
    public static double MinDistance(uint a, uint b) => Views.Min(v => Distance(a, b, v));
}

/// <summary>The marker shapes drawn beside a faction's colour (a second channel that needs no colour at all).</summary>
public enum MarkerShape { Circle, Square, Triangle, Diamond, Cross, Star, Ring, Bar }

/// <summary>A state colour of the UI and the icon shape that always goes with it (accessibility 3.3): good, warning, bad, seen and unseen.</summary>
public readonly record struct StateColour(string Id, uint Rgb, string Icon);

/// <summary>
/// The faction palette rows and the UI's state colours, as data the game draws from and the check measures. Faction i takes colour i and shape i (a faction beyond the last wraps: colour and shape repeat, the
/// legend's names still tell them apart). Chosen by search so that every pair is at least <see cref="MinDeltaE"/> apart in CIEDE2000 under normal vision and each of the three dichromacies.
/// </summary>
public static class FactionPalette
{
    /// <summary>The pass mark of accessibility 3.3.</summary>
    public const double MinDeltaE = 20;

    /// <summary>The faction colours as 0xRRGGBB, in assignment order.</summary>
    public static readonly uint[] Colours = [0x8000C0, 0x408080, 0x404000, 0x808040, 0x004040, 0xE0E000, 0x80E0C0, 0xE080E0];
    public static readonly MarkerShape[] Shapes = [MarkerShape.Circle, MarkerShape.Square, MarkerShape.Triangle, MarkerShape.Diamond, MarkerShape.Cross, MarkerShape.Star, MarkerShape.Ring, MarkerShape.Bar];

    public static int Count => Colours.Length;
    public static uint ColourOf(int faction) => Colours[Math.Abs(faction) % Colours.Length];
    public static MarkerShape ShapeOf(int faction) => Shapes[Math.Abs(faction) % Shapes.Length];

    /// <summary>The UI's state colours; each has an icon the screens draw with it (a tick, a bang, a cross, an eye and a crossed eye).</summary>
    public static readonly StateColour[] States =
    [
        new("good", 0x8FC46A, "tick"), new("warning", 0xE0B450, "bang"), new("bad", 0xD96A4A, "cross"), new("seen", 0xE8DCC0, "eye"), new("unseen", 0x8C7E68, "eye_closed"),
    ];
}

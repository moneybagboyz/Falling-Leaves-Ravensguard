namespace Ravensguard.Art.Rig;

/// <summary>A set of head-local pixels (x across, y from the crown at -11 down to the chin at -3, the neck at -2 and the collar at 0) that a hair or hood shape fills.
/// Shapes are authored as row spans, shaded per pixel from their neighbours (lit left and top, dark right and bottom).</summary>
public sealed class HeadMask
{
    readonly HashSet<(int X, int Y)> _c = new();
    readonly HashSet<(int X, int Y)> _dark = new();
    int _x0 = 99, _y0 = 99, _x1 = -99, _y1 = -99;

    public HeadMask R(int y, int a, int b)
    {
        for (int x = a; x <= b; x++) _c.Add((x, y));
        _x0 = Math.Min(_x0, a); _x1 = Math.Max(_x1, b); _y0 = Math.Min(_y0, y); _y1 = Math.Max(_y1, y);
        return this;
    }
    public HeadMask Rows(int y0, int y1, int a, int b) { for (int y = y0; y <= y1; y++) R(y, a, b); return this; }
    /// <summary>Removes the span (a hole: the face of a hood).</summary>
    public HeadMask Cut(int y, int a, int b) { for (int x = a; x <= b; x++) _c.Remove((x, y)); return this; }
    /// <summary>Marks pixels drawn in the darkest shade (a tie, a seam).</summary>
    public HeadMask Dark(int y, int a, int b) { for (int x = a; x <= b; x++) _dark.Add((x, y)); return this; }

    public bool Has(int x, int y) => _c.Contains((x, y));
    public bool IsDark(int x, int y) => _dark.Contains((x, y));
    public Box Box => new(_x0, _y0, _x1 + 1, _y1 + 1);
    public bool Empty => _c.Count == 0;
}

/// <summary>One drawn part of a head shape: the pixels, the depth plane (0 far, 1 body, 2 near) and the texture of the fill.</summary>
public readonly record struct HeadPart(HeadMask M, int Plane, int Tex);

/// <summary>Hair shapes (6 styles x 3 views) and the hood's cowl. Hair is one rig layer per style (<c>hair_cropped</c> ...), baked in the brown reference ramp; the game swaps the ramp per person.</summary>
public static class RigHair
{
    /// <summary>The six styles, in the order the appearance code indexes them.</summary>
    public static readonly string[] Styles = { "cropped", "short", "tied", "long", "braided", "bald" };

    public const int Plain = 0, Strands = 1, Braid = 2, Flat = 3;

    static HeadMask M() => new();

    /// <summary>Shapes of a style in a view. Head cells: crown y -11 (x -2..1), -10 (-3..2), -9 to -5 (-4..3), -4 (-3..2), chin -3 (-2..1); the face is a front and side thing, the back view is all hair.</summary>
    public static List<HeadPart> Shape(string style, View v)
    {
        var l = new List<HeadPart>();
        void Add(HeadMask m, int plane = 1, int tex = Plain) => l.Add(new HeadPart(m, plane, tex));
        // the cap the short styles share
        HeadMask FrontCap() => M().R(-12, -2, 1).R(-11, -3, 2).R(-10, -4, 3).R(-9, -4, 3);
        HeadMask BackCap(int downTo = -5) { var m = FrontCap(); for (int y = -8; y <= downTo; y++) m.R(y, -4, 3); return m.R(downTo + 1, -3, 2); }
        switch (v)
        {
            case View.Front:
                switch (style)
                {
                    case "cropped": Add(M().R(-11, -2, 1).R(-10, -3, 2).R(-9, -4, -2).R(-9, 1, 3)); break;
                    case "short": Add(FrontCap().Rows(-8, -7, -4, -4).Rows(-8, -7, 3, 3)); break;
                    case "tied": Add(M().R(-12, -2, 1).R(-11, -3, 2).R(-10, -4, 3).R(-9, -4, -3).R(-9, 2, 3)); break;
                    case "long":
                    {
                        var m = FrontCap().Rows(-8, -4, -5, -4).Rows(-8, -4, 3, 4).R(-3, -4, -3).R(-3, 2, 3);
                        Add(m);
                        // behind the face and the shoulders: down the sides of the neck to the collar, mostly hidden by the torso and the arms
                        var b = M().Rows(-9, 0, -6, -4).Rows(-9, 0, 3, 5).Rows(1, 2, -6, -5).Rows(1, 2, 4, 5);
                        Add(b, 0, Strands);
                        break;
                    }
                    case "braided":
                        Add(M().R(-12, -2, 1).R(-11, -3, 2).R(-10, -4, 3).R(-9, -4, -1).R(-9, 1, 3));
                        Add(M().Rows(-8, -2, -5, -4).Rows(-8, -2, 3, 4), 0, Strands);
                        break;
                    case "bald": Add(M().Rows(-9, -7, -4, -4).Rows(-9, -7, 3, 3)); break;
                }
                break;
            case View.Back:
                switch (style)
                {
                    case "cropped": Add(M().R(-11, -2, 1).R(-10, -3, 2).Rows(-9, -6, -4, 3).R(-5, -3, 2)); break;
                    case "short": Add(BackCap(-5)); break;
                    case "tied":
                    {
                        Add(BackCap(-5));
                        // the tail gathered at the crown of the nape, tied, hanging down the back
                        var t = M().R(-6, -2, 1).Rows(-5, 3, -2, 1).Rows(4, 6, -1, 0).Dark(-6, -2, 1);
                        Add(t, 2, Strands);
                        break;
                    }
                    case "long":
                    {
                        Add(BackCap(-4));
                        var f = M().R(-3, -5, 4).Rows(-2, 8, -5, 4).Rows(9, 10, -4, 3).Rows(11, 12, -3, 2).R(13, -3, -2).R(13, 1, 2);
                        Add(f, 2, Strands);
                        break;
                    }
                    case "braided":
                    {
                        Add(BackCap(-5));
                        var br = M().R(-5, -2, 1).Rows(-4, 12, -1, 1).R(13, -1, 0).Dark(13, -1, 0);
                        Add(br, 2, Braid);
                        break;
                    }
                    case "bald": Add(M().Rows(-8, -5, -4, 3).R(-4, -3, 2)); break;
                }
                break;
            default: // side, facing east
                switch (style)
                {
                    case "cropped": Add(M().R(-11, -2, 1).R(-10, -3, 2).R(-9, -4, 2).R(-8, -4, 0).Rows(-7, -6, -4, -2).R(-5, -4, -3)); break;
                    case "short": Add(SideCap()); break;
                    case "tied":
                    {
                        Add(SideCap());
                        var t = M().R(-8, -6, -5).R(-7, -7, -5).Rows(-6, -2, -7, -5).Rows(-1, 3, -7, -6).R(4, -7, -7).Dark(-7, -6, -5);
                        Add(t, 1, Strands);
                        break;
                    }
                    case "long":
                    {
                        Add(SideCap());
                        var f = M().Rows(-9, -6, -7, -5).Rows(-5, 7, -8, -5).Rows(8, 10, -7, -5).R(11, -7, -6);
                        Add(f, 1, Strands);
                        break;
                    }
                    case "braided":
                    {
                        Add(SideCap());
                        var br = M().R(-8, -6, -5).Rows(-7, 12, -7, -5).R(13, -7, -6).Dark(13, -7, -6);
                        Add(br, 1, Braid);
                        break;
                    }
                    case "bald": Add(M().R(-8, -4, -3).Rows(-7, -6, -5, -2).R(-5, -5, -3).R(-4, -4, -3)); break;
                }
                break;
        }
        return l;

        HeadMask SideCap() => M().R(-12, -2, 1).R(-11, -3, 2).Rows(-10, -9, -5, 2).R(-8, -5, 0).Rows(-7, -6, -5, -2).R(-5, -5, -3).R(-4, -4, -3);
    }

    /// <summary>The hood's cowl: a rounded cap over the head (open to the face in front, to the profile in the side view) that runs into a mantle on the shoulders.</summary>
    public static HeadMask Cowl(View v)
    {
        var m = M();
        if (v == View.Side)
        {
            m.R(-12, -3, 1).R(-11, -4, 2).R(-10, -6, 2).R(-9, -6, 1).Rows(-8, -3, -6, 0);
            m.R(-2, -6, 2).R(-1, -6, 3).Rows(0, 2, -6, 4).R(3, -5, 3);
            return m;
        }
        m.R(-12, -3, 2).R(-11, -4, 3).Rows(-10, -3, -5, 4);
        m.R(-2, -6, 5).R(-1, -7, 6).Rows(0, 2, -8, 7).R(3, -7, 6);
        if (v == View.Front)
        {
            // the face: round at the brow, straight at the cheeks, open at the chin
            m.Cut(-10, -2, 1);
            for (int y = -9; y <= -4; y++) m.Cut(y, -3, 2);
            m.Cut(-3, -2, 1);
        }
        else for (int y = -12; y <= -3; y++) m.Dark(y, 0, 0);   // the back seam
        return m;
    }

    /// <summary>The shader of a mask in a ramp (dark to light, 4 entries): 2 is the base, the lit left edge and top 3, the dark right edge and bottom 1 and 0.</summary>
    public static Shader Shade(HeadMask m, uint[] r, int tex = Plain)
    {
        var b = m.Box; int bx = (int)b.X0, by = (int)b.Y0;
        return (in Cell k) =>
        {
            int x = bx + k.I, y = by + k.J;
            if (!m.Has(x, y)) return 0;
            if (m.IsDark(x, y)) return r[0];
            int kk = 2;
            if (!m.Has(x - 1, y)) kk = 3;
            if (!m.Has(x + 1, y)) kk = 1;
            if (!m.Has(x, y - 1)) kk = Math.Min(3, kk + 1);
            if (!m.Has(x, y + 1)) kk = Math.Max(0, kk - 1);
            if (tex == Strands && kk == 2 && (x + y / 5 + 20) % 3 == 0) kk = 1;
            if (tex == Strands && kk == 2 && (x * 2 + y + 20) % 7 == 0) kk = 3;
            if (tex == Braid) kk = (y + (x & 1) + 20) % 4 < 2 ? (kk == 1 ? 1 : 2) : (kk == 3 ? 2 : 1);
            if (tex == Plain && kk == 2 && (x * 3 + y * 5 + 40) % 11 == 0) kk = 3;
            return r[Math.Clamp(kk, 0, 3)];
        };
    }
}

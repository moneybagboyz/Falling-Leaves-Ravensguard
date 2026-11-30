using static Ravensguard.Art.Noise;
using static Ravensguard.Art.Sprites.Prim;

namespace Ravensguard.Art.Sprites;

/// <summary>
/// War art of the approved v2 concept page (section "war"): the war wagon (boards down and up, its end view), the cheval-de-frise, the siege ladder in its four frames and the siege tower with its drawbridge up and down.
/// Faction is a palette swap of the red ramp. The chariot is <see cref="Chariot"/>. Everything is palette-only and outlined like the other objects; sizes are the page's.
/// </summary>
public sealed class War
{
    private readonly ColorLookup P;
    private readonly RampLookup R;
    /// <summary>Sprite sizes: the page's drawing plus <see cref="Margin"/> px on every side, so every edge can carry the outline.</summary>
    public const int Margin = 2, WagonW = 104 + 2 * Margin, WagonH = 68 + 2 * Margin, EndW = 44 + 2 * Margin, EndH = 68 + 2 * Margin, LadderW = 192, LadderH = 144, TowerW = 196 + 2 * Margin, TowerH = 210 + 2 * Margin;
    public static readonly string[] Factions = { "red", "blue", "green" };
    public const int WheelFrames = 4;
    /// <summary>The ladder's frames: raised, pushed off, falling, down (angle of the ladder from the ground, the page's stage of the fall).</summary>
    public static readonly (int Deg, int Fall)[] LadderFrames = { (75, 0), (90, 1), (118, 2), (172, 3) };
    /// <summary>The foot of the ladder on its sheet, the same in every frame.</summary>
    public static readonly (int X, int Y) LadderFoot = (130, 130);
    public War(Palette pal) { P = pal.P; R = pal.R; }

    /// <summary>The drawing inside a margin of <see cref="Margin"/> px, outlined.</summary>
    private PixelBuffer Pad(PixelBuffer raw)
    {
        var b = new PixelBuffer(raw.W + 2 * Margin, raw.H + 2 * Margin); b.Blit(raw, Margin, Margin);
        return b.Outline(P["out"]);
    }

    /// <summary>The palette swap from the red faction ramp to another faction's.</summary>
    public Dictionary<uint, uint> Swap(string faction) => PixelBuffer.RampSwap(R["red"], R[faction]);

    // ------------------------------------------------------------------ wheels, chains, shields

    /// <summary>A side-on wheel, iron tyre, 8 spokes.</summary>
    public void SpokeWheel(PixelBuffer b, int cx, int cy, int r, double ph)
    {
        var iron = R["iron"]; var wood = R["wood"];
        for (int y = -r; y <= r; y++)
            for (int x = -r; x <= r; x++)
            {
                double d = Math.Sqrt((x + .5) * (x + .5) + (y + .5) * (y + .5));
                if (d > r) continue;
                double lx = -(x + .5) / d, ly = -(y + .5) / d, l = Clamp((lx * .5 + ly * .62) * .5 + .5, 0, .99);
                if (d > r - 1.6) b.Set(cx + x, cy + y, iron[(int)Math.Floor(l * 3) + 1]);
                else if (d > r - 4.2) b.Set(cx + x, cy + y, wood[(int)Math.Floor(l * 3) + 1]);
                else b.Set(cx + x, cy + y, P["w1"]);
            }
        for (int i = 0; i < 8; i++)
        {
            double a = ph + i * Math.PI / 4, c = Math.Cos(a), s = Math.Sin(a);
            for (double t = 2; t < r - 3.5; t += .5)
            {
                double x = cx + c * t, y = cy + s * t;
                b.Set(x, y, (c * -.5 + s * -.62) > 0 ? P["w4"] : P["w3"]);
                b.Set(x + (Math.Abs(s) > .7 ? 1 : 0), y + (Math.Abs(s) > .7 ? 0 : 1), P["w2"]);
            }
        }
        Blob(b, cx, cy, 3, 3, [P["w2"], P["w3"], P["w4"], P["w5"]]);
        b.Set(cx, cy, P["m3"]); b.Set(cx - 1, cy - 1, P["m4"]);
    }

    public void ChainLine(PixelBuffer b, double x0, double y0, double x1, double y1, double sag)
    {
        int n = Math.Max(2, Round(Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0)) / 2));
        for (int i = 0; i <= n; i++)
        {
            double t = (double)i / n, x = x0 + (x1 - x0) * t, y = y0 + (y1 - y0) * t + Math.Sin(t * Math.PI) * sag;
            b.Set(x, y, i % 2 != 0 ? P["m3"] : P["m4"]);
            b.Set(x + (i % 2 != 0 ? 0 : 1), y + 1, P["m1"]);
        }
    }

    private void ShieldDisc(PixelBuffer b, int cx, int cy, int r, uint[] team)
    {
        var iron = R["iron"];
        for (int y = -r; y <= r; y++)
            for (int x = -r; x <= r; x++)
            {
                double d = Math.Sqrt(x * x + y * y);
                if (d > r + .3) continue;
                double l = Clamp((-x * .5 - y * .62) / r * .5 + .55, 0, .99);
                b.Set(cx + x, cy + y, d > r - 1 ? iron[(int)Math.Floor(l * 3) + 1] : team[(int)Math.Floor(l * 3.9)]);
            }
        b.Set(cx, cy, P["m5"]); b.Set(cx - 1, cy, P["m4"]); b.Set(cx, cy - 1, P["m4"]);
    }

    // ------------------------------------------------------------------ the war wagon

    /// <summary>The wagon from the side (tongue on the left), in the red faction. <paramref name="up"/>: boards raised; <paramref name="ph"/> the wheel phase.</summary>
    public PixelBuffer WagonSide(bool up, double ph)
    {
        var b = new PixelBuffer(WagonW - 2 * Margin, WagonH - 2 * Margin); var wood = R["wood"]; var red = R["red"];
        int gy = 65;
        SpokeWheel(b, 28, gy - 12, 12, ph);
        b.Shade(10, 32, 86, 16, wood, TopHi);
        for (int x = 14; x < 94; x += 7) b.Rect(x, 33, 1, 14, P["w1"]);
        b.Rect(10, 32, 86, 1, P["w5"]); b.Rect(10, 47, 86, 1, P["w1"]);
        foreach (int x in new[] { 18, 52, 86 }) { b.Rect(x, 32, 3, 16, P["m2"]); b.Rect(x, 32, 1, 16, P["m3"]); }
        SpokeWheel(b, 78, gy - 12, 12, ph + .2);
        b.Rect(2, 41, 10, 3, P["w3"]); b.Rect(2, 41, 10, 1, P["w4"]); b.Rect(2, 43, 10, 1, P["w1"]); b.Rect(0, 39, 3, 7, P["m2"]); b.Rect(1, 40, 1, 5, P["m4"]);   // tongue and yoke
        if (up)
        {
            b.Shade(8, 8, 90, 25, wood, TopHi);
            for (int y = 14; y < 32; y += 6) b.Rect(8, y, 90, 1, P["w1"]);
            for (int x = 8; x < 98; x += 11) b.Rect(x, 8, 1, 25, P["w1"]);
            foreach (int x in new[] { 14, 34, 54, 74, 92 }) { b.Rect(x, 8, 3, 25, P["m2"]); b.Rect(x, 8, 1, 25, P["m3"]); }
            foreach (int x in new[] { 26, 46, 66, 84 }) { b.Rect(x, 17, 6, 2, P["out"]); b.Set(x, 16, P["w1"]); }
            for (int x = 10; x < 96; x += 6)
            {
                int x0 = x;
                Poly(b, [Pt(x, 8), Pt(x + 2, 1), Pt(x + 4, 8)], (px, _) => px < x0 + 2 ? P["w4"] : P["w2"]);
                b.Set(x + 2, 1, P["m4"]);
            }
            foreach (var (x, y) in new[] { (22, 24), (44, 24), (64, 24), (84, 24) }) ShieldDisc(b, x, y, 5, red);
        }
        else
        {
            b.Shade(8, 24, 90, 9, wood, TopHi);
            for (int x = 8; x < 98; x += 11) b.Rect(x, 24, 1, 9, P["w1"]);
            b.Rect(8, 24, 90, 1, P["w5"]);
            foreach (int x in new[] { 16, 40, 60, 80 }) b.Rect(x, 24, 3, 9, P["m2"]);
            foreach (var (x, h, lean) in new[] { (20, 26, -3), (26, 30, -1), (48, 27, 2), (56, 31, 0), (76, 28, -2), (84, 24, 3) })
            {
                b.Line(x, 24, x + lean, 24 - h + 6, P["w3"]); b.Set(x + lean, 24 - h + 5, P["m5"]); b.Set(x + lean, 24 - h + 6, P["m4"]);
            }
            b.Shade(30, 12, 12, 12, wood, TopHi); b.Rect(30, 17, 12, 1, P["m2"]); b.Shade(62, 14, 11, 10, wood); b.Line(62, 14, 73, 24, P["w1"]);
            foreach (int x in new[] { 20, 44, 66, 86 }) ShieldDisc(b, x, 38, 5, red);   // shields hung on the sideboard
        }
        b.Rect(96, 38, 5, 2, P["m3"]); b.Set(100, 40, P["m4"]); b.Set(100, 37, P["m3"]);   // hooks for the chain
        b.Rect(8, 46, 90, 2, P["w1"]);
        return Pad(b);
    }

    /// <summary>The wagon end, boards up (the short side of a fort).</summary>
    public PixelBuffer WagonEnd()
    {
        var b = new PixelBuffer(EndW - 2 * Margin, EndH - 2 * Margin); var wood = R["wood"]; var red = R["red"];
        b.Rect(2, 44, 5, 20, P["m2"]); b.Rect(2, 44, 2, 20, P["m3"]); b.Rect(37, 44, 5, 20, P["m2"]); b.Rect(37, 44, 2, 20, P["m1"]);
        b.Rect(2, 40, 40, 5, P["w3"]); b.Rect(2, 40, 40, 1, P["w5"]); b.Rect(2, 44, 40, 1, P["w1"]);
        b.Shade(8, 6, 28, 40, wood, TopHi);
        for (int y = 12; y < 44; y += 6) b.Rect(8, y, 28, 1, P["w1"]);
        foreach (int x in new[] { 8, 22, 35 }) b.Rect(x, 6, 1, 40, P["w1"]);
        b.Rect(8, 20, 28, 3, P["m2"]); b.Rect(8, 20, 28, 1, P["m3"]); b.Rect(8, 34, 28, 3, P["m2"]); b.Rect(8, 34, 28, 1, P["m3"]);
        for (int x = 8; x < 36; x += 5)
        {
            int x0 = x;
            Poly(b, [Pt(x, 6), Pt(x + 2, 0), Pt(x + 4, 6)], (px, _) => px < x0 + 2 ? P["w4"] : P["w2"]);
            b.Set(x + 2, 0, P["m4"]);
        }
        ShieldDisc(b, 22, 28, 6, red); b.Rect(14, 12, 2, 6, P["out"]); b.Rect(27, 12, 2, 6, P["out"]);
        b.Rect(14, 46, 16, 2, P["m2"]); b.Set(22, 48, P["m3"]);
        return Pad(b);
    }

    // ------------------------------------------------------------------ cheval-de-frise

    /// <summary>One tile, 32 x 32: two crossed pairs of iron-shod stakes along a beam.</summary>
    public PixelBuffer Cheval()
    {
        var b = new PixelBuffer(32, 32); var wood = R["wood"];
        b.Shade(0, 19, 32, 6, wood, TopHi); b.Rect(0, 19, 32, 1, P["w5"]); b.Rect(0, 24, 32, 1, P["w1"]);
        foreach (int cx in new[] { 8, 24 })
        {
            Cap(b, cx - 6, 29, cx + 6, 9, 1.7, 1.5, wood); Cap(b, cx + 6, 29, cx - 6, 9, 1.7, 1.5, wood);
            Poly(b, [Pt(cx - 8, 10), Pt(cx - 5, 8), Pt(cx - 5, 12)], P["m4"]); Poly(b, [Pt(cx + 8, 10), Pt(cx + 5, 8), Pt(cx + 5, 12)], P["m4"]);
            b.Set(cx - 8, 10, P["m5"]); b.Set(cx + 8, 10, P["m5"]);
            b.Rect(cx - 1, 19, 3, 6, P["m2"]); b.Rect(cx - 1, 19, 1, 6, P["m3"]);
            Cap(b, cx, 24, cx, 31, 2.2, 1.6, wood); Poly(b, [Pt(cx - 2, 30), Pt(cx + 2, 30), Pt(cx, 32)], P["m4"]);
        }
        b.Rect(15, 19, 2, 6, P["m2"]);
        return b.Outline(P["out"]);
    }

    // ------------------------------------------------------------------ the siege ladder

    private void LadderBody(PixelBuffer b, int x0, int y0, int deg, int len, double bow)
    {
        double a = deg * Math.PI / 180, c = Math.Cos(a), s = -Math.Sin(a), nx = -s, ny = c; const int HW = 5;
        double[] Pos(double t, double k) { double bw = bow * Math.Sin(Math.PI * t / len); return [x0 + c * t + nx * (k * HW + bw), y0 + s * t + ny * (k * HW + bw)]; }
        void L(double ax, double ay, double bx, double by, uint col) => LineD(b, ax, ay, bx, by, col);
        var rungs = new List<(int T, int I)>();
        { int i = 0; for (int t = 6; t < len - 3; t += 8, i++) rungs.Add((t, i)); }
        foreach (var (t, i) in rungs)
        {
            var A = Pos(t, -1); var B = Pos(t, 1);
            L(A[0], A[1], B[0], B[1], i == 3 ? P["w2"] : P["w3"]); L(A[0] + 1, A[1], B[0] + 1, B[1], i == 3 ? P["w3"] : P["w4"]); L(A[0], A[1] + 1, B[0], B[1] + 1, P["w1"]);
            if (i == 5) { var M = Pos(t, .1); b.Set(M[0], M[1], P["dk2"]); b.Set(M[0] + 1, M[1] + 1, P["dk2"]); }
        }
        for (double t = 0; t <= len; t += .6)
            foreach (int k in new[] { -1, 1 })
            {
                var p = Pos(t, k); double h = Hash(Round(t), k + 3, 17); var worn = k < 0 ? new[] { P["w2"], P["w1"] } : new[] { P["w4"], P["w3"] };
                b.Set(p[0], p[1], h < .09 ? P["w1"] : h > .93 ? P["w5"] : worn[0]); b.Set(p[0] + 1, p[1], h < .09 ? P["w1"] : worn[1]); b.Set(p[0], p[1] + 1, P["w1"]);
            }
        { var p = Pos(len * .42, -1); var q = Pos(len * .5, -1); L(p[0], p[1], q[0], q[1], P["dk2"]); var m = Pos(len * .7, 1); b.Set(m[0], m[1], P["w1"]); b.Set(m[0] + 1, m[1], P["w5"]); }
        foreach (var (t, i) in rungs)
            foreach (int k in new[] { -1, 1 })
            {
                for (int d = -1; d <= 1; d++)
                {
                    var p = Pos(t + d * 1.4, k);
                    b.Set(p[0] - 1, p[1], d == 0 ? P["ln3"] : P["ln1"]); b.Set(p[0], p[1], d % 2 != 0 ? P["ln2"] : P["ln1"]); b.Set(p[0] + 1, p[1], P["ln1"]); b.Set(p[0] + 2, p[1], d == 0 ? P["ln2"] : P["ln1"]);
                }
                if (i % 2 == 0) { var p = Pos(t - 2.4, k); b.Set(p[0] + 2, p[1] + 1, P["ln1"]); b.Set(p[0] + 2, p[1] + 2, P["ln2"]); }
            }
        {
            var f = Pos(0, 0);
            b.Rect(Round(f[0] - HW - 1), Round(f[1] - 1), HW * 2 + 3, 3, P["m2"]); b.Rect(Round(f[0] - HW - 1), Round(f[1] - 1), HW * 2 + 3, 1, P["m3"]);
            foreach (int k in new[] { -1, 1 }) { var p = Pos(-1, k); b.Set(p[0], p[1] + 1, P["m4"]); b.Set(p[0] + 1, p[1] + 2, P["m3"]); }
        }
        foreach (int k in new[] { -1, 1 })
        {
            var p = Pos(len, k); var q = Pos(len - 5, k); double ex = nx * 6, ey = ny * 6;
            L(p[0], p[1], q[0], q[1], P["m2"]); L(p[0] + 1, p[1], q[0] + 1, q[1], P["m3"]);
            double t1x = p[0] + ex, t1y = p[1] + ey, t2x = t1x - c * 5, t2y = t1y - s * 5;
            L(p[0], p[1], t1x, t1y, P["m4"]); L(p[0], p[1] + 1, t1x, t1y + 1, P["m2"]); L(t1x, t1y, t2x, t2y, P["m3"]); b.Set(t2x, t2y, P["m5"]); b.Set(t2x - nx, t2y - ny, P["m4"]);
        }
    }

    /// <summary>One frame of the ladder (0 raised, 1 pushed off, 2 falling, 3 down) on a transparent <see cref="LadderW"/> x <see cref="LadderH"/> sheet; the foot is at <see cref="LadderFoot"/>.</summary>
    public PixelBuffer Ladder(int frame)
    {
        var (deg, fall) = LadderFrames[frame];
        var b = new PixelBuffer(LadderW, LadderH); var lb = new PixelBuffer(LadderW, LadderH);
        LadderBody(lb, LadderFoot.X, LadderFoot.Y, deg, 112, new double[] { 3, 2, 4, 0 }[fall]);
        lb.Outline(P["out"]);
        // motion marks, then the ladder over them, then the dust where it lands
        if (fall == 1) for (int i = 0; i < 5; i++) { double a = (60 + i * 14) * Math.PI / 180; b.Set(130 + Math.Cos(a) * 118, 130 - Math.Sin(a) * 118, P["pl2"]); b.Set(130 + Math.Cos(a) * 118 + 1, 130 - Math.Sin(a) * 118, P["pl1"]); }
        if (fall == 2) for (int i = 0; i < 7; i++) { double a = (95 + i * 12) * Math.PI / 180; b.Set(130 + Math.Cos(a) * (100 + i), 130 - Math.Sin(a) * (100 + i), P["pl3"]); b.Set(130 + Math.Cos(a) * (100 + i) + 1, 130 - Math.Sin(a) * (100 + i), P["pl2"]); }
        b.Blit(lb, 0, 0);
        if (fall == 3)
            foreach (var (x, y, r) in new[] { (130, 134, 6), (40, 134, 7), (24, 132, 5), (60, 135, 5) })
                Blob(b, x, y, r, r * .55, [P["sd1"], P["sd2"], P["sd3"], P["sd4"]], new ShapeOpts { Mask = (px, py) => Hash(px, py, 3) < .85 });
        return b;
    }

    // ------------------------------------------------------------------ the siege tower

    /// <summary>The tower on a <see cref="TowerW"/> x <see cref="TowerH"/> sheet. The front (the drawbridge side) is to the right and the wheels rest on row 201.</summary>
    public PixelBuffer Tower(bool down)
    {
        const int TX = 24, TW = 104;
        var t = new PixelBuffer(TowerW - 2 * Margin, TowerH - 2 * Margin); var wood = R["wood"]; var brown = R["brown"]; var red = R["red"];
        void Wh(int cx) => SpokeWheel(t, cx, 186, 13, cx * .05);
        t.Shade(TX, 40, TW, 126, brown, TopHi);
        for (int y = 48; y < 166; y += 9) t.Rect(TX, y, TW, 1, P["br1"]);
        for (int y = 44; y < 166; y += 9) t.Rect(TX, y, TW, 1, P["br4"]);
        for (int y = 46; y < 166; y += 9) for (int x = TX + 4; x < TX + TW; x += 14) if (Hash(x, y, 7) < .35) t.Set(x, y, P["br2"]);
        foreach (int x in new[] { TX, TX + TW / 2 - 2, TX + TW - 4 }) t.Shade(x, 36, 5, 134, wood, TopHi);
        t.Rect(TX, 36, TW + 1, 4, P["w3"]); t.Rect(TX, 36, TW + 1, 1, P["w5"]);
        foreach (int y in new[] { 88, 128, 164 }) t.Shade(TX, y, TW + 1, 5, wood, TopHi);
        t.Line(TX + 5, 128, TX + TW / 2 - 3, 92, P["w3"]); t.Line(TX + 6, 128, TX + TW / 2 - 2, 93, P["w2"]); t.Line(TX + TW / 2 + 3, 92, TX + TW - 5, 128, P["w3"]); t.Line(TX + TW / 2 + 4, 92, TX + TW - 4, 129, P["w2"]);
        t.Line(TX + 5, 166, TX + TW / 2 - 3, 132, P["w3"]); t.Line(TX + 6, 166, TX + TW / 2 - 2, 133, P["w2"]); t.Line(TX + TW / 2 + 3, 132, TX + TW - 5, 166, P["w3"]); t.Line(TX + TW / 2 + 4, 132, TX + TW - 4, 167, P["w2"]);
        foreach (var (x, y) in new[] { (TX + 2, 60), (TX + 2, 110), (TX + 2, 146), (TX + TW - 2, 60), (TX + TW - 2, 110), (TX + TW - 2, 146) }) { t.Rect(x - 1, y, 3, 2, P["ln2"]); t.Rect(x - 1, y + 3, 3, 1, P["ln1"]); }
        foreach (var (x, y) in new[] { (TX + 20, 60), (TX + 44, 60), (TX + 20, 104), (TX + 44, 104), (TX + 20, 142), (TX + 44, 142) }) { t.Rect(x, y, 3, 9, P["out"]); t.Set(x, y, P["dk2"]); }
        t.Shade(TX - 4, 26, TW + 9, 12, wood, TopHi);
        for (int x = TX - 4; x < TX + TW + 5; x += 9) { t.Rect(x, 12, 7, 14, P["w2"]); t.Rect(x, 12, 7, 1, P["w4"]); t.Rect(x, 12, 1, 14, P["w3"]); t.Rect(x + 6, 12, 1, 14, P["w1"]); }
        for (int x = TX; x < TX + TW; x += 9) t.Rect(x + 7, 24, 2, 2, P["out"]);
        t.Rect(TX + TW / 2, -4, 2, 20, P["w3"]); t.Shade(TX + TW / 2 + 2, -3, 16, 10, red); t.Rect(TX + TW / 2 + 8, -1, 4, 6, P["au3"]);
        Wh(TX + 22); Wh(TX + TW - 18); t.Rect(TX + 4, 168, TW - 8, 6, P["w2"]); t.Rect(TX + 4, 168, TW - 8, 1, P["w4"]);
        for (int y = 60; y < 150; y += 18) t.Rect(TX + TW - 6, y, 6, 12, P["br1"]);   // hide skirt on the front, damp and dark
        t.Rect(TX + TW - 3, 58, 6, 5, P["m2"]); t.Set(TX + TW - 1, 60, P["m4"]);        // drawbridge hinge
        int hx = TX + TW + 3, hy = 60;
        if (down)
        {
            t.Shade(hx, hy, 60, 6, wood, TopHi);
            for (int x = hx; x < hx + 60; x += 6) t.Rect(x, hy, 1, 6, P["w1"]);
            t.Rect(hx + 56, hy, 4, 6, P["m2"]); t.Rect(hx, hy + 5, 60, 1, P["m1"]);
            ChainLine(t, TX + TW - 2, 38, hx + 58, hy, 4); ChainLine(t, TX + TW - 5, 38, hx + 54, hy, 6);
        }
        else
        {
            t.Shade(hx - 4, 34, 8, 62, wood, TopHi);
            for (int y = 36; y < 96; y += 7) t.Rect(hx - 4, y, 8, 1, P["w1"]);
            t.Rect(hx - 4, 38, 8, 2, P["m2"]); t.Rect(hx - 4, 88, 8, 2, P["m2"]);
            ChainLine(t, hx - 1, 34, TX + TW - 4, 28, 3); t.Rect(hx - 4, 34, 8, 1, P["w5"]);
        }
        return Pad(t);
    }
}

using static Ravensguard.Art.Noise;
using static Ravensguard.Art.Sprites.Prim;

namespace Ravensguard.Art.Sprites;

/// <summary>
/// The logo of the v2 concept page: a pixel wordmark drawn from a small letter table, a raven on the left and leaves falling through the title; and the 32 x 32 icon (raven and two leaves on a framed tile).
/// On dark it is the title and loading screen, on light the manual, the store page and print. <c>Lockup</c> is 720 x 176; <paramref name="background"/> false leaves the field transparent so it can sit on the game's own backdrop.
/// </summary>
public sealed class Logo
{
    private readonly ColorLookup P;
    private readonly RampLookup R;
    public const int W = 720, H = 176, IconSize = 32;

    private static readonly Dictionary<char, string[]> Font = new()
    {
        ['A'] = ["01110", "10001", "10001", "11111", "10001", "10001", "10001"], ['D'] = ["11110", "10001", "10001", "10001", "10001", "10001", "11110"],
        ['E'] = ["11111", "10000", "10000", "11110", "10000", "10000", "11111"], ['F'] = ["11111", "10000", "10000", "11110", "10000", "10000", "10000"],
        ['G'] = ["01111", "10000", "10000", "10011", "10001", "10001", "01111"], ['I'] = ["11111", "00100", "00100", "00100", "00100", "00100", "11111"],
        ['L'] = ["10000", "10000", "10000", "10000", "10000", "10000", "11111"], ['N'] = ["10001", "11001", "10101", "10101", "10011", "10001", "10001"],
        ['R'] = ["11110", "10001", "10001", "11110", "10100", "10010", "10001"], ['S'] = ["01111", "10000", "10000", "01110", "00001", "00001", "11110"],
        ['U'] = ["10001", "10001", "10001", "10001", "10001", "10001", "01110"], ['V'] = ["10001", "10001", "10001", "10001", "01010", "01010", "00100"],
        [':'] = ["0", "0", "1", "0", "0", "1", "0"], [' '] = ["000", "000", "000", "000", "000", "000", "000"],
    };

    public Logo(Palette pal) { P = pal.P; R = pal.R; }

    private sealed class Mask { public int W, H; public bool[][] Cols = []; public bool At(int x, int y, int s) => x >= 0 && y >= 0 && x < W && y < H && Cols[x / s][y / s]; }

    private static Mask TextMask(string str, int s)
    {
        var cols = new List<bool[]>();
        for (int i = 0; i < str.Length; i++)
        {
            var g = Font[str[i]];
            for (int x = 0; x < g[0].Length; x++) { var col = new bool[7]; for (int y = 0; y < 7; y++) col[y] = g[y][x] == '1'; cols.Add(col); }
            if (i < str.Length - 1 && str[i] != ' ' && str[i + 1] != ' ') cols.Add(new bool[7]);
        }
        return new Mask { W = cols.Count * s, H = 7 * s, Cols = cols.ToArray() };
    }

    private static void InkWord(PixelBuffer b, int ox, int oy, string str, int s, uint[] ramp, uint shadow)
    {
        var m = TextMask(str, s); int n = ramp.Length, d = Math.Max(1, Round(s / 4.0));
        for (int y = 0; y < m.H; y++) for (int x = 0; x < m.W; x++) if (m.At(x, y, s)) b.Set(ox + x + d, oy + y + d, shadow);
        for (int y = 0; y < m.H; y++)
            for (int x = 0; x < m.W; x++)
            {
                if (!m.At(x, y, s)) continue;
                int k = Math.Min(n - 1, (int)Math.Floor((1 - (double)y / m.H) * (n - 1) + .5));
                if (!m.At(x - d, y, s) || !m.At(x, y - d, s)) k = Math.Min(n - 1, k + 1);
                else if (!m.At(x + d, y, s) || !m.At(x, y + d, s)) k = Math.Max(0, k - 1);
                b.Set(ox + x, oy + y, ramp[k]);
            }
    }

    /// <summary>A falling leaf of <paramref name="sz"/> px turned by <paramref name="ang"/> radians (no outline).</summary>
    public PixelBuffer Leaf(double ang, uint[] ramp, int sz)
    {
        var b = new PixelBuffer(sz, sz); double c = Math.Cos(ang), s = Math.Sin(ang), h = (sz - 1) / 2.0;
        for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                double dx = x - h, dy = y - h, u = dx * c + dy * s, v = -dx * s + dy * c, L = h * .95, Wd = h * .5 * (1 - (u / L) * (u / L) * .5);
                if (Math.Abs(u) > L || Math.Abs(v) > Wd) continue;
                int k = v < 0 ? 2 : 1;
                if (Math.Abs(v) < .55) k = 0;
                if (v < -Wd * .55) k = 3;
                b.Set(x, y, ramp[Clamp(k, 0, 3)]);
            }
        b.Set(Round(h - c * h), Round(h - s * h), ramp[0]);
        return b;
    }

    /// <summary>The raven, 32 x 32, facing right; <paramref name="perch"/> adds the branch it sits on.</summary>
    public PixelBuffer Raven(bool perch)
    {
        var b = new PixelBuffer(32, 32); var bk = new[] { P["dk1"], P["dk2"], P["m1"], P["m2"] };
        if (perch) { Cap(b, 0, 29, 31, 27, 1.6, 1.4, R["wood"]); b.Rect(0, 27, 31, 1, P["w4"]); }
        Poly(b, [Pt(9, 19), Pt(1, 27), Pt(4, 29), Pt(13, 23)], (x, _) => bk[x < 5 ? 1 : 2]); Poly(b, [Pt(13, 19), Pt(9, 27), Pt(12, 28), Pt(15, 23)], bk[1]);
        Cap(b, 10, 21, 19, 15, 6, 6.2, bk); Blob(b, 18, 15, 7, 6, bk);
        Cap(b, 11, 14, 9, 24, 3.4, 3, bk, new ShapeOpts { Tex = (x, y) => Hash(x, y >> 1, 3) < .2 ? -1 : 0 });
        foreach (var (x, y) in new[] { (12, 12), (13, 12), (14, 12), (11, 14), (12, 15), (11, 18), (10, 21) }) b.Set(x, y, P["b2"]);
        b.Set(12, 11, P["b3"]); b.Set(13, 11, P["b3"]); b.Set(10, 15, P["b3"]);
        Blob(b, 22, 9, 4.8, 4.4, bk);
        Poly(b, [Pt(25, 7), Pt(31, 10), Pt(26, 13), Pt(25, 12)], (_, y) => y < 10 ? P["m3"] : y < 12 ? P["m2"] : P["m1"]); b.Set(30, 10, P["m1"]); b.Rect(25, 10, 5, 1, P["dk1"]);
        b.Rect(22, 7, 2, 2, P["pl3"]); b.Set(23, 7, P["out"]); b.Set(22, 7, P["f4"]);
        b.Rect(15, 22, 1, 5, P["m2"]); b.Rect(19, 22, 1, 5, P["m2"]); b.Rect(14, 27, 3, 1, P["m2"]); b.Rect(18, 27, 3, 1, P["m2"]);
        return b.Outline(P["out"]);
    }

    /// <summary>The three leaf ramps: autumn orange, red and gold.</summary>
    private (uint[] A, uint[] B, uint[] C) Leaves() => ([P["lf1"], P["lf2"], P["lf3"], P["lf4"]], R["red"], R["gold"]);

    private void Scatter(PixelBuffer dst, (double X, double Y, double Ang, uint[] Ramp, int Sz, int K)[] list)
    {
        foreach (var l in list) DrawScaled(dst, Leaf(l.Ang, l.Ramp, l.Sz), l.K, Round(l.X), Round(l.Y));
    }

    /// <summary>The wordmark with the raven and the leaves, 720 x 176.</summary>
    public PixelBuffer Lockup(bool dark, bool background)
    {
        var b = new PixelBuffer(W, H);
        if (background) b.Rect(0, 0, W, H, dark ? P["dk2"] : P["pl4"]);
        var (lfa, lfb, lfc) = Leaves();
        var w1 = dark ? lfa : lfb; var w2 = dark ? lfc : [P["br1"], P["w1"], P["w2"], P["w3"]];
        var words = new PixelBuffer(W, H);
        InkWord(words, 148, 28, "FALLING LEAVES:", 4, w1, dark ? P["dk1"] : P["pl1"]);
        InkWord(words, 148, 72, "RAVENSGUARD", 8, w2, dark ? P["dk1"] : P["pl1"]);
        words.Outline(P["out"]); words.Outline(P["out"]);
        b.Blit(words, 0, 0);
        DrawScaled(b, Raven(true), 3, 18, 40);
        Scatter(b, new (double, double, double, uint[], int, int)[]
        {
            (470, 10, .6, lfa, 9, 2), (586, 14, 2.2, dark ? lfa : lfb, 9, 2), (684, 8, 1.2, lfc, 7, 2), (430, 52, 2.9, dark ? lfa : lfb, 7, 2), (626, 56, .2, lfa, 9, 2), (690, 60, 2.6, dark ? lfc : lfa, 7, 2),
            (26, 10, 1.4, lfa, 9, 2), (120, 126, .9, dark ? lfb : lfa, 7, 2), (100, 14, 2.4, dark ? lfc : lfb, 7, 2), (660, 138, 2.0, lfa, 9, 2), (560, 150, .4, dark ? lfb : lfa, 7, 2), (180, 148, 2.8, lfc, 7, 2),
        });
        return b;
    }

    /// <summary>The 32 x 32 icon: a framed tile (rounded corners), the raven and two leaves.</summary>
    public PixelBuffer Icon(bool dark)
    {
        var b = new PixelBuffer(IconSize, IconSize);
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                bool cut = (x < 2 && y < 2 && x + y < 2) || (x > 29 && y < 2 && (31 - x) + y < 2) || (x < 2 && y > 29 && x + (31 - y) < 2) || (x > 29 && y > 29 && (31 - x) + (31 - y) < 2);
                if (cut) continue;
                bool edge = x == 0 || y == 0 || x == 31 || y == 31;
                b.Set(x, y, edge ? (dark ? P["w2"] : P["w3"]) : (x == 1 || y == 1 || x == 30 || y == 30) ? (dark ? P["dk1"] : P["pl2"]) : (dark ? P["dk2"] : P["pl4"]));
            }
        b.Blit(Raven(false), 0, 0);
        var (lfa, lfb, _) = Leaves();
        Scatter(b, new (double, double, double, uint[], int, int)[] { (3, 3, .7, lfa, 5, 1), (24, 18, 2.3, dark ? lfa : lfb, 5, 1) });
        return b;
    }
}

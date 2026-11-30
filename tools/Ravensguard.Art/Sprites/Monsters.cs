using static Ravensguard.Art.Noise;

namespace Ravensguard.Art.Sprites;

/// <summary>
/// The bestiary (style sheet v2, <c>docs/redesign/concept/ravensguard-v2.html</c>, section Monsters): the draugr, the cave beast, the bog-thing, the barghest and the lindworm, a C# port of the page's drawing code
/// (same shapes, same noise, palette colours only). They are drawn on their own bodies, not tinted humans. Side views all face east (the game mirrors them for west; the page drew the cave beast facing west and flipped it, so it is flipped here).
/// Sizes: draugr 32x64, bog-thing 32x64 front and 56x64 side, cave beast 64x64 front and 104x64 side, barghest 64x64 (day and night eyes), lindworm six 64x64 segments laid out stretched (392x64) and the same six bent into a coil (176x148).
/// </summary>
public sealed class Monsters
{
    private readonly ColorLookup P;
    private readonly uint[] Dry, Bone, OldM, Rag, Hide, HideD, Peat, Moss, Reed, Bk, Worm, Belly;

    public Monsters(Palette pal)
    {
        P = pal.P;
        uint[] A(params string[] n) => n.Select(x => P[x]).ToArray();
        Dry = A("pt3", "sh2", "sh3", "sh4"); Bone = A("ln1", "ln2", "ln3", "bone"); OldM = A("m1", "m2", "m3", "m4"); Rag = A("mu1", "mu2", "mu3", "br3");
        Hide = A("sh1", "sh2", "sh3", "sh4"); HideD = A("dk2", "sh1", "sh2", "sh3");
        Peat = A("pt1", "pt2", "pt3", "mu3"); Moss = A("mg1", "mg2", "gr2", "gr3"); Reed = A("rd1", "rd2", "rd3", "ln2");
        Bk = A("dk1", "dk2", "m1", "m2"); Worm = A("pa1", "gw1", "gw2", "gw3"); Belly = A("sh2", "sh3", "sh4", "ln1");
    }

    // ------------------------------------------------------------------ shaped drawing helpers (the page's blob / cap / poly / rough)

    private sealed class Opt
    {
        public Func<int, int, int, int>? Tex;
        public bool Rim;
        public Func<int, int, bool>? Mask;
        public double? Wob;
        public double Moss, Wet;
    }

    private static double Clamp(double v, double a, double b) => Math.Max(a, Math.Min(b, v));
    private static int Clamp(int v, int a, int b) => Math.Max(a, Math.Min(b, v));
    /// <summary>Light from the top left, a little toward you.</summary>
    private static double Lit(double nx, double ny, double nz) => Clamp((-nx * .5 - ny * .62 + nz * .6) * .62 + .5, 0, .999);
    private static int Sh(int v, int n) => v >> n;

    private void Blob(PixelBuffer b, double cx, double cy, double rx, double ry, uint[] ramp, Opt? o = null)
    {
        int n = ramp.Length;
        for (int y = (int)Math.Floor(cy - ry); y <= (int)Math.Ceiling(cy + ry); y++)
            for (int x = (int)Math.Floor(cx - rx); x <= (int)Math.Ceiling(cx + rx); x++)
            {
                double nx = (x - cx) / rx, ny = (y - cy) / ry, d = nx * nx + ny * ny;
                if (d > 1) continue;
                if (o?.Mask != null && !o.Mask(x, y)) continue;
                double nz = Math.Sqrt(1 - d);
                int k = (int)Math.Floor(Lit(nx, ny, nz) * n);
                if (o?.Tex != null) k += o.Tex(x, y, k);
                if (o is { Rim: true } && d > .78) k -= 1;
                b.Set(x, y, ramp[Clamp(k, 0, n - 1)]);
            }
    }

    private void Cap(PixelBuffer b, double x0, double y0, double x1, double y1, double r0, double r1, uint[] ramp, Opt? o = null)
    {
        int n = ramp.Length;
        double dx = x1 - x0, dy = y1 - y0, L2 = dx * dx + dy * dy; if (L2 == 0) L2 = 1;
        double R = Math.Max(r0, r1) + 1;
        for (int y = (int)Math.Floor(Math.Min(y0, y1) - R); y <= (int)Math.Ceiling(Math.Max(y0, y1) + R); y++)
            for (int x = (int)Math.Floor(Math.Min(x0, x1) - R); x <= (int)Math.Ceiling(Math.Max(x0, x1) + R); x++)
            {
                double t = Clamp(((x - x0) * dx + (y - y0) * dy) / L2, 0, 1), px = x0 + dx * t, py = y0 + dy * t, r = r0 + (r1 - r0) * t, ex = x - px, ey = y - py, d = Math.Sqrt(ex * ex + ey * ey);
                if (d > r) continue;
                if (o?.Mask != null && !o.Mask(x, y)) continue;
                double nx = ex / r, ny = ey / r, nz = Math.Sqrt(Math.Max(0, 1 - nx * nx - ny * ny));
                int k = (int)Math.Floor(Lit(nx, ny, nz) * n);
                if (o?.Tex != null) k += o.Tex(x, y, k);
                b.Set(x, y, ramp[Clamp(k, 0, n - 1)]);
            }
    }

    private static void Poly(PixelBuffer b, double[][] pts, Func<int, int, uint> f)
    {
        double y0 = 1e9, y1 = -1e9;
        foreach (var p in pts) { y0 = Math.Min(y0, p[1]); y1 = Math.Max(y1, p[1]); }
        for (int y = (int)Math.Ceiling(y0); y <= (int)Math.Floor(y1); y++)
        {
            var xs = new List<double>();
            for (int i = 0; i < pts.Length; i++)
            {
                var a = pts[i]; var c = pts[(i + 1) % pts.Length];
                if ((a[1] <= y && c[1] > y) || (c[1] <= y && a[1] > y)) xs.Add(a[0] + (y - a[1]) / (c[1] - a[1]) * (c[0] - a[0]));
            }
            xs.Sort();
            for (int i = 0; i + 1 < xs.Count; i += 2)
                for (int x = Round(xs[i]); x <= Round(xs[i + 1]); x++) b.Set(x, y, f(x, y));
        }
    }
    private static void Poly(PixelBuffer b, double[][] pts, uint c) => Poly(b, pts, (_, _) => c);
    private static double[] Pt(double x, double y) => [x, y];

    private PixelBuffer Mk(int w, int h, Action<PixelBuffer> fn)
    {
        var b = new PixelBuffer(w, h); fn(b); b.Outline(P["out"]);
        // the page lets a few body pixels run into the cell edge (a clipped foot, a reaching hand): there is no room to outline them, so the edge pixel itself takes the outline colour
        uint o = P["out"];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if ((x == 0 || y == 0 || x == w - 1 || y == h - 1) && b.Opaque(x, y) && b.Get(x, y) != o) b.Data[y * w + x] = o;
        return b;
    }

    private static PixelBuffer Mirror(PixelBuffer s)
    {
        var r = new PixelBuffer(s.W, s.H);
        for (int y = 0; y < s.H; y++) for (int x = 0; x < s.W; x++) r.Data[y * s.W + (s.W - 1 - x)] = s.Data[y * s.W + x];
        return r;
    }

    private uint MailAt(int x, int y, int xl, int xr)
    {
        int k = x < xl ? 3 : x > xr ? 1 : 2;
        if ((x + y) % 2 != 0) k -= 1;
        uint c = OldM[Clamp(k, 0, 3)];
        double h = Hash(x, y, 5);
        if (h < .12) c = P["lf1"]; else if (h < .17) c = P["lf2"]; else if (h < .2) c = P["dk2"];
        return c;
    }

    // ------------------------------------------------------------------ draugr (barrow dead, 32x64)

    public PixelBuffer DraugrFront() => Mk(32, 64, b =>
    {
        Cap(b, 13, 41, 13, 57, 2.7, 1.9, Dry); Cap(b, 19, 41, 19, 57, 2.7, 1.9, Dry);
        foreach (int lx in new[] { 13, 19 }) { b.Rect(lx - 2, 47, 5, 2, Rag[1]); b.Rect(lx - 2, 52, 5, 2, Rag[2]); b.Set(lx - 2, 49, Rag[0]); b.Set(lx + 2, 54, Rag[0]); }
        b.Rect(10, 57, 6, 2, Dry[1]); b.Rect(16, 57, 6, 2, Dry[1]); foreach (int x in new[] { 10, 12, 16, 18, 20 }) b.Set(x, 59, Bone[2]);
        Poly(b, [Pt(11, 38), Pt(21, 38), Pt(22, 47), Pt(19, 44), Pt(17, 50), Pt(15, 45), Pt(12, 49), Pt(10, 45)], (x, y) => Rag[y < 42 ? 2 : y < 46 ? 1 : 0]);
        Cap(b, 16, 22, 16, 39, 5.6, 4.2, Dry);
        b.Rect(12, 31, 9, 8, P["dk2"]);
        foreach (int y in new[] { 31, 33, 35, 37 })
        {
            for (int x = 12; x <= 14; x++) b.Set(x, y, Bone[x == 12 ? 3 : 2]);
            for (int x = 18; x <= 20; x++) b.Set(x, y, Bone[x == 20 ? 1 : 2]);
        }
        for (int y = 30; y <= 39; y++) b.Set(16, y, Bone[1]);
        b.Rect(14, 39, 5, 1, Bone[1]);
        Poly(b, [Pt(9, 22), Pt(23, 22), Pt(24, 27), Pt(22, 31), Pt(20, 29), Pt(18, 33), Pt(16, 30), Pt(14, 32), Pt(12, 29), Pt(10, 31), Pt(8, 27)], (x, y) => MailAt(x, y, 13, 19));
        Cap(b, 9, 23, 6, 38, 2.1, 1.6, Dry); Cap(b, 6, 38, 6, 47, 1.6, 1.2, Dry); Cap(b, 23, 23, 26, 38, 2.1, 1.6, Dry); Cap(b, 26, 38, 25, 47, 1.6, 1.2, Dry);
        b.Rect(5, 28, 3, 2, OldM[1]); b.Rect(24, 28, 3, 2, OldM[2]); b.Set(6, 43, Rag[2]); b.Set(26, 43, Rag[1]);
        foreach (var (x, y, dx) in new[] { (5, 48, -1), (6, 48, 0), (7, 48, 1) }) b.Line(x, y, x + dx, y + 4, Bone[2]);
        b.Rect(23, 46, 5, 2, P["m3"]);
        for (int y = 48; y <= 60; y++) { b.Set(25, y, y % 5 == 0 ? P["lf1"] : P["m3"]); b.Set(26, y, P["m2"]); }
        b.Set(25, 61, P["m4"]); b.Rect(22, 46, 7, 1, P["au1"]); b.Set(25, 45, P["m2"]); b.Set(25, 44, P["au1"]);
        Cap(b, 16, 17, 16, 24, 2, 2.3, Dry);
        Blob(b, 16, 12, 5.2, 6, Dry, new Opt { Rim = true });
        b.Rect(13, 11, 3, 2, P["dk2"]); b.Rect(17, 11, 3, 2, P["dk2"]); b.Set(13, 11, P["wa4"]); b.Set(18, 11, P["wa4"]); b.Set(14, 12, P["ic1"]); b.Set(19, 12, P["ic1"]);
        b.Set(15, 14, P["dk2"]); b.Set(16, 14, P["dk2"]); b.Set(15, 13, Dry[0]);
        b.Set(12, 14, Dry[0]); b.Set(20, 14, Dry[0]); b.Set(12, 15, Dry[0]); b.Set(20, 15, Dry[0]);
        b.Rect(13, 17, 7, 1, P["dk2"]); for (int x = 13; x <= 19; x += 2) b.Set(x, 17, Bone[3]);
        b.Rect(14, 18, 5, 2, Dry[0]); b.Set(16, 19, Bone[1]);
        Blob(b, 16, 8, 5.6, 3.4, OldM, new Opt { Mask = (x, y) => y <= 9, Tex = (x, y, k) => Hash(x, y, 9) < .16 ? -1 : 0 });
        b.Rect(11, 9, 10, 1, P["m1"]); b.Set(14, 6, P["lf2"]); b.Set(17, 7, P["lf1"]); b.Rect(16, 10, 1, 4, P["m2"]);
        for (int y = 10; y <= 22; y++) { if (y % 3 != 0) b.Set(10, y, P["sh1"]); if (y % 4 != 0) b.Set(22, y, P["sh1"]); }
    });

    /// <summary>The profile, facing east: stooped, head and shoulders thrust forward, knees bent, sword held low.</summary>
    public PixelBuffer DraugrSide() => Mk(32, 64, b =>
    {
        uint[] dd = [Dry[0], Dry[0], Dry[1], Dry[2]];
        // far leg, in shadow
        Cap(b, 12, 39, 15, 48, 2.1, 1.7, dd); Cap(b, 15, 48, 11, 57, 1.7, 1.3, dd); b.Rect(7, 57, 6, 2, dd[1]); b.Set(14, 48, Bone[1]);
        Poly(b, [Pt(11, 38), Pt(16, 38), Pt(17, 46), Pt(14, 44), Pt(12, 50), Pt(9, 43), Pt(7, 46)], (x, y) => Rag[y < 42 ? 2 : y < 46 ? 1 : 0]);
        Poly(b, [Pt(16, 26), Pt(13, 27), Pt(7, 38), Pt(9, 37), Pt(6, 46), Pt(10, 43), Pt(9, 49), Pt(13, 40), Pt(15, 33)], (x, y) => Rag[x < 8 ? 0 : x < 11 ? 1 : 2]);
        // near leg
        Cap(b, 14, 39, 19, 48, 2.4, 1.8, Dry); Cap(b, 19, 48, 19, 57, 1.8, 1.4, Dry); b.Rect(18, 57, 8, 2, Dry[1]); foreach (int x in new[] { 23, 25 }) b.Set(x, 59, Bone[2]);
        Blob(b, 19, 48, 2, 1.9, [Dry[1], Dry[2], Dry[3], Bone[1]]); b.Rect(17, 52, 4, 1, Rag[1]); b.Rect(17, 54, 4, 1, Rag[2]);
        // far arm
        Cap(b, 16, 28, 17, 37, 1.6, 1.3, dd); Cap(b, 17, 37, 19, 45, 1.3, 1.1, dd);
        // trunk
        Cap(b, 13, 38, 16, 33, 2.9, 2.8, Dry); Cap(b, 16, 33, 20, 27, 2.8, 2.8, Dry);
        for (int y = 32; y <= 38; y++)
        {
            int cx = Round(13 + 7.0 * (38 - y) / 12);
            b.Rect(cx - 1, y, 5, 1, y % 2 != 0 ? P["dk2"] : Bone[y == 34 ? 3 : 2]);
            if (y % 2 == 0) b.Set(cx + 3, y, Bone[1]);
        }
        b.Rect(14, 38, 4, 1, P["dk2"]);
        for (int i = 0; i < 6; i++) { double t = i / 5.5; b.Set(13 + 7 * t - 3.3 - (i > 3 ? .5 : 0), 38 - 12 * t + (i > 3 ? -1 : 0), Bone[i % 2 != 0 ? 2 : 1]); }
        Poly(b, [Pt(14, 25), Pt(21, 23), Pt(23, 27), Pt(22, 31), Pt(21, 31), Pt(19, 33), Pt(17, 30), Pt(15, 32), Pt(13, 29), Pt(12, 28), Pt(12, 26)], (x, y) => MailAt(x, y, 14, 19));
        // neck and head
        Cap(b, 19, 26, 22, 21, 1.7, 1.7, Dry); b.Set(19, 24, Dry[0]); b.Set(20, 22, Bone[1]);
        Blob(b, 25, 16, 4.6, 4.8, Dry, new Opt { Rim = true });
        Poly(b, [Pt(24, 19), Pt(29, 19), Pt(31, 23), Pt(30, 25), Pt(26, 24), Pt(24, 22)], (x, y) => Dry[y < 21 ? 1 : 0]);
        b.Rect(27, 21, 4, 1, P["dk2"]); foreach (int x in new[] { 27, 29, 30 }) b.Set(x, 22, Bone[3]); b.Set(28, 20, Bone[3]); b.Set(31, 24, Bone[1]); b.Rect(26, 24, 4, 1, Dry[0]);
        b.Rect(26, 14, 3, 2, P["dk2"]); b.Set(27, 14, P["wa4"]); b.Set(26, 13, Dry[0]);
        b.Rect(29, 17, 2, 2, P["dk2"]); b.Set(29, 19, Dry[0]); b.Set(28, 18, Dry[0]); b.Set(24, 18, Dry[0]);
        Blob(b, 24, 11, 5, 3, OldM, new Opt { Mask = (x, y) => y <= 12, Tex = (x, y, k) => Hash(x, y, 9) < .16 ? -1 : 0 }); b.Rect(20, 12, 9, 1, P["m1"]); b.Set(22, 9, P["lf1"]); b.Set(26, 9, P["lf2"]);
        for (int y = 12; y <= 22; y++) if (y % 3 != 0) b.Set(20, y, P["sh1"]);
        for (int y = 13; y <= 18; y++) if (y % 2 != 0) b.Set(19, y, P["sh1"]);
        // near arm and the notched sword
        Cap(b, 21, 28, 25, 36, 1.9, 1.5, Dry); Cap(b, 25, 36, 27, 44, 1.5, 1.3, Dry); Blob(b, 25, 36, 1.8, 1.6, [Dry[1], Dry[2], Dry[3], Bone[1]]);
        foreach (var (dx, dy) in new[] { (-1, 2), (0, 2), (1, 2) }) b.Line(27, 44, 27 + dx, 44 + dy, Bone[2]);
        b.Rect(24, 45, 7, 1, P["au1"]); b.Rect(25, 45, 5, 1, P["au2"]);
        for (int i = 0; i < 14; i++)
        {
            int x = 27 + Round(i * .3), y = 46 + i;
            b.Set(x, y, P["m4"]); b.Set(x + 1, y, P["m3"]);
            if (i == 3 || i == 7) b.Set(x + 1, y, P["lf1"]);
            if (i == 9) b.Set(x + 1, y, P["dk2"]);
            if (i == 5) b.Set(x, y, P["lf1"]);
        }
        b.Set(31, 60, P["m5"]); b.Set(31, 61, P["m4"]);
    });

    // ------------------------------------------------------------------ cave beast (64x64 front, 104x64 side)

    private static Func<int, int, int, int> Fur(int seed) => (x, y, k) => Hash(x, Sh(y, 1), seed) < .24 ? -1 : Hash(x, y, seed + 1) < .07 ? 1 : 0;

    private void Claws(PixelBuffer b, int x, int y, int n)
    {
        for (int i = 0; i < n; i++) { int cx = x + i * 3; b.Rect(cx, y, 2, 3, Bone[2]); b.Set(cx, y + 3, Bone[1]); b.Set(cx + 1, y, Bone[3]); }
    }

    public PixelBuffer CaveFront() => Mk(64, 64, b =>
    {
        var T = new Opt { Tex = Fur(3) };
        Blob(b, 13, 46, 9, 11, HideD, T); Blob(b, 51, 46, 9, 11, HideD, T);
        Cap(b, 17, 37, 15, 56, 9, 7, Hide, T); Cap(b, 47, 37, 49, 56, 9, 7, Hide, T);
        Blob(b, 14, 58, 8, 4, Hide, T); Blob(b, 50, 58, 8, 4, Hide, T); Claws(b, 9, 59, 3); Claws(b, 45, 59, 3);
        Blob(b, 32, 39, 22, 15, Hide, T);
        Blob(b, 32, 27, 17, 10, Hide, T);
        Blob(b, 23, 18, 4, 4, Hide, T); Blob(b, 41, 18, 4, 4, Hide, T); b.Set(23, 18, P["k1"]); b.Set(41, 18, P["k1"]);
        Blob(b, 32, 27, 10.5, 9, Hide, T);
        Blob(b, 32, 33, 5.5, 4.2, [P["sh2"], P["sh3"], P["sh4"], P["ln1"]]); b.Rect(30, 31, 4, 2, P["dk2"]); b.Set(31, 31, P["sh3"]);
        b.Rect(28, 35, 9, 1, P["dk2"]); b.Set(29, 36, Bone[3]); b.Set(30, 36, Bone[3]); b.Set(34, 36, Bone[3]); b.Set(35, 36, Bone[3]);
        // pale, scarred, nearly blind eyes
        b.Rect(26, 24, 3, 2, P["ln2"]); b.Set(27, 24, P["ln3"]); b.Rect(36, 24, 3, 2, P["ln2"]); b.Set(37, 24, P["ln3"]); b.Set(28, 25, P["sh1"]); b.Set(36, 25, P["sh1"]);
        b.Line(40, 19, 37, 26, Bone[0]); b.Line(24, 38, 28, 47, Bone[0]); b.Line(41, 36, 37, 45, P["sh4"]);
        for (int i = 0; i < 9; i++) { int x = 20 + i * 3; b.Set(x, 45 + i % 3, P["sh1"]); b.Set(x + 1, 46 + i % 2, P["sh1"]); }
    });

    /// <summary>Facing east (the page drew it facing west and flipped it).</summary>
    public PixelBuffer CaveSide() => Mirror(Mk(104, 64, b =>
    {
        var T = new Opt { Tex = Fur(8) };
        Cap(b, 46, 46, 42, 57, 7, 5.5, HideD, T); Cap(b, 86, 46, 90, 57, 7, 5.5, HideD, T); Blob(b, 42, 59, 8, 3.5, HideD, T); Blob(b, 90, 59, 8, 3.5, HideD, T);
        Blob(b, 76, 37, 19, 15, Hide, T); Cap(b, 44, 40, 76, 40, 13, 13, Hide, T); Blob(b, 46, 34, 19, 16, Hide, T); Blob(b, 50, 27, 12, 8, Hide, T);
        Cap(b, 38, 44, 34, 57, 8, 6.5, Hide, T); Cap(b, 78, 46, 82, 57, 8, 6.5, Hide, T);
        Blob(b, 33, 59, 9, 3.8, Hide, T); Blob(b, 81, 59, 9, 3.8, Hide, T); Claws(b, 26, 59, 3); Claws(b, 74, 59, 3);
        b.Rect(93, 31, 6, 4, Hide[1]);
        Blob(b, 22, 41, 10.5, 9.5, Hide, T); Blob(b, 12, 46, 6.5, 5, [P["sh2"], P["sh3"], P["sh4"], P["ln1"]]); b.Rect(6, 44, 3, 2, P["dk2"]); b.Rect(8, 50, 9, 1, P["dk2"]); b.Set(10, 51, Bone[3]); b.Set(14, 51, Bone[3]);
        Blob(b, 27, 32, 3.4, 3.6, Hide, T); b.Rect(17, 38, 3, 2, P["ln2"]); b.Set(18, 38, P["ln3"]);
        b.Line(54, 22, 58, 36, Bone[0]); b.Line(64, 32, 68, 44, P["sh4"]);
    }));

    // ------------------------------------------------------------------ bog-thing (peat, root and reed; the mud pool is part of the sprite)

    private void Rough(PixelBuffer b, double cx, double cy, double rx, double ry, uint[] ramp, int seed, Opt? o = null)
    {
        int n = ramp.Length; double wob = o?.Wob ?? .3, R = Math.Max(rx, ry) * (1 + wob) + 1;
        for (int y = (int)Math.Floor(cy - R); y <= (int)Math.Ceiling(cy + R); y++)
            for (int x = (int)Math.Floor(cx - R); x <= (int)Math.Ceiling(cx + R); x++)
            {
                double dx = x - cx, dy = y - cy, a = Math.Atan2(dy, dx), rr = 1 + wob * (Vn(Math.Cos(a) * 1.7 + seed, Math.Sin(a) * 1.7 + seed * .7, seed) - .5) * 2, nx = dx / (rx * rr), ny = dy / (ry * rr), d = nx * nx + ny * ny;
                if (d > 1) continue;
                if (o?.Mask != null && !o.Mask(x, y)) continue;
                double nz = Math.Sqrt(1 - d); int k = (int)Math.Floor(Lit(nx, ny, nz) * n); double h = Hash(x, y, seed + 3);
                if (h < .1) k -= 1; else if (h > .95) k += 1;
                if (((x * 2 + Sh(y, 1) * 3 + seed) % 7) == 0 && h < .6) k -= 1;
                k = Clamp(k, 0, n - 1); uint c = ramp[k];
                if (o != null && o.Moss > 0 && Vn(x / 3.0, y / 3.0, seed + 9) > 1 - o.Moss) c = Moss[Clamp(k + (h < .3 ? -1 : 0), 0, 3)];
                else if (o != null && o.Wet > 0 && k >= n - 2 && h < o.Wet) c = h < o.Wet * .45 ? P["wa2"] : P["wa1"];
                b.Set(x, y, c);
            }
    }

    private void LumpyCap(PixelBuffer b, double x0, double y0, double x1, double y1, double r0, double r1, uint[] ramp, int seed, Opt? o = null)
    {
        int N = Math.Max(2, Round(Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0)) / 2.2));
        for (int i = 0; i <= N; i++)
        {
            double t = (double)i / N, r = r0 + (r1 - r0) * t, j = (Hash(i, seed, 1) - .5) * 1.6;
            Rough(b, x0 + (x1 - x0) * t + j * .5, y0 + (y1 - y0) * t + j, r, r, ramp, seed + i, new Opt { Wob = o?.Wob ?? .22, Moss = o?.Moss ?? 0, Wet = o?.Wet ?? 0 });
        }
    }

    /// <summary>A trailing root: a random walk that keeps heading one way.</summary>
    private void RootLine(PixelBuffer b, double x, double y, double ang, int len, int seed, bool w, double wn = .8)
    {
        double px = x, py = y, a = ang;
        for (int i = 0; i < len; i++)
        {
            double f = (double)i / len; uint c = f < .5 ? Peat[2] : Peat[1];
            b.Set(px, py, c);
            if (w && f < .6) { b.Set(px + 1, py, Peat[0]); b.Set(px - 1, py, Peat[2]); }
            a += (Hash(i, seed, 2) - .5) * wn; px += Math.Cos(a); py += Math.Sin(a);
        }
    }

    private void ReedAt(PixelBuffer b, int x, int y, int h, int lean, bool head)
    {
        int L(int i) => Round(x + lean * Math.Pow((double)i / h, 1.7));
        for (int i = 0; i < h; i++)
        {
            int px = L(i); bool top = i > h * .75;
            b.Set(px, y - i, top ? Reed[2] : Reed[1]); b.Set(px + 1, y - i, top ? Reed[1] : Reed[0]);
        }
        b.Set(L(h), y - h, Reed[3]); b.Set(L(h) + 1, y - h - 1, Reed[2]);
        if (head) { int px = L(h - 4); b.Rect(px, y - h + 1, 2, 4, P["br2"]); b.Set(px, y - h + 1, P["br3"]); b.Rect(px, y - h + 4, 2, 1, P["br1"]); }
    }

    private void HollowFace(PixelBuffer b, int cx, int cy)
    {
        b.Ellipse(cx, cy, 3, 4, P["dk2"], true); b.Ellipse(cx, cy, 2, 3, P["dk1"], true);
        b.Set(cx - 2, cy - 1, P["pl2"]); b.Set(cx + 1, cy - 1, P["pl3"]); b.Set(cx - 2, cy, P["wa2"]); b.Rect(cx - 1, cy + 3, 3, 1, P["dk1"]); b.Set(cx - 1, cy + 3, P["pt3"]); b.Set(cx + 1, cy + 3, P["pt3"]);
    }

    private void BogPool(PixelBuffer b, int cx, int w)
    {
        b.Ellipse(cx, 58, w, 4, P["wa1"], true); b.Ellipse(cx, 58, w - 3, 3, P["wa2"], true); b.Ellipse(cx - 3, 57, 5, 1, P["wa3"], true); b.Set(cx - 7, 57, P["wa4"]); b.Set(cx - 6, 57, P["wa4"]); b.Ellipse(cx, 60, w - 1, 2, P["pt1"], false);
        for (int i = 0; i < w * 2; i++)
        {
            int x = (int)(cx - w + Hash(i, 1, 7) * w * 2), y = (int)(55 + Hash(i, 2, 7) * 7);
            if (b.Opaque(x, y) && Hash(i, 3, 7) < .5) b.Set(x, y, P["pt1"]);
        }
    }

    public PixelBuffer BogFront() => Mk(32, 64, b =>
    {
        BogPool(b, 16, 15);
        foreach (var (x, h, l, s) in new[] { (2, 22, -2, 1), (5, 15, 3, 2), (28, 19, 2, 3), (30, 13, -3, 4) }) ReedAt(b, x, 57, h, l, s == 3);
        var W = new Opt { Wet = .08, Moss = .14 };
        Rough(b, 16, 47, 6.5, 11, Peat, 3, W); Rough(b, 16, 38, 7.5, 9, Peat, 4, W); Rough(b, 16, 30, 10.5, 6, Peat, 5, W);
        Rough(b, 8, 28, 5, 4.5, Peat, 6, new Opt { Wet = .08, Moss = .3 }); Rough(b, 24, 27, 5.5, 5, Peat, 7, new Opt { Wet = .08, Moss = .25 }); Rough(b, 17, 24, 4, 3.5, Peat, 8, W);
        // arms, too long: hands trail in the pool, fingers are roots
        LumpyCap(b, 6, 29, 3, 42, 3.8, 3.3, Peat, 11, W); LumpyCap(b, 3, 42, 4, 56, 3.4, 2.4, Peat, 12, W);
        LumpyCap(b, 26, 29, 29, 40, 3.8, 3.3, Peat, 13, W); LumpyCap(b, 29, 40, 27, 56, 3.4, 2.4, Peat, 14, W);
        foreach (var (x, y, a) in new[] { (4, 56, 1.9), (4, 57, 1.5), (5, 57, 1.1), (3, 57, 2.3) }) RootLine(b, x, y, a, 7, x * 3 + y, true);
        foreach (var (x, y, a) in new[] { (27, 56, 1.2), (27, 57, 1.6), (26, 57, 2.0), (28, 57, .9) }) RootLine(b, x, y, a, 7, x * 5 + y, true);
        // head: a knot sunk between the shoulders, no ears
        Rough(b, 16, 15, 5.6, 6, Peat, 15, new Opt { Wet = .08, Moss = .15, Wob = .2 });
        HollowFace(b, 16, 16);
        foreach (var (x, y, a) in new[] { (10, 14, 1.7), (11, 18, 1.6), (21, 15, 1.5), (22, 19, 1.5) }) RootLine(b, x, y, a, 8 + x % 3, x + y, false);
        ReedAt(b, 13, 12, 8, -2, false); ReedAt(b, 9, 24, 13, -3, true); ReedAt(b, 23, 22, 10, 3, false); ReedAt(b, 28, 28, 7, 5, false); ReedAt(b, 17, 10, 5, 1, false);
        foreach (var (x, y, a) in new[] { (6, 34, 1.8), (12, 48, 1.6), (20, 50, 1.5), (26, 36, 1.3), (16, 56, 1.57) }) RootLine(b, x, y, a, 6 + x % 5, x * 7 + y, false);
        foreach (var (x, y) in new[] { (9, 40), (22, 38), (15, 44), (19, 31) }) { b.Set(x, y, P["wa2"]); b.Set(x, y + 1, P["wa1"]); }
        b.Set(8, 29, P["wa4"]); b.Set(21, 25, P["wa3"]); b.Set(13, 15, P["wa3"]);
    });

    /// <summary>Reaching to grapple, facing east.</summary>
    public PixelBuffer BogSide() => Mk(56, 64, b =>
    {
        BogPool(b, 24, 21);
        foreach (var (x, h, l, s) in new[] { (2, 20, -2, 1), (5, 13, -3, 2), (8, 17, 2, 3) }) ReedAt(b, x, 57, h, l, s == 3);
        var W = new Opt { Wet = .08, Moss = .14 };
        Rough(b, 16, 47, 8, 12, Peat, 21, W); Rough(b, 13, 53, 9, 6, Peat, 22, W);
        Rough(b, 16, 37, 9, 9, Peat, 23, W); Rough(b, 12, 28, 8, 6.5, Peat, 24, new Opt { Wet = .08, Moss = .3 });
        Rough(b, 20, 26, 6.5, 5, Peat, 25, W);
        // the reaching arm: long, knotted, root fingers spread
        LumpyCap(b, 21, 30, 33, 32, 3.7, 3, Peat, 31, W); LumpyCap(b, 33, 32, 45, 34, 3, 2.1, Peat, 32, W);
        foreach (var (dy, a) in new[] { (-3, -.55), (-1, -.2), (1, .1), (3, .45) }) RootLine(b, 45, 34 + dy * .5, a, 10, 31 + dy, false, .25);
        // the other arm braced in the water
        LumpyCap(b, 19, 34, 25, 46, 3.3, 2.9, Peat, 33, W); LumpyCap(b, 25, 46, 33, 56, 2.9, 2.4, Peat, 34, W);
        foreach (var (x, y, a) in new[] { (33, 56, .2), (33, 57, .6), (32, 57, .9) }) RootLine(b, x, y, a, 6, x + y, true);
        // head thrust forward, with a hollow face and a root jaw
        Rough(b, 29, 21, 6, 6, Peat, 35, new Opt { Wet = .08, Moss = .1, Wob = .2 });
        b.Ellipse(32, 21, 2, 3, P["dk2"], true); b.Set(33, 20, P["pl3"]); b.Set(32, 20, P["pl2"]); b.Set(31, 22, P["dk1"]); b.Rect(31, 25, 5, 1, P["dk1"]); b.Set(32, 26, P["pt3"]); b.Set(34, 26, P["pt3"]);
        foreach (var (x, y, a) in new[] { (26, 17, 2.6), (25, 20, 2.8), (27, 28, 1.8) }) RootLine(b, x, y, a, 7 + y % 3, x + y, false);
        ReedAt(b, 9, 24, 14, -4, true); ReedAt(b, 15, 21, 10, -2, false); ReedAt(b, 22, 19, 8, 3, false); ReedAt(b, 28, 17, 6, -1, false);
        foreach (var (x, y, a) in new[] { (7, 34, 3.1), (8, 40, 3.0), (6, 48, 3.3), (12, 56, 1.5), (22, 52, 1.7), (30, 36, 1.9) }) RootLine(b, x, y, a, 7 + x % 4, x * 7 + y, false);
        foreach (var (x, y) in new[] { (14, 40), (24, 40), (18, 31) }) { b.Set(x, y, P["wa2"]); b.Set(x, y + 1, P["wa1"]); }
        b.Set(12, 30, P["wa4"]); b.Set(27, 24, P["wa3"]);
    });

    // ------------------------------------------------------------------ barghest (black hound, 64x64; flare = the eyes at night, the fear shock)

    private void Hackle(PixelBuffer b, int[][] pts)
    {
        foreach (var p in pts) { b.Set(p[0], p[1], Bk[2]); b.Set(p[0], p[1] - 1, Bk[1]); b.Set(p[0] + (p.Length > 2 ? p[2] : 0), p[1] - 2, Bk[1]); }
    }

    private void Eyes(PixelBuffer b, int[] xs, int y, bool flare)
    {
        foreach (int x in xs)
        {
            if (flare) { b.Rect(x - 1, y - 1, 4, 3, P["r2"]); b.Rect(x, y - 1, 2, 2, P["f3"]); b.Set(x, y - 1, P["f4"]); b.Set(x - 1, y + 1, P["r3"]); b.Set(x + 2, y - 2, P["r3"]); }
            else { b.Rect(x, y, 2, 1, P["r3"]); b.Set(x, y, P["f2"]); }
        }
    }

    public PixelBuffer BarghestFront(bool flare) => Mk(64, 64, b =>
    {
        var T = new Opt { Tex = (x, y, k) => Hash(x, Sh(y, 1), 13) < .2 ? -1 : 0 };
        Cap(b, 25, 44, 25, 59, 4.6, 2.8, Bk, T); Cap(b, 39, 44, 39, 59, 4.6, 2.8, Bk, T);
        b.Rect(21, 59, 8, 3, Bk[2]); b.Rect(35, 59, 8, 3, Bk[2]); foreach (int x in new[] { 22, 25, 28, 36, 39, 42 }) b.Set(x, 62, P["ln1"]);
        Blob(b, 32, 41, 12, 14, Bk, T); Blob(b, 32, 32, 16, 8, Bk, T);
        Hackle(b, [[18, 27, -1], [22, 24], [26, 22, -1], [32, 21], [38, 22, 1], [42, 24], [46, 27, 1]]);
        Blob(b, 32, 30, 12, 9, Bk, T);
        Poly(b, [Pt(24, 19), Pt(22, 5), Pt(30, 14)], (x, y) => Bk[x < 25 ? 2 : 1]); Poly(b, [Pt(40, 19), Pt(42, 5), Pt(34, 14)], (x, y) => Bk[x > 39 ? 1 : 2]); b.Set(23, 9, P["m3"]); b.Set(41, 9, P["m2"]);
        Blob(b, 32, 24, 8, 7, Bk, T);
        Cap(b, 32, 26, 32, 35, 3.8, 3, [P["dk1"], P["dk2"], P["m1"], P["m2"]]); Blob(b, 32, 36, 3, 2, [P["dk1"], P["dk2"], P["m1"]]);
        Eyes(b, [27, 35], 21, flare); b.Rect(27, 19, 3, 1, Bk[0]); b.Rect(34, 19, 3, 1, Bk[0]);
        b.Set(29, 38, Bone[3]); b.Set(35, 38, Bone[3]); b.Rect(30, 38, 5, 1, P["dk1"]); b.Rect(31, 39, 3, 2, P["r2"]);
    });

    /// <summary>Facing east.</summary>
    public PixelBuffer BarghestSide(bool flare) => Mk(64, 64, b =>
    {
        var T = new Opt { Tex = (x, y, k) => Hash(x, Sh(y, 1), 14) < .2 ? -1 : 0 };
        uint[] bd = [Bk[0], Bk[0], Bk[1], Bk[2]];
        Cap(b, 38, 40, 36, 59, 4, 2.4, bd, T); Cap(b, 16, 38, 12, 50, 5, 3, bd, T); Cap(b, 12, 50, 15, 59, 3, 2.2, bd, T);
        b.Rect(33, 58, 6, 2, bd[2]); b.Rect(12, 58, 6, 2, bd[2]);
        Cap(b, 10, 32, 3, 46, 2.8, 1.4, Bk, T);
        Cap(b, 16, 33, 38, 32, 8, 9, Bk, T); Blob(b, 38, 36, 10, 10, Bk, T); Blob(b, 16, 34, 8, 8, Bk, T);
        Cap(b, 42, 40, 43, 59, 4.6, 2.6, Bk, T); Cap(b, 20, 38, 15, 50, 6, 3.4, Bk, T); Cap(b, 15, 50, 18, 59, 3.4, 2.4, Bk, T);
        b.Rect(39, 58, 7, 3, Bk[2]); b.Rect(15, 58, 7, 3, Bk[2]);
        Hackle(b, [[14, 24, -1], [20, 22], [26, 21], [32, 21], [38, 22, 1], [43, 25, 1]]);
        Cap(b, 42, 30, 50, 23, 7, 5, Bk, T); Blob(b, 53, 23, 6, 5.2, Bk, T);
        Poly(b, [Pt(50, 19), Pt(49, 9), Pt(55, 18)], (x, y) => Bk[x < 51 ? 2 : 1]);
        Cap(b, 55, 25, 62, 28, 3.8, 2.6, [P["dk2"], P["m1"], P["m2"], P["m3"]]); b.Set(63, 27, P["dk1"]);
        Eyes(b, [55], 22, flare); b.Rect(53, 20, 3, 1, Bk[0]);
        b.Rect(56, 30, 6, 1, P["dk1"]); b.Set(57, 31, Bone[3]); b.Set(60, 31, Bone[3]); b.Rect(57, 32, 3, 1, P["r2"]);
    });

    // ------------------------------------------------------------------ lindworm (six 64x64 segments: stretched, and bent into a coil)

    private static readonly double[] WR = [0, 6, 9, 12, 13.5, 12, 10.5]; // radius at each joint, tail to head

    /// <summary>One straight segment, west to east, between radii r0 and r1.</summary>
    private void WormSeg(PixelBuffer b, int ox, int oy, double r0, double r1, int seed, bool spines)
    {
        const int N = 96;
        var px = new double[N + 1];
        for (int i = 0; i <= N; i++) px[i] = 64.0 * i / N;
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                double best = 1e9; int bi = 0;
                for (int i = 0; i <= N; i++) { double dx = x + .5 - px[i], dy = y + .5 - 32, d = dx * dx + dy * dy; if (d < best) { best = d; bi = i; } }
                double s = (double)bi / N, r = r0 + (r1 - r0) * s, dd = Math.Sqrt(best);
                if (dd > r || r < .6) continue;
                double ex = x + .5 - px[bi], ey = y + .5 - 32, nx = ex / r, ny = ey / r, nz = Math.Sqrt(Math.Max(0, 1 - nx * nx - ny * ny));
                double arc = s * 64;
                int k = (int)Math.Floor(Lit(nx, ny, nz) * 4); uint c;
                bool belly = ny > .52 && Math.Abs(nx) < 1;
                if (belly) { int plate = (int)Math.Floor(arc / 4) % 2; c = Belly[Clamp(k - (plate != 0 ? 1 : 0) - 1, 0, 3)]; }
                else
                {
                    int row = (int)Math.Floor((ny * r + r) / 4); double uu = arc + (row % 2) * 2; int sc = 0;
                    if ((int)Math.Floor(uu) % 4 == 0 && (int)Math.Floor(ny * r + r) % 4 == 0) sc = 1;
                    else if (Hash((int)Math.Floor(uu / 4), row, seed) < .16) sc = -1;
                    if (dd < r * .22 && ny < 0) k -= 1;
                    c = Worm[Clamp(k + sc, 0, 3)];
                }
                b.Set(ox + x, oy + y, c);
            }
        if (spines)
            for (int x = 3; x < 62; x += 6)
            {
                double s = x / 64.0, r = r0 + (r1 - r0) * s; int y = Round(32 - r);
                if (r < 2) continue;
                int h = Math.Min(4, 1 + ((int)r >> 2));
                for (int j = 1; j <= h; j++) b.Set(ox + x, oy + y - j, Worm[1]);
                for (int j = 1; j <= h - 1; j++) b.Set(ox + x - 1, oy + y - j + 1, Worm[0]);
            }
    }

    /// <summary>The head on the east end of the last segment, facing east.</summary>
    private void WormHead(PixelBuffer b, int ox, int oy)
    {
        Cap(b, ox + 28, oy + 32, ox + 46, oy + 31, 10.5, 8, Worm);
        Blob(b, ox + 49, oy + 29, 9, 7, Worm, new Opt { Tex = (x, y, k) => Hash(x, y, 4) < .1 ? -1 : 0 });
        Cap(b, ox + 53, oy + 31, ox + 65, oy + 33, 5.5, 4, Worm);
        Cap(b, ox + 50, oy + 38, ox + 64, oy + 37, 2.8, 1.8, [Worm[0], Worm[1], Worm[1], Worm[2]]);
        b.Rect(ox + 54, oy + 35, 11, 1, P["dk2"]); foreach (int x in new[] { 56, 59, 62, 64 }) b.Rect(ox + x, oy + 35, 1, 2, Bone[3]); b.Set(ox + 58, oy + 34, Bone[3]); b.Set(ox + 62, oy + 34, Bone[3]);
        Blob(b, ox + 51, oy + 26, 2.6, 2.2, [P["dk2"], P["f1"], P["f3"], P["f4"]]); b.Set(ox + 51, oy + 26, P["dk1"]); b.Set(ox + 50, oy + 25, P["f4"]);
        b.Set(ox + 64, oy + 31, P["dk2"]); b.Set(ox + 65, oy + 32, P["dk2"]);
        Poly(b, [Pt(ox + 40, oy + 23), Pt(ox + 30, oy + 14), Pt(ox + 47, oy + 22)], (x, y) => Worm[x < ox + 38 ? 0 : 1]); Poly(b, [Pt(ox + 46, oy + 23), Pt(ox + 40, oy + 15), Pt(ox + 52, oy + 22)], Worm[1]);
        b.Set(ox + 66, oy + 38, P["r3"]); b.Set(ox + 67, oy + 39, P["r2"]); b.Set(ox + 68, oy + 38, P["r3"]);
    }

    /// <summary>Two small forelegs on the fifth segment.</summary>
    private void WormLegs(PixelBuffer b, int ox, int oy)
    {
        Cap(b, ox + 26, oy + 40, ox + 24, oy + 54, 4.5, 3.2, Worm); b.Rect(ox + 20, oy + 53, 9, 3, Worm[1]); foreach (int x in new[] { 20, 23, 26 }) b.Rect(ox + x, oy + 56, 2, 2, Bone[2]);
        Cap(b, ox + 40, oy + 41, ox + 43, oy + 55, 4.5, 3.2, Worm); b.Rect(ox + 39, oy + 54, 9, 3, Worm[1]); foreach (int x in new[] { 39, 42, 45 }) b.Rect(ox + x, oy + 57, 2, 2, Bone[2]);
    }

    /// <summary>Stretched out, tail on the left and head on the right, 392x64: about 11 m with the head. The ground is row 57.</summary>
    public PixelBuffer LindwormStretch()
    {
        var b = new PixelBuffer(392, 64);
        for (int i = 0; i < 6; i++) { if (i == 4) WormLegs(b, i * 64, 0); WormSeg(b, i * 64, 0, WR[i], WR[i + 1], i + 2, true); }
        WormHead(b, 5 * 64, 0);
        return b.Outline(P["out"]);
    }

    /// <summary>The same six segments bent into a spiral of 1.75 turns, tail outermost; the last segment lifts out of the middle and the head rides above the coil. 176x148, the ground at the bottom of the coil.</summary>
    public PixelBuffer LindwormCoil()
    {
        const int W = 176, H = 148, CX = 84, CY = 106, N = 260;
        const double TURNS = 1.75, SB = .82, SQ = .6;
        var b = new PixelBuffer(W, H);
        double Prof(double s) { double f = Math.Min(5.999, s * 6); int i = (int)Math.Floor(f); double u = f - i; return WR[i] + (WR[i + 1] - WR[i]) * u; }
        var pts = new List<(double x, double y, double z, double r, int i)>();
        double th0 = 2.9, thE = th0 + TURNS * 2 * Math.PI;
        for (int i = 0; i <= N; i++)
        {
            double s = (double)i / N, X, Z, h;
            if (s <= SB) { double u = s / SB, R = 64 - 42 * Math.Pow(u, .9), th = th0 + TURNS * 2 * Math.PI * u; X = Math.Cos(th) * R; Z = Math.Sin(th) * R; h = 30 * u; }
            else { double u = (s - SB) / (1 - SB), e = u * u * (3 - 2 * u), ex = Math.Cos(thE) * 22, ez = Math.Sin(thE) * 22; X = ex + (6 - ex) * e; Z = ez * (1 - e); h = 30 + 38 * u; }
            pts.Add((CX + X, CY + Z * SQ - h, Z, Math.Max(.8, Prof(s)), i));
        }
        foreach (var p in pts.OrderBy(q => q.z).ThenBy(q => q.i))
        {
            int pi = p.i;
            Blob(b, p.x, p.y, p.r, p.r, Worm, new Opt { Tex = (x, y, k) => (Hash(x, y, pi % 7 + 4) < .12 ? -1 : 0) + (pi % 6 == 0 ? -1 : 0) });
            if (pi % 8 == 3 && p.r > 4 && pi < N * SB)
            {
                int h = Math.Min(4, 1 + ((int)p.r >> 2)), x = Round(p.x), y = Round(p.y - p.r);
                for (int j = 0; j < h; j++) { b.Set(x, y - j, Worm[1]); b.Set(x - 1, y - j + 1, Worm[0]); }
            }
        }
        var e0 = pts[N]; var t = new PixelBuffer(80, 64); WormHead(t, 0, 0);
        int ox = Round(e0.x) - 28, oy = Round(e0.y) - 32;
        for (int y = 0; y < t.H; y++) for (int x = 0; x < t.W; x++) { uint c = t.Data[y * t.W + x]; if (c == 0) continue; int nx = ox + x, ny = oy + y; if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue; b.Data[ny * W + nx] = c; }
        return b.Outline(P["out"]);
    }
}

using static Ravensguard.Art.Noise;
using static Ravensguard.Art.Sprites.Prim;

namespace Ravensguard.Art.Sprites;

/// <summary>
/// The war chariot of the v2 concept page: one small 3-D model (a horse, a pole, a plank car, a driver and two spoked wheels) ray-marched from a signed distance field to 8 facings x 4 wheel frames, shaded into the palette ramps and outlined.
/// Facings run east then counter-clockwise (E, NE, N, NW, W, SW, S, SE). The wheel turns a quarter of a spoke gap per frame, so four frames loop one gap. Frames 1 to 3 of a facing only re-cast the rays that can touch a wheel.
/// </summary>
public sealed class Chariot
{
    /// <summary>The page renders 112 x 104 with the horse cut off at the left edge when it faces west; the sprite is 136 wide (origin at x 68) and 8 px taller so the whole car closes in its outline.</summary>
    public const int Margin = 4, W = 136, H = 104 + 2 * Margin, Facings = 8, Frames = 4;
    private const double OriginX = 68;
    /// <summary>Where the model's origin (the ground under the car's rear axle line) lands on a sprite: the game puts the vehicle's position here.</summary>
    public static readonly (double X, double Y) Origin = (OriginX, 104 - 22 + Margin);
    public static readonly string[] FacingNames = { "e", "ne", "n", "nw", "w", "sw", "s", "se" };
    private readonly ColorLookup P;
    private readonly RampLookup R;
    private PixelBuffer[]?[] _red = new PixelBuffer[]?[Facings];

    public Chariot(Palette pal) { P = pal.P; R = pal.R; }

    public Dictionary<uint, uint> Swap(string faction) => PixelBuffer.RampSwap(R["red"], R[faction]);

    /// <summary>The red chariot at a facing (0 to 7) and wheel frame (0 to 3). The four frames of a facing are made together and kept.</summary>
    public PixelBuffer Frame(int facing, int frame)
    {
        lock (_red) { _red[facing] ??= Make(facing * 45); return _red[facing]![frame]; }
    }

    // ------------------------------------------------------------------ signed distance helpers

    private static double SdBox(double x, double y, double z, double cx, double cy, double cz, double hx, double hy, double hz)
    {
        double dx = Math.Abs(x - cx) - hx, dy = Math.Abs(y - cy) - hy, dz = Math.Abs(z - cz) - hz;
        return Math.Min(Math.Max(dx, Math.Max(dy, dz)), 0) + Hyp(Math.Max(dx, 0), Math.Max(dy, 0), Math.Max(dz, 0));
    }
    private static double Hyp(double a, double b, double c = 0) => Math.Sqrt(a * a + b * b + c * c);
    private static double SdEll(double x, double y, double z, double cx, double cy, double cz, double a, double b, double c)
    {
        double px = (x - cx) / a, py = (y - cy) / b, pz = (z - cz) / c, k0 = Hyp(px, py, pz), k1 = Hyp(px / a, py / b, pz / c);
        return k0 * (k0 - 1) / (k1 == 0 ? 1e-6 : k1);
    }
    private static double SdCap(double x, double y, double z, double ax, double ay, double az, double bx, double by, double bz, double r0, double r1)
    {
        double pax = x - ax, pay = y - ay, paz = z - az, bax = bx - ax, bay = by - ay, baz = bz - az;
        double h = Clamp((pax * bax + pay * bay + paz * baz) / (bax * bax + bay * bay + baz * baz), 0, 1);
        return Hyp(pax - bax * h, pay - bay * h, paz - baz * h) - (r0 + (r1 - r0) * h);
    }

    /// <summary>The distance to the chariot and the material of the nearest part: 0 horse, 1 dark horse parts, 2 wood, 3 iron, 4 faction cloth, 5 skin, 6 leather.</summary>
    private static double Sdf(double x, double y, double z, double ph, out int mat)
    {
        double d = 1e9; int m = 0;
        void U(double dd, int mm) { if (dd < d) { d = dd; m = mm; } }
        double dh = SdBox(x, y, z, 33, 31, 0, 32, 32, 11);
        if (dh > 3) U(dh, 0);
        else
        {
            U(SdEll(x, y, z, 30, 31, 0, 13, 8.2, 8.2), 0); U(SdEll(x, y, z, 40, 30, 0, 7.5, 10, 7.8), 0); U(SdEll(x, y, z, 19, 31.5, 0, 8.5, 9.3, 8.6), 0); U(SdEll(x, y, z, 37, 40, 0, 4, 3, 5), 0);
            U(SdCap(x, y, z, 40, 34, 0, 46, 45, 0, 5.7, 4.2), 0); U(SdCap(x, y, z, 46, 45, 0, 50, 52, 0, 4.2, 3.4), 0);
            U(SdCap(x, y, z, 51, 52.5, 0, 58, 43.5, 0, 3.5, 2.3), 0); U(SdEll(x, y, z, 53, 48.5, 0, 3.2, 3.6, 3.5), 0); U(SdEll(x, y, z, 59, 42.7, 0, 2.8, 2.4, 2.4), 1);
            U(SdCap(x, y, z, 50.5, 54.5, 1.8, 49, 60.5, 1.4, 1.1, .35), 0); U(SdCap(x, y, z, 50.5, 54.5, -1.8, 49, 60.5, -1.4, 1.1, .35), 0);
            U(SdEll(x, y, z, 54.6, 49.4, 3.2, 1, 1, .6), 1); U(SdEll(x, y, z, 54.6, 49.4, -3.2, 1, 1, .6), 1);
            U(SdCap(x, y, z, 35.4, 36.5, 0, 41.4, 47, 0, 2, 1.6), 1); U(SdCap(x, y, z, 41.4, 47, 0, 46.3, 54, 0, 1.6, 1.3), 1); U(SdCap(x, y, z, 51.5, 55.5, 0, 55.5, 51, 0, 1.2, .7), 1);
            U(SdCap(x, y, z, 13, 38, 0, 7.5, 32, .6, 2.8, 2.4), 1); U(SdCap(x, y, z, 7.5, 32, .6, 5.5, 22, 1.6, 2.3, 1.8), 1); U(SdCap(x, y, z, 5.5, 22, 1.6, 6.5, 11, 1, 1.5, .8), 1);
            foreach (double lz in new[] { -5.0, 5.0 })
            {
                double f = lz > 0 ? 1.8 : -1.8, h = -f;
                U(SdCap(x, y, z, 41 + f, 26, lz, 41.5 + f, 13.2, lz, 3, 1.8), 0); U(SdEll(x, y, z, 41.5 + f, 12.6, lz, 1.9, 1.9, 1.9), 0); U(SdCap(x, y, z, 41.5 + f, 12, lz, 41 + f, 5.5, lz, 1.3, 1.05), 0);
                U(SdEll(x, y, z, 41 + f, 4.6, lz, 1.5, 1.4, 1.5), 1); U(SdCap(x, y, z, 41 + f, 4, lz, 42.2 + f, 1.8, lz, 1.1, 1.3), 1); U(SdBox(x, y, z, 42.5 + f, .9, lz, 2, 1, 1.8), 1);
                U(SdCap(x, y, z, 19 + h, 28, lz, 22.5 + h, 17.5, lz, 3.6, 2.3), 0); U(SdCap(x, y, z, 22.5 + h, 17.5, lz, 16.5 + h, 10, lz, 2.3, 1.6), 0); U(SdEll(x, y, z, 16.2 + h, 10, lz, 1.7, 1.9, 1.7), 0);
                U(SdCap(x, y, z, 16.5 + h, 9.5, lz, 17.5 + h, 5, lz, 1.2, 1.05), 0); U(SdEll(x, y, z, 17.5 + h, 4.6, lz, 1.5, 1.4, 1.5), 1); U(SdCap(x, y, z, 17.5 + h, 4, lz, 19 + h, 1.8, lz, 1.1, 1.3), 1); U(SdBox(x, y, z, 19.3 + h, .9, lz, 2, 1, 1.8), 1);
            }
            U(SdEll(x, y, z, 41, 31, 0, 1.3, 9.8, 6.9), 6); U(SdCap(x, y, z, 53, 52, 0, 58.3, 44, 0, .6, .6), 6);
        }
        U(SdCap(x, y, z, 30, 24, 0, -2, 19, 0, 1.2, 1.2), 2);
        double dc = SdBox(x, y, z, -14, 22, 0, 13, 20, 11);
        if (dc > 3) U(dc, 2);
        else
        {
            U(SdBox(x, y, z, -14, 15, 0, 9, .9, 6.2), 2); U(SdBox(x, y, z, -14, 19, 6.4, 9, 3.5, .7), 2); U(SdBox(x, y, z, -14, 19, -6.4, 9, 3.5, .7), 2); U(SdBox(x, y, z, -5, 20.5, 0, .9, 5.5, 6.4), 2);
            U(SdCap(x, y, z, -14, 10, -9, -14, 10, 9, 1, 1), 3);
            U(SdBox(x, y, z, -12, 21.5, 7.3, 3.3, 3.3, .5), 4); U(SdBox(x, y, z, -12, 21.5, -7.3, 3.3, 3.3, .5), 4); U(SdBox(x, y, z, -12, 21.5, 7.8, 1, 1, .4), 3); U(SdBox(x, y, z, -12, 21.5, -7.8, 1, 1, .4), 3);
            U(SdCap(x, y, z, -14, 23, 0, -14, 33, 0, 3.4, 2.9), 4); U(SdEll(x, y, z, -14, 37, 0, 2.5, 2.8, 2.4), 5); U(SdEll(x, y, z, -14, 38.7, 0, 2.8, 2.3, 2.8), 3);
            U(SdCap(x, y, z, -14, 31, 3, -8, 28, 2.4, 1.2, 1.1), 4); U(SdCap(x, y, z, -14, 31, -3, -8, 28, -2.4, 1.2, 1.1), 4); U(SdCap(x, y, z, -8, 28, 0, 46, 44, 0, .55, .55), 6);
            U(SdCap(x, y, z, -15, 36, -5.8, -15, 34, -5.8, 0, 0), 4);
            foreach (double wz in new[] { -8.6, 8.6 })
            {
                double px = x + 14, py = y - 10, pz = z - wz, r = Hyp(px, py);
                if (Hyp(r, pz) > 13) { U(Hyp(r, pz) - 11.5, 3); continue; }
                double fell = Math.Max(Math.Abs(r - 8.2) - 1.1, Math.Abs(pz) - 1.2), tyre = Math.Max(Math.Abs(r - 9.8) - .9, Math.Abs(pz) - 1.5), hub = Math.Max(r - 2.6, Math.Abs(pz) - 2);
                double a = Math.Atan2(py, px) - ph; a = ((a % (Math.PI / 4)) + Math.PI / 4) % (Math.PI / 4) - Math.PI / 8;
                double qx = r * Math.Cos(a), qy = r * Math.Sin(a);
                double spoke = Math.Max(Math.Max(Math.Abs(qx - 5.2) - 3.4, Math.Abs(qy) - .75), Math.Abs(pz) - .8);
                U(fell, 2); U(tyre, 3); U(hub, 2); U(spoke, 2); U(Math.Max(r - 1.2, Math.Abs(pz) - 2.6), 3);
            }
        }
        mat = m; return d;
    }

    private static bool RayBox(double[] o, double[] dv, double[] lo, double[] hi, out double t0, out double t1)
    {
        t0 = 0; t1 = 1e9;
        for (int a = 0; a < 3; a++)
        {
            if (Math.Abs(dv[a]) < 1e-6) { if (o[a] < lo[a] || o[a] > hi[a]) return false; }
            else
            {
                double ta = (lo[a] - o[a]) / dv[a], tb = (hi[a] - o[a]) / dv[a];
                if (ta > tb) (ta, tb) = (tb, ta);
                t0 = Math.Max(t0, ta); t1 = Math.Min(t1, tb);
            }
        }
        return t0 <= t1;
    }

    private uint[][] Ramps() =>
    [
        [P["br1"], P["br2"], P["br3"], P["br4"]], [P["dk1"], P["dk2"], P["hb"], P["br1"]], R["wood"][1..5], R["iron"][0..4], R["red"], R["skin"], [P["w1"], P["w2"], P["k1"], P["w4"]],
    ];

    /// <summary>The four wheel frames of a facing (yaw in degrees, east 0, counter-clockwise).</summary>
    private PixelBuffer[] Make(double yawDeg)
    {
        const int Wd = W, Hd = H; const double RH = 104;
        double pit = 30 * Math.PI / 180, sp = Math.Sin(pit), cp = Math.Cos(pit), yaw = yawDeg * Math.PI / 180, cy = Math.Cos(yaw), sy = Math.Sin(yaw);
        double[] ToL(double x, double y, double z) => [x * cy - z * sy, y, x * sy + z * cy];
        var dv = ToL(0, -sp, -cp); var rl = ToL(1, 0, 0); var ul = ToL(0, cp, -sp); var tl = ToL(0, sp, cp);
        var ll = ToL(-.5, .7 * cp + .55 * sp, -.7 * sp + .55 * cp); double ln = Hyp(ll[0], ll[1], ll[2]); for (int i = 0; i < 3; i++) ll[i] /= ln;
        var rr = Ramps(); double ox = OriginX, oy = RH - 22 + Margin;
        double[] lo = [-30, 0, -12], hi = [66, 64, 12], wl1 = [-27, -2.5, 5], wh1 = [-1, 22.5, 12.5], wl2 = [-27, -2.5, -12.5], wh2 = [-1, 22.5, -5];
        var cache = new uint[Wd * Hd]; var wheelPx = new bool[Wd * Hd];
        var frames = new PixelBuffer[Frames];
        for (int frame = 0; frame < Frames; frame++)
        {
            bool first = frame == 0; double ph = frame * (Math.PI / 4) / 4;
            var b = new PixelBuffer(Wd, Hd);
            for (int j = 0; j < Hd; j++)
                for (int i = 0; i < Wd; i++)
                {
                    int idx = j * Wd + i;
                    if (!first && !wheelPx[idx]) { if (cache[idx] != 0) b.Set(i, j, cache[idx]); continue; }
                    double sx = i + .5 - ox, sy2 = oy - (j + .5);
                    double[] o = [rl[0] * sx + ul[0] * sy2 + tl[0] * 300, rl[1] * sx + ul[1] * sy2 + tl[1] * 300, rl[2] * sx + ul[2] * sy2 + tl[2] * 300];
                    if (!RayBox(o, dv, lo, hi, out double b0, out double b1)) continue;
                    if (first) wheelPx[idx] = RayBox(o, dv, wl1, wh1, out _, out _) || RayBox(o, dv, wl2, wh2, out _, out _);
                    double t = b0; bool hit = false;
                    for (int s = 0; s < 90 && t <= b1 + 1; s++)
                    {
                        double d = Sdf(o[0] + dv[0] * t, o[1] + dv[1] * t, o[2] + dv[2] * t, ph, out _);
                        if (d < .2) { hit = true; break; }
                        t += Math.Max(d * .85, .12);
                    }
                    if (!hit) continue;
                    double hx = o[0] + dv[0] * t, hy = o[1] + dv[1] * t, hz = o[2] + dv[2] * t;
                    Sdf(hx, hy, hz, ph, out int mat); const double e = .45;
                    double nx = Sdf(hx + e, hy, hz, ph, out _) - Sdf(hx - e, hy, hz, ph, out _), ny = Sdf(hx, hy + e, hz, ph, out _) - Sdf(hx, hy - e, hz, ph, out _), nz = Sdf(hx, hy, hz + e, ph, out _) - Sdf(hx, hy, hz - e, ph, out _);
                    double nl = Hyp(nx, ny, nz); if (nl == 0) nl = 1; nx /= nl; ny /= nl; nz /= nl;
                    double lam = nx * ll[0] + ny * ll[1] + nz * ll[2]; var ramp = rr[mat];
                    int k = Clamp((int)Math.Floor(Clamp(lam * .55 + .5, 0, .999) * ramp.Length + (hy < 2 && mat == 0 ? -1 : 0)), 0, ramp.Length - 1);
                    if (first) cache[idx] = ramp[k];
                    b.Set(i, j, ramp[k]);
                }
            frames[frame] = b.Outline(P["out"]);
        }
        return frames;
    }
}

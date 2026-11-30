using static Ravensguard.Art.Noise;

namespace Ravensguard.Art.Sprites;

/// <summary>Options of <see cref="Prim.Blob"/> and <see cref="Prim.Cap"/> (the concept page's blob and cap helpers). <c>Tex</c> adds to the ramp index of a texel.</summary>
public sealed class ShapeOpts
{
    public Func<int, int, bool>? Mask { get; init; }
    public bool Under { get; init; }
    public Func<int, int, int>? Tex { get; init; }
    public bool Rim { get; init; }
}

/// <summary>Shaded primitives of the v2 concept page (blobs, capsules, polygons), ported with the same arithmetic so the C# sprites match the approved ones. Light comes from the top left.</summary>
public static class Prim
{
    public static double Clamp(double v, double a, double b) => Math.Max(a, Math.Min(b, v));
    public static int Clamp(int v, int a, int b) => Math.Max(a, Math.Min(b, v));
    public static double Lit(double nx, double ny, double nz) => Clamp((-nx * .5 - ny * .62 + nz * .6) * .62 + .5, 0, .999);
    public static readonly ShadeOptions TopHi = new() { TopHi = true };

    public static void Blob(PixelBuffer b, double cx, double cy, double rx, double ry, uint[] ramp, ShapeOpts? o = null)
    {
        int n = ramp.Length;
        for (int y = (int)Math.Floor(cy - ry); y <= (int)Math.Ceiling(cy + ry); y++)
            for (int x = (int)Math.Floor(cx - rx); x <= (int)Math.Ceiling(cx + rx); x++)
            {
                double nx = (x - cx) / rx, ny = (y - cy) / ry, d = nx * nx + ny * ny;
                if (d > 1) continue;
                if (o?.Mask != null && !o.Mask(x, y)) continue;
                if (o?.Under == true && b.Opaque(x, y)) continue;
                double nz = Math.Sqrt(1 - d);
                int k = (int)Math.Floor(Lit(nx, ny, nz) * n);
                if (o?.Tex != null) k += o.Tex(x, y);
                if (o?.Rim == true && d > .78) k -= 1;
                b.Set(x, y, ramp[Clamp(k, 0, n - 1)]);
            }
    }

    public static void Cap(PixelBuffer b, double x0, double y0, double x1, double y1, double r0, double r1, uint[] ramp, ShapeOpts? o = null)
    {
        int n = ramp.Length; double dx = x1 - x0, dy = y1 - y0, l2 = dx * dx + dy * dy; if (l2 == 0) l2 = 1;
        double rr = Math.Max(r0, r1) + 1;
        for (int y = (int)Math.Floor(Math.Min(y0, y1) - rr); y <= (int)Math.Ceiling(Math.Max(y0, y1) + rr); y++)
            for (int x = (int)Math.Floor(Math.Min(x0, x1) - rr); x <= (int)Math.Ceiling(Math.Max(x0, x1) + rr); x++)
            {
                double t = Clamp(((x - x0) * dx + (y - y0) * dy) / l2, 0, 1), px = x0 + dx * t, py = y0 + dy * t, r = r0 + (r1 - r0) * t;
                double ex = x - px, ey = y - py, d = Math.Sqrt(ex * ex + ey * ey);
                if (d > r) continue;
                if (o?.Mask != null && !o.Mask(x, y)) continue;
                if (o?.Under == true && b.Opaque(x, y)) continue;
                double nx = ex / r, ny = ey / r, nz = Math.Sqrt(Math.Max(0, 1 - nx * nx - ny * ny));
                int k = (int)Math.Floor(Lit(nx, ny, nz) * n);
                if (o?.Tex != null) k += o.Tex(x, y);
                b.Set(x, y, ramp[Clamp(k, 0, n - 1)]);
            }
    }

    public static void Poly(PixelBuffer b, double[][] pts, Func<int, int, uint> f)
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

    public static void Poly(PixelBuffer b, double[][] pts, uint c) => Poly(b, pts, (_, _) => c);
    public static double[] Pt(double x, double y) => [x, y];

    /// <summary>Rectangle with real-number origin: every texel is rounded as the page's <c>set</c> does.</summary>
    public static void RectD(PixelBuffer b, double x, double y, int w, int h, uint c)
    {
        for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) b.Set(x + i, y + j, c);
    }

    /// <summary>The page's line with real endpoints (they are rounded first, as its callers do).</summary>
    public static void LineD(PixelBuffer b, double x0, double y0, double x1, double y1, uint c) => b.Line(Round(x0), Round(y0), Round(x1), Round(y1), c);

    /// <summary>Copies an upscaled (nearest) image onto a buffer at (x, y).</summary>
    public static void DrawScaled(PixelBuffer dst, PixelBuffer src, int k, int x, int y) => dst.Blit(src.Scaled(k), x, y);
}

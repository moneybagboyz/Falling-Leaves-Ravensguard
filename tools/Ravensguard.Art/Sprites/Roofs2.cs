using static Ravensguard.Art.Noise;
using static Ravensguard.Art.Sprites.Prim;

namespace Ravensguard.Art.Sprites;

/// <summary>
/// The four roof sets of the v2 concept page (section "roofs"): thatch, shingle, slate and clay tile, drawn as plans with the light from the top left (the north slope is bright, the south slope dark). From one plan routine come
/// the 32 x 32 tile set (eave, slope, ridge, slope, eave down; gable end, open, gable end across), the Field zoom cells (8 px a metre), the small Field and Command zoom houses (8 and 2 px a metre) and the cells the far renderer lays over
/// a building. The game picks the set from the building's culture and the wealth of its owner (see <c>FarBake</c>). Palette-only.
/// </summary>
public sealed class Roofs2
{
    private readonly ColorLookup P;
    private readonly RampLookup R;
    public static readonly string[] Mats = { "thatch", "shingle", "slate", "tile" };
    /// <summary>Roof cells of the far renderer: slope cells (<c>hi</c> bright, <c>lo</c> dark; <c>_r</c> the cell next to the ridge), and the cell that holds the ridge.</summary>
    public static readonly string[] CellParts = { "hi", "hi_r", "lo", "lo_r", "ridge" };
    public const int CellVariants = 4;
    public static readonly string[] SetRows = { "eave_n", "slope_n", "ridge", "slope_s", "eave_s" };
    public static readonly string[] SetCols = { "gable_w", "open", "gable_e" };

    // cw, ch: the shingle size in px at 32 px a metre; wall: the house wall under the south eave
    private static readonly Dictionary<string, (int Cw, int Ch, string Wall)> Info = new()
    {
        ["thatch"] = (2, 9, "cob"), ["shingle"] = (4, 5, "log"), ["slate"] = (8, 7, "stone"), ["tile"] = (8, 9, "plaster"),
    };

    public Roofs2(Palette pal) { P = pal.P; R = pal.R; }

    private (int K, uint Special) RoofCell(string mat, int u, int e, int pxm, int seed)
    {
        var (rcw, rch, _) = Info[mat];
        int cw = Math.Max(1, Round(rcw * pxm / 32.0)), ch = Math.Max(1, Round(rch * pxm / 32.0)); int k = 1; uint sp = 0;
        if (mat == "thatch")
        {
            int si = u / cw, sh = (int)Math.Floor(Hash(si, 0, seed) * ch), row = (e + sh) / ch, f = (e + sh) % ch;
            k = 1 + (Hash(si, row, seed) < .38 ? 1 : 0);
            if (f == 0) k -= 1; else if (f == ch - 1 && ch > 2) k += 1;
            if (Hash(u, e, seed + 4) < .02 && pxm >= 16) sp = P["mg2"];
            if (pxm < 16 && Hash(u, e, seed + 9) < .18) k -= 1;
        }
        else if (mat == "shingle")
        {
            int row = e / ch, off = (int)Math.Floor(Hash(row, 1, seed) * cw), si = (u + off) / cw;
            k = 1 + (Hash(si, row, seed) < .45 ? 1 : 0);
            if ((u + off) % cw == 0 && cw > 1) k -= 1;
            if (e % ch == 0) k -= 1; else if (e % ch == ch - 1 && ch > 1) k += 1;
            if (pxm >= 16 && Hash(si, row, seed + 2) < .06) k -= 1;
        }
        else if (mat == "slate")
        {
            int row = e / ch, off = (row % 2) * (cw >> 1), si = (u + off) / cw;
            k = 1 + (Hash(si, row, seed) < .3 ? 1 : 0);
            if ((u + off) % cw == 0 && cw > 1) k -= 1;
            if (e % ch == 0) k -= 1; else if (e % ch == ch - 1 && ch > 1) k += 1;
            if (Hash(si, row, seed + 6) < .05) k += 1;
        }
        else
        {
            int row = e / ch, off = (row % 2) * (cw >> 1); double cu = (double)((u + off) % cw) / cw;
            k = 1 + (cu < .34 ? 1 : cu > .72 ? -1 : 0);
            if (e % ch == 0) k -= 1; else if (e % ch == ch - 1 && ch > 2) k += 1;
            if (Hash((u + off) / cw, row, seed) < .14) k -= 1;
        }
        return (k, sp);
    }

    private uint RidgeCell(string mat, int u, int t, int rt, int pxm, int seed)
    {
        bool top = t == 0, bot = t == rt - 1; var ramp = R[mat]; int k = 2;
        if (mat == "thatch")
        {
            k = top ? 3 : bot ? 1 : 2;
            if (pxm >= 16 && u % 8 == 0) return P["rd1"];
            if (pxm >= 16 && Hash(u >> 1, t, seed) < .2) k -= 1;
        }
        else if (mat == "shingle")
        {
            k = top ? 3 : bot ? 1 : 2;
            if (pxm >= 16 && u % 16 == 0) return P["w1"];
            if (pxm >= 16 && u % 16 == 8 && t == 1) return P["m3"];
        }
        else if (mat == "slate")
        {
            int c = top ? 3 : bot ? 1 : 2;
            if (pxm >= 16 && u % 12 == 0) return P["sl1"];
            return R["iron"][1..5][c];
        }
        else
        {
            int sw = Math.Max(1, Round(8 * pxm / 32.0)); double cu = (double)(u % sw) / sw;
            k = top ? 3 : bot ? 1 : 2;
            if (cu < .2 && pxm >= 8) k -= 1;
            if (cu > .55 && cu < .8) k += 0; else if (!top && !bot && cu >= .8) k -= 1;
            if (pxm >= 16 && u % 8 == 7) return P["tc1"];
        }
        return ramp[Clamp(k, 0, 3)];
    }

    /// <summary>A roof plan over (x0, y0, w, h): a ridge across the middle, the north slope bright, the south slope dark, verge boards at both ends. <paramref name="period"/> repeats the pattern along the ridge.</summary>
    public void Plan(PixelBuffer b, int x0, int y0, int w, int h, string mat, int pxm, int seed, int period = 99999)
    {
        var ramp = R[mat]; var wood = R["wood"];
        int rt = Math.Max(1, Round(.22 * pxm)), vg = Math.Max(1, Round(.1 * pxm)), mid = y0 + (h >> 1), r0 = mid - (rt >> 1), r1 = r0 + rt - 1;
        for (int y = y0; y < y0 + h; y++)
            for (int x = x0; x < x0 + w; x++)
            {
                int u = (x - x0) % period; bool inRidge = y >= r0 && y <= r1; uint c;
                if (inRidge) c = RidgeCell(mat, u, y - r0, rt, pxm, seed);
                else
                {
                    bool north = y < r0; int e = north ? y - y0 : y0 + h - 1 - y;
                    var (k, sp) = RoofCell(mat, u, e, pxm, seed);
                    int idx = Clamp(k + (north ? 1 : 0), 0, 3);
                    c = sp != 0 ? sp : ramp[idx];
                    if (e == 0 && pxm >= 16) c = mat == "thatch" ? ramp[0] : wood[north ? 2 : 1];      // the eave's fascia and drip edge
                    if (e == 1 && pxm >= 16 && mat == "thatch") c = ramp[Clamp(idx - 1, 0, 3)];
                }
                if (x < x0 + vg && pxm >= 4) c = wood[vg > 2 ? new[] { 4, 3, 2 }[x - x0] : 3];
                if (x >= x0 + w - vg && pxm >= 4) c = wood[vg > 2 ? new[] { 1, 1, 0 }[x0 + w - 1 - x] : 1];
                b.Set(x, y, c);
            }
        if (mat == "tile" && pxm >= 16) for (int x = x0 + vg; x < x0 + w - vg; x += 2) b.Set(x, r1 + 1, P["tc1"]);
    }

    // ------------------------------------------------------------------ the 32 px tile set

    /// <summary>One tile of the page's set: five rows (eave, slope, ridge, slope, eave) by three columns (gable end, open, gable end).</summary>
    public PixelBuffer SetTile(string mat, int row, int col, int seed)
    {
        var plan = new PixelBuffer(96, 160); Plan(plan, 0, 0, 96, 160, mat, 32, seed, 32);
        var t = new PixelBuffer(32, 32);
        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) t.Set(x, y, plan.Get(col * 32 + x, row * 32 + y));
        return t;
    }

    public static int SetSeed(string mat) => 5 + Array.IndexOf(Mats, mat) * 4;

    // ------------------------------------------------------------------ the 8 px cells of the far renderer

    /// <summary>A Field zoom roof cell (8 x 8) cut from a plan so that cells laid side by side read as one roof: <c>hi</c> / <c>lo</c> slope cells, <c>_r</c> next to the ridge, and the <c>ridge</c> cell with the ridge through its middle.</summary>
    public PixelBuffer Cell(string mat, string part, int variant)
    {
        int seed = 31 + Array.IndexOf(Mats, mat) * 7;
        bool ridgeCell = part == "ridge";
        int rows = ridgeCell ? 5 : 6, row = part switch { "hi" => 1, "hi_r" => 2, "lo_r" => 3, "lo" => 4, _ => 2 };
        var plan = new PixelBuffer(48, rows * 8); Plan(plan, 0, 0, 48, rows * 8, mat, 8, seed);
        var t = new PixelBuffer(8, 8);
        for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++) t.Set(x, y, plan.Get(8 + variant * 8 + x, row * 8 + y));
        return t;
    }

    // ------------------------------------------------------------------ small houses

    private void Chimney(PixelBuffer b, int x, int y, int w, int h)
    {
        b.Shade(x, y, w, h, R["stone"], TopHi); b.Rect(x + 1, y + 1, w - 2, h - 2, P["dk2"]);
        b.Rect(x, y, w, 1, P["s4"]); b.Rect(x, y, 1, h, P["s4"]); b.Rect(x + w - 1, y, 1, h, P["s2"]); b.Rect(x, y + h - 1, w, 1, P["s2"]); b.Set(x + 1, y + 1, P["s1"]);
    }

    private static (int W, int H, int Ov, double Wm, double Hm, bool Rich) FieldDims(string mat)
    {
        bool rich = mat is "slate" or "tile"; double wm = rich ? 7 : mat == "shingle" ? 6.5 : 6, hm = rich ? 5 : mat == "shingle" ? 4.5 : 4;
        int ov = Round(.45 * 8), w = Round(wm * 8) + ov * 2, h = Round(hm * 8) + ov * 2;
        return (w + 18, h + 34, ov, wm, hm, rich);
    }

    public static (int W, int H) FieldSize(string mat) { var d = FieldDims(mat); return (d.W, d.H); }
    public const int CommandW = 72, CommandH = 48;

    /// <summary>A small house at Field zoom (8 px a metre): its south wall with a door and windows, and the roof with its chimney; no ground, so it can stand on any.</summary>
    public PixelBuffer FieldHouse(string mat, int seed)
    {
        var (W, H, ov, wm, hm, rich) = FieldDims(mat);
        int w = W - 18, h = H - 34, x0 = 8, y0 = 14; string wallKind = Info[mat].Wall;
        var wall = wallKind switch { "cob" => new[] { P["pl1"], P["pl2"], P["pl3"] }, "log" => [P["w2"], P["w3"], P["w4"]], "stone" => [P["s2"], P["s3"], P["s4"]], _ => [P["pl2"], P["pl3"], P["pl4"]] };
        var wb = new PixelBuffer(W, H); int wy = y0 + h - 6;
        for (int y = wy; y < wy + 13; y++)
            for (int x = x0 + ov - 1; x < x0 + w - ov + 1; x++)
            {
                int k = 1;
                if (wallKind == "log") k = (y - wy) % 3 == 0 ? 0 : (y - wy) % 3 == 1 ? 2 : 1;
                else if (wallKind == "stone")
                {
                    k = (((y - wy) / 4) + (x + (((y - wy) >> 2) % 2) * 3) / 6) % 2 != 0 ? 1 : 2;
                    if ((y - wy) % 4 == 0 || (x + (((y - wy) >> 2) % 2) * 3) % 6 == 0) k = 0;
                }
                else { k = Hash(x, y, 3) < .12 ? 0 : 1; if (wallKind == "cob" && Hash(x, y, 5) < .1) k = 2; }
                wb.Set(x, y, wall[k]);
            }
        if (wallKind is "plaster" or "cob")
        {
            for (int x = x0 + ov - 1; x < x0 + w - ov + 1; x += wm > 6 ? 14 : 12) wb.Rect(x, wy, 2, 13, P["w2"]);
            wb.Rect(x0 + ov - 1, wy + 4, w - 2 * ov + 2, 1, P["w2"]);
        }
        wb.Rect(x0 + ov - 1, wy + 12, w - 2 * ov + 2, 1, P["s1"]);
        wb.Rect(x0 + 15, wy + 3, 6, 10, P["out"]); wb.Rect(x0 + 16, wy + 4, 4, 9, P["w3"]); wb.Rect(x0 + 16, wy + 4, 1, 9, P["w4"]); wb.Set(x0 + 19, wy + 8, P["au3"]);
        foreach (int wx in new[] { x0 + 34, x0 + w - 30 })
        {
            wb.Rect(wx, wy + 4, 5, 5, P["out"]); wb.Rect(wx + 1, wy + 5, 3, 3, P["dk2"]); wb.Set(wx + 1, wy + 5, P["wa3"]); wb.Rect(wx - 1, wy + 9, 7, 1, P["w3"]);
        }
        if (rich) { wb.Rect(x0 + w - 28, wy + 3, 6, 10, P["out"]); wb.Rect(x0 + w - 27, wy + 4, 4, 9, P["w3"]); }
        wb.Outline(P["out"]);
        var rb = new PixelBuffer(W, H); Plan(rb, x0, y0, w, h, mat, 8, seed);
        int cx = x0 + Round(w * .68), cy = y0 + (h >> 1) - 5;
        Chimney(rb, cx, cy, 7, 8); if (rich) Chimney(rb, x0 + Round(w * .25), cy + 1, 6, 7);
        if (mat == "tile") { rb.Rect(x0 + 3, y0 + (h >> 1) - 1, 3, 3, P["au2"]); rb.Rect(x0 + w - 6, y0 + (h >> 1) - 1, 3, 3, P["au2"]); }
        if (mat == "thatch") { var sm = new[] { P["sn2"], P["sn1"], P["ln1"], P["ln2"], P["ln3"] }; for (int i = 0; i < 5; i++) rb.Set(cx + 3 + (i % 2), cy - 2 - i, sm[i]); }
        rb.Outline(P["out"]);
        var b = new PixelBuffer(W, H); b.Blit(wb, 0, 0); b.Blit(rb, 0, 0);
        _ = hm; return b;
    }

    /// <summary>A cluster of roofs at Command zoom (2 px a metre), 72 x 48; the rich sets get a fifth house.</summary>
    public PixelBuffer CommandHouses(string mat, int seed)
    {
        bool rich = mat is "slate" or "tile";
        var list = new List<int[]> { new[] { 3, 5, 15, 9 }, new[] { 24, 3, 16, 10 }, new[] { 46, 6, 12, 8 }, new[] { 8, 19, 12, 8 }, new[] { 30, 20, 17, 10 } };
        if (!rich) list.RemoveAt(list.Count - 1);
        var rb = new PixelBuffer(CommandW, CommandH);
        for (int i = 0; i < list.Count; i++)
        {
            var l = list[i]; Plan(rb, l[0], l[1], l[2], l[3], mat, 2, seed + i);
            rb.Rect(l[0] + Round(l[2] * .65), l[1] + (l[3] >> 1) - 1, 2, 2, P["s3"]);
        }
        return rb.Outline(P["out"]);
    }
}

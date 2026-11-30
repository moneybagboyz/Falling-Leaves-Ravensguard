using static Ravensguard.Art.Noise;

namespace Ravensguard.Art.Sprites;

/// <summary>
/// Layered paper-doll description. Ramp-valued fields are ramp names from palette.jsonc, hair is a colour name.
/// Layer order: body, under (shirt), over (body colour, dress, apron, gambeson), armour (mail), cover (surcoat, robe, fur),
/// head gear, held items, wounds.
/// </summary>
public sealed record PersonOpts
{
    public bool Dark { get; init; }
    public bool Fem { get; init; }
    /// <summary>Long hair falls behind the shoulders (women always have it).</summary>
    public bool Long { get; init; }
    public string? Legs { get; init; }
    public string? Shirt { get; init; }
    public int Sleeve { get; init; } = 12;
    public string? Body { get; init; }
    public bool Apron { get; init; }
    public bool Gambeson { get; init; }
    public bool Mail { get; init; }
    public string? Surcoat { get; init; }
    public bool Emblem { get; init; } = true;
    public string? Robe { get; init; }
    public bool Fur { get; init; }
    public bool Beard { get; init; }
    public string? Hair { get; init; }
    public bool Coif { get; init; }
    public string? Hood { get; init; }
    public bool Helm { get; init; }
    public bool Hat { get; init; }
    public bool Spear { get; init; }
    public bool Sword { get; init; }
    public bool Axe { get; init; }
    public bool Hammer { get; init; }
    public bool Bow { get; init; }
    public bool Carry { get; init; }
    public string? Shield { get; init; }
    // wounds
    public (int X, int Y)[]? Blood { get; init; }
    public bool BandageArm { get; init; }
    public bool Limp { get; init; }
    public bool NoLeftArm { get; init; }
}

/// <summary>32x64 front-view characters (port of person(o)).</summary>
public sealed class People
{
    private readonly ColorLookup P;
    private readonly RampLookup R;
    private static readonly ShadeOptions Top = new() { TopHi = true };
    public People(Palette pal) { P = pal.P; R = pal.R; }

    private uint[] Rp(params string[] names) => names.Select(n => P[n]).ToArray();

    // ---- natural-proportion build (style sheet v2 option A, ravensguard-townsfolk.html fig(o,'A')) ----
    const int W = 32, HH = 64;
    const int Head = 9, HeadW = 8, ChestW = 12, WaistW = 10, HipW = 10, LegLen = 23, TorsoRows = 20, ArmW = 3, ThighW = 4;
    static int Rnd(double v) => (int)Math.Floor(v + 0.5);
    static int Lx(int w) => Rnd(16 - w / 2.0);
    static int Rx(int w) => Rnd(15 + w / 2.0);
    static int Even(int w) => w - (w % 2);

    /// <summary>Hair ramp (dark to light) for a hair colour name.</summary>
    private uint[] HairRamp(string? name) => name switch
    {
        "hb" => Rp("out", "hb", "br1", "br2"),
        "hbl" => Rp("au1", "hbl", "au3", "f4"),
        "hr" => Rp("r1", "hr", "lf2", "lf3"),
        "hg" => Rp("s2", "hg", "s4", "s5"),
        _ => Rp("br1", "hbr", "br3", "br4"),
    };

    public PixelBuffer Person(PersonOpts o)
    {
        const int feet = 59; // the sole row; the outline ring falls on row 60 like the old build
        int hipY = feet - 2 - LegLen, torsoTop = hipY - TorsoRows, neckTop = torsoTop - 2, headTop = neckTop - Head;
        var part = new string?[HH, W]; var mat = new uint[]?[HH, W]; var pat = new string?[HH, W];
        void Put(int x, int y, string p, uint[] m, string? pt = null)
        { if (x < 0 || y < 0 || x >= W || y >= HH) return; part[y, x] = p; mat[y, x] = m; pat[y, x] = pt; }
        void Span(int y, int x0, int x1, string p, uint[] m, string? pt = null) { for (int x = x0; x <= x1; x++) Put(x, y, p, m, pt); }
        bool fem = o.Fem, noLA = o.NoLeftArm, isLong = o.Long || o.Fem;
        var sk = o.Dark ? Rp("br1", "k1", "k2", "k3") : R["skin"];
        var hose = o.Legs != null ? R[o.Legs] : R["brown"];
        var boot = Rp("w1", "br1", "br2", "br3");
        var hair = HairRamp(o.Hair);
        var linen = R["linen"]; var iron = R["iron"]; var leather = R["leather"];
        var body = o.Body != null ? R[o.Body] : R["green"];

        // legs and feet
        int tl = Lx(HipW), tr = Rx(HipW), lL0 = tl, lL1 = tl + ThighW - 1, lR0 = tr - ThighW + 1, lR1 = tr;
        for (int y = hipY; y <= feet - 3; y++)
        {
            int calf = (y - hipY) / (double)(LegLen - 3) > .55 ? 1 : 0;
            Span(y, lL0 + calf, lL1, "legL", hose); Span(y, lR0, lR1 - calf, "legR", hose);
            if (y < hipY + 2) Span(y, lL1 + 1, lR0 - 1, "torso", hose);
        }
        foreach (var (y, a) in new[] { (feet - 2, 1), (feet - 1, 0), (feet, -1) }) { Span(y, lL0 + a, lL1, "footL", boot); Span(y, lR0, lR1 - a, "footR", boot); }
        // torso
        int waistY = torsoTop + Rnd(TorsoRows * .62);
        for (int i = 0; i < TorsoRows; i++)
        {
            double t = i / (double)(TorsoRows - 1);
            int w = i == 0 ? ChestW - 4 : t < .45 ? ChestW : t < .7 ? Even(Rnd(ChestW + (WaistW - ChestW) * ((t - .45) / .25))) : HipW;
            Span(torsoTop + i, Lx(w), Rx(w), "torso", sk);
        }
        // arms and hands
        int aL1 = Lx(ChestW) - 1, aL0 = aL1 - ArmW + 1, aR0 = Rx(ChestW) + 1, aR1 = aR0 + ArmW - 1, elbow = torsoTop + Rnd(TorsoRows * .5), wrist = hipY + 1;
        for (int y = torsoTop + 1; y <= wrist; y++)
        {
            int sh = y > elbow + 1 ? 1 : 0, top = y == torsoTop + 1 ? 1 : 0;
            if (!noLA) Span(y, aL0 - sh + top, aL1 - sh, "armL", sk);
            Span(y, aR0 + sh, aR1 + sh - top, "armR", sk);
        }
        for (int y = wrist + 1; y <= wrist + 3; y++)
        {
            int last = y == wrist + 3 ? 1 : 0;
            if (!noLA) Span(y, aL0 - 1 + last, aL1 - 1, "handL", sk);
            Span(y, aR0 + 1, aR1 + 1 - last, "handR", sk);
        }
        // neck and head
        for (int y = neckTop; y < neckTop + 2; y++) Span(y, Lx(4), Rx(4), "neck", sk);
        int[] ins = { 2, 1 };
        for (int r = 0; r < Head; r++) { int i = r < 2 ? ins[r] : r >= Head - 2 ? ins[Head - 1 - r] : 0; Span(headTop + r, Lx(HeadW) + i, Rx(HeadW) - i, "head", sk); }
        int eyeY = headTop + Head / 2, chin = headTop + Head - 1;
        bool ears = o.Hood == null && !o.Helm && !isLong;

        // clothing
        void Paint(string[] parts, int y0, int y1, uint[] ramp, string? pt = null, Func<int, int, bool>? cond = null, string? np = null)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = 0; x < W; x++)
                {
                    var p = part[y, x];
                    if (p != null && Array.IndexOf(parts, p) >= 0 && (cond == null || cond(x, y))) { mat[y, x] = ramp; pat[y, x] = pt; if (np != null) part[y, x] = np; }
                }
        }
        void Skirt(int y0, int y1, int w0, int flare, uint[] ramp, string id, string? pt = null)
        { for (int y = y0; y <= y1; y++) { int w = w0 + 2 * ((y - y0) / flare); Span(y, Lx(w), Rx(w), id, ramp, pt); } }
        var arms = new[] { "armL", "armR" };
        var shirt = o.Shirt != null ? R[o.Shirt] : linen;
        Paint(new[] { "torso" }, torsoTop, hipY - 1, shirt); Paint(arms, torsoTop, wrist, shirt);
        if (o.Body != null && !fem)
        {
            Paint(new[] { "torso" }, torsoTop, hipY - 1, body); Paint(arms, torsoTop, elbow + 1, body);
            Skirt(hipY, hipY + Rnd(LegLen * .3), HipW + 2, 4, body, "skirt");
        }
        if (fem) { Paint(new[] { "torso" }, torsoTop, hipY - 1, body); Paint(arms, torsoTop, elbow + 1, body); Skirt(hipY, feet - 3, HipW + 2, 5, body, "skirt"); }
        if (o.Robe != null)
        {
            var rr = R[o.Robe];
            Paint(new[] { "torso" }, torsoTop, hipY - 1, rr); Paint(arms, torsoTop, wrist, rr); Skirt(hipY, feet - 2, HipW + 2, 5, rr, "skirt");
        }
        if (o.Gambeson)
        {
            Paint(new[] { "torso" }, torsoTop, hipY - 1, linen, "quilt"); Paint(arms, torsoTop, wrist, linen, "quilt"); Skirt(hipY, hipY + 5, HipW + 2, 9, linen, "skirt", "quilt");
        }
        if (o.Mail)
        {
            Paint(new[] { "torso" }, torsoTop, hipY - 1, iron, "mail"); Paint(arms, torsoTop, elbow + 2, iron, "mail"); Skirt(hipY, hipY + 7, HipW + 2, 9, iron, "mskirt", "mail");
        }
        if (o.Surcoat != null)
        {
            var sr = R[o.Surcoat];
            Paint(new[] { "torso" }, torsoTop + 1, hipY - 1, sr, null, (x, y) => x >= Lx(ChestW - 2) && x <= Rx(ChestW - 2), "surcoat");
            Skirt(hipY, hipY + Rnd(LegLen * .42), HipW, 7, sr, "surcoat");
        }
        if (o.Apron)
        {
            int w = ChestW - 4, ay1 = hipY + Rnd(LegLen * .55);
            Paint(new[] { "torso", "skirt" }, torsoTop + Rnd(TorsoRows * .3), ay1, leather, null, (x, y) => x >= Lx(w) && x <= Rx(w), "apron");
            for (int y = hipY; y <= ay1; y++) if (part[y, Lx(w)] != "apron") Span(y, Lx(w), Rx(w), "apron", leather);
        }
        if (o.Fur)
            Paint(new[] { "torso", "armL", "armR" }, torsoTop, torsoTop + 1, new[] { linen[1], linen[2], linen[3], P["pl4"] }, null, null, "fur");
        // hair (under hats and hoods)
        int hL = Lx(HeadW), hR = Rx(HeadW);
        if (o.Hood == null && !o.Helm)
        {
            int[] hi = { 1, 0, 0 };
            for (int r = 0; r < 3; r++) Span(headTop + r, hL + hi[r], hR - hi[r], "hair", hair);
            Span(headTop - 1, hL + 2, hR - 2, "hair", hair);
            for (int y = headTop + 3; y < eyeY - (fem ? 0 : 1); y++) { Put(hL, y, "hair", hair); Put(hR, y, "hair", hair); }
            if (fem) for (int y = headTop + 3; y < eyeY + 1; y++) Put(hL + 1, y, "hair", hair);
            if (isLong)
                for (int y = headTop + 2; y <= torsoTop + 5; y++)
                    foreach (int x in new[] { hL - 1, hL - 2, hR + 1, hR + 2 })
                        if (part[y, x] == null || part[y, x] == "neck") Put(x, y, x < 16 ? "hairL" : "hairR", hair);
        }
        if (o.Hood != null)
        {
            var hd = R[o.Hood];
            for (int y = headTop - 1; y <= torsoTop + 3; y++)
                for (int x = hL - 1; x <= hR + 1; x++)
                {
                    bool face = y >= eyeY - 2 && y <= chin && x >= hL + 1 && x <= hR - 1;
                    if (face) continue;
                    if (y > chin && y < torsoTop) continue;
                    if (y == headTop - 1 && (x < hL + 2 || x > hR - 2)) continue;
                    Put(x, y, "hood", hd);
                }
            for (int y = neckTop; y <= torsoTop + 3; y++) { int w = Math.Min(ChestW + 6, HeadW + 2 + 2 * (y - neckTop)); Span(y, Lx(w), Rx(w), "hood", hd); }
        }
        // shading by part and material: lit left column, dark right column(s), lit top row, dark bottom row
        var b = new PixelBuffer(W, HH);
        bool Same(int a, int c, string? p, uint[] m) => a >= 0 && c >= 0 && a < W && c < HH && part[c, a] == p && mat[c, a] != null && (ReferenceEquals(mat[c, a], m) || mat[c, a]!.SequenceEqual(m));
        uint Sh(int x, int y)
        {
            var p = part[y, x]; var m = mat[y, x]!; int n = m.Length;
            int x0 = x, x1 = x;
            while (Same(x0 - 1, y, p, m)) x0--;
            while (Same(x1 + 1, y, p, m)) x1++;
            int w = x1 - x0 + 1;
            int k = n - 2;
            if (x == x0 && w > 1) k = n - 1;
            if (x == x1 && w > 1) k = n - 3; else if (x == x1 - 1 && w >= 6) k = n - 3;
            if (!Same(x, y - 1, p, m)) k = Math.Min(n - 1, k + 1);
            if (!Same(x, y + 1, p, m)) k = Math.Max(0, k - 1);
            if (pat[y, x] == "mail" && ((x + y) & 1) != 0) k = Math.Max(0, k - 1);
            if (pat[y, x] == "quilt" && (y - torsoTop) % 3 == 2) k = Math.Max(0, k - 1);
            return m[Math.Max(0, Math.Min(n - 1, k))];
        }
        // held things behind the body
        if (o.Spear)
        {
            const int tip = 1; // top of the blade; the outline ring still fits inside the cell
            for (int y = tip + 6; y <= feet; y++) { b.Set(aL0 - 1, y, P["w3"]); b.Set(aL0, y, P["w2"]); }
            b.Rect(aL0 - 2, tip + 2, 4, 4, P["m4"]); b.Set(aL0 - 1, tip + 1, P["m5"]); b.Set(aL0, tip + 1, P["m4"]); b.Set(aL0 - 1, tip, P["m5"]);
        }
        if (o.Bow)
            for (int y = torsoTop - 2; y <= hipY + 12; y++)
            {
                double t = (y - torsoTop + 2) / (double)(hipY + 14 - torsoTop);
                b.Set(aL0 - 2 - Rnd(3 * Math.Sin(t * Math.PI)), y, P["w3"]); b.Set(aL0 - 1, y, P["pl3"]);
            }
        for (int y = 0; y < HH; y++) for (int x = 0; x < W; x++) if (mat[y, x] != null) b.Set(x, y, Sh(x, y));
        if (ears) { b.Set(hL - 1, eyeY, sk[2]); b.Set(hR + 1, eyeY, sk[1]); b.Set(hL - 1, eyeY + 1, sk[1]); b.Set(hR + 1, eyeY + 1, sk[0]); }
        // belt
        if (!(o.Robe != null && !fem))
        {
            for (int x = 0; x < W; x++) { var p = part[waistY, x]; if (p == "torso" || p == "surcoat") b.Set(x, waistY, P["br1"]); }
            b.Set(16, waistY, P["au3"]);
        }
        // face: brows (skin shade), 1-px eyes, a lit nose, a mouth
        {
            var brow = sk[1];
            b.Set(14, eyeY, P["hb"]); b.Set(17, eyeY, P["hb"]); b.Set(14, eyeY - 1, brow); b.Set(17, eyeY - 1, brow); b.Set(13, eyeY - 1, brow); b.Set(18, eyeY - 1, brow);
            b.Set(15, eyeY + 1, sk[3]); b.Set(16, eyeY + 2, sk[1]); b.Set(15, eyeY + 3, sk[1]); b.Set(16, eyeY + 3, sk[1]);
        }
        if (o.Beard)
        {
            for (int y = eyeY + 2; y <= chin + 1; y++)
                for (int x = hL; x <= hR; x++)
                {
                    if (y == eyeY + 2 && x > hL + 1 && x < hR - 1) continue;
                    if (y == chin + 1 && (x < hL + 2 || x > hR - 2)) continue;
                    if (part[y, x] == "head" || y == chin + 1) b.Set(x, y, hair[(x - hL) < 2 ? 2 : (hR - x) < 2 ? 0 : 1]);
                }
            b.Set(15, eyeY + 3, hair[0]); b.Set(16, eyeY + 3, hair[0]);
        }
        if (o.Helm)
        {
            for (int y = headTop - 1; y < eyeY; y++)
            {
                int ii = y == headTop - 1 ? 3 : y == headTop ? 1 : 0;
                for (int x = hL - 1 + ii; x <= hR + 1 - ii; x++)
                {
                    int k = x < hL + 1 ? 4 : x > hR - 1 ? 1 : y < headTop + 1 ? 4 : 3;
                    b.Set(x, y, iron[(x - hL + y) % 5 == 0 ? Math.Min(4, k) : k - 1]);
                }
            }
            for (int x = hL - 1; x <= hR + 1; x++) b.Set(x, eyeY - 1, P["m1"]);
            b.Set(15, eyeY - 1, P["m3"]); b.Set(16, eyeY - 1, P["m3"]); b.Set(15, eyeY, P["m3"]); b.Set(16, eyeY, P["m2"]); b.Set(15, eyeY + 1, P["m3"]);
            b.Set(14, eyeY, P["hb"]); b.Set(17, eyeY, P["hb"]);
        }
        if (o.Hat)
        {
            for (int x = hL - 3; x <= hR + 3; x++) b.Set(x, headTop + 1, x < hL ? P["au3"] : P["au2"]);
            var hc = Rp("au1", "au2", "au3", "f4");
            for (int y = headTop - 2; y <= headTop; y++) for (int x = hL + 1; x <= hR - 1; x++) b.Set(x, y, hc[x == hL + 1 ? 3 : x >= hR - 2 ? 1 : 2]);
            for (int x = hL + 1; x <= hR - 1; x++) b.Set(x, headTop, P["br2"]);
        }
        // emblem on the surcoat
        if (o.Surcoat != null && o.Emblem)
        {
            int cy = torsoTop + 4;
            foreach (var (ex, ey) in new[] { (15, cy), (16, cy), (15, cy + 1), (16, cy + 1), (14, cy), (17, cy), (13, cy - 1), (18, cy - 1), (15, cy + 2), (16, cy + 2), (15, cy + 3), (16, cy + 3) }) b.Set(ex, ey, P["out"]);
        }
        // held in front
        if (o.Sword)
        {
            b.Set(aL0 - 1, wrist + 2, P["au3"]); b.Set(aL0 - 3, wrist + 3, P["au2"]); b.Set(aL0 - 2, wrist + 3, P["au3"]); b.Set(aL0, wrist + 3, P["au3"]); b.Set(aL0 + 1, wrist + 3, P["au2"]);
            for (int y = wrist + 4; y < wrist + 18; y++) { b.Set(aL0 - 1, y, P["m5"]); b.Set(aL0, y, P["m3"]); }
            b.Set(aL0 - 1, wrist + 18, P["m4"]);
        }
        if (o.Axe)
        {
            for (int y = wrist - 14; y <= wrist + 4; y++) b.Set(aL0 - 1, y, P["w3"]);
            for (int y = wrist - 15; y < wrist - 9; y++)
                for (int x = aL0 - 6; x < aL0 - 1; x++) b.Set(x, y, x == aL0 - 6 ? P["m5"] : (y == wrist - 10 ? P["m2"] : P["m3"]));
        }
        if (o.Hammer)
        {
            for (int y = wrist + 2; y <= wrist + 11; y++) b.Set(aR1 + 1, y, P["w3"]);
            for (int y = wrist + 10; y <= wrist + 13; y++) for (int x = aR1 - 1; x <= aR1 + 4; x++) b.Set(x, y, y == wrist + 10 ? P["m4"] : P["m3"]);
        }
        if (o.Carry)
        {
            int x0 = Lx(ChestW) - 1, x1 = Rx(ChestW) + 1, y0 = waistY - 1, y1 = waistY + 5;
            for (int y = y0; y <= y1; y++) for (int x = x0 + (y == y1 ? 1 : 0); x <= x1 - (y == y1 ? 1 : 0); x++) b.Set(x, y, ((x + y) & 1) != 0 ? P["au1"] : P["au2"]);
            for (int x = x0; x <= x1; x++) b.Set(x, y0, P["f3"]);
            for (int x = x0 + 2; x <= x1 - 2; x++) b.Set(x, y0 - 5, P["au1"]);
            for (int y = y0 - 4; y < y0; y++) { b.Set(x0 + 1, y, P["au1"]); b.Set(x1 - 1, y, P["au1"]); }
            foreach (var (fx, fy, fc) in new[] { (x0 + 3, y0 - 1, "r3"), (x0 + 5, y0 - 2, "r4"), (x0 + 7, y0 - 1, "g4"), (x0 + 9, y0 - 1, "r3") })
                if (fx < x1) { b.Set(fx, fy, P[fc]); b.Set(fx + 1, fy, P[fc]); }
            b.Set(x0 - 1, y0 + 1, sk[2]); b.Set(x1 + 1, y0 + 1, sk[1]);
        }
        if (o.Shield != null)
        {
            var sc = R[o.Shield]; int cx = aR1 - 1, top = torsoTop + 3;
            for (int y = top; y < top + 24; y++)
            {
                int w = y < top + 12 ? 6 : Math.Max(0, 6 - Rnd((y - top - 11) * .55));
                for (int x = cx - w; x < cx + w; x++) b.Set(x, y, sc[x == cx - w ? 3 : x >= cx + w - 2 ? 1 : 2]);
            }
            for (int y = top; y < top + 20; y++) b.Set(cx, y, P["au2"]);
            for (int x = cx - 4; x < cx + 4; x++) b.Set(x, top + 6, P["au2"]);
            b.Set(cx, top + 6, P["au3"]);
        }
        // wounds
        if (o.Blood != null)
            foreach (var (x, y) in o.Blood) { b.Set(x, y, P["bl3"]); b.Set(x + 1, y, P["bl2"]); b.Set(x, y + 1, P["bl2"]); b.Set(x + 1, y + 2, P["bl1"]); }
        if (o.BandageArm)
        {
            for (int y = elbow - 2; y <= elbow + 1; y++) for (int x = aR0; x <= aR1; x++) b.Set(x, y, y == elbow ? P["pl2"] : P["pl4"]);
            b.Set(aR0 + 1, elbow - 1, P["bl3"]);
        }
        if (o.Limp) { for (int y = hipY + 3; y <= hipY + 12; y++) b.Set(lL0, y, P["bl2"]); b.Set(lL0 + 1, hipY + 13, P["bl3"]); b.Set(lL0, hipY + 14, P["bl2"]); }
        if (noLA) { b.Set(Lx(ChestW), torsoTop + 1, P["bl3"]); b.Set(Lx(ChestW) + 1, torsoTop + 1, P["bl2"]); b.Set(Lx(ChestW), torsoTop + 2, P["bl2"]); b.Set(Lx(ChestW) + 1, torsoTop + 2, P["bl1"]); }
        b.Outline(P["out"]);
        return b;
    }

    public static PersonOpts Soldier(string col, PersonOpts? extra = null) =>
        (extra ?? new PersonOpts()) with { Mail = true, Surcoat = col, Helm = true, Spear = true, Shield = col, Legs = "brown" };

    /// <summary>Preset characters: id, options. Mirrors the concept page's town cast plus soldiers and wound states.</summary>
    public static IEnumerable<(string Id, PersonOpts O)> Presets()
    {
        yield return ("smith", new() { Apron = true, Hammer = true, Beard = true, Hair = "hbr" });
        yield return ("guard_gambeson", new() { Gambeson = true, Shield = "red", Hair = "hb", Beard = true });
        yield return ("woman_apron", new() { Fem = true, Body = "green", Apron = true, Carry = true, Hair = "hr" });
        yield return ("hero", new() { Gambeson = true, Sword = true, Hair = "hbr", BandageArm = true });
        yield return ("peasant_hat", new() { Body = "brown", Hat = true });
        yield return ("woman_red", new() { Fem = true, Body = "red", Hair = "hbl" });
        yield return ("elder_blue", new() { Body = "blue", Hair = "hg", Beard = true });
        yield return ("woman_linen_dark", new() { Fem = true, Body = "linen", Hair = "hb", Dark = true });
        yield return ("traveller_hood", new() { Body = "green", Hood = "brown" });
        yield return ("porter_dark", new() { Body = "brown", Carry = true, Dark = true });
        yield return ("man_red", new() { Body = "red", Hair = "hbl" });
        yield return ("spearman_red", new() { Gambeson = true, Surcoat = "red", Helm = true, Spear = true });
        yield return ("woman_blue", new() { Fem = true, Body = "blue", Hair = "hbr" });
        yield return ("furred_elder", new() { Body = "linen", Fur = true, Hair = "hg" });
        yield return ("man_beard", new() { Body = "brown", Beard = true, Hair = "hb" });
        yield return ("woman_apron_red", new() { Fem = true, Body = "red", Apron = true, Hair = "hbr" });
        yield return ("woman_linen", new() { Fem = true, Body = "linen", Hair = "hb" });
        yield return ("soldier_red", Soldier("red"));
        yield return ("soldier_blue", Soldier("blue"));
        yield return ("soldier_green", Soldier("green"));
        yield return ("coif_axeman", new() { Mail = true, Coif = true, Axe = true, Shirt = "linen", Legs = "brown", Hair = "hb" });
        yield return ("archer", new() { Body = "green", Hood = "green", Bow = true, Legs = "brown" });
        yield return ("priest_robe", new() { Robe = "linen", Hair = "hg", Beard = true });
        yield return ("mage_robe", new() { Robe = "blue", Hood = "blue" });
        yield return ("wounded_bleeding", new() { Gambeson = true, Sword = true, Hair = "hbr", Blood = new[] { (14, 28), (17, 40) } });
        yield return ("wounded_limp", new() { Body = "brown", Hair = "hb", Limp = true, Blood = new[] { (12, 44) } });
        yield return ("wounded_one_arm", new() { Body = "red", Hair = "hbl", NoLeftArm = true, BandageArm = true });
        yield return ("soldier_hurt", Soldier("red", new() { Blood = new[] { (14, 30) }, BandageArm = true }));
    }
}

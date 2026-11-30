namespace Ravensguard.Art.Rig;

/// <summary>A pixel inside a piece: grid cell (I,J of W x H, in bone-local units), screen pixel and view.</summary>
public readonly record struct Cell(int I, int J, int W, int H, int Sx, int Sy, View V);

public delegate uint Shader(in Cell c);

/// <summary>Row extent (first and last filled cell column) of a part's row j in a box w wide.</summary>
public delegate (int A, int B) Ext(int j, int w);

/// <summary>Per-pixel detail drawn over a shaded part (null = leave the shading).</summary>
public delegate uint? Over(in Cell c);

/// <summary>Draws one layer of the paper-doll. Pieces are bone-local shapes sampled per pixel (nearest, never blurred).</summary>
public sealed class Ctx
{
    public readonly Skeleton S;
    public readonly View V;
    public readonly PixelBuffer[] Planes = { new(32, 64), new(32, 64), new(32, 64) };
    /// <summary>P4-C: the same pixels split by limb group (0 the rest; 1 left forearm and hand, 2 right forearm and hand, 3 left shin and foot, 4 right shin and foot) per depth
    /// plane: index = plane + 3 x group. The game draws these instead of <see cref="Planes"/> to leave a lost limb out (a stump overlay covers the end).</summary>
    public readonly PixelBuffer[] Split = Enumerable.Range(0, 15).Select(_ => new PixelBuffer(32, 64)).ToArray();

    public static int GroupOf(Bone b) => b switch
    {
        Bone.LArmL or Bone.HandL => 1, Bone.LArmR or Bone.HandR => 2, Bone.LLegL or Bone.FootL => 3, Bone.LLegR or Bone.FootR => 4, _ => 0,
    };
    readonly List<(int Plane, int Order, Bone Bone, Box Box, Shader Sh, BoneFrame? Frame)> _q = new();
    int _seq;

    public Ctx(Skeleton s) { S = s; V = s.V; }

    static readonly Bone[] FrontOrder =
    {
        Bone.ULegL, Bone.LLegL, Bone.FootL, Bone.ULegR, Bone.LLegR, Bone.FootR, Bone.Pelvis, Bone.Torso, Bone.Head,
        Bone.UArmL, Bone.LArmL, Bone.HandL, Bone.UArmR, Bone.LArmR, Bone.HandR,
    };
    static readonly Bone[] SideOrder =
    {
        Bone.ULegL, Bone.LLegL, Bone.FootL, Bone.UArmL, Bone.LArmL, Bone.HandL,
        Bone.Pelvis, Bone.Torso, Bone.ULegR, Bone.LLegR, Bone.FootR, Bone.Head,
        Bone.UArmR, Bone.LArmR, Bone.HandR,
    };

    /// <summary>Depth plane a bone is drawn in: 0 far (behind the body), 1 body, 2 near (in front of the body).</summary>
    public static int PlaneOf(View v, Bone b)
    {
        if (v == View.Side)
        {
            if (Dims.IsLeft(b) && b != Bone.Head) return 0;
            return Dims.IsArm(b) ? 2 : 1;
        }
        return Dims.IsArm(b) ? 2 : 1;
    }

    int OrderOf(Bone b) => Array.IndexOf(V == View.Side ? SideOrder : FrontOrder, b);

    /// <summary>Adds a piece on a bone. Side box defaults to the front box (torso and pelvis narrow by a third).</summary>
    public void P(Bone b, Box f, Shader sh, Box? side = null, int? plane = null)
    {
        var bx = f;
        if (V == View.Side)
            bx = side ?? (b is Bone.Torso or Bone.Pelvis ? new Box(MathF.Round(f.X0 * 2 / 3), f.Y0, MathF.Round(f.X1 * 2 / 3), f.Y1) : f);
        _q.Add((plane ?? PlaneOf(V, b), OrderOf(b) * 100 + _seq++, b, bx, sh, null));
    }

    /// <summary>Piece in an arbitrary frame (weapons), always drawn in the given plane after bone pieces.</summary>
    public void Free(int plane, BoneFrame fr, Box bx, Shader sh) => _q.Add((plane, 100000 + _seq++, Bone.Pelvis, bx, sh, fr));

    public void Flush()
    {
        foreach (var q in _q.OrderBy(q => q.Plane).ThenBy(q => q.Order))
        {
            Fill(Planes[q.Plane], q.Frame ?? S.F[q.Bone], q.Box, q.Sh);
            Fill(Split[q.Plane + 3 * (q.Frame == null ? GroupOf(q.Bone) : 0)], q.Frame ?? S.F[q.Bone], q.Box, q.Sh);
        }
        _q.Clear();
    }

    void Fill(PixelBuffer buf, BoneFrame f, Box b, Shader sh)
    {
        float minX = 999, maxX = -999, minY = 999, maxY = -999;
        foreach (var (lx, ly) in new[] { (b.X0, b.Y0), (b.X1, b.Y0), (b.X0, b.Y1), (b.X1, b.Y1) })
        {
            var (x, y) = Skeleton.ToScreen(f, lx, ly);
            minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
        }
        int w = (int)MathF.Round(b.W), h = (int)MathF.Round(b.H);
        for (int py = Math.Max(0, (int)MathF.Floor(minY) - 1); py <= Math.Min(63, (int)MathF.Ceiling(maxY) + 1); py++)
            for (int px = Math.Max(0, (int)MathF.Floor(minX) - 1); px <= Math.Min(31, (int)MathF.Ceiling(maxX) + 1); px++)
            {
                float cx = px + 0.5f - f.Ox, cy = py + 0.5f - f.Oy;
                float lx = (cx * f.Dy - cy * f.Dx) / f.Ws, ly = (cx * f.Dx + cy * f.Dy) / f.Scale;
                if (lx < b.X0 || lx >= b.X1 || ly < b.Y0 || ly >= b.Y1) continue;
                var cell = new Cell(Math.Min(w - 1, (int)MathF.Floor(lx - b.X0)), Math.Min(h - 1, (int)MathF.Floor(ly - b.Y0)), w, h, px, py, V);
                uint c = sh(cell);
                if (c != 0) buf.Data[py * 32 + px] = c;
            }
    }

    /// <summary>True when the pixel lies inside the given body bone's nominal box (used to keep fists visible over weapons).</summary>
    public bool InBone(Bone bone, int px, int py)
    {
        var f = S.F[bone];
        var (bf, bs) = Dims.Of(bone);
        var b = V == View.Side ? bs : bf;
        float cx = px + 0.5f - f.Ox, cy = py + 0.5f - f.Oy;
        float lx = (cx * f.Dy - cy * f.Dx) / f.Ws, ly = (cx * f.Dx + cy * f.Dy) / f.Scale;
        return lx >= b.X0 && lx < b.X1 && ly >= b.Y0 && ly < b.Y1;
    }
}

public abstract class RigLayer
{
    public string Id { get; }
    public virtual bool Has(Stance s) => true;
    protected RigLayer(string id) { Id = id; }
    public abstract void Render(Ctx c);
}

sealed class PieceLayer : RigLayer
{
    readonly Action<Ctx> _f;
    public PieceLayer(string id, Action<Ctx> f) : base(id) { _f = f; }
    public override void Render(Ctx c) => _f(c);
}

sealed class StanceLayer : RigLayer
{
    readonly Action<Ctx> _f; readonly Stance _s;
    public StanceLayer(string id, Stance s, Action<Ctx> f) : base(id) { _f = f; _s = s; }
    public override bool Has(Stance s) => s == _s;
    public override void Render(Ctx c) => _f(c);
}

/// <summary>The paper-doll layers in §2.6 draw order: body, under (hose, linen), over (tunic, gambeson), armour (mail, plate),
/// cover (surcoat, cloak), then hood, helm, shield, weapons. Each layer is baked on its own so the game can stack any outfit.</summary>
public static class RigLayers
{
    public static readonly string[] Order =
        { "body", "hair_cropped", "hair_short", "hair_tied", "hair_long", "hair_braided", "hair_bald", "hose", "linen", "tunic", "dress", "gambeson", "mail", "plate", "surcoat", "cloak", "hood", "helm",
          // P4-C wound overlays (plan 2.7): drawn over the clothes, under the shield and weapon; the game adds the ones a fighter's wound book calls for
          "blood_head", "blood_torso", "blood_arm_l", "blood_arm_r", "blood_leg_l", "blood_leg_r",
          "bandage_head", "bandage_torso", "bandage_arm_l", "bandage_arm_r", "bandage_leg_l", "bandage_leg_r",
          "splint_arm_l", "splint_arm_r", "splint_leg_l", "splint_leg_r", "stump_arm_l", "stump_arm_r", "stump_leg_l", "stump_leg_r",
          "shield", "sword", "spear" };

    /// <summary>The wound overlay layers (not part of any outfit; the fight view stacks them per fighter).</summary>
    public static readonly string[] Overlays = Order.Where(o => o.StartsWith("blood_", StringComparison.Ordinal) || o.StartsWith("bandage_", StringComparison.Ordinal)
        || o.StartsWith("splint_", StringComparison.Ordinal) || o.StartsWith("stump_", StringComparison.Ordinal)).ToArray();

    /// <summary>True when the bone's outer side (away from the body axis) is the screen-left column of its box.</summary>
    public static bool OuterLeft(Bone b, View v) => v == View.Front ? !Dims.IsLeft(b) : Dims.IsLeft(b);

    static uint[] Rp(Palette pal, params string[] n) => n.Select(x => pal.P[x]).ToArray();

    /// <summary>Standard block shading, same rule as PixelBuffer.Shade (light from the top left).</summary>
    public static uint Std(uint[] r, in Cell c, bool topHi = false)
    {
        int n = r.Length, k = Math.Min(n - 2, Math.Max(1, n >> 1));
        if (c.I == 0) k = Math.Min(n - 1, k + 1);
        if (c.I >= c.W - 2) k = Math.Max(0, k - 1);
        if (c.J >= c.H - 1) k = Math.Max(0, k - 1);
        if (c.J == 0 && topHi) k = Math.Min(n - 1, k + 1);
        return r[k];
    }

    public static List<RigLayer> Build(Palette pal)
    {
        var P = pal.P; var R = pal.R;
        var skin = R["skin"]; var brown = R["brown"]; var boots = Rp(pal, "w1", "br1", "br2", "br3"); var iron = R["iron"]; var linen = R["linen"];
        var l = new List<RigLayer>();

        // ---- shape helpers: every part is a row-width table (centred or one-sided), shaded per part as in People.cs
        // (lit left column, dark right column(s), lit top row, dark bottom row; mail is a checker, the gambeson is quilted)
        const int None = 0, Mail = 1, Quilt = 2;
        bool Cov(Ext e, int j, int i, int h, int w) { if (j < 0 || j >= h) return false; var (a, b) = e(j, w); return i >= a && i <= b; }
        Shader Pc(uint[] r, Ext e, int pat = None, Over? over = null)
            => (in Cell k) =>
            {
                var (a, b) = e(k.J, k.W);
                if (k.I < a || k.I > b) return 0;
                if (over != null) { var u = over(k); if (u.HasValue) return u.Value; }
                int n = r.Length, w = b - a + 1, kk = n - 2;
                if (k.I == a && w > 1) kk = n - 1;
                if (k.I == b && w > 1) kk = n - 3; else if (k.I == b - 1 && w >= 6) kk = n - 3;
                if (!Cov(e, k.J - 1, k.I, k.H, k.W)) kk = Math.Min(n - 1, kk + 1);
                if (!Cov(e, k.J + 1, k.I, k.H, k.W)) kk = Math.Max(0, kk - 1);
                if (pat == Mail && ((k.Sx + k.Sy) & 1) != 0) kk = Math.Max(0, kk - 1);
                if (pat == Quilt && k.J % 3 == 2) kk = Math.Max(0, kk - 1);
                return r[Math.Clamp(kk, 0, n - 1)];
            };
        // centred width tables
        Ext Cen(Func<int, int, int> wf) => (j, w) => { int ww = Math.Min(wf(j, w), w); int a = (w - ww) / 2; return (a, a + ww - 1); };
        // torso: a narrower top row (sloped shoulders), chest 12, tapering to a 10-wide waist, then 10-wide hips; side view two thirds
        Ext torso = Cen((j, w) => w >= 12 ? (j == 0 ? 8 : j <= 9 ? 12 : 10) : (j == 0 ? 4 : j <= 9 ? 8 : 6));
        Ext plain = (j, w) => (0, w - 1);
        // limbs have an outer side: the arm's top row loses its outer pixel, the calf is a column narrower, hands and feet step outward
        Ext OuterCut(Bone b, View v, Func<int, bool> cut) => (j, w) =>
        {
            if (v == View.Side || !cut(j)) return (0, w - 1);
            return OuterLeft(b, v) ? (1, w - 1) : (0, w - 2);
        };
        Ext Foot(Bone b, View v) => (j, w) =>
        {
            if (v == View.Side) return j == 0 ? (1, w - 1) : (0, w - 1);
            // 5 wide, the sole row sticks out one pixel on the outer side (turned out)
            int inset = j == 0 ? 2 : j == 1 ? 1 : 0;
            return OuterLeft(b, v) ? (inset, w - 1) : (0, w - 1 - inset);
        };
        Box FootBox(Bone b, View v) => v == View.Side ? new(-2, 0, 4, 3) : OuterLeft(b, v) ? new(-3, 0, 2, 3) : new(-2, 0, 3, 3);
        Bone[] UArms = { Bone.UArmL, Bone.UArmR }, LArms = { Bone.LArmL, Bone.LArmR }, ULegs = { Bone.ULegL, Bone.ULegR }, LLegs = { Bone.LLegL, Bone.LLegR }, Feet = { Bone.FootL, Bone.FootR };
        Box UA = new(-1.5f, 0, 1.5f, 11), LA = new(-1.5f, 0, 1.5f, 10), UL = new(-2, 0, 2, 11), LL = new(-2, 0, 2, 12), TB = new(-6, -20, 6, 0), TS = new(-4, -20, 4, 0);
        void Arm(Ctx c, uint[] r, int pat = None, int lowerRows = 10)
        {
            foreach (var b in UArms) c.P(b, UA, Pc(r, OuterCut(b, c.V, j => j == 0), pat));
            if (lowerRows > 0) foreach (var b in LArms) c.P(b, new(-1.5f, 0, 1.5f, lowerRows), Pc(r, plain, pat));
        }
        void Torso(Ctx c, uint[] r, int pat = None, Over? over = null, int rows = 20)
            => c.P(Bone.Torso, new(-6, -20, 6, -20 + rows), Pc(r, torso, pat, over), new Box(-4, -20, 4, -20 + rows));
        // belt at the waist (torso row 12) with a gold buckle in front
        Over Belt(Func<Cell, bool>? buckle = null) => (in Cell k) => k.J == 12 ? (buckle != null && buckle(k) ? P["au3"] : P["br1"]) : null;

        // ---- body: skin and face. Hair is a layer of its own per style (hair_*), baked in the brown reference ramp and swapped per person.
        var hair = pal.R["hair_brown"];
        // rounded head: insets 2,1 at the crown and 1,2 at the chin
        Ext headExt = (j, w) => { int i = j < 2 ? 2 - j : j >= 7 ? j - 6 : 0; return (i, w - 1 - i); };
        l.Add(new PieceLayer("body", c =>
        {
            Shader Sk(Ext e) => Pc(skin, e);
            bool side = c.V == View.Side, back = c.V == View.Back;
            foreach (var b in ULegs) c.P(b, UL, Sk(plain));
            foreach (var b in LLegs) c.P(b, LL, Sk(OuterCut(b, c.V, j => j >= 1)));
            c.P(Bone.Pelvis, new(-1, 0, 1, 2), Sk(plain), new Box(-2, 0, 2, 2));
            Torso(c, skin);
            foreach (var b in UArms) c.P(b, UA, Sk(OuterCut(b, c.V, j => j == 0)));
            foreach (var b in LArms) c.P(b, LA, Sk(plain));
            foreach (var b in new[] { Bone.HandL, Bone.HandR }) c.P(b, new(-1.5f, 0, 1.5f, 3), Sk(OuterCut(b, c.V, j => j == 2)));
            c.P(Bone.Head, new(-2, -2, 2, 0), Sk(plain));
            // ears (under hair, hood and helm)
            if (!side)
            {
                c.P(Bone.Head, new(-5, -7, -4, -5), (in Cell k) => k.J == 0 ? skin[2] : skin[1]);
                c.P(Bone.Head, new(4, -7, 5, -5), (in Cell k) => k.J == 0 ? skin[1] : skin[0]);
            }
            else c.P(Bone.Head, new(-1, -7, 1, -5), (in Cell k) => k.J == 0 ? skin[2] : skin[1]);
            // head: brows (skin shade), 1-px eyes, a lit nose, a mouth. No face from behind.
            c.P(Bone.Head, new(-4, -11, 4, -2), Pc(skin, headExt, None, (in Cell k) =>
            {
                if (back) return null;
                if (!side)
                {
                    if (k.J == 4 && (k.I == 2 || k.I == 5)) return P["hb"];
                    if (k.J == 3 && (k.I == 1 || k.I == 2 || k.I == 5 || k.I == 6)) return skin[1];
                    if (k.J == 5 && k.I == 3) return skin[3];
                    if (k.J == 6 && k.I == 4) return skin[1];
                    if (k.J == 7 && (k.I == 3 || k.I == 4)) return skin[1];
                }
                else
                {
                    if (k.J == 4 && k.I == 6) return P["hb"];
                    if (k.J == 3 && k.I >= 5 && k.I <= 6) return skin[1];
                    if (k.J == 5 && k.I == 7) return skin[3];
                    if (k.J == 6 && k.I == 6) return skin[1];
                    if (k.J == 7 && k.I >= 5 && k.I <= 6) return skin[1];
                }
                return null;
            }));
        }));

        foreach (var style in RigHair.Styles)
            l.Add(new PieceLayer("hair_" + style, c =>
            {
                foreach (var (m, plane, tex) in RigHair.Shape(style, c.V))
                    c.P(Bone.Head, m.Box, RigHair.Shade(m, hair, tex), m.Box, plane);
            }));

        // ---- under layer: hose and boots, linen shirt
        l.Add(new PieceLayer("hose", c =>
        {
            foreach (var b in ULegs) c.P(b, UL, Pc(brown, plain));
            foreach (var b in LLegs) c.P(b, LL, Pc(brown, OuterCut(b, c.V, j => j >= 1)));
            foreach (var b in Feet) c.P(b, FootBox(b, c.V), Pc(boots, Foot(b, c.V)));
            c.P(Bone.Pelvis, new(-1, 0, 1, 2), Pc(brown, plain), new Box(-2, 0, 2, 2));
        }));
        l.Add(new PieceLayer("linen", c => { Torso(c, linen); Arm(c, linen); }));

        // ---- over layer: tunic (recolour via ramp swap), gambeson
        var tun = R["green"];
        l.Add(new PieceLayer("tunic", c =>
        {
            Torso(c, tun, None, Belt(k => c.V == View.Front && k.I == 6));
            // the skirt flares: 12 wide, then 14
            c.P(Bone.Pelvis, new(-7, 0, 7, 8), Pc(tun, Cen((j, w) => w >= 14 ? (j < 4 ? 12 : 14) : (j < 4 ? 8 : 10))), new Box(-5, 0, 5, 8));
            Arm(c, tun, None, 0);
        }));
        // a woman's dress: a bodice with a neckline and a waist seam, long sleeves, and a skirt that flares from the hip to the ankle. The skirt hangs from the pelvis; the legs swing under it
        // and, seen from the side, the hem is drawn out toward the leading and the trailing foot so the cloth follows the stride
        var drs = R["red"];
        l.Add(new PieceLayer("dress", c =>
        {
            bool front = c.V == View.Front, side = c.V == View.Side;
            Torso(c, drs, None, (in Cell k) =>
            {
                if (front && k.W == 12 && ((k.J == 0 && k.I >= 4 && k.I <= 7) || (k.J == 1 && k.I >= 5 && k.I <= 6))) return 0u;     // the neckline shows the shirt
                if (k.J == 10) return drs[1];                                                                                       // the waist seam
                if (k.J == 11 && front && k.I >= 5 && k.I <= 6) return P["au3"];                                                    // a clasp on the girdle
                return null;
            });
            Arm(c, drs, None, 8);
            const int Rows = 23;
            static int Wd(int j) => j < 6 ? 10 : j < 12 ? 12 : j < 18 ? 14 : 16;
            if (!side)
                c.P(Bone.Pelvis, new(-8, 0, 8, Rows), Pc(drs, Cen((j, w) => Wd(j)), None, (in Cell k) =>
                {
                    if (k.J < 3) return null;
                    int ww = Wd(k.J);
                    foreach (int p in new[] { -5, -2, 1, 4 })
                        if (k.I - k.W / 2 == (int)MathF.Round(p * ww / 16f)) return drs[1];
                    return k.J == Rows - 2 ? drs[3] : null;                                                                          // a trim above the hem
                }));
            else
            {
                float lead = Math.Max(c.S.P.LegL.Swing, c.S.P.LegR.Swing), trail = Math.Max(-c.S.P.LegL.Swing, -c.S.P.LegR.Swing);
                Ext se = (j, w) =>
                {
                    int hw = j < 6 ? 4 : j < 12 ? 5 : 6;
                    float t = j / (float)(Rows - 1);
                    int fw = (int)MathF.Round(Math.Max(0, lead) * 0.13f * t), bk = (int)MathF.Round(Math.Max(0, trail) * 0.13f * t);
                    return (Math.Max(0, w / 2 - hw - bk), Math.Min(w - 1, w / 2 + hw - 1 + fw));
                };
                var sbox = new Box(-8, 0, 8, Rows);
                c.P(Bone.Pelvis, sbox, Pc(drs, se, None, (in Cell k) => k.J == Rows - 2 ? drs[3] : null), sbox);
            }
        }));
        l.Add(new PieceLayer("gambeson", c =>
        {
            Torso(c, linen, Quilt, Belt(k => c.V == View.Front && k.I == 6));
            c.P(Bone.Pelvis, new(-6, 0, 6, 6), Pc(linen, Cen((j, w) => w), Quilt), new Box(-4, 0, 4, 6));
            Arm(c, linen, Quilt);
        }));

        // ---- armour: mail, plate
        l.Add(new PieceLayer("mail", c =>
        {
            Torso(c, iron, Mail, Belt(k => c.V == View.Front && k.I == 6));
            c.P(Bone.Pelvis, new(-6, 0, 6, 8), Pc(iron, Cen((j, w) => w), Mail), new Box(-4, 0, 4, 8));
            Arm(c, iron, Mail, 1);
        }));
        l.Add(new PieceLayer("plate", c =>
        {
            bool front = c.V == View.Front;
            c.P(Bone.Torso, new(-6, -20, 6, -4), Pc(iron, torso, None, (in Cell k) =>
            {
                if (k.J % 5 == 4) return P["m2"];
                if (front && (k.I == 5 || k.I == 6)) return P["m5"];
                return null;
            }), new Box(-4, -20, 4, -4));
            foreach (var b in UArms)
                c.P(b, new(-2.5f, -1, 2.5f, 5), Pc(iron, (j, w) => j == 0 ? (1, w - 2) : (0, w - 1), None, (in Cell k) => k.J == 5 ? P["m2"] : null));
            c.P(Bone.Pelvis, new(-6, 0, 6, 3), Pc(iron, Cen((j, w) => w), None, (in Cell k) => k.J == 2 ? P["m2"] : null), new Box(-4, 0, 4, 3));
            foreach (var b in ULegs) c.P(b, new(-2, 0, 2, 5), Pc(iron, plain));
            foreach (var b in LArms) c.P(b, new(-1.5f, 0, 1.5f, 6), Pc(iron, plain));
        }));

        // ---- cover: surcoat (narrower than the chest, tabard hangs from the pelvis), cloak
        var sur = R["red"];
        l.Add(new PieceLayer("surcoat", c =>
        {
            bool front = c.V == View.Front;
            // chest 10 wide from the second row down, emblem in front
            c.P(Bone.Torso, new(-5, -19, 5, 0), Pc(sur, plain, None, (in Cell k) =>
            {
                if (k.J == 11) return k.I == 5 && front ? P["au3"] : P["br1"];
                if (!front) return null;
                // emblem (rows relative to the torso top: 3 to 7)
                int t = k.J + 1;
                if (t == 3 && (k.I == 2 || k.I == 7)) return P["out"];
                if (t == 4 && k.I is >= 3 and <= 6) return P["out"];
                if (t >= 5 && t <= 7 && k.I is 4 or 5) return P["out"];
                return null;
            }), new Box(-3, -19, 3, 0));
            c.P(Bone.Pelvis, new(-6, 0, 6, 11), Pc(sur, Cen((j, w) => w >= 12 ? (j < 7 ? 10 : 12) : (j < 7 ? 6 : 8))), new Box(-4, 0, 4, 11));
        }));
        var cl = R["blue"];
        // the cloak hangs from the shoulders and narrows to the hem; two folds run down it and the hem is darker. Seen from the front and the side it hangs behind the body
        l.Add(new PieceLayer("cloak", c =>
        {
            bool back = c.V == View.Back, side = c.V == View.Side;
            int half = back ? 8 : 9;
            // width of the whole cloak at row r (0 = the shoulder line, 20 = the hip, 42 = the hem)
            int Wd(int r) => r == 0 ? 2 * half - 6 : r == 1 ? 2 * half - 2 : r < 20 ? 2 * half : 2 * half - 2 * ((r - 20) / 6);
            Shader Fold(int row0, Ext e) => Pc(cl, e, None, (in Cell k) =>
            {
                int r = row0 + k.J;
                if (row0 > 0 && k.J == k.H - 1) return cl[0];
                if (r < 5) return null;
                int ww = Wd(r), dx = k.I - k.W / 2;
                int f1 = (int)MathF.Round(-3 * ww / 16f), f2 = (int)MathF.Round(2 * ww / 16f);
                if (dx == f1 || dx == f2) return cl[1];
                if (dx == f1 - 1 || dx == f2 - 1) return cl[3];
                return null;
            });
            if (!side)
            {
                var tb = new Box(-half, -20, half, 0); var pb = new Box(-half, 0, half, 22);
                Ext te = Cen((j, w) => Wd(j)), pe = Cen((j, w) => Wd(20 + j));
                c.P(Bone.Torso, tb, Fold(0, te), null, back ? 1 : 0);
                c.P(Bone.Pelvis, pb, Fold(20, pe), pb, back ? 1 : 0);
                if (c.V == View.Front)
                    // a short collar and shoulder cape in front, with the clasp
                    c.P(Bone.Torso, new(-7, -20, 7, -15), Pc(cl, Cen((j, w) => j == 0 ? 8 : j == 1 ? 12 : j < 4 ? 14 : 12), None,
                        (in Cell k) => k.J == 4 ? cl[0] : (k.J == 2 && (k.I == 6 || k.I == 7) ? P["au3"] : null)), null, 1);
            }
            else
            {
                // side: the back edge leaves the nape, bulges over the shoulder blades and comes in toward the hem; the front edge hides behind the body
                int Back(int r) => r == 0 ? 5 : r == 1 ? 3 : r == 2 ? 2 : r < 9 ? 1 : r < 17 ? 2 : r < 27 ? 3 : r < 36 ? 4 : 5;
                Shader Sd(int row0) => Pc(cl, (j, w) => (Back(row0 + j), w - 1), None, (in Cell k) =>
                {
                    if (k.J == k.H - 1 && row0 > 0) return cl[0];
                    int r = row0 + k.J, o = k.I - Back(r);
                    if (r < 5) return null;
                    return o == 2 ? cl[1] : o == 1 ? cl[3] : o == 4 ? cl[1] : null;
                });
                c.P(Bone.Torso, new(-10, -20, 3, 0), Sd(0), new Box(-10, -20, 3, 0), 0);
                c.P(Bone.Pelvis, new(-10, 0, 3, 22), Sd(20), new Box(-10, 0, 3, 22), 0);
            }
        }));

        // ---- head gear: hood (head ring plus a cape on the shoulders), kettle helm
        var hood = R["brown"];
        l.Add(new PieceLayer("hood", c =>
        {
            // a rounded cowl over the head, open to the face in front and to the profile at the side, running into a mantle on the shoulders
            var m = RigHair.Cowl(c.V);
            c.P(Bone.Head, m.Box, RigHair.Shade(m, hood, RigHair.Flat), m.Box, 1);
        }));
        l.Add(new PieceLayer("helm", c =>
        {
            bool back = c.V == View.Back, side = c.V == View.Side;
            Ext he = (j, w) => j == 0 ? (3, 6) : j == 1 ? (1, 8) : (0, 9);
            c.P(Bone.Head, new(-5, -12, 5, -7), (in Cell k) =>
            {
                var (a, b) = he(k.J, k.W);
                if (k.I < a || k.I > b) return 0u;
                if (k.J == 4) return P["m1"];
                int kk = k.I < 2 ? 4 : k.I > 7 ? 1 : k.J < 2 ? 4 : 3;
                return iron[(k.I + k.J + 1) % 5 == 0 ? Math.Min(4, kk) : kk - 1];
            });
            if (!back)
                c.P(Bone.Head, new(-1, -8, 1, -5), (in Cell k) => k.J == 2 && k.I == 1 ? 0u : (k.J == 1 && k.I == 1 ? P["m2"] : P["m3"]), new Box(3, -8, 5, -5));
        }));

        // ---- wound overlays (P4-C, plan 2.7): blood, bandage, splint and the stump of a lost limb, one layer per body region
        uint b1 = P["r1"], b2 = P["r2"], ln = P["ln3"], lnD = P["ln1"], wd = P["w3"], wdD = P["w2"];
        Shader Blood = (in Cell k) => ((k.Sx * 7 + k.Sy * 3) % 5) switch { 0 => b2, 4 => 0u, _ => b1 };
        Shader Wrap = (in Cell k) => k.J % 2 == 0 ? ln : lnD;
        void Region(string id, Action<Ctx> f) => l.Add(new PieceLayer(id, f));
        Region("blood_head", c => c.P(Bone.Head, new(-3, -10, 3, -6), Blood));
        Region("blood_torso", c => { c.P(Bone.Torso, new(-4, -16, 3, -8), Blood); c.P(Bone.Pelvis, new(-1, 0, 2, 2), (in Cell k) => k.I == 1 ? b1 : 0u); });
        Region("blood_arm_l", c => { c.P(Bone.LArmL, new(-1.5f, 2, 1.5f, 8), Blood); c.P(Bone.HandL, new(-1, 0, 1, 2), (in Cell k) => b1); });
        Region("blood_arm_r", c => { c.P(Bone.LArmR, new(-1.5f, 2, 1.5f, 8), Blood); c.P(Bone.HandR, new(-1, 0, 1, 2), (in Cell k) => b1); });
        Region("blood_leg_l", c => { c.P(Bone.ULegL, new(-2, 3, 2, 10), Blood); c.P(Bone.LLegL, new(-1, 1, 1, 4), (in Cell k) => b1); });
        Region("blood_leg_r", c => { c.P(Bone.ULegR, new(-2, 3, 2, 10), Blood); c.P(Bone.LLegR, new(-1, 1, 1, 4), (in Cell k) => b1); });
        Region("bandage_head", c => c.P(Bone.Head, new(-5, -8, 5, -5), (in Cell k) => k.J == 1 && k.I == 3 ? b2 : Wrap(k)));
        Region("bandage_torso", c => c.P(Bone.Torso, new(-6.5f, -15, 6.5f, -10), (in Cell k) => k.J == 2 ? 0u : (k.J == 1 && k.I == 4 ? b2 : Wrap(k))));
        Region("bandage_arm_l", c => c.P(Bone.LArmL, new(-2, 1, 2, 6), (in Cell k) => k.J == 2 && k.I == 1 ? b2 : Wrap(k)));
        Region("bandage_arm_r", c => c.P(Bone.LArmR, new(-2, 1, 2, 6), (in Cell k) => k.J == 2 && k.I == 1 ? b2 : Wrap(k)));
        Region("bandage_leg_l", c => c.P(Bone.LLegL, new(-2.5f, 2, 2.5f, 7), (in Cell k) => k.J == 2 && k.I == 2 ? b2 : Wrap(k)));
        Region("bandage_leg_r", c => c.P(Bone.LLegR, new(-2.5f, 2, 2.5f, 7), (in Cell k) => k.J == 2 && k.I == 2 ? b2 : Wrap(k)));
        Shader Splint = (in Cell k) => k.J % 3 == 1 ? ln : (k.I == 0 || k.I == k.W - 1 ? (k.I == 0 ? wdD : wd) : 0u);
        Region("splint_arm_l", c => c.P(Bone.LArmL, new(-2.5f, 1, 2.5f, 9), Splint));
        Region("splint_arm_r", c => c.P(Bone.LArmR, new(-2.5f, 1, 2.5f, 9), Splint));
        Region("splint_leg_l", c => c.P(Bone.LLegL, new(-3, 1, 3, 11), Splint));
        Region("splint_leg_r", c => c.P(Bone.LLegR, new(-3, 1, 3, 11), Splint));
        Shader Stump = (in Cell k) => k.J >= k.H - 1 ? b1 : k.J >= k.H - 2 ? b2 : Wrap(k);
        Region("stump_arm_l", c => c.P(Bone.UArmL, new(-2, 7, 2, 11), Stump));
        Region("stump_arm_r", c => c.P(Bone.UArmR, new(-2, 7, 2, 11), Stump));
        Region("stump_leg_l", c => c.P(Bone.ULegL, new(-3, 8, 3, 12), Stump));
        Region("stump_leg_r", c => c.P(Bone.ULegR, new(-3, 8, 3, 12), Stump));

        // ---- round shield on the left forearm
        var shr = R["red"];
        l.Add(new PieceLayer("shield", c =>
        {
            var sk = c.S;
            var (cx, cy) = sk.Screen(sk.HandLCentre + sk.TorsoM.Apply(new V3(2.5f, 4, 6f)));
            var n = sk.TorsoM.Apply(new V3(0, 1, 0));
            float vis = c.V == View.Side ? MathF.Abs(n.X) : MathF.Abs(n.Y);
            float rx = Math.Max(1.6f, 5.5f * vis), ry = 6f;
            int icx = (int)MathF.Floor(cx + 0.5f), icy = (int)MathF.Floor(cy + 0.5f);
            bool back = c.V == View.Back;
            int plane = c.V == View.Front ? 2 : 0;
            for (int py = icy - 8; py <= icy + 8; py++)
                for (int px = icx - 8; px <= icx + 8; px++)
                {
                    float dx = (px + 0.5f - icx) / rx, dy = (py + 0.5f - icy) / ry;
                    float d = dx * dx + dy * dy;
                    if (d > 1.0f) continue;
                    uint col;
                    float edge = 1 - MathF.Sqrt(d);
                    if (edge < 1.1f / 6f) col = (dx + dy > 0.3f) ? P["m2"] : P["m3"];
                    else if (back) col = (px + py) % 4 == 0 ? P["w2"] : P["w3"];
                    else if (MathF.Abs(dx * rx) < 1.6f && MathF.Abs(dy * ry) < 1.6f) col = (dx + dy < 0) ? P["au3"] : P["au2"];
                    else col = dx * rx + dy * ry < -2 ? shr[3] : dx * rx + dy * ry > 2.5f ? shr[1] : shr[2];
                    c.Planes[plane].Set(px, py, col);
                }
        }));

        // ---- weapons in the right hand
        l.Add(new StanceLayer("sword", Stance.Blade, c =>
        {
            var (o, m) = c.S.WeaponFrame();
            var fr = Frame(c.S, o, m);
            Shader noHand(Shader s) => (in Cell k) => c.InBone(Bone.HandR, k.Sx, k.Sy) ? 0u : s(k);
            c.Free(2, fr, new(-1, -5, 1, -4), noHand((in Cell k) => P["au3"]));
            c.Free(2, fr, new(-1, -4, 1, 2), noHand((in Cell k) => k.I == 0 ? P["w3"] : P["w2"]));
            c.Free(2, fr, new(-3, 2, 3, 3), (in Cell k) => k.I is 0 or 5 ? P["au2"] : P["au3"]);
            c.Free(2, fr, new(-1, 3, 1, 17), (in Cell k) => (k.J == 13 && k.I == 1) ? 0u : (k.I == 0 ? P["m5"] : P["m4"]));
        }));
        l.Add(new StanceLayer("spear", Stance.Pole, c =>
        {
            var (o, m) = c.S.WeaponFrame();
            var fr = Frame(c.S, o, m);
            Shader noHand(Shader s) => (in Cell k) => c.InBone(Bone.HandR, k.Sx, k.Sy) ? 0u : s(k);
            c.Free(2, fr, new(-1, -9, 1, 19), noHand((in Cell k) => k.I == 0 ? P["w4"] : P["w3"]));
            c.Free(2, fr, new(-1, 18, 1, 19), (in Cell k) => P["au2"]);
            c.Free(2, fr, new(-2, 19, 2, 26), (in Cell k) =>
                k.J switch { <= 2 => P["m4"], <= 4 => (k.I is 1 or 2 ? P["m4"] : 0u), 5 => (k.I == 1 ? P["m5"] : 0u), _ => 0u });
        }));
        return l;
    }

    static BoneFrame Frame(Skeleton s, V3 o, M3 m)
    {
        var f = s.MakeFrame(o, m);
        f.Ox = MathF.Floor(f.Ox + s.BaseX + 0.5f);
        f.Oy = MathF.Floor(f.Oy + 38 + s.GroundShift + 0.5f);
        return f;
    }
}

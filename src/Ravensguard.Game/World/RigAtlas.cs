using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using Ravensguard.Sim.Live;

namespace Ravensguard.Game.World;

/// <summary>The baked paper-doll rig (tools/Ravensguard.Art `rig`): rig_32x64.png + rig_index.json, copied to assets/art.
/// A figure is a stack of layer sprites per frame; see <see cref="RigActor"/>.</summary>
public sealed class RigAtlas
{
    public readonly record struct Piece(int Plane, int X, int Y, int W, int H, int Ox, int Oy);

    public string[] Order = System.Array.Empty<string>();
    public readonly Dictionary<string, string[]> Outfits = new();
    public readonly Dictionary<string, string> OutfitStance = new();
    public readonly Dictionary<string, int> Frames = new();
    public readonly int[] AnchorX = { 16, 16, 15 }; // front, back, side
    /// <summary>The baked reference ramps and the hair colours and skin tones a person's look swaps them for (dark to light, 4 colours each), from the index's <c>looks</c>.</summary>
    public Color[] HairRef = System.Array.Empty<Color>(), SkinRef = System.Array.Empty<Color>();
    public readonly Dictionary<string, Color[]> HairRamps = new(), SkinRamps = new();
    ImageTexture _tex = null!;
    Image _img = null!;
    /// <summary>The atlas texture (the fight view draws pieces itself, by region).</summary>
    public Texture2D Atlas => _tex;
    readonly Dictionary<string, Piece[][]> _sprites = new();
    readonly Dictionary<Piece, AtlasTexture> _cache = new();

    static RigAtlas? _shared;
    public static RigAtlas Shared => _shared ??= Load();

    public static RigAtlas Load()
    {
        var a = new RigAtlas();
        string dir = ArtAtlas.Dir;
        using var doc = JsonDocument.Parse(ArtAtlas.ReadText(dir + "rig_index.json"));
        var r = doc.RootElement;
        var img = ArtAtlas.ReadImage(dir + r.GetProperty("atlas").GetString());
        a._img = img;
        a._tex = ImageTexture.CreateFromImage(img);
        a.Order = r.GetProperty("order").EnumerateArray().Select(e => e.GetString()!).ToArray();
        var anc = r.GetProperty("anchorX");
        a.AnchorX[0] = anc.GetProperty("front").GetInt32(); a.AnchorX[1] = anc.GetProperty("back").GetInt32(); a.AnchorX[2] = anc.GetProperty("side").GetInt32();
        foreach (var f in r.GetProperty("actions").EnumerateObject()) a.Frames[f.Name] = f.Value.GetInt32();
        if (r.TryGetProperty("looks", out var lk))
        {
            static Color[] Ramp(JsonElement e) => e.EnumerateArray().Select(x => Color.FromHtml(x.GetString()!)).ToArray();
            a.HairRef = Ramp(lk.GetProperty("hairRef")); a.SkinRef = Ramp(lk.GetProperty("skinRef"));
            foreach (var h in lk.GetProperty("hair").EnumerateObject()) a.HairRamps[h.Name] = Ramp(h.Value);
            foreach (var h in lk.GetProperty("skin").EnumerateObject()) a.SkinRamps[h.Name] = Ramp(h.Value);
        }
        foreach (var o in r.GetProperty("outfits").EnumerateObject())
        {
            a.Outfits[o.Name] = o.Value.GetProperty("layers").EnumerateArray().Select(e => e.GetString()!).ToArray();
            a.OutfitStance[o.Name] = o.Value.GetProperty("stance").GetString()!;
        }
        foreach (var layer in r.GetProperty("sprites").EnumerateObject())
            foreach (var view in layer.Value.EnumerateObject())
                foreach (var stance in view.Value.EnumerateObject())
                    foreach (var act in stance.Value.EnumerateObject())
                        a._sprites[$"{layer.Name}/{view.Name}/{stance.Name}/{act.Name}"] = act.Value.EnumerateArray()
                            .Select(fr => fr.EnumerateArray().Select(p => { var q = p.EnumerateArray().Select(n => n.GetInt32()).ToArray(); return new Piece(q[0], q[1], q[2], q[3], q[4], q[5], q[6]); }).ToArray())
                            .ToArray();
        return a;
    }

    public static readonly string[] ViewNames = { "front", "back", "side" };

    /// <summary>Pieces of one layer for a frame (empty when the layer draws nothing there).</summary>
    public Piece[] Get(string layer, int view, string stance, string action, int frame)
    {
        if (!_sprites.TryGetValue($"{layer}/{ViewNames[view]}/{stance}/{action}", out var fr) || fr.Length == 0) return System.Array.Empty<Piece>();
        return fr[frame % fr.Length];
    }

    readonly Dictionary<(Piece, string, string), ImageTexture> _painted = new();
    /// <summary>
    /// A piece of a body or hair layer with the baked brown hair and fair skin ramps swapped for a look's own (what <see cref="RigActor.Paint(Ravensguard.Sim.People.Appearance.Look)"/> does with a shader, for the fight view, which draws the atlas by region).
    /// Made once per piece and look, from the atlas image; null for any other layer, or when the look is the baked one.
    /// </summary>
    public Texture2D? Painted(string layer, Piece p, Ravensguard.Sim.People.Appearance.Look look)
    {
        bool hair = layer.StartsWith("hair_", System.StringComparison.Ordinal);
        if (!hair && layer != "body") return null;
        HairRamps.TryGetValue(look.ColourName, out var h); SkinRamps.TryGetValue(look.SkinName, out var s);
        if (hair ? h == null || HairRef.Length != 4 || h.Length != 4 : s == null || SkinRef.Length != 4 || s.Length != 4) return null;
        var key = (p, hair ? look.ColourName : "", hair ? "" : look.SkinName);
        if (_painted.TryGetValue(key, out var t)) return t;
        var from = hair ? HairRef : SkinRef; var to = hair ? h! : s!;
        var im = _img.GetRegion(new Rect2I(p.X, p.Y, p.W, p.H));
        for (int y = 0; y < im.GetHeight(); y++)
            for (int x = 0; x < im.GetWidth(); x++)
            {
                var c = im.GetPixel(x, y);
                if (c.A <= 0f) continue;
                for (int i = 0; i < 4; i++)
                    if (new Vector3(c.R - from[i].R, c.G - from[i].G, c.B - from[i].B).Length() < 0.02f) { im.SetPixel(x, y, new Color(to[i].R, to[i].G, to[i].B, c.A)); break; }
            }
        t = ImageTexture.CreateFromImage(im);
        _painted[key] = t;
        return t;
    }

    public AtlasTexture Texture(Piece p)
    {
        if (_cache.TryGetValue(p, out var t)) return t;
        t = new AtlasTexture { Atlas = _tex, Region = new Rect2(p.X, p.Y, p.W, p.H) };
        _cache[p] = t;
        return t;
    }

    /// <summary>Facing to (view index, mirrored). West is the side view mirrored.</summary>
    public static (int View, bool Mirror) ViewOf(Facing f) => f switch { Facing.South => (0, false), Facing.North => (1, false), Facing.East => (2, false), _ => (2, true) };
}

/// <summary>A paper-doll figure: one Sprite2D per (plane, layer) of an outfit, restacked each frame from the atlas.
/// The node origin is the feet position (the 32x64 frame sits at (-16,-64)); west mirrors the whole stack.</summary>
public sealed partial class RigActor : Node2D
{
    readonly RigAtlas _rig;
    readonly string _stance;
    readonly Node2D _flip = new();
    readonly List<(string Layer, int Plane, Sprite2D Node)> _sprites = new();
    readonly string _outfit;

    /// <summary>A figure of an outfit (a baked layer list). <paramref name="layers"/> replaces the outfit's layers (the clothing view: the pieces the person actually wears); the outfit then only names the outline and the stance.</summary>
    public RigActor(RigAtlas rig, string outfit, IReadOnlyCollection<string>? layers = null)
    {
        _rig = rig; _outfit = outfit; _stance = rig.OutfitStance[outfit];
        layers ??= rig.Outfits[outfit];
        AddChild(_flip);
        void Add(string layer, int plane)
            => _sprites.Add((layer, plane, MakeSprite()));
        Sprite2D MakeSprite() { var s = new Sprite2D { Centered = false, TextureFilter = CanvasItem.TextureFilterEnum.Nearest, Visible = false }; _flip.AddChild(s); return s; }
        Add("outline." + outfit, 0);
        foreach (var l in rig.Order) if (l.StartsWith("hair_", System.StringComparison.Ordinal) && layers.Contains(l)) Add("outline." + l, 0);     // the ring the hair pushes the silhouette out by
        for (int p = 0; p < 3; p++)
            foreach (var l in rig.Order)
                if (layers.Contains(l)) Add(l, p);
    }

    static Shader? _tintShader;
    /// <summary>Palette swap of the baked layers (plan 2.7): each listed layer is drawn in the luminance of its baked colours times the given tint, so one baked tunic becomes any dye. Layers not listed keep their baked colours.</summary>
    public void Dress(IReadOnlyDictionary<string, Color> tints)
    {
        _tintShader ??= new Shader { Code = "shader_type canvas_item;\nuniform vec4 tint : source_color = vec4(1.0);\nvoid fragment() { vec4 t = texture(TEXTURE, UV); float l = dot(t.rgb, vec3(0.3, 0.59, 0.11)); COLOR = vec4(clamp(l * 2.2 * tint.rgb, 0.0, 1.0), t.a); }" };
        foreach (var (layer, plane, node) in _sprites)
            if (tints.TryGetValue(layer, out var c)) { var m = new ShaderMaterial { Shader = _tintShader }; m.SetShaderParameter("tint", c); node.Material = m; }
    }

    static Shader? _swapShader;
    /// <summary>A person's own hair colour and skin tone (P8-PP-1b): the baked brown hair ramp and fair skin ramp are swapped, colour for colour, for the given ramps (4 colours, dark to light). Colours not in the baked ramp (brows, the eyes) are kept.</summary>
    public void Paint(Color[] hairFrom, Color[] hairTo, Color[] skinFrom, Color[] skinTo)
    {
        _swapShader ??= new Shader { Code = "shader_type canvas_item;\nuniform vec3 s0; uniform vec3 s1; uniform vec3 s2; uniform vec3 s3;\nuniform vec3 d0; uniform vec3 d1; uniform vec3 d2; uniform vec3 d3;\nvoid fragment() { vec4 t = texture(TEXTURE, UV); vec3 c = t.rgb; vec3 o = c;\nif (distance(c, s0) < 0.02) o = d0; else if (distance(c, s1) < 0.02) o = d1; else if (distance(c, s2) < 0.02) o = d2; else if (distance(c, s3) < 0.02) o = d3;\nCOLOR = vec4(o, t.a); }" };
        ShaderMaterial Make(Color[] from, Color[] to)
        {
            var m = new ShaderMaterial { Shader = _swapShader };
            for (int i = 0; i < 4; i++) { m.SetShaderParameter("s" + i, new Vector3(from[i].R, from[i].G, from[i].B)); m.SetShaderParameter("d" + i, new Vector3(to[i].R, to[i].G, to[i].B)); }
            return m;
        }
        ShaderMaterial? hair = hairFrom.Length == 4 && hairTo.Length == 4 ? Make(hairFrom, hairTo) : null, skin = skinFrom.Length == 4 && skinTo.Length == 4 ? Make(skinFrom, skinTo) : null;
        foreach (var (layer, _, node) in _sprites)
        {
            if (layer.StartsWith("hair_", System.StringComparison.Ordinal) && hair != null) node.Material = hair;
            else if (layer == "body" && skin != null) node.Material = skin;
        }
    }

    /// <summary>Paints the figure with a look (see <see cref="Paint(Color[], Color[], Color[], Color[])"/>), by the atlas's ramps.</summary>
    public void Paint(Ravensguard.Sim.People.Appearance.Look look)
    {
        _rig.HairRamps.TryGetValue(look.ColourName, out var h); _rig.SkinRamps.TryGetValue(look.SkinName, out var s);
        Paint(_rig.HairRef, h ?? System.Array.Empty<Color>(), _rig.SkinRef, s ?? System.Array.Empty<Color>());
    }

    readonly record struct Slot(bool Visible, Texture2D? Tex, Vector2 Pos);
    /// <summary>Pixels the whole figure is raised (a rider on a horse's back, a driver on a bench); the node origin stays at the ground.</summary>
    public float Lift { get => -_flip.Position.Y; set => _flip.Position = new Vector2(0, -value); }

    readonly Dictionary<(Facing Facing, string Action, int Frame), Slot[]> _poses = new();
    (Facing, string, int)? _last;

    /// <summary>Sets the figure's pose. Resolved slots are cached per (facing, action, frame), so a steady pose costs a dictionary lookup, and an unchanged one nothing.</summary>
    public void Pose(Facing facing, string action, int frame)
    {
        int n = _rig.Frames.TryGetValue(action, out var c) ? c : 1;
        frame = ((frame % n) + n) % n;
        var key = (facing, action, frame);
        if (_last == key) return;
        _last = key;
        if (!_poses.TryGetValue(key, out var slots)) _poses[key] = slots = Resolve(facing, action, frame);
        var (_, mirror) = RigAtlas.ViewOf(facing);
        _flip.Scale = new Vector2(mirror ? -1 : 1, 1);
        for (int i = 0; i < slots.Length; i++)
        {
            var node = _sprites[i].Node;
            node.Visible = slots[i].Visible;
            if (!slots[i].Visible) continue;
            node.Texture = slots[i].Tex; node.Position = slots[i].Pos;
        }
    }

    Slot[] Resolve(Facing facing, string action, int frame)
    {
        var (view, _) = RigAtlas.ViewOf(facing);
        int ax = _rig.AnchorX[view];
        var res = new Slot[_sprites.Count];
        string? lastLayer = null; RigAtlas.Piece[] pcs = System.Array.Empty<RigAtlas.Piece>();
        for (int i = 0; i < res.Length; i++)
        {
            var (layer, plane, _) = _sprites[i];
            if (layer != lastLayer) { pcs = _rig.Get(layer, view, _stance, action, frame); lastLayer = layer; }
            var piece = pcs.FirstOrDefault(p => p.Plane == plane && p.W > 0);
            res[i] = piece.W == 0 ? new Slot(false, null, default) : new Slot(true, _rig.Texture(piece), new Vector2(piece.Ox - ax, piece.Oy - 64));
        }
        return res;
    }
}

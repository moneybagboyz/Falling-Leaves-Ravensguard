using Ravensguard.Art;
using Ravensguard.Sim.Access;

static string? FindRoot()
{
    var d = new DirectoryInfo(Directory.GetCurrentDirectory());
    while (d != null && !File.Exists(Path.Combine(d.FullName, "Ravensguard.slnx"))) d = d.Parent;
    return d?.FullName;
}

static string? Opt(string[] a, string name)
{
    for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
    return null;
}

if (args.Length == 0 || args[0] is "-h" or "--help")
{
    Console.WriteLine("""
        Ravensguard.Art - sprite baker
          brand    [--out dir]   write the logo (dark, light) and icon PNGs for the store page and press
          bake     [--out art/out] [--out-game dir] [--palette path]   write PNG atlases + index.json (--out-game also copies them to the game's assets/art)
          validate [--palette path]                    check palette use, sizes, outlines (exit 1 on failure)
          preview  [--out art/out/preview.png] [--set v2] [--filter id-prefix,..] [--scale 2] [--width 1500]   contact sheet (--set v2: tileset v2 only)
          scene    [--out dir] [--scale 2]             village-corner composites scene-summer.png / scene-winter.png (season recolour demo)
          rig      [--out art/out] [--out-game dir]    bake the posed paper-doll rig: rig_32x64.png + rig_index.json
          cvd                                          colour-blind check of the faction palette and the UI state colours (CIEDE2000 under protan, deutan and tritan sight; exit 1 on failure; P8-AX-1)
          same     <dirA> <dirB>                      compare two atlas folders: PNGs by decoded pixels, other files by bytes (*.import ignored); exit 1 on any difference
          rig-preview [--out path] [--scale 3] [--outfits soldier,peasant] [--cols idle:0,walk:1,..] [--looks hair[:outfit]|skin]   contact sheet of rig outfits, 4 directions; --looks draws the hair styles x colours or the skin tones
        """);
    return args.Length == 0 ? 2 : 0;
}

if (args[0] == "same")
{
    if (args.Length < 3) { Console.Error.WriteLine("usage: same <dirA> <dirB>"); return 2; }
    // recursive; paths relative to the folder with '/' separators so both sides compare equal on Windows and Linux
    static string[] Files(string d) => !Directory.Exists(d) ? Array.Empty<string>()
        : Directory.GetFiles(d, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(d, f).Replace('\\', '/')).Where(f => !f.EndsWith(".import", StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal).ToArray();
    var fa = Files(args[1]); var fb = Files(args[2]);
    int diffs = 0;
    if (fa.Length == 0 || fb.Length == 0) { Console.Error.WriteLine($"same: nothing to compare ({args[1]}: {fa.Length} files, {args[2]}: {fb.Length} files)"); return 1; }
    foreach (var f in fa.Except(fb)) { Console.WriteLine($"only in {args[1]}: {f}"); diffs++; }
    foreach (var f in fb.Except(fa)) { Console.WriteLine($"only in {args[2]}: {f}"); diffs++; }
    foreach (var f in fa.Intersect(fb))
    {
        string pa = Path.Combine(args[1], f), pb = Path.Combine(args[2], f);
        bool same = f.EndsWith(".png", StringComparison.Ordinal)
            ? Png.ReadPixels(pa) is var x && Png.ReadPixels(pb) is var y && x.W == y.W && x.H == y.H && x.Rgba.AsSpan().SequenceEqual(y.Rgba)
            : File.ReadAllBytes(pa).AsSpan().SequenceEqual(File.ReadAllBytes(pb));
        if (!same) { Console.WriteLine($"differs: {f}"); diffs++; }
    }
    Console.WriteLine(diffs == 0 ? $"same: {fa.Length} files match" : $"{diffs} difference(s)");
    return diffs == 0 ? 0 : 1;
}

if (args[0] == "cvd")
{
    // accessibility 3.3: every pair of faction colours at least 20 apart in CIEDE2000 under normal sight and each dichromacy, every pair also apart by its shape marker, every state colour with an icon
    var cols = FactionPalette.Colours; int bad = 0; double worst = 1000;
    var worstByView = new Dictionary<Cvd, double>();
    for (int i = 0; i < cols.Length; i++)
        for (int j = i + 1; j < cols.Length; j++)
            foreach (var v in ColourVision.Views)
            {
                double de = ColourVision.Distance(cols[i], cols[j], v);
                worst = Math.Min(worst, de); worstByView[v] = Math.Min(worstByView.GetValueOrDefault(v, 1000), de);
                if (de < FactionPalette.MinDeltaE) { Console.Error.WriteLine($"faction {i} and {j}: {de:0.0} under {v} (need {FactionPalette.MinDeltaE})"); bad++; }
            }
    for (int i = 0; i < cols.Length; i++)
        for (int j = i + 1; j < cols.Length; j++)
            if (FactionPalette.Shapes[i] == FactionPalette.Shapes[j]) { Console.Error.WriteLine($"faction {i} and {j} share the shape {FactionPalette.Shapes[i]}"); bad++; }
    foreach (var s in FactionPalette.States) if (string.IsNullOrEmpty(s.Icon)) { Console.Error.WriteLine($"state colour {s.Id} has no icon"); bad++; }
    Console.WriteLine($"cvd: {cols.Length} factions, {cols.Length * (cols.Length - 1) / 2} pairs; smallest distance {worst:0.0} (pass mark {FactionPalette.MinDeltaE}); by view: {string.Join(", ", worstByView.Select(kv => $"{kv.Key} {kv.Value:0.0}"))}");
    foreach (var s in FactionPalette.States)
        Console.WriteLine($"  state {s.Id,-8} #{s.Rgb:X6} icon {s.Icon,-10} against the backdrop: " + string.Join(", ", ColourVision.Views.Select(v => $"{v} {ColourVision.Distance(s.Rgb, 0x141118, v):0}")));
    Console.WriteLine(bad == 0 ? "cvd: ok" : $"cvd: {bad} failure(s)");
    return bad == 0 ? 0 : 1;
}

var root = FindRoot() ?? Directory.GetCurrentDirectory();
var palPath = Opt(args, "--palette") ?? Path.Combine(root, "art", "palette.jsonc");
if (!File.Exists(palPath)) { Console.Error.WriteLine($"palette not found: {palPath}"); return 2; }
var pal = Palette.Load(palPath);
if (args[0] is "rig" or "rig-preview")
{
    var rb = new Ravensguard.Art.Rig.RigBake(pal);
    var rerrs = rb.Validate();
    foreach (var e in rerrs) Console.Error.WriteLine("FAIL " + e);
    Console.WriteLine($"rig: {rb.Warnings.Count} frame(s) touch the 32x64 frame edge (combat/fall reach), see README");
    if (rerrs.Count > 0 && args[0] == "rig") return 1;
    if (args[0] == "rig")
    {
        var od = Path.GetFullPath(Opt(args, "--out") ?? Path.Combine(root, "art", "out"), Directory.GetCurrentDirectory());
        rb.Write(od);
        Console.WriteLine($"baked rig ({rb.Sprites.Count} layer frames) to {od}");
        if (Opt(args, "--out-game") is { } og)
        {
            var gd = Path.GetFullPath(og, Directory.GetCurrentDirectory());
            Directory.CreateDirectory(gd);
            foreach (var f in new[] { "rig_32x64.png", "rig_index.json" }) File.Copy(Path.Combine(od, f), Path.Combine(gd, f), true);
            Console.WriteLine($"copied rig atlas to {gd}");
        }
        return 0;
    }
    var scale = int.Parse(Opt(args, "--scale") ?? "3");
    if (Opt(args, "--looks") is { } looks)
    {
        // --looks hair[:outfit] | skin: the 6 hair styles x 8 colours on one body, or the 5 skin tones (P8-PP-1b)
        var lp = Path.GetFullPath(Opt(args, "--out") ?? Path.Combine(root, "art", "out", "looks.png"), Directory.GetCurrentDirectory());
        Directory.CreateDirectory(Path.GetDirectoryName(lp)!);
        var lq = looks.Split(':');
        Png.Write(lp, lq[0] == "skin" ? rb.SkinSheet(scale) : rb.HairSheet(lq.Length > 1 ? lq[1] : "peasant", scale));
        Console.WriteLine($"wrote {lp}");
        return 0;
    }
    var ids = (Opt(args, "--outfits") ?? "soldier,peasant").Split(',');
    var rec = new Dictionary<string, (string, string)[]> { ["peasant"] = new[] { ("green", "red") }, ["traveller"] = new[] { ("green", "brown") } };
    var op = Path.GetFullPath(Opt(args, "--out") ?? Path.Combine(root, "art", "out", "rig.png"), Directory.GetCurrentDirectory());
    Directory.CreateDirectory(Path.GetDirectoryName(op)!);
    Png.Write(op, rb.Sheet(ids, scale, rec, Opt(args, "--cols")));
    Console.WriteLine($"wrote {op}");
    return 0;
}
var defs = Catalog.Build(pal);
// Duplicate ids must surface as a validator error, not an ArgumentException from ToDictionary: keep the first build per id.
var cache = new Dictionary<string, PixelBuffer>();
foreach (var d in defs) if (!cache.ContainsKey(d.Id)) cache[d.Id] = d.Build();

string Rel(string? p, string def) => Path.GetFullPath(p ?? def, Directory.GetCurrentDirectory());

switch (args[0])
{
    case "validate":
    {
        var errs = Validator.Validate(defs, pal, cache);
        foreach (var e in errs) Console.Error.WriteLine("FAIL " + e);
        var rerr = new Ravensguard.Art.Rig.RigBake(pal).Validate();
        foreach (var e in rerr) Console.Error.WriteLine("FAIL " + e);
        errs.AddRange(rerr);
        Console.WriteLine(errs.Count == 0 ? $"OK: {defs.Count} sprites + rig valid ({pal.Colors.Count} palette colours)" : $"{errs.Count} problem(s) in {defs.Count} sprites and rig");
        return errs.Count == 0 ? 0 : 1;
    }
    case "bake":
    {
        var errs = Validator.Validate(defs, pal, cache);
        if (errs.Count > 0) { foreach (var e in errs) Console.Error.WriteLine("FAIL " + e); return 1; }
        var outDir = Rel(Opt(args, "--out"), Path.Combine(root, "art", "out"));
        Atlas.Bake(defs, pal, outDir, cache);
        Console.WriteLine($"baked {defs.Count} sprites to {outDir}");
        if (Opt(args, "--out-game") is { } og)
        {
            var gd = Rel(og, ".");
            Directory.CreateDirectory(gd);
            foreach (var atlas in defs.Select(d => d.Atlas).Distinct()) File.Copy(Path.Combine(outDir, atlas + ".png"), Path.Combine(gd, atlas + ".png"), true);
            foreach (var f in new[] { "index.json", "season_ramps.json", "season_ramps.png" }) File.Copy(Path.Combine(outDir, f), Path.Combine(gd, f), true);
            Console.WriteLine($"copied sprite atlases + index.json to {gd}");
            // P8-PP-1g: the window and app icon (project.godot config/icon), baked with the sprites so the committed copy is checked with them
            Directory.CreateDirectory(Path.Combine(gd, "brand"));
            Png.Write(Path.Combine(gd, "brand", "icon_32.png"), cache["logo.icon.dark"]);
        }
        return 0;
    }
    case "brand":
    {
        // P8-PP-1g: the logo files for the store page and press (docs/release): the wordmark on dark and on light and the 32 x 32 icon, each with a 4x copy
        var dir = Rel(Opt(args, "--out"), Path.Combine(root, "art", "out", "brand"));
        Directory.CreateDirectory(dir);
        foreach (var (id, file, k) in new[] { ("logo.dark", "logo_dark.png", 1), ("logo.light", "logo_light.png", 1), ("logo.icon.dark", "icon_dark_32.png", 1), ("logo.icon.light", "icon_light_32.png", 1), ("logo.icon.dark", "icon_dark_128.png", 4), ("logo.icon.light", "icon_light_128.png", 4) })
            Png.Write(Path.Combine(dir, file), k == 1 ? cache[id] : cache[id].Scaled(k));
        Console.WriteLine($"wrote the logo files to {dir}");
        return 0;
    }
    case "preview":
    {
        var outPath = Rel(Opt(args, "--out"), Path.Combine(root, "art", "out", "preview.png"));
        var shown = defs;
        if (Opt(args, "--set") == "v2") shown = defs.Where(d => CatalogV2.Atlases.Contains(d.Atlas)).ToList();
        if (Opt(args, "--filter") is { } flt) { var pre = flt.Split(','); shown = shown.Where(d => pre.Any(p => d.Id.StartsWith(p))).ToList(); }
        Png.Write(outPath, Preview.Compose(shown, cache, int.Parse(Opt(args, "--scale") ?? "2"), int.Parse(Opt(args, "--width") ?? "1500")));
        Console.WriteLine($"wrote {outPath}");
        return 0;
    }
    case "scene":
    {
        var errs = Validator.Validate(defs, pal, cache);
        if (errs.Count > 0) { foreach (var e in errs) Console.Error.WriteLine("FAIL " + e); return 1; }
        var dir = Rel(Opt(args, "--out"), Path.Combine(root, "art", "out"));
        Scene.Write(pal, cache, dir, int.Parse(Opt(args, "--scale") ?? "2"));
        Console.WriteLine($"wrote scene-summer/autumn/winter.png to {dir}");
        return 0;
    }
    default:
        Console.Error.WriteLine($"unknown command '{args[0]}'");
        return 2;
}

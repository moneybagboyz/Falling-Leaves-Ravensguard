using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Ravensguard.Content;
using Ravensguard.Sim.Clothing;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Live;
using Ravensguard.Sim.People;

namespace Ravensguard.Game.World;

/// <summary>
/// The street view's side of the clothing and exposure model (docs/specs/phase3/clothing-warmth-exposure.md): the <see cref="ClothingBook"/> the people bridge and the hero share, the weather turned
/// into an <see cref="ExposureEnv"/>, the hero's body stepped once a game minute, and the text of the HUD condition line. Holds no state of its own beyond the book.
/// </summary>
public sealed class ClothingFeed
{
    /// <summary>The hero's id in the book: a person id in the wardrobe's own region, which no world person has.</summary>
    public static readonly EntityId HeroId = EntityId.MakeIn(IdKind.Person, ClothingBook.WardrobeRegion, 1);

    public ClothingBook Book { get; }
    public Tracked? Hero { get; private set; }

    public ClothingFeed(ContentDatabase db) { Book = new ClothingBook(db); }

    /// <summary>Weather and place as the body model reads them (centi-degrees, cm/s, tenths of mm an hour).</summary>
    public static ExposureEnv EnvOf(in WeatherView w) => new((int)MathF.Round(w.TempC * 100f), (int)MathF.Round(w.WindMps * 100f), (int)MathF.Round(w.Mm * 10f), w.Snowing, w.Sunny);

    /// <summary>The ambient answer the people bridge asks once a game minute per person: the open-air weather at the continent millimetre position, at the minute's own second.</summary>
    public Func<long, long, long, ExposureEnv> Ambient(WeatherFeed feed, long originXM, long originYM)
        => (sec, xMm, yMm) => EnvOf(feed.Raw(sec, (int)(xMm / 1000 - originXM), (int)(yMm / 1000 - originYM)));

    /// <summary>Dresses the hero from the wardrobe of their origin's class (a minor heir like gentry, a peddler like a burgher) the first time it is called.</summary>
    /// <param name="fromInventory">True when the hero's clothes are the world's item rows (trade spec 3.2): they are put on with <see cref="DressHero"/>, not drawn from the wardrobe.</param>
    public Tracked EnsureHero(Ravensguard.Sim.Characters.HeroRecord hero, long gameSec, bool fromInventory = false)
    {
        if (Hero != null) return Hero;
        var cls = Ravensguard.Sim.Inventory.HeroOutfit.ClassOf(hero.Origin);
        Hero = Book.Track(HeroId, hero.Female ? Sex.Female : Sex.Male, cls, Occupation.None, hero.Attribute(Ravensguard.Sim.Characters.HeroAttr.Toughness), (ulong)hero.Name.GetHashCode() ^ 0x48455230UL, gameSec, dress: !fromInventory);
        return Hero;
    }

    string _dressedKey = "";

    /// <summary>
    /// Puts on the hero exactly what the inventory says is worn (shape, material, condition), when that changed: the warmth model's copies of the hero's worn item rows. Garments it does not
    /// know (a weapon, a container) are skipped; pieces that do not stack are left off, inner layers first.
    /// </summary>
    public void DressHero(IReadOnlyList<(string Shape, string Material, int Cond)> worn)
    {
        if (Hero == null) return;
        string key = string.Join(";", worn.Select(w => $"{w.Shape}/{w.Material}/{w.Cond}"));
        if (key == _dressedKey) return;
        _dressedKey = key;
        foreach (var it in Hero.Worn.ToArray()) { Book.Remove(Hero, it); Book.Items.Free(it); }
        foreach (var (shape, material, cond) in worn.OrderBy(w => Book.Garments.TryGetValue(w.Shape, out var g) ? (int)g.Layer * 100 + g.Order : 999))
        {
            if (!Book.Garments.TryGetValue(shape, out var g) || !g.Wearable) continue;
            var id = Book.Create(g, material.Length > 0 ? material : g.DefaultMaterial ?? "wool", HeroId, cond, 0, Hero.SizeCm3);
            if (Book.CannotWear(Hero, id) == null) Book.Wear(Hero, id); else Book.Items.Free(id);
        }
    }

    /// <summary>Steps the hero's body to <paramref name="gameSec"/>'s minute (a no-op within a minute).</summary>
    public void StepHero(long gameSec, in WeatherView w, bool indoors, bool fire, Activity act, bool inBed = false)
    {
        if (Hero == null) return;
        long minute = gameSec / 60;
        if (Hero.LastMinute == minute) return;
        var env = EnvOf(w) with { Roofed = indoors, Fire = fire, InBed = inBed };
        Book.StepTo(Hero, minute, env, act);
    }

    /// <summary>The HUD's condition line for the hero, or empty when all is well (spec 6: a chill is announced hours before it matters).</summary>
    public string HudLine()
    {
        var t = Hero; if (t == null) return "";
        var r = t.Last; string core = $"{t.CoreCenti / 100.0:0.0} °C";
        string clo = L.F("HUD_WARMTH", $"{r.IEffCloX100 / 100.0:0.00}", $"{r.IReqCloX100 / 100.0:0.00}");
        switch (t.State)
        {
            case BodyState.Normal:
                if (r.ColdStressPm > 300)
                {
                    int m = Book.MinutesTo(t, Book.Tuning.Def.ChilledCc);
                    return m > 0 ? L.F("HUD_COLD_SOON", Hours(m), clo) : L.F("HUD_COLD", clo);
                }
                if (r.HeatStressPm > 300) return L.F("HUD_HOT", clo);
                if (r.WetAvgPm > 400) return L.T("HUD_WET");
                return "";
            case BodyState.Chilled: return L.F("HUD_CHILLED", core, clo);
            case BodyState.Moderate: return L.F("HUD_COLD_MODERATE", core);
            case BodyState.Severe: case BodyState.Lethal: return t.Collapsed ? L.F("HUD_HYPO_OUT", core) : L.F("HUD_HYPO", core);
            case BodyState.Warm: return L.F("HUD_WARM", core);
            case BodyState.Exhausted: return L.F("HUD_HEAT_EXH", core);
            default: return L.F("HUD_HEATSTROKE", core);
        }
    }

    static string Hours(int minutes) => minutes >= 90 ? L.F("HUD_HOURS", $"{minutes / 60.0:0.0}") : L.F("HUD_MINUTES", minutes);

    // ------------------------------------------------------------------ what a person looks like

    /// <summary>The rig layers a person's worn clothes draw (a cloak or hood only if one is worn), their tints, and which baked outline to draw with.</summary>
    public readonly record struct Look(string Outfit, string[] Layers, Dictionary<string, Color> Tints, string Key);

    static readonly string[] BaseLayers = ["body", "hose", "linen", "tunic"], DressLayers = ["body", "hose", "linen", "dress"];

    /// <summary>
    /// The look of a person from what they wear: the base layers of a peasant (body, hose, shirt, tunic), plus the cloak, hood or gambeson layers of the pieces actually worn, each tinted by the piece's dye or,
    /// undyed, by its material. The outline is the traveller's when a cloak is worn (its silhouette is bigger), else the peasant's. A person with no clothes record gets the plain peasant.
    /// </summary>
    public Look LookOf(Tracked? t, Occupation occ, bool female = false)
    {
        if (occ == Occupation.Guard) return new Look("spearman", [], new(), "spearman");
        var layers = new List<string>(female ? DressLayers : BaseLayers); var tints = new Dictionary<string, Color>(); var key = new System.Text.StringBuilder();
        bool cloak = false;
        if (t != null)
        {
            foreach (var w in t.Worn)
            {
                var g = Book.GarmentOf(w); if (g.RigLayer == "") continue;
                string rl = female && g.RigLayer == "tunic" ? "dress" : g.RigLayer;                     // a woman's tunic is drawn as a dress
                ref var row = ref Book.Items.Get(w); var ex = Book.ExtraOf(w);
                string mat = Book.Items.Component(row.ComponentStart).Material;
                if (!layers.Contains(rl)) layers.Add(rl);
                if (rl == "cloak") cloak = true;
                if (g.RigLayer == "linen") { key.Append(g.Id).Append(','); continue; }                  // the shirt keeps its baked linen
                var c = ex.Dye != 0 ? FromRgb(ex.Dye) : MaterialColour(mat);
                // a piece of the same rig layer over another (a gambeson over a tunic): the outer wins the colour; a threadbare piece is drawn paler
                if (rl != "gambeson" || !tints.ContainsKey("gambeson")) tints[rl] = row.ConditionPermille < 400 ? c.Lerp(new Color(0.55f, 0.52f, 0.48f), 0.35f) : c;
                key.Append(g.Id).Append(ex.Dye).Append(row.ConditionPermille < 400 ? 'x' : '.').Append(',');
            }
        }
        if (!tints.ContainsKey("hose")) tints["hose"] = new Color(0.32f, 0.27f, 0.22f);
        if (female) key.Append('F');
        return new Look(female ? (cloak ? "woman_traveller" : "woman") : cloak ? "traveller" : "peasant", [.. layers], tints, key.ToString());
    }

    static Color FromRgb(uint rgb) => new(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);

    /// <summary>The colour of an undyed piece by its material: bleached linen, grey-brown wool, brown leather and fur.</summary>
    static Color MaterialColour(string material) => material switch
    {
        "linen" => new Color(0.86f, 0.80f, 0.68f), "wool" => new Color(0.58f, 0.50f, 0.40f), "leather" => new Color(0.46f, 0.32f, 0.21f), "fur" => new Color(0.52f, 0.40f, 0.30f), _ => new Color(0.6f, 0.6f, 0.6f),
    };
}

using Godot;
using Ravensguard.Sim.Combat.Melee2;

namespace Ravensguard.Game.World;

/// <summary>
/// The bestiary's own art (style sheet v2, baked as <c>monster.*</c> sprites): the draugr, cave beast, bog-thing, barghest and lindworm, drawn on their own bodies instead of the human rig or a disc.
/// Each has a front view (facing the viewer) and a side view facing east that is mirrored for west; the sim has one body per creature, so the lindworm is drawn as its stretched or its coiled sprite by state
/// (the page's six chained segments are baked into those two). The barghest's eyes flare at night (the fear shock). The mountain troll has no art yet and keeps the old disc.
/// </summary>
public static class MonsterSprites
{
    /// <summary>One creature: sprite ids and, per sprite, the row that stands on the ground and the column that is the centre (the page's own anchors).</summary>
    readonly record struct Def(string Front, string Side, int FrontFoot, int SideFoot, int FrontCx, int SideCx, int ShadowPx);

    static readonly System.Collections.Generic.Dictionary<string, Def> Defs = new()
    {
        ["draugr"] = new("monster.draugr.front", "monster.draugr.side", 59, 59, 16, 16, 9),
        ["cave_beast"] = new("monster.cave_beast.front", "monster.cave_beast.side", 60, 60, 32, 52, 26),
        ["bog_thing"] = new("monster.bog_thing.front", "monster.bog_thing.side", 59, 59, 16, 22, 11),
        ["barghest"] = new("monster.barghest.front", "monster.barghest.side", 61, 61, 32, 32, 18),
    };

    const string Stretch = "monster.lindworm.stretch", Coil = "monster.lindworm.coil";

    /// <summary>Does this body plan have monster art?</summary>
    public static bool Has(string planId) => Defs.ContainsKey(planId) || planId == "lindworm";

    /// <summary>The lindworm lies coiled when it rests, waits or holds someone, and stretches out to move and strike.</summary>
    public static bool Coiled(Fighter f, bool holding) => (f.Act is FAct.Idle or FAct.Block or FAct.Recover or FAct.Stagger && f.LastMoveMm <= 0) || holding;

    /// <summary>Shadow half-width in sprite pixels.</summary>
    public static int ShadowPx(string planId, bool coiled) => planId == "lindworm" ? (coiled ? 46 : 90) : Defs[planId].ShadowPx;

    /// <summary>The height of the sprite above the ground row, in sprite pixels (where a nameplate goes).</summary>
    public static int Height(string planId, bool coiled) => planId switch { "lindworm" => coiled ? 130 : 60, "cave_beast" => 56, "barghest" => 56, _ => 64 };

    /// <summary>
    /// Draws the creature standing at <paramref name="pos"/> (its feet), <paramref name="z"/> screen pixels per sprite pixel, facing (fx, fy) (the sim's facing: +x east, +y south = toward the viewer).
    /// A creature facing north is drawn from the front, as there is no back view. A creature down or dead lies on its side.
    /// </summary>
    public static void Draw(CanvasItem ci, string planId, Vector2 pos, float z, int fx, int fy, bool night, bool coiled, bool lying, Color tint)
    {
        var art = ArtAtlas.Shared;
        string id; int foot, cx; bool mirror = fx < 0;
        if (planId == "lindworm")
        {
            id = coiled ? Coil : Stretch; foot = coiled ? 138 : 57; cx = coiled ? 84 : 196;
        }
        else
        {
            var d = Defs[planId];
            bool side = System.Math.Abs(fx) >= System.Math.Abs(fy);
            string baseId = side ? d.Side : d.Front;
            id = planId == "barghest" && night ? baseId + "_night" : baseId;
            foot = side ? d.SideFoot : d.FrontFoot; cx = side ? d.SideCx : d.FrontCx;
            if (!side) mirror = false;
        }
        if (!art.Has(id)) return;
        var r = art.Get(id);
        float ang = lying && planId != "lindworm" ? (mirror ? -Mathf.Pi / 2 : Mathf.Pi / 2) : 0;
        ci.DrawSetTransform(pos, ang, new Vector2(mirror ? -1 : 1, 1));
        ci.DrawTextureRect(art.Texture(id), new Rect2(-cx * z, -foot * z, r.W * z, r.H * z), false, tint);
        ci.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
}

using System;
using Godot;

namespace Ravensguard.Game.World.Combat;

public enum WarKind { Wagon, Chariot, Cheval, Ladder, Tower }

/// <summary>
/// One war machine to draw (P8-PP-1g), in the fight's plane: where it stands (mm), the way it faces (a byte of a full turn, east 0, the fight's y running down the screen), the side it is on and what state it is in. <paramref name="State"/> is
/// boards up (1) or down (0) for a wagon, the ladder's frame (0 raised, 1 pushed off, 2 falling, 3 down), the drawbridge down (1) or up (0) for a tower. <paramref name="Roll"/> is how far the machine has rolled, in wheel frames (the wheels turn
/// while it moves). The sim's layers are read into these each frame; a demo can make them by hand.
/// </summary>
public readonly record struct WarProp(WarKind Kind, int XMm, int YMm, int Facing, int Team, int State = 0, int Roll = 0, bool Mirror = false);

/// <summary>
/// Draws the approved war art (the <c>war.*</c> sprites of the art atlas, 32 px a metre) in the fight's view: the war wagon with its boards down or up (side or end view by the way it lies, a faction palette swap per side), the chariot at one of eight
/// facings with its wheel frame, the cheval-de-frise, the siege ladder's four frames and the tower with its drawbridge. Holds no state.
/// </summary>
public static class WarArt
{
    /// <summary>Art pixels to a metre (the sprites are drawn at 32 px a metre).</summary>
    public const float PxPerM = 32f;
    // anchors: the pixel of each sprite that sits on the prop's ground point
    static readonly Vector2 WagonFoot = new(54, 67), EndFoot = new(24, 67), TowerFoot = new(78, 202), LadderFoot = new(130, 130), ChevalFoot = new(16, 26);
    static readonly Vector2 ChariotFoot = new(68, 86);

    /// <summary>The faction row of a side: the hero's side is Ravensguard red, the first other side House Vell blue, any further one Ashby green.</summary>
    public static string Faction(int team, int heroTeam) => team == heroTeam ? "red" : team <= 1 ? "blue" : "green";

    /// <summary>The chariot facing (0 east, then counter-clockwise on the screen) of a heading byte; the fight's y runs down, so a quarter turn (64) is south.</summary>
    public static int ChariotFacing(int facing) => (((int)Math.Round(-(facing & 255) * 360.0 / 256 / 45) % 8) + 8) % 8;

    static readonly string[] Dir8 = { "e", "ne", "n", "nw", "w", "sw", "s", "se" };

    /// <summary>The sprite id of a chariot at a heading byte and wheel frame.</summary>
    public static string ChariotId(int facing, string faction, int frame) => $"war.chariot.{faction}.{Dir8[ChariotFacing(facing)]}.{((frame % 4) + 4) % 4}";

    /// <summary>Where the art's anchors are: the pixel of each sprite that stands on the machine's ground point.</summary>
    public static Vector2 ChariotAnchor => ChariotFoot;
    public static Vector2 WagonAnchor(bool end) => end ? EndFoot : WagonFoot;

    /// <summary>The sprite id of a wagon: side or end by which way its length lies, with the faction row and the wheel frame; and whether it is drawn mirrored (the art's tongue points west).</summary>
    public static (string Id, bool Mirror, Vector2 Foot) WagonSprite(WarProp p, string faction, ArtAtlas art)
    {
        double a = (p.Facing & 255) * Math.Tau / 256; double hx = Math.Cos(a), hy = Math.Sin(a);
        bool side = Math.Abs(hx) >= Math.Abs(hy);
        if (!side) return ($"war.wagon_end.{faction}", false, EndFoot);
        string id = p.State != 0 ? $"war.wagon.up.{faction}" : $"war.wagon.down.{faction}.{((p.Roll % 4) + 4) % 4}";
        return (art.Has(id) ? id : $"war.wagon.up.{faction}", hx > 0, WagonFoot);
    }

    /// <summary>Draws one prop at the screen point of its ground position; <paramref name="scale"/> is screen pixels per art pixel.</summary>
    public static void Draw(CanvasItem ci, ArtAtlas art, WarProp p, Vector2 at, float scale, string faction)
    {
        string id; Vector2 foot; bool mirror = p.Mirror;
        switch (p.Kind)
        {
            case WarKind.Wagon: (id, mirror, foot) = WagonSprite(p, faction, art); break;
            case WarKind.Chariot: id = ChariotId(p.Facing, faction, p.Roll); foot = ChariotFoot; break;
            case WarKind.Cheval: id = "war.cheval"; foot = ChevalFoot; break;
            case WarKind.Ladder: id = $"war.ladder.{Math.Clamp(p.State, 0, 3)}"; foot = LadderFoot; break;
            default: id = p.State != 0 ? "war.tower.down" : "war.tower.up"; foot = TowerFoot; mirror = Math.Cos((p.Facing & 255) * Math.Tau / 256) < 0; break;
        }
        if (!art.Has(id)) return;
        var r = art.Get(id);
        var tex = art.Texture(id);
        if (p.Kind == WarKind.Ladder) mirror = p.Mirror;
        float w = r.W * scale, h = r.H * scale;
        var origin = at - foot * scale;
        if (mirror)
        {
            ci.DrawSetTransform(at, 0, new Vector2(-1, 1));
            ci.DrawTextureRect(tex, new Rect2(-foot.X * scale, -foot.Y * scale, w, h), false);
            ci.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        }
        else ci.DrawTextureRect(tex, new Rect2(origin, new Vector2(w, h)), false);
    }

    /// <summary>The ground shadow of a machine: a flattened dark ellipse about its foot, as wide as the machine.</summary>
    public static void Shadow(CanvasItem ci, Vector2 at, float widthPx)
    {
        ci.DrawSetTransform(at, 0, new Vector2(1, 0.22f));
        ci.DrawCircle(Vector2.Zero, widthPx * 0.5f, new Color(0, 0, 0, 0.3f));
        ci.DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
}

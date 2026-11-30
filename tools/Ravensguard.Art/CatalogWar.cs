using Ravensguard.Art.Sprites;

namespace Ravensguard.Art;

/// <summary>
/// P8-PP-1g: the approved v2 war art, roofs and logo (concept page <c>ravensguard-v2.html</c>), each in atlases of its own. Ids:
/// <c>war.wagon.down.&lt;faction&gt;.&lt;0-3&gt;</c> (boards down, four wheel frames), <c>war.wagon.up.&lt;faction&gt;</c>, <c>war.wagon_end.&lt;faction&gt;</c>, <c>war.chariot.&lt;faction&gt;.&lt;facing&gt;.&lt;0-3&gt;</c> (facing e ne n nw w sw s se),
/// <c>war.cheval</c>, <c>war.ladder.&lt;0-3&gt;</c> (raised, pushed off, falling, down), <c>war.tower.up</c> / <c>war.tower.down</c>; factions red, blue, green.
/// <c>roofset.&lt;mat&gt;.&lt;row&gt;.&lt;col&gt;</c> (the 32 px tile sets), <c>field.roofv2.&lt;mat&gt;.&lt;part&gt;.&lt;0-3&gt;</c> (8 px cells of the far renderer), <c>house.field.&lt;mat&gt;</c>, <c>house.command.&lt;mat&gt;</c>;
/// <c>logo.dark</c>, <c>logo.light</c> (720 x 176 on their ground), <c>logo.dark.clear</c>, <c>logo.light.clear</c> (no ground), <c>logo.icon.dark</c>, <c>logo.icon.light</c> (32 x 32).
/// </summary>
public static class CatalogWar
{
    public static void Add(List<SpriteDef> l, Palette pal)
    {
        var war = new War(pal); var chariot = new Chariot(pal); var roofs = new Roofs2(pal); var logo = new Logo(pal);

        void Obj(string id, string atlas, int w, int h, Func<PixelBuffer> f) => l.Add(new SpriteDef(id, SpriteKind.Object, atlas, "war", w, h, f));
        PixelBuffer Faction(PixelBuffer red, string f) => f == "red" ? red : red.Recolor(war.Swap(f));

        foreach (var f in War.Factions)
        {
            var ff = f;
            for (int k = 0; k < War.WheelFrames; k++) { int kk = k; Obj($"war.wagon.down.{ff}.{kk}", "war_wagon", War.WagonW, War.WagonH, () => Faction(war.WagonSide(false, kk * Math.PI / 16), ff)); }
            Obj($"war.wagon.up.{ff}", "war_wagon", War.WagonW, War.WagonH, () => Faction(war.WagonSide(true, .3), ff));
            Obj($"war.wagon_end.{ff}", "war_wagon", War.EndW, War.EndH, () => Faction(war.WagonEnd(), ff));
        }
        // a cheval-de-frise is one metre wide and chains edge to edge: its stakes and beam reach the tile's edge, so it takes no outline rule
        l.Add(new SpriteDef("war.cheval", SpriteKind.Overlay, "war_wagon", "war", 32, 32, war.Cheval));

        foreach (var f in War.Factions)
            for (int q = 0; q < Chariot.Facings; q++)
                for (int k = 0; k < Chariot.Frames; k++)
                {
                    var ff = f; int qq = q, kk = k;
                    Obj($"war.chariot.{ff}.{Chariot.FacingNames[qq]}.{kk}", "war_chariot", Chariot.W, Chariot.H, () => Faction(chariot.Frame(qq, kk), ff));
                }

        // the ladder sheets carry loose motion marks and dust that are not outlined, so they take no outline rule (the ladder itself is outlined)
        for (int i = 0; i < War.LadderFrames.Length; i++) { int ii = i; l.Add(new SpriteDef($"war.ladder.{ii}", SpriteKind.Overlay, "war_big", "war", War.LadderW, War.LadderH, () => war.Ladder(ii))); }
        Obj("war.tower.up", "war_big", War.TowerW, War.TowerH, () => war.Tower(false));
        Obj("war.tower.down", "war_big", War.TowerW, War.TowerH, () => war.Tower(true));

        // ---- roofs
        for (int mi = 0; mi < Roofs2.Mats.Length; mi++)
        {
            var mat = Roofs2.Mats[mi];
            for (int r = 0; r < Roofs2.SetRows.Length; r++)
                for (int c = 0; c < Roofs2.SetCols.Length; c++)
                {
                    int rr = r, cc = c;
                    l.Add(new SpriteDef($"roofset.{mat}.{Roofs2.SetRows[r]}.{Roofs2.SetCols[c]}", SpriteKind.Terrain, "roofset_32", "roofset." + mat, 32, 32, () => roofs.SetTile(mat, rr, cc, Roofs2.SetSeed(mat))));
                }
            foreach (var part in Roofs2.CellParts)
                for (int v = 0; v < Roofs2.CellVariants; v++)
                {
                    var pp = part; int vv = v;
                    l.Add(new SpriteDef($"field.roofv2.{mat}.{part}.{v}", SpriteKind.Terrain, "roof_cells_8", "roofcell", 8, 8, () => roofs.Cell(mat, pp, vv)));
                }
            var (fw, fh) = Roofs2.FieldSize(mat); int seed = 3 + mi * 3, cseed = 2 + mi;
            l.Add(new SpriteDef($"house.field.{mat}", SpriteKind.Overlay, "roof_houses", "house", fw, fh, () => roofs.FieldHouse(mat, seed)));
            l.Add(new SpriteDef($"house.command.{mat}", SpriteKind.Overlay, "roof_houses", "house", Roofs2.CommandW, Roofs2.CommandH, () => roofs.CommandHouses(mat, cseed)));
        }

        // ---- logo
        void Lg(string id, int w, int h, Func<PixelBuffer> f) => l.Add(new SpriteDef(id, SpriteKind.Overlay, "logo", "logo", w, h, f));
        Lg("logo.dark", Logo.W, Logo.H, () => logo.Lockup(true, true));
        Lg("logo.light", Logo.W, Logo.H, () => logo.Lockup(false, true));
        Lg("logo.dark.clear", Logo.W, Logo.H, () => logo.Lockup(true, false));
        Lg("logo.light.clear", Logo.W, Logo.H, () => logo.Lockup(false, false));
        Lg("logo.icon.dark", Logo.IconSize, Logo.IconSize, () => logo.Icon(true));
        Lg("logo.icon.light", Logo.IconSize, Logo.IconSize, () => logo.Icon(false));
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Ravensguard.Game.UI;
using Ravensguard.Sim.Construction;

namespace Ravensguard.Game.World;

/// <summary>
/// Build mode's Q verbs and E on a ghost (P8-PP-2, presentation polish 2.2). Q opens a menu of what can be done at the cell under the cursor (on a ghost: work on it by hand, take it off, its site; on bare ground:
/// the plan library, roof over the room, take down, save a rectangle), so none of build mode's verbs depends on remembering a key. E on a ghost starts the hero's own hands on it (the "work by hand" of the site
/// panel); off a ghost it says so. Both keys are Build actions (<c>build.verbs</c>, <c>build.act</c>), shown on the controls overlay's Build page with the World keys build mode keeps.
/// </summary>
public partial class StreetView
{
    /// <summary>The ghost on the cell under the build cursor at the level in view, if any.</summary>
    GhostView? GhostAtCursor()
    {
        if (Runtime?.State.Construction?.View is not { } v) return null;
        var (x, y) = _bCursor; int z = _viewZ;
        return v.Ghosts.Where(g => g.X == x && g.Y == y && g.Z == z).OrderBy(g => g.Id).Cast<GhostView?>().FirstOrDefault();
    }

    /// <summary>Q in build mode.</summary>
    void BuildVerbsMenu()
    {
        if (_router == null) return;
        var v = new List<QMenu.Verb>();
        var g = GhostAtCursor();
        long now = HeroNow(); var (cx, cy) = _bCursor; int z = _viewZ;
        if (g is { } gh)
        {
            v.Add(new(L.F("pp_bq_head_ghost", gh.Piece.Replace('_', ' ')), () => { }, Heading: true));
            v.Add(new(L.T("pp_bq_work"), () => BuildAct(), null));
            v.Add(new(L.T("pp_bq_remove"), () => IssueBuild(ConstructionDesk.RemoveRect(cx, cy, cx, cy, z, now))));
            v.Add(new(L.T("pp_bq_site"), () => OpenSitePanel()));
        }
        else
        {
            v.Add(new(L.T("pp_bq_head_here"), () => { }, Heading: true));
            v.Add(new(L.T("pp_bq_roof"), RoofOverCursor));
            v.Add(new(L.T("pp_bq_takedown"), () => { _bTool = BTool.TakeDown; _bFrom = null; RefreshPalette(); }));
            v.Add(new(L.T("pp_bq_site"), () => OpenSitePanel()));
        }
        v.Add(new(L.T("pp_bq_head_build"), () => { }, Heading: true));
        v.Add(new(L.T("pp_bq_plans"), OpenPlanLibrary));
        v.Add(new(L.T("pp_bq_save"), () => { _bTool = BTool.SaveRect; _bFrom = null; RefreshPalette(); }));
        v.Add(new(L.T("pp_bq_undo"), () => IssueBuild(ConstructionDesk.Undo(now))));
        _router.Push(new QMenu(_router, L.T("pp_bq_title"), v));
    }

    /// <summary>E in build mode: the hero's own hands on the ghost under the cursor (the "work by hand" of the site panel); off a ghost, a word saying so.</summary>
    void BuildAct()
    {
        if (GhostAtCursor() == null) { _router?.ShowToast(L.T("pp_bact_none"), 3f); return; }
        _handWork = true; _handFrom = HeroNow(); _handAt = HeroNow();
        _router?.ShowToast(L.T("BUILD_HAND_ON"), 3f);
        RefreshPalette();
    }
}

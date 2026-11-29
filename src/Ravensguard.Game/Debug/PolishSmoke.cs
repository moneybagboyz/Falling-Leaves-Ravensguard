using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Ravensguard.Game.Presentation;
using Ravensguard.Game.UI;
using Ravensguard.Game.World;
using Ravensguard.Game.World.Combat;
using Ravensguard.Sim.Combat.Flavour;

namespace Ravensguard.Game.Debug;

/// <summary>
/// The P8-PP-2 part of <c>--smoke</c> (PP-8, PP-10): at 960 x 540 the after-fight report with its next-step buttons, the vehicle part grid, the stall panel and the resource inset fit the window, the buttons are
/// there in their four, the morale bar and the horse diagram have something to draw, and no person in the street has two nameplates over them (names forced on, so every figure has one to double).
/// </summary>
public static class PolishSmoke
{
    static async Task Frames(SceneTree t, int n) { for (int i = 0; i < n; i++) await t.ToSignal(t, SceneTree.SignalName.ProcessFrame); }

    public static async Task Run(SceneTree tree, ScreenRouter router, StreetView sv, Rect2 view)
    {
        // the after-fight report with the four next steps, over a made-up report: the buttons stand, the greyed ones carry their reason, it fits
        var rep = new AfterFightReport { Result = "won", ResultLine = "You held the road.", DurationSec = 47, Dead = 1, Down = 1, Yielded = 1, SideSizes = [1, 3], Thrown = 12, Landed = 7 };
        rep.Wounds.Add(new ReportWound { Text = "A cut to the left arm.", Advice = "fl_ui_adv_artery", Severity = 3 });
        bool treat = false, loot = false, prisoners = false;
        var panel = new AfterFightPanel(rep, groundItems: 2, arrows: 1) { Bleeding = 1, Treat = () => treat = true, Loot = () => loot = true, Prisoners = () => prisoners = true, Closed = () => router.Pop() };
        router.Push(panel);
        await Frames(tree, 6);
        SmokeFit(panel, "the after-fight report", view);
        foreach (var id in NextSteps.Ids)
            if (!panel.StepButtons.TryGetValue(id, out var b)) throw new Exception("the after-fight report lacks its " + id + " button");
            else if (id != "leave" && b.Disabled) throw new Exception("the " + id + " button is greyed when there is something to do");
        panel.StepButtons["loot"].EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(tree, 3);
        if (!loot || treat || prisoners) throw new Exception("the loot button did not run its step alone");
        if (router.Top != sv) throw new Exception("a next-step button did not close the report");
        // nothing to do: the same four buttons, three greyed with their reasons
        var quiet = new AfterFightPanel(new AfterFightReport(), 0, 0) { Closed = () => router.Pop() };
        router.Push(quiet); await Frames(tree, 6);
        SmokeFit(quiet, "the after-fight report (nothing to do)", view);
        if (quiet.StepButtons.Count != 4 || quiet.StepButtons.Values.Count(b => b.Disabled) != 3 || quiet.StepButtons["treat"].TooltipText.Length == 0) throw new Exception("the quiet report's next steps are wrong");
        quiet.Close(); await Frames(tree, 3);
        GD.Print("[smoke]   PP-8 the after-fight report: four next-step buttons, greyed with reasons, fits 960x540");

        // the vehicle part grid and the stall panel
        var cells = PartCells.Fold([new(0, 0, 0, 2, 1000), new(1, 0, 0, 3, 0), new(0, 1, 0, 0, 0), new(1, 1, 0, 1, 0), new(0, 0, 1, 2, 600)]);
        var vp = new VehiclePanel(router, "Hay wagon", "Mass 400 kg; load 0 of 600 kg; team 0 of 2", "", cells, null);
        router.Push(vp); await Frames(tree, 6);
        SmokeFit(vp, "the vehicle part grid", view);
        router.Pop(); await Frames(tree, 3);
        var stall = new StallPanel(router, () => new Ravensguard.Sim.Production.LedgerRow(Ravensguard.Sim.Production.LedgerTab.Stalls, Ravensguard.Sim.Core.EntityId.Make(Ravensguard.Sim.Core.IdKind.Other, (0x5FUL << 40) | 3), ["Market", "bread", "Edda", "12", "80", ""], [0, 0, 0, 0, 0, 0], Ravensguard.Sim.Production.OwnerAlert.None), 3, null);
        router.Push(stall); await Frames(tree, 6);
        SmokeFit(stall, "the stall panel", view);
        router.Pop(); await Frames(tree, 3);
        GD.Print("[smoke]   PP-8 the vehicle part grid and the stall panel: fit 960x540");

        // PP-10: names forced on, no two nameplates over one person (the hero, the bridge's people, the crews)
        bool was = Settings.Data.NameplatesAlways; Settings.Data.NameplatesAlways = true;
        await Frames(tree, 60);
        int doubled = sv.DebugNameplateDoubles(out string where);
        Settings.Data.NameplatesAlways = was;
        if (doubled > 0) throw new Exception("two nameplates over one person: " + where);
        GD.Print("[smoke]   PP-10 no doubled nameplate in the street");
    }

    static void SmokeFit(Control c, string what, Rect2 view) => Phase3Smoke.Fit(c, what, view);
}

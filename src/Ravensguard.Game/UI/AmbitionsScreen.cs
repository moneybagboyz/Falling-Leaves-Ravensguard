using System;
using Godot;
using Ravensguard.Game.Inputs;
using Ravensguard.Game.UI.NewGame;
using Ravensguard.Sim.Characters;

namespace Ravensguard.Game.UI;

/// <summary>
/// The Journal's Ambitions tab (P8-CX-2, ambitions spec 3.2 and 5): the hero's ambition with its steps (done, now, later), the progress of the step being worked on, the condition holding it back in plain words
/// and, when the AI has no way to move that condition, that it needs the player. Below, what has been done and what is on offer. It draws a <see cref="AmbitionTabView"/> the street view hands it; it keeps no game state.
/// </summary>
public partial class AmbitionsScreen : Control
{
    readonly ScreenRouter _router; readonly Func<AmbitionTabView?> _data; readonly Action _refresh; readonly Action _openRumours, _openWork;
    VBoxContainer _body = null!; AmbitionTabView? _shown; double _clock;
    public string? ShotPath { get; init; }
    /// <summary>The player's choice among the offered ambitions (P8-CL-2): told the id; the street view takes it at a barrier. Null: the offers are only listed.</summary>
    public Action<string>? Choose { get; init; }
    /// <summary>The choose buttons of the shown offers by ambition id (the smoke presses them).</summary>
    public System.Collections.Generic.Dictionary<string, Button> ChooseButtons { get; } = [];
    int _shotWait;

    public AmbitionsScreen(ScreenRouter router, Func<AmbitionTabView?> data, Action refresh, Action openRumours, Action openWork)
    { _router = router; _data = data; _refresh = refresh; _openRumours = openRumours; _openWork = openWork; }

    public override void _Ready()
    {
        Ravensguard.Game.Onboarding.HintRelay.Raise("ambitions_opened");
        var margin = UiKit.Margin(this, 14);
        var root = new VBoxContainer(); root.AddThemeConstantOverride("separation", 6); margin.AddChild(root);
        var tabs = new HBoxContainer(); tabs.AddThemeConstantOverride("separation", 8); root.AddChild(tabs);
        tabs.AddChild(UiKit.Title(L.T("JOURNAL_TITLE")));
        var rum = new Button { Text = L.T("JOURNAL_TAB_RUMOURS"), CustomMinimumSize = new Vector2(120, 28) }; rum.Pressed += () => { _router.Pop(); _openRumours(); }; tabs.AddChild(rum);
        tabs.AddChild(new Button { Text = L.T("JOURNAL_TAB_AMBITIONS"), ToggleMode = true, ButtonPressed = true, CustomMinimumSize = new Vector2(120, 28) });
        var work = new Button { Text = L.T("JOURNAL_TAB_WORK"), CustomMinimumSize = new Vector2(120, 28) }; work.Pressed += () => { _router.Pop(); _openWork(); }; tabs.AddChild(work);
        _body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; _body.AddThemeConstantOverride("separation", 5);
        var scroll = new ScrollContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; scroll.AddChild(_body);
        var panel = UiKit.Panel(scroll, 0, 0); panel.SizeFlagsVertical = SizeFlags.ExpandFill; root.AddChild(panel);
        var back = UiKit.Key(L.T("UI_BACK"), "menu.back", 200); back.Pressed += _router.Pop; root.AddChild(back);
        _refresh();
        Fill();
    }

    void Fill()
    {
        foreach (var c in _body.GetChildren()) { _body.RemoveChild(c); c.QueueFree(); }
        _shown = _data();
        var v = _shown;
        if (v == null) { _body.AddChild(UiKit.Body(L.T("MAP_NONE"))); return; }
        if (!v.HasAmbition)
        {
            _body.AddChild(UiKit.Body(L.T("amb_tab_none")));
        }
        else
        {
            _body.AddChild(UiKit.Title(v.Name));
            _body.AddChild(UiKit.Hint(L.T("amb_tab_tier_" + v.Tier), true));
            if (v.Description.Length > 0) _body.AddChild(UiKit.Body(v.Description));
            foreach (var s in v.Steps)
            {
                string tag = L.T("amb_tab_step_" + s.State.ToString().ToLowerInvariant());
                var l = new Label { Text = $"[{tag}] {s.Name}", AutowrapMode = TextServer.AutowrapMode.WordSmart };
                if (s.State == AmbitionStepState.Done) l.Modulate = new Color(1, 1, 1, 0.55f);
                else if (s.State == AmbitionStepState.Current) l.AddThemeColorOverride("font_color", PixelTheme.Gold);
                _body.AddChild(l);
                if (s.State != AmbitionStepState.Current) continue;
                if (s.Description.Length > 0) _body.AddChild(UiKit.Hint(s.Description, true));
                var bar = new ProgressBar { MinValue = 0, MaxValue = 1000, Value = s.ProgressPm, ShowPercentage = false, CustomMinimumSize = new Vector2(0, 12), SizeFlagsHorizontal = SizeFlags.ExpandFill };
                _body.AddChild(bar);
                _body.AddChild(UiKit.Hint(L.F("amb_tab_progress", s.ProgressPm / 10), true));
                if (s.LimitingCondition.Length > 0) _body.AddChild(UiKit.Hint(L.F("amb_tab_held_by", L.T("amb_cond_" + s.LimitingCondition)), true));
                if (s.NeedsYou) _body.AddChild(UiKit.Body(L.T("amb_tab_needs_you")));
            }
        }
        _body.AddChild(new HSeparator());
        _body.AddChild(UiKit.Title(L.T("amb_tab_offered")));
        if (v.Offered.Count == 0) _body.AddChild(UiKit.Hint(L.T("amb_tab_nothing_offered"), true));
        ChooseButtons.Clear();
        foreach (var (id, name) in v.Offered)
        {
            _body.AddChild(UiKit.Body("- " + name));
            if (v.OfferedText != null && v.OfferedText.TryGetValue(id, out var d) && d.Length > 0) _body.AddChild(UiKit.Hint(d, true));
            if (Choose == null) continue;
            var pick = id; var b = new Button { Text = L.F("amb_tab_choose", name), CustomMinimumSize = new Vector2(0, 28), ClipText = true, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
            b.Pressed += () => { Choose(pick); _refresh(); Fill(); };
            _body.AddChild(b); ChooseButtons[id] = b;
        }
        if (v.Done.Count > 0)
        {
            _body.AddChild(UiKit.Title(L.T("amb_tab_done")));
            foreach (var (_, name) in v.Done) _body.AddChild(UiKit.Body("- " + name));
        }
    }

    public override void _Process(double delta)
    {
        if ((_clock += delta) > 1.0) { _clock = 0; _refresh(); if (!ReferenceEquals(_data(), _shown)) Fill(); }
        if (ShotPath == null || ++_shotWait != 12) return;
        var img = GetViewport().GetTexture().GetImage();
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ShotPath) ?? ".");
        GD.Print($"[ambitions] screenshot {ShotPath}: {img.SavePng(ShotPath)}");
        GetTree().Quit();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!Visible) return;
        if (Actions.Pressed(e, "world.panel_journal")) { _router.Pop(); GetViewport().SetInputAsHandled(); }
    }
}

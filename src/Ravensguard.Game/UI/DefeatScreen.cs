using System;
using System.Collections.Generic;
using Godot;
using Ravensguard.Game.UI.NewGame;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Onboarding;

namespace Ravensguard.Game.UI;

/// <summary>
/// The defeat screen (P8-CX-2, codex spec 3.4, failure teaches v2): the cause chain behind a defeat, three to six links, the newest last. Each link is one line of the chronicle and a "what could have helped" line
/// for the kind of cause behind it, with a button to the manual page the line is about. It draws what <see cref="DefeatChain"/> found; it keeps no game state.
/// </summary>
public partial class DefeatScreen : Control
{
    readonly ScreenRouter _router; readonly IReadOnlyList<DefeatLink> _links; readonly Func<EntityId, string> _line; readonly Action<string> _openCodex; readonly Action _openChronicle; readonly Func<string, string> _pageTitle;
    public string? ShotPath { get; init; }
    int _shotWait;

    public DefeatScreen(ScreenRouter router, IReadOnlyList<DefeatLink> links, Func<EntityId, string> line, Func<string, string> pageTitle, Action<string> openCodex, Action openChronicle)
    { _router = router; _links = links; _line = line; _pageTitle = pageTitle; _openCodex = openCodex; _openChronicle = openChronicle; }

    /// <summary>The number of links on screen (for the smoke).</summary>
    public int LinkCount => _links.Count;

    public override void _Ready()
    {
        var margin = UiKit.Margin(this, 16);
        var root = new VBoxContainer(); root.AddThemeConstantOverride("separation", 6); margin.AddChild(root);
        root.AddChild(UiKit.Title(L.T("defeat_title")));
        root.AddChild(UiKit.Hint(L.T("defeat_intro"), true));
        var box = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; box.AddThemeConstantOverride("separation", 8);
        if (_links.Count == 0) box.AddChild(UiKit.Body(L.T("defeat_none")));
        for (int i = 0; i < _links.Count; i++)
        {
            var l = _links[i];
            var row = new VBoxContainer(); row.AddThemeConstantOverride("separation", 2);
            row.AddChild(new Label { Text = $"{i + 1}. {_line(l.Entry)}", AutowrapMode = TextServer.AutowrapMode.WordSmart, ThemeTypeVariation = i == _links.Count - 1 ? "TitleLabel" : "" });
            if (l.LessonKey.Length > 0) row.AddChild(UiKit.Body(L.F("defeat_helped", L.T(l.LessonKey))));
            if (l.CodexId.Length > 0)
            {
                string id = l.CodexId;
                var b = new Button { Text = L.F("defeat_codex_btn", _pageTitle(id)), CustomMinimumSize = new Vector2(0, 28), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
                b.Pressed += () => _openCodex(id);
                row.AddChild(b);
            }
            box.AddChild(row);
        }
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; scroll.AddChild(box);
        var panel = UiKit.Panel(scroll, 0, 0); panel.SizeFlagsVertical = SizeFlags.ExpandFill; root.AddChild(panel);
        var bottom = new HBoxContainer(); bottom.AddThemeConstantOverride("separation", 10); root.AddChild(bottom);
        var back = UiKit.Key(L.T("UI_BACK"), "menu.back", 200); back.Pressed += _router.Pop; bottom.AddChild(back);
        var chron = new Button { Text = L.T("defeat_chronicle_btn"), CustomMinimumSize = new Vector2(220, 36) }; chron.Pressed += () => { _router.Pop(); _openChronicle(); }; bottom.AddChild(chron);
    }

    public override void _Process(double delta)
    {
        if (ShotPath == null || ++_shotWait != 12) return;
        var img = GetViewport().GetTexture().GetImage();
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ShotPath) ?? ".");
        GD.Print($"[defeat] screenshot {ShotPath}: {img.SavePng(ShotPath)}");
    }
}

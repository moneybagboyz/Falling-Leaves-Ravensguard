using System;
using System.Linq;
using Godot;
using Ravensguard.Game.UI.NewGame;
using Ravensguard.Sim.Production;

namespace Ravensguard.Game.UI;

/// <summary>
/// A stall on its own (P8-PP-2, presentation polish 2.2: a separate stall panel): where it stands, what it sells, who minds it, what it took today and this season, and what is wrong, read from the Ledger's Stalls
/// row; "Mind an hour" puts the hero behind the counter for an hour (the same command as the business panel's). Enter on a Stalls row of the Ledger opens it; Back or Esc closes it.
/// </summary>
public partial class StallPanel : Control
{
    readonly ScreenRouter _router;
    readonly Func<LedgerRow?> _row;
    readonly Action<long>? _mind;
    readonly long _subject;
    VBoxContainer _body = null!;
    LedgerRow? _shown;
    double _refresh;

    /// <param name="row">the stall's row, read again each half second (null once it is gone)</param>
    /// <param name="subject">the stall's subject number (what <c>MindHour</c> takes)</param>
    public StallPanel(ScreenRouter router, Func<LedgerRow?> row, long subject, Action<long>? mind) { _router = router; _row = row; _subject = subject; _mind = mind; Name = "StallPanel"; }

    /// <summary>The subject number of a Stalls row: the low 40 bits of its id (<c>(0x5F &lt;&lt; 40) | subject</c>).</summary>
    public static long SubjectOf(LedgerRow r) => (long)(r.Id.Value & ((1UL << 40) - 1));

    public override void _Ready()
    {
        var margin = UiKit.Margin(this, 12);
        var root = new VBoxContainer(); root.AddThemeConstantOverride("separation", 6); margin.AddChild(root);
        root.AddChild(UiKit.Title(L.T("pp_stall_title")));
        _body = new VBoxContainer(); _body.AddThemeConstantOverride("separation", 4);
        var p = UiKit.Panel(UiKit.Scroll(_body), 0, 0); p.SizeFlagsVertical = SizeFlags.ExpandFill; p.SizeFlagsHorizontal = SizeFlags.ExpandFill; root.AddChild(p);
        var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 8); root.AddChild(row);
        var back = UiKit.Key(L.T("UI_BACK"), "menu.back", 200); back.Pressed += _router.Pop; row.AddChild(back);
        var mind = new Button { Text = L.T("bz_ui_btn_mind"), CustomMinimumSize = new Vector2(200, 36), Disabled = _mind == null }; mind.Pressed += () => _mind?.Invoke(_subject); row.AddChild(mind);
        Build();
    }

    public override void _Process(double delta)
    {
        _refresh += delta;
        if (_refresh > 0.5) { _refresh = 0; if (!ReferenceEquals(_row(), _shown)) Build(); }
    }

    void Build()
    {
        foreach (var c in _body.GetChildren()) { _body.RemoveChild(c); c.QueueFree(); }
        var r = _row(); _shown = r;
        if (r == null) { _body.AddChild(UiKit.Hint(L.T("lg_waiting"))); return; }
        var cols = LedgerView.Columns[LedgerTab.Stalls];
        for (int i = 0; i < cols.Length; i++)
        {
            var line = new HBoxContainer(); line.AddThemeConstantOverride("separation", 10);
            var k = new Label { Text = L.T(cols[i]), CustomMinimumSize = new Vector2(200, 0), ThemeTypeVariation = "HintLabel" }; line.AddChild(k);
            var v = new Label { Text = i < r.Cells.Length ? r.Cells[i] : "", SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart }; line.AddChild(v);
            _body.AddChild(line);
        }
    }
}

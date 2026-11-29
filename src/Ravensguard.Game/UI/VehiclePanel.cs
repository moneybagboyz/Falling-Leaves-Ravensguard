using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Ravensguard.Game.Presentation;
using Ravensguard.Game.UI.NewGame;

namespace Ravensguard.Game.UI;

/// <summary>
/// The vehicle panel as a part grid (P8-PP-2, presentation polish 2.2): one square per place on the vehicle, deck by deck, from the rear (bottom) to the front (top). Each square shows its worst part by colour and by a mark
/// (+ whole, ~ worn, x broken, o to fit, / fitting), with the hit points as a bar under it, so a wagon with a broken axle shows where. A view over the parts the street view hands in; closing it is Back or Esc.
/// </summary>
public partial class VehiclePanel : Control
{
    readonly ScreenRouter _router;
    readonly string _title, _summary, _wanted;
    readonly IReadOnlyList<PartCell> _cells;
    readonly Action? _design;
    public string? ShotPath { get; init; }

    public VehiclePanel(ScreenRouter router, string title, string summary, string wanted, IReadOnlyList<PartCell> cells, Action? design)
    { _router = router; _title = title; _summary = summary; _wanted = wanted; _cells = cells; _design = design; Name = "VehiclePanel"; }

    public IReadOnlyList<PartCell> Cells => _cells;

    public override void _Ready()
    {
        var margin = UiKit.Margin(this, 12);
        var root = new VBoxContainer(); root.AddThemeConstantOverride("separation", 6); margin.AddChild(root);
        root.AddChild(UiKit.Title(_title, true));
        root.AddChild(UiKit.Hint(_summary, true));
        var grid = new GridDraw(_cells) { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        var p = UiKit.Panel(grid, 0, 0); p.SizeFlagsHorizontal = SizeFlags.ExpandFill; p.SizeFlagsVertical = SizeFlags.ExpandFill; root.AddChild(p);
        root.AddChild(UiKit.Hint(L.T("pp_veh_legend"), true));
        if (_wanted.Length > 0) root.AddChild(UiKit.Hint(_wanted, true));
        var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 8); root.AddChild(row);
        var back = UiKit.Key(L.T("UI_BACK"), "menu.back", 200); back.Pressed += _router.Pop; row.AddChild(back);
        if (_design != null) { var d = new Button { Text = L.T("vd_q_design_this"), CustomMinimumSize = new Vector2(200, 36) }; d.Pressed += () => { _router.Pop(); _design(); }; row.AddChild(d); }
    }

    sealed partial class GridDraw : Control
    {
        readonly IReadOnlyList<PartCell> _cells;
        public GridDraw(IReadOnlyList<PartCell> cells) { _cells = cells; CustomMinimumSize = new Vector2(300, 150); }

        static Color ColourOf(CellState s) => s switch
        {
            CellState.Whole => new Color(0.36f, 0.62f, 0.4f), CellState.Worn => new Color(0.82f, 0.66f, 0.25f), CellState.Broken => new Color(0.78f, 0.2f, 0.18f),
            CellState.ToFit => new Color(0.25f, 0.27f, 0.33f), _ => new Color(0.35f, 0.5f, 0.75f),
        };

        public override void _Draw()
        {
            var font = ThemeDB.FallbackFont;
            if (_cells.Count == 0) return;
            var decks = _cells.Select(c => c.Deck).Distinct().OrderBy(d => d).ToList();
            int minX = _cells.Min(c => c.X), maxX = _cells.Max(c => c.X), minY = _cells.Min(c => c.Y), maxY = _cells.Max(c => c.Y);
            int cols = maxX - minX + 1, rows = maxY - minY + 1;
            float cell = Math.Clamp(Math.Min((Size.X - 12 * decks.Count) / Math.Max(1, cols * decks.Count), (Size.Y - 24) / Math.Max(1, rows)), 14, 40);
            for (int di = 0; di < decks.Count; di++)
            {
                float ox = 6 + di * (cols * cell + 14);
                DrawString(font, new Vector2(ox, 14), L.F("pp_veh_deck", decks[di] + 1), HorizontalAlignment.Left, -1, 12, new Color(0.8f, 0.75f, 0.6f));
                foreach (var c in _cells.Where(c => c.Deck == decks[di]))
                {
                    // from the rear: row 0 at the bottom
                    var r = new Rect2(ox + (c.X - minX) * cell, 20 + (maxY - c.Y) * cell, cell - 2, cell - 2);
                    DrawRect(r, ColourOf(c.State));
                    DrawRect(r, new Color(0.1f, 0.09f, 0.08f), false, 1);
                    DrawString(font, r.Position + new Vector2(0, cell * 0.62f), PartCells.Mark(c.State), HorizontalAlignment.Center, r.Size.X, (int)(cell * 0.5f), Colors.White);
                    DrawRect(new Rect2(r.Position.X + 1, r.End.Y - 4, (r.Size.X - 2) * Math.Clamp(c.HpPm, 0, 1000) / 1000f, 3), new Color(0.95f, 0.95f, 0.9f));
                    if (c.Parts > 1) DrawString(font, r.Position + new Vector2(r.Size.X - 8, 9), c.Parts.ToString(), HorizontalAlignment.Left, -1, 9, new Color(1, 1, 1, 0.8f));
                }
            }
        }
    }
}

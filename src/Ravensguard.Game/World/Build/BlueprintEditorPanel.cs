using System;
using System.Linq;
using Godot;
using Ravensguard.Game.UI;
using Ravensguard.Game.UI.NewGame;
using Ravensguard.Sim.Building;
using Ravensguard.Sim.Construction;

namespace Ravensguard.Game.World.Build;

/// <summary>
/// P8-MD-2 (modding 3.2): the player's blueprint editor. A saved blueprint opens as its text (the same <c>rows</c>, <c>legend</c>, <c>levels</c> a modder writes) beside a live preview of the plan; every change is
/// checked again (<see cref="BlueprintEditorChecks"/>: the text reads, legend ids resolve, rooms are reachable, declared purposes can be met and the room detector agrees) and each problem is listed with its line
/// and field, a click taking the caret there. Save writes the plan into the player's mod and the save's designs (the caller's job); it is refused while a problem would stop the plan reading as a building.
/// Opened from the plan library for the player's own plans. Esc leaves the text field first, then closes.
/// </summary>
public partial class BlueprintEditorPanel : Control, IHandlesBack
{
    readonly ScreenRouter _router;
    readonly BuildingLibrary _lib;
    readonly string _id, _file;
    readonly Action<string, string> _save;
    TextEdit _text = null!;
    ItemList _issues = null!;
    Label _status = null!;
    PlanLibraryPanel.PlanPicture _picture = null!;
    Button _saveBtn = null!;
    readonly string _initial;
    EditorCheck _check = new([], null, null);
    bool _saved;

    public BlueprintEditorPanel(ScreenRouter router, BuildingLibrary lib, string id, string file, string text, Action<string, string> save)
    {
        _router = router; _lib = lib; _id = id; _file = file; _initial = text; _save = save;
    }

    public override void _Ready()
    {
        var margin = UiKit.Margin(this, 14);
        var root = new VBoxContainer(); root.AddThemeConstantOverride("separation", 6); margin.AddChild(root);
        root.AddChild(UiKit.Title(L.F("BP_ED_TITLE", _id)));
        var hint = UiKit.Hint(L.T("BP_ED_HINT"), wrap: true); root.AddChild(hint);

        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill }; body.AddThemeConstantOverride("separation", 10); root.AddChild(body);
        _text = new CodeEdit
        {
            Text = _initial, CustomMinimumSize = new Vector2(540, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill,
            GuttersDrawLineNumbers = true, AutoBraceCompletionEnabled = false, IndentAutomatic = false, WrapMode = TextEdit.LineWrappingMode.None, PlaceholderText = L.T("BP_ED_EMPTY"),
        };
        _text.AddThemeFontSizeOverride("font_size", 13);
        UiKit.CaptureKeys(_text);
        _text.TextChanged += Recheck;
        body.AddChild(_text);

        var right = new VBoxContainer { CustomMinimumSize = new Vector2(360, 0), SizeFlagsVertical = SizeFlags.ExpandFill }; right.AddThemeConstantOverride("separation", 4); body.AddChild(right);
        _picture = new PlanLibraryPanel.PlanPicture { CustomMinimumSize = new Vector2(0, 170), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        right.AddChild(UiKit.Panel(_picture));
        _status = UiKit.Body(""); right.AddChild(_status);
        _issues = new ItemList { SizeFlagsVertical = SizeFlags.ExpandFill, SelectMode = ItemList.SelectModeEnum.Single };
        _issues.AddThemeFontSizeOverride("font_size", 13);
        _issues.ItemSelected += i => GoTo((int)i);
        var ip = UiKit.Panel(_issues); ip.SizeFlagsVertical = SizeFlags.ExpandFill; right.AddChild(ip);
        right.AddChild(UiKit.Hint(L.F("BP_ED_FILE", _file), wrap: true));

        var bar = new HBoxContainer(); bar.AddThemeConstantOverride("separation", 10); root.AddChild(bar);
        _saveBtn = new Button { Text = L.T("BP_ED_SAVE") + "  [" + Inputs.Binding.K(Key.S, Inputs.Mods.Ctrl).Describe() + "]", CustomMinimumSize = new Vector2(260, 32) }; _saveBtn.Pressed += Save; bar.AddChild(_saveBtn);
        var back = new Button { Text = L.T("UI_BACK") + "  [" + Inputs.Binding.K(Key.Escape).Describe() + "]", CustomMinimumSize = new Vector2(180, 32) }; back.Pressed += _router.Pop; bar.AddChild(back);
        Recheck();
    }

    /// <summary>The checks on the text as it is now (cheap: one blueprint), shown beside it.</summary>
    void Recheck()
    {
        var c = BlueprintEditorChecks.Check(_text.Text, _file, _lib);
        var problems = c.Problems.ToList();
        if (c.Entry != null && c.Entry.Def.Id != _id)
            problems.Insert(0, new BlueprintProblem(_file, c.Entry.Where("id")?.Line ?? 1, 1, "id", "text", L.F("BP_ED_ID", _id, c.Entry.Def.Id), true));
        _check = c with { Problems = problems };
        _saved = false;
        _issues.Clear();
        foreach (var p in problems)
            _issues.AddItem(L.F(p.Fatal ? "BP_ED_ROW_ERR" : "BP_ED_ROW_WARN", p.Line, p.Field.Length > 0 ? p.Field : "-", p.Message));
        _picture.Show(c.Grid, _lib.Pieces);
        int errors = problems.Count(p => p.Fatal);
        _status.Text = errors > 0 ? L.F("BP_ED_BAD", errors) : problems.Count > 0 ? L.F("BP_ED_WARN", problems.Count) : L.T("BP_ED_OK");
        _saveBtn.Disabled = errors > 0 || c.Entry == null;
    }

    void GoTo(int i)
    {
        if (i < 0 || i >= _check.Problems.Count || _check.Problems[i].Line <= 0) return;
        _text.SetCaretLine(_check.Problems[i].Line - 1);
        _text.CenterViewportToCaret();
    }

    void Save()
    {
        if (_saveBtn.Disabled) return;
        _save(_id, _text.Text);
        _saved = true;
        _status.Text = L.T("BP_ED_SAVED");
        _router.ShowToast(L.F("BP_ED_SAVED_TOAST", _id), 3f);
    }

    /// <summary>Dev and smoke: replace the text (as typing would), then the checks run.</summary>
    public void DebugSetText(string t) { _text.Text = t; Recheck(); }
    public bool DebugCanSave => !_saveBtn.Disabled;
    public int DebugProblemCount => _check.Problems.Count;
    public bool DebugSaved => _saved;
    public void DebugSave() => Save();

    public override void _Input(InputEvent e)
    {
        if (!Visible || e is not InputEventKey { Pressed: true } k) return;
        if (k.Keycode == Key.S && k.CtrlPressed) { Save(); GetViewport().SetInputAsHandled(); }
        else if (k.Keycode == Key.Escape)
        {
            if (_text.HasFocus()) _text.ReleaseFocus(); else _router.Pop();
            GetViewport().SetInputAsHandled();
        }
    }
}

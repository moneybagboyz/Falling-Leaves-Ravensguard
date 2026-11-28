using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using Ravensguard.Game.Inputs;
using Ravensguard.Game.UI.NewGame;
using Ravensguard.Sim.Codex;
using Ravensguard.Sim.WorldGen.History;

namespace Ravensguard.Game.UI;

/// <summary>
/// The Codex (K, plan 2.8 and 3f): the in-game manual and the legends of the world you have heard of. A column of categories (legends, places, figures, landmarks, the manual's sixteen groups, the rules
/// and controls), a search box, a list in which locked entries show only as "?", the page with "see also" links, back and forward through the pages seen, and a link into the legends viewer for
/// entries that rest on a chronicle event (P8-CX-1).
/// </summary>
public partial class CodexScreen : Control
{
    /// <summary>One entry of the category column: the Codex's own categories and the manual's groups.</summary>
    sealed record Cat(string Key, string Label, Func<CodexEntry, bool> Match);

    readonly ScreenRouter _router;
    readonly CodexBook _book;
    readonly WorldHistory? _history;
    readonly List<CodexEntry> _shown = new();
    readonly List<Cat> _cats = new();
    readonly List<string> _hist = new();   // the pages seen, oldest first: back and forward walk it
    int _hpos = -1;
    int _cat; // 0 = all
    CodexEntry? _current;
    LineEdit _search = null!;
    Button _open = null!, _back = null!, _fwd = null!;
    ItemList _list = null!, _catList = null!;
    Label _count = null!;
    RichTextLabel _detail = null!;
    int _shotWait;
    double _debounce = -1; // seconds until the pending search runs; < 0 = nothing pending
    (CodexEntry E, string Blob)[] _blobs = Array.Empty<(CodexEntry, string)>(); // lower-cased "title text", built once, not on every key
    /// <summary>Dev: when set, the screen saves its own picture to this path and quits.</summary>
    public string? ShotPath { get; init; }
    /// <summary>Dev: category to start on (a CodexCategory name or a manual group id) and entry id to show.</summary>
    public string? StartCategory { get; init; }
    public string? StartEntry { get; init; }

    public CodexScreen(ScreenRouter router, CodexBook book, WorldHistory? history) { _router = router; _book = book; _history = history; }

    void BuildCats()
    {
        _cats.Add(new("all", L.T("LG_ALL"), _ => true));
        foreach (var c in new[] { CodexCategory.Legend, CodexCategory.Place, CodexCategory.Person, CodexCategory.Landmark })
        {
            var cc = c;
            _cats.Add(new(cc.ToString(), L.T("CODEX_CAT_" + cc.ToString().ToUpperInvariant()), e => e.Category == cc));
        }
        foreach (var g in Ravensguard.Content.CodexGroups.All)
        {
            var gg = g;
            if (gg == "controls") continue;       // the rule pages and the controls pages are the last category
            _cats.Add(new(gg, L.T("cx_group_" + gg), e => e.Category == CodexCategory.Manual && e.Group == gg));
        }
        _cats.Add(new("Rule", L.T("CODEX_CAT_RULE"), e => e.Category == CodexCategory.Rule));
    }

    public override void _Ready()
    {
        BuildCats();
        if (StartCategory != null) { int i = _cats.FindIndex(c => string.Equals(c.Key, StartCategory, StringComparison.OrdinalIgnoreCase)); if (i >= 0) _cat = i; }
        var margin = UiKit.Margin(this, 12);
        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 6);
        margin.AddChild(root);
        root.AddChild(UiKit.Title(L.T("CODEX_TITLE")));
        var cols = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        cols.AddThemeConstantOverride("separation", 10);
        root.AddChild(cols);

        // the category column
        _catList = new ItemList { CustomMinimumSize = new Vector2(150, 0), SizeFlagsVertical = SizeFlags.ExpandFill, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, AllowReselect = true };
        foreach (var c in _cats) _catList.AddItem(c.Label);
        _catList.ItemSelected += i => { _cat = (int)i; Refilter(); };
        cols.AddChild(_catList);

        var left = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.1f };
        left.AddThemeConstantOverride("separation", 6);
        cols.AddChild(left);
        _search = new LineEdit { PlaceholderText = L.T("CODEX_SEARCH") + "  " + InputBootstrap.Hint("menu.search"), CustomMinimumSize = new Vector2(0, 30), ClearButtonEnabled = true };
        UiKit.CaptureKeys(_search);
        _search.TextChanged += _ => _debounce = 0.18; // typing runs the search once the player pauses
        left.AddChild(_search);
        _count = UiKit.Hint("");
        left.AddChild(_count);
        _list = new ItemList { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill, AllowReselect = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        _list.ItemSelected += i => { if (i >= 0 && i < _shown.Count) GoTo(_shown[(int)i].Id); };
        left.AddChild(_list);

        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 2f };
        right.AddThemeConstantOverride("separation", 6);
        cols.AddChild(right);
        _detail = new RichTextLabel { BbcodeEnabled = true, SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _detail.MetaClicked += meta => GoTo(meta.AsString());
        var dp = UiKit.Panel(_detail);
        dp.SizeFlagsVertical = SizeFlags.ExpandFill;
        right.AddChild(dp);
        _open = UiKit.Key(L.T("CODEX_OPEN_LEGENDS"), "menu.open_here", 0, 32);
        _open.Pressed += OpenLegends;
        right.AddChild(_open);

        var bottom = new HBoxContainer();
        bottom.AddThemeConstantOverride("separation", 8);
        var back = UiKit.Key(L.T("UI_BACK"), "menu.back", 200);
        back.Pressed += _router.Pop;
        bottom.AddChild(back);
        _back = UiKit.Key(L.T("CODEX_PREV"), "menu.left", 150, 36); _back.Pressed += Prev;
        _fwd = UiKit.Key(L.T("CODEX_NEXT"), "menu.right", 150, 36); _fwd.Pressed += Next;
        bottom.AddChild(_back); bottom.AddChild(_fwd);
        bottom.AddChild(UiKit.Hint(L.F("CODEX_CLOSE_HINT", InputBootstrap.Hint("world.panel_codex"))));
        root.AddChild(bottom);

        _blobs = _book.Entries.Select(e => (e, (e.Title + " " + e.Text).ToLowerInvariant())).ToArray();
        _catList.Select(_cat);
        Refilter();
        var start = StartEntry != null ? _book.Get(StartEntry) : null;
        start ??= _shown.FirstOrDefault(e => e.Unlocked);
        if (start != null) GoTo(start.Id); else Show(null);
    }

    void CycleCategory() { _cat = _cat + 1 >= _cats.Count ? 0 : _cat + 1; _catList.Select(_cat); Refilter(); }

    void Refilter()
    {
        _shown.Clear(); _list.Clear();
        var match = _cats[_cat].Match;
        var query = _search.Text;
        int total = 0, known = 0;
        foreach (var e in Filter(query, match).OrderBy(e => e.Unlocked ? 0 : 1)) // known pages first, then the "?" ones
        {
            total++;
            if (e.Unlocked) known++;
            // a search shows only what is known; the plain list shows the locked pages as "?" so you can see how much there is to find
            _shown.Add(e);
            _list.AddItem(e.Unlocked ? ItemText(e) : "?  " + L.T("CODEX_LOCKED"));
            if (!e.Unlocked) _list.SetItemCustomFgColor(_list.ItemCount - 1, PixelTheme.Dim);
        }
        _count.Text = L.F("CODEX_COUNT", known, total);
        if (_current != null) { int p = _shown.IndexOf(_current); if (p >= 0) _list.Select(p); }
    }

    /// <summary>Same rules as <see cref="CodexBook.Search"/> (every term must appear; locked pages only show with an empty query) over the precomputed lower-case text.</summary>
    IEnumerable<CodexEntry> Filter(string query, Func<CodexEntry, bool> match)
    {
        var terms = query.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach (var (e, blob) in _blobs)
        {
            if (!match(e)) continue;
            if (terms.Length == 0) { yield return e; continue; }
            if (!e.Unlocked) continue;
            bool all = true;
            foreach (var t in terms) if (!blob.Contains(t, StringComparison.Ordinal)) { all = false; break; }
            if (all) yield return e;
        }
    }

    static string ItemText(CodexEntry e) => e.Year >= 0 && e.Category is CodexCategory.Legend ? $"{e.Year,3}  {e.Title}" : e.Title;

    /// <summary>Opens a page by id and notes it in the history; a link to a locked page opens nothing.</summary>
    void GoTo(string id, bool push = true)
    {
        var e = _book.Get(id);
        if (e == null || !e.Unlocked) return;
        if (push && (_hpos < 0 || _hist[_hpos] != id))
        {
            if (_hpos + 1 < _hist.Count) _hist.RemoveRange(_hpos + 1, _hist.Count - _hpos - 1);
            _hist.Add(id); _hpos = _hist.Count - 1;
        }
        // a page that the list does not show (another category, or a search that does not find it): the list follows the page, so it is in view
        if (!_shown.Contains(e)) { _cat = 0; _catList.Select(0); _search.Text = ""; Refilter(); }
        Show(e);
    }

    void Prev() { if (_hpos > 0) { _hpos--; GoTo(_hist[_hpos], false); } }
    void Next() { if (_hpos + 1 < _hist.Count) { _hpos++; GoTo(_hist[_hpos], false); } }

    static string KindName(CodexEntry e) => e.Category == CodexCategory.Manual ? L.T("cx_group_" + e.Group) : L.T("CODEX_CAT_" + e.Category.ToString().ToUpperInvariant());

    static string KindLine(CodexEntry e)
    {
        string line = L.F("CODEX_KIND", KindName(e));
        if (e.Def is { Monster.Length: > 0 }) line += "  -  " + L.T("CODEX_STAGE_" + Math.Max(1, e.Stage));
        if (e.Year >= 0) line += "  -  " + L.F("CODEX_YEAR", e.Year);
        return line;
    }

    void Show(CodexEntry? e)
    {
        _current = e;
        string gold = PixelTheme.Gold.ToHtml(false), dim = PixelTheme.Dim.ToHtml(false);
        if (e == null) { _detail.Text = $"[color=#{dim}]{L.T("CODEX_EMPTY")}[/color]"; _open.Visible = false; UpdateNav(); return; }
        int pos = _shown.IndexOf(e);
        if (pos >= 0) { _list.Select(pos); _list.EnsureCurrentIsVisible(); }
        var sb = new StringBuilder();
        if (!e.Unlocked)
        {
            sb.Append($"[color=#{gold}]?[/color]\n[color=#{dim}]{L.F("CODEX_KIND", KindName(e))}[/color]\n\n{L.T("CODEX_LOCKED_TEXT")}");
            _open.Visible = false;
        }
        else
        {
            sb.Append($"[color=#{gold}]{e.Title}[/color]\n");
            sb.Append($"[color=#{dim}]{KindLine(e)}[/color]\n\n");
            sb.Append(CodexRules.ResolveKeys(e.Text));
            AppendLinks(sb, e, gold, dim);
            _open.Visible = e.Sources.Count > 0 && _history != null;
        }
        _detail.Text = sb.ToString();
        UpdateNav();
    }

    /// <summary>"See also": the manual pages and the rule pages the page leads to; a page not yet found shows as a question mark and cannot be opened.</summary>
    void AppendLinks(StringBuilder sb, CodexEntry e, string gold, string dim)
    {
        if (e.Def is not { } d || d.Links.Count + d.Rules.Count == 0) return;
        sb.Append($"\n\n[color=#{dim}]{L.T("CODEX_SEE_ALSO")}[/color]");
        foreach (var id in d.Links.Concat(d.Rules))
        {
            var t = _book.Get(id);
            if (t == null) continue;
            if (t.Unlocked) sb.Append($"\n[url={id}][color=#{gold}]{t.Title}[/color][/url]");
            else sb.Append($"\n[color=#{dim}]?  {L.T("CODEX_LOCKED")}[/color]");
        }
    }

    void UpdateNav() { _back.Disabled = _hpos <= 0; _fwd.Disabled = _hpos + 1 >= _hist.Count; }

    void OpenLegends()
    {
        if (_current is not { Unlocked: true } e || e.Sources.Count == 0 || _history == null) return;
        _router.Push(new LegendsScreen(_router, _history, e.Sources[0]));
    }

    public override void _Process(double delta)
    {
        if (_debounce >= 0 && (_debounce -= delta) < 0) { _debounce = -1; Refilter(); }
        if (ShotPath == null || !Visible || ++_shotWait != 8) return;
        var img = GetViewport().GetTexture().GetImage();
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ShotPath) ?? ".");
        GD.Print($"[codex] screenshot {ShotPath}: {img.SavePng(ShotPath)}");
        GetTree().Quit();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!Visible) return;
        if (Actions.Pressed(e, "world.panel_codex")) _router.Pop();
        else if (Actions.Pressed(e, "menu.search")) _search.GrabFocus();
        else if (Actions.Pressed(e, "menu.filter_type")) CycleCategory();
        else if (Actions.Pressed(e, "menu.open_here")) OpenLegends();
        else if (Actions.Pressed(e, "menu.left")) Prev();
        else if (Actions.Pressed(e, "menu.right")) Next();
        else return;
        GetViewport().SetInputAsHandled();
    }
}

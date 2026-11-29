using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Ravensguard.Game.Inputs;
using Ravensguard.Game.UI.NewGame;
using Ravensguard.Sim.Leisure;

namespace Ravensguard.Game.UI;

/// <summary>What the leisure screen can do: each runs on the tick worker between two hours through the leisure desk, issued by the street view, which keeps the latest answer line.</summary>
public sealed class LeisureActions
{
    public required Func<LeisureScreenView?> View { get; init; }
    public required Func<string> Last { get; init; }
    public required Action<int> Catch { get; init; }
    public required Action<ulong> Buy { get; init; }
    public required Action<int> Enter { get; init; }
    public required Action<int> Shoot { get; init; }
    public required Action PlayTavern { get; init; }
    public required Action PlayFair { get; init; }
    public required Action KeepHall { get; init; }
    /// <summary>A bet on a contest (P8-CL-2): the pool, the entrant's side, the stake in mites; a recorded vice command through the street view.</summary>
    public Action<int, int, long> Bet { get; init; } = (_, _, _) => { };
    public Action Refresh { get; init; } = () => { };
}

/// <summary>
/// The leisure screen (P8-LV-5's front end; bees-contests-minstrels spec 2 to 4): three tabs over the barrier's <see cref="LeisureScreenView"/>. Bees: the hive state (strength, stores, the skep), what a usual harvest would
/// take, the days to the harvest and the winter check, the swarms hanging here to catch and the keepers who sell one, and the years the yards have had. Contests: the fair's announced archery and wrestling, the purse, the
/// entry fee, who has entered and at what odds, entering, and the round at the butts. Minstrel: the instrument, the skill, a night in a tavern, the fair's crowd, a lord's hall and the circuit. Every act shows its key; Tab turns
/// the tabs; Esc goes back. A modal screen (the Leisure context, alone with Global). It keeps no game state but the tab and the chosen row.
/// </summary>
public partial class LeisureScreen : Control
{
    readonly ScreenRouter _router;
    readonly LeisureActions _link;
    VBoxContainer _list = null!, _detail = null!;
    HFlowContainer _acts = null!, _tabs = null!;
    Label _head = null!, _status = null!, _pick = null!;
    LeisureScreenView? _shown;
    int _tab, _sel, _shotWait, _runner;
    long _stake = 50;
    double _clock;
    readonly Dictionary<string, (Action Run, string? Why)> _keyed = [];
    public Dictionary<string, Button> ActButtons { get; } = [];
    public int Tab => _tab;
    public string? ShotPath { get; init; }
    public int StartTab { init => _tab = Math.Clamp(value, 0, 2); }

    public LeisureScreen(ScreenRouter router, LeisureActions link) { _router = router; _link = link; }

    public override void _Ready()
    {
        ActiveContexts.Enter(InputContext.Leisure);
        var margin = UiKit.Margin(this, 12);
        var root = new VBoxContainer(); root.AddThemeConstantOverride("separation", 4); margin.AddChild(root);
        root.AddChild(UiKit.Title(L.T("lvu_title"), true));
        _head = UiKit.Hint("", true); root.AddChild(_head);
        _tabs = new HFlowContainer(); _tabs.AddThemeConstantOverride("h_separation", 6); _tabs.AddThemeConstantOverride("v_separation", 4); root.AddChild(_tabs);
        _status = UiKit.Body("", true); _status.AddThemeColorOverride("font_color", PixelTheme.Gold); root.AddChild(_status);
        var cols = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill }; cols.AddThemeConstantOverride("separation", 8); root.AddChild(cols);
        _list = new VBoxContainer(); _list.AddThemeConstantOverride("separation", 2);
        var lp = UiKit.Panel(UiKit.Scroll(_list), 0, 0); lp.SizeFlagsHorizontal = SizeFlags.ExpandFill; lp.SizeFlagsVertical = SizeFlags.ExpandFill; lp.SizeFlagsStretchRatio = 0.8f; cols.AddChild(lp);
        _detail = new VBoxContainer(); _detail.AddThemeConstantOverride("separation", 3);
        var rp = UiKit.Panel(UiKit.Scroll(_detail), 0, 0); rp.SizeFlagsHorizontal = SizeFlags.ExpandFill; rp.SizeFlagsVertical = SizeFlags.ExpandFill; cols.AddChild(rp);
        _pick = UiKit.Hint("", true); root.AddChild(_pick);
        _acts = new HFlowContainer(); _acts.AddThemeConstantOverride("h_separation", 6); _acts.AddThemeConstantOverride("v_separation", 4); root.AddChild(_acts);
        Build();
    }

    public override void _ExitTree() => ActiveContexts.Exit(InputContext.Leisure);

    static string Money(long mites) => UiKit.Money(mites);
    /// <summary>Grams as kilograms with one decimal ("4.2"), the digits not the unit.</summary>
    static string Kg(long g) => (g / 1000).ToString(CultureInfo.InvariantCulture) + "." + (Math.Abs(g) % 1000 / 100).ToString(CultureInfo.InvariantCulture);
    public const int StakeStep = 10, StakeMin = 10, StakeMax = 500;
    static int ViceDuty => Ravensguard.Sim.Vice.ViceScreenView.DutyPct;
    static string KindName(ContestKind k) => L.T(k == ContestKind.Archery ? "lvu_kind_archery" : "lvu_kind_wrestling");

    Button Act(string text, string action, Action run, string? why = null, int w = 190)
    {
        var b = UiKit.Key(text, action, w, 30); b.Disabled = why != null; if (why != null) b.TooltipText = why;
        b.Pressed += () => { if (why == null) run(); };
        _acts.AddChild(b); _keyed[action] = (run, why); ActButtons[action] = b;
        return b;
    }

    void Row(string line, int index)
    {
        var b = new Button { Text = line, Alignment = HorizontalAlignment.Left, ClipText = true, ToggleMode = true, ButtonPressed = _sel == index, CustomMinimumSize = new Vector2(0, 26), SizeFlagsHorizontal = SizeFlags.ExpandFill, TooltipText = line };
        int i = index; b.Pressed += () => { _sel = i; Build(); };
        _list.AddChild(b);
    }

    static void Clear(Node n) { foreach (var c in n.GetChildren()) { n.RemoveChild(c); c.QueueFree(); } }

    void Build()
    {
        _shown = _link.View();
        var v = _shown;
        Clear(_tabs); Clear(_list); Clear(_detail); Clear(_acts); _keyed.Clear(); ActButtons.Clear();
        string[] names = ["lvu_tab_hives", "lvu_tab_contests", "lvu_tab_minstrel"];
        for (int i = 0; i < names.Length; i++)
        {
            int ti = i;
            var b = new Button { Text = L.T(names[i]), ToggleMode = true, ButtonPressed = _tab == i, CustomMinimumSize = new Vector2(110, 28), ClipText = true };
            b.Pressed += () => SetTab(ti);
            _tabs.AddChild(b);
        }
        var prev = UiKit.Key(L.T("lvu_tab_prev"), "leisure.prev_tab", 190, 28); prev.Pressed += () => SetTab(_tab + 2); _tabs.AddChild(prev);
        var next = UiKit.Key(L.T("lvu_tab_next"), "leisure.next_tab", 190, 28); next.Pressed += () => SetTab(_tab + 1); _tabs.AddChild(next);
        _status.Text = _link.Last();
        _status.Visible = _status.Text.Length > 0;
        _pick.Text = L.F("lvu_pick_hint", InputBootstrap.Hint("leisure.up"), InputBootstrap.Hint("leisure.down"));
        if (v == null) { _head.Text = L.T("lvu_none"); return; }
        _head.Text = L.F("lvu_head", v.Place.Length > 0 ? v.Place : L.T("lvu_nowhere"), v.DayOfYear, Money(v.CoinMites));
        switch (_tab)
        {
            case 0: BuildBees(v); break;
            case 1: BuildContests(v); break;
            default: BuildMinstrel(v); break;
        }
        var back = UiKit.Key(L.T("UI_BACK"), "menu.back", 150, 30); back.Pressed += _router.Pop; _acts.AddChild(back);
    }

    void SetTab(int t) { _tab = (t % 3 + 3) % 3; _sel = 0; Build(); }

    // ------------------------------------------------------------------ tab 0: the bees and the harvest

    void BuildBees(LeisureScreenView v)
    {
        if (v.Hives.Count == 0) _list.AddChild(UiKit.Body(L.T("lvu_hive_none")));
        for (int i = 0; i < v.Hives.Count; i++) { var h = v.Hives[i]; Row(L.F("lvu_hive_row", h.Id, h.PlaceName, h.StrengthPm / 10, Kg(h.StoresG)), i); }
        _detail.AddChild(UiKit.Title(L.T("lvu_tab_hives")));
        _detail.AddChild(UiKit.Hint(L.F("lvu_skill", v.Beekeeping), true));
        if (v.Hives.Count > 0)
        {
            _sel = Math.Clamp(_sel, 0, v.Hives.Count - 1); var h = v.Hives[_sel];
            _detail.AddChild(UiKit.Body(L.F("lvu_hive_detail", h.StrengthPm / 10, Kg(h.StoresG), L.T(h.InSkep ? "lvu_yes" : "lvu_no"), h.Gardens)));
            var bar = new ProgressBar { MinValue = 0, MaxValue = 1000, Value = h.StrengthPm, ShowPercentage = false, CustomMinimumSize = new Vector2(0, 12), SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _detail.AddChild(bar);
            _detail.AddChild(UiKit.Body(L.F("lvu_hive_usual", Kg(h.UsualYieldG), Kg(h.UsualTakeG), h.UsualWaxG)));
        }
        _detail.AddChild(UiKit.Body(v.HarvestDone ? L.T("lvu_harvest_done") : L.F("lvu_harvest_when", v.DaysToHarvest)));
        _detail.AddChild(UiKit.Hint(L.F("lvu_winter", v.DaysToWinter), true));
        _detail.AddChild(new HSeparator());
        _detail.AddChild(UiKit.Title(L.F("lvu_swarm_head", v.Place.Length > 0 ? v.Place : L.T("lvu_nowhere")), true));
        if (v.Swarms.Count == 0) _detail.AddChild(UiKit.Hint(L.T("lvu_swarm_none"), true));
        foreach (var s in v.Swarms) _detail.AddChild(UiKit.Body(L.F("lvu_swarm_row", s.StrengthPm / 10, s.DaysLeft)));
        _detail.AddChild(UiKit.Hint(v.FreeSkeps > 0 ? L.F("lvu_skep_free", v.FreeSkeps) : L.T("lvu_skep_none"), true));
        if (v.Sellers.Count > 0) _detail.AddChild(UiKit.Title(L.T("lvu_sellers_head")));
        foreach (var s in v.Sellers) _detail.AddChild(UiKit.Body(L.F("lvu_seller_row", s.Name, Money(s.PriceMites))));
        if (v.Years.Count > 0) _detail.AddChild(UiKit.Title(L.T("lvu_years_head")));
        foreach (var y in v.Years) _detail.AddChild(UiKit.Body(L.F("lvu_year_row", y.Year, y.ForagePm / 10, y.Hives, Kg(y.HoneyG), y.Wintered, y.Lost)));
        string? cwhy = v.Swarms.Count == 0 ? L.T("lvu_swarm_none") : v.FreeSkeps == 0 ? L.T("lvu_skep_none") : null;
        string? bwhy = v.Sellers.Count == 0 ? L.T("lvu_no_seller") : v.FreeSkeps == 0 ? L.T("lvu_skep_none") : v.CoinMites < v.SwarmPriceMites ? L.T("lvu_why_poor") : null;
        var sw = v.Swarms.FirstOrDefault(); var se = v.Sellers.FirstOrDefault();
        Act(L.T("lvu_btn_catch"), "leisure.catch_swarm", () => { if (sw != null) { _link.Catch(sw.Id); _link.Refresh(); } }, cwhy);
        Act(L.T("lvu_btn_buy"), "leisure.buy_swarm", () => { if (se != null) { _link.Buy(se.Keeper); _link.Refresh(); } }, bwhy);
    }

    // ------------------------------------------------------------------ tab 1: the fair's contests

    void BuildContests(LeisureScreenView v)
    {
        if (v.Contests.Count == 0) _list.AddChild(UiKit.Body(L.T("lvu_contest_none")));
        for (int i = 0; i < v.Contests.Count; i++) { var c = v.Contests[i]; Row(L.F("lvu_contest_row", KindName(c.Kind), c.Place, c.FairDay % 60 + 1), i); }
        _detail.AddChild(UiKit.Title(L.T("lvu_tab_contests")));
        ContestRow? sel = null;
        if (v.Contests.Count > 0)
        {
            _sel = Math.Clamp(_sel, 0, v.Contests.Count - 1); var c = v.Contests[_sel]; sel = c;
            string state = c.Cancelled ? L.T("lvu_state_off") : c.Paid ? L.F("lvu_state_paid", c.Winner == "*" ? L.T("lvu_you") : c.Winner) : c.Drawn ? L.T("lvu_state_drawn") : L.F("lvu_state_open", c.DaysUntil);
            _detail.AddChild(UiKit.Body(state));
            _detail.AddChild(UiKit.Body(L.F("lvu_contest_detail", Money(c.PurseMites), L.T(c.Patron ? "lvu_src_patron" : "lvu_src_treasury"), Money(c.Fee), c.Entrants.Count)));
            _detail.AddChild(UiKit.Hint(L.F("lvu_rating", c.HeroRating), true));
            if (c.Entrants.Count > 0) _detail.AddChild(UiKit.Title(L.T("lvu_entrants")));
            foreach (var e in c.Entrants) _detail.AddChild(UiKit.Body(L.F("lvu_entrant_row", e.Hero ? L.T("lvu_you") : e.Name, e.OddsPm / 10)));
            if (c.Kind == ContestKind.Archery && c.HeroEntered) _detail.AddChild(UiKit.Body(c.HeroScore >= 0 ? L.F("lvu_score", c.HeroScore) : L.T("lvu_not_shot")));
            if (c.Kind == ContestKind.Wrestling)
            {
                _detail.AddChild(UiKit.Hint(L.T("lvu_wrestle_note"), true));
                foreach (var b in c.Bouts) _detail.AddChild(UiKit.Body(L.F("lvu_bout_row", b.Round + 1, b.A.Length == 0 ? L.T("lvu_you") : b.A, b.B.Length == 0 ? L.T("lvu_bye") : b.B, b.Winner.Length == 0 ? L.T("lvu_pending") : b.Winner == "*" ? L.T("lvu_you") : b.Winner)));
            }
        }
        ContestBetRow? book = sel?.Bet;
        if (sel != null) { _runner = book == null ? 0 : Math.Clamp(_runner, 0, Math.Max(0, book.Runners.Count - 1)); BuildBook(sel, book); }
        string? bwhy = sel == null ? L.T("lvu_contest_none") : book is not { Open: true } ? L.T("lvu_why_book_shut") : v.CoinMites < _stake ? L.T("vcu_why_poor") : null;
        string? ewhy = sel == null ? L.T("lvu_contest_none") : sel.Cancelled || sel.Paid ? L.T("lvu_why_done") : sel.HeroEntered ? L.T("lvu_why_in") : sel.Drawn ? L.T("lvu_why_late")
            : sel.Entrants.Count >= Contests.MaxEntrants ? L.T("lvu_why_full") : !sel.CanEnter ? L.T("lvu_why_poor") : null;
        string? swhy = sel == null ? L.T("lvu_contest_none") : sel.Kind != ContestKind.Archery ? L.T("lvu_why_not_archery") : !sel.CanShoot ? L.T("lvu_why_not_now") : null;
        var s2 = sel;
        Act(sel == null ? L.T("lvu_btn_enter") : L.F("lvu_btn_enter_fee", Money(sel.Fee)), "leisure.enter", () => { if (s2 != null) { _link.Enter(s2.Id); _link.Refresh(); } }, ewhy, 240);
        Act(L.T("lvu_btn_shoot"), "leisure.shoot", () => { if (s2 != null) { _link.Shoot(s2.Id); _link.Refresh(); } }, swhy, 190);
        string? rwhy = book == null || book.Runners.Count < 2 ? L.T("lvu_why_book_shut") : null;
        Act(L.T("lvu_btn_runner"), "leisure.runner", () => { _runner++; Build(); }, rwhy, 190);
        Act(L.T("vcu_stake_less"), "leisure.less", () => { _stake = Math.Max(StakeMin, _stake - StakeStep); Build(); }, _stake <= StakeMin ? L.T("vcu_why_min") : null, 150);
        Act(L.T("vcu_stake_more"), "leisure.more", () => { _stake = Math.Min(StakeMax, _stake + StakeStep); Build(); }, _stake >= StakeMax ? L.T("vcu_why_max") : null, 150);
        string runnerName = book == null || book.Runners.Count == 0 ? "" : RunnerName(book.Runners[Math.Clamp(_runner, 0, book.Runners.Count - 1)]);
        Act(L.F("vcu_btn_back", runnerName), "leisure.bet", () => { if (book != null && s2 != null) { _link.Bet(book.Pool, Math.Clamp(_runner, 0, book.Runners.Count - 1), _stake); _link.Refresh(); } }, bwhy, 220);
    }

    static string RunnerName(RunnerRow r) => r.Hero ? L.T("lvu_you") : r.Name;

    /// <summary>The book on a contest (P8-CL-2): a row for each runner with the town's odds and the stakes laid, the chosen runner marked, and what the chosen stake would return.</summary>
    void BuildBook(ContestRow c, ContestBetRow? book)
    {
        _detail.AddChild(new HSeparator());
        _detail.AddChild(UiKit.Title(L.T("lvu_book_head")));
        if (book == null || book.Runners.Count == 0) { _detail.AddChild(UiKit.Hint(L.T(c.Cancelled ? "lvu_book_shut" : "lvu_book_wait"), true)); return; }
        _detail.AddChild(UiKit.Hint(L.T(book.Open ? "lvu_book_open" : "lvu_book_shut"), true));
        foreach (var r in book.Runners)
            _detail.AddChild(UiKit.Body((r.Side == _runner ? "> " : "  ") + L.F("lvu_runner_row", RunnerName(r), r.OddsPm / 10, Money(r.Staked), Money(r.HeroStaked))));
        _detail.AddChild(UiKit.Body(L.F("vcu_stake", Money(_stake), Money(StakeMax))));
        if (book.Open)
        {
            var pick = book.Runners[Math.Clamp(_runner, 0, book.Runners.Count - 1)];
            _detail.AddChild(UiKit.Hint(L.F("lvu_book_quote", Money(_stake), RunnerName(pick), Money(ContestBetRow.Quote(book, pick.Side, _stake)), ViceDuty), true));
        }
    }

    // ------------------------------------------------------------------ tab 2: the minstrel

    void BuildMinstrel(LeisureScreenView v)
    {
        var m = v.Minstrel;
        _list.AddChild(UiKit.Title(L.T("lvu_circuit_head"), true));
        if (m.Circuit.Count == 0) _list.AddChild(UiKit.Body(L.T("lvu_circuit_none")));
        foreach (var s in m.Circuit) _list.AddChild(UiKit.Body(L.F("lvu_circuit_row", s.Name, s.DistanceM / 1000) + (s.ThisSeason ? L.T("lvu_circuit_now") : "") + (s.Here ? L.T("lvu_circuit_here") : "")));
        _list.AddChild(UiKit.Hint(L.T("lvu_circuit_note"), true));
        _detail.AddChild(UiKit.Title(L.T("lvu_tab_minstrel")));
        _detail.AddChild(UiKit.Body(m.HasInstrument ? L.F("lvu_m_inst", L.T("lvu_inst_" + m.Instrument), m.Skill, m.Played, Money(m.EarnedMites)) : L.T("lvu_m_no_inst")));
        _detail.AddChild(UiKit.Body(m.TavernHere ? L.F("lvu_m_tavern", Money(m.TavernPayMites)) : L.T("lvu_m_no_tavern")));
        _detail.AddChild(UiKit.Body(L.T(m.FairToday ? "lvu_m_fair" : "lvu_m_nofair")));
        _detail.AddChild(UiKit.Body(m.KeptBy >= 0 ? L.F("lvu_m_hall_kept", m.KeptByName) : L.F(m.CanKeep ? "lvu_m_hall_can" : "lvu_m_hall_low", Minstrels.HallMinSkill)));
        string? twhy = !m.HasInstrument ? L.T("lvu_m_no_inst") : !m.TavernHere ? L.T("lvu_m_no_tavern") : m.PlayedToday ? L.T("lvu_why_played") : null;
        string? fwhy = !m.HasInstrument ? L.T("lvu_m_no_inst") : !m.FairToday ? L.T("lvu_m_nofair") : m.PlayedToday ? L.T("lvu_why_played") : null;
        string? kwhy = !m.HasInstrument ? L.T("lvu_m_no_inst") : m.KeptBy >= 0 ? L.T("lvu_why_kept") : !m.CanKeep ? L.F("lvu_m_hall_low", Minstrels.HallMinSkill) : null;
        Act(L.T("lvu_btn_tavern"), "leisure.play_tavern", () => { _link.PlayTavern(); _link.Refresh(); }, twhy);
        Act(L.T("lvu_btn_fair"), "leisure.play_fair", () => { _link.PlayFair(); _link.Refresh(); }, fwhy);
        Act(L.T("lvu_btn_hall"), "leisure.keep_hall", () => { _link.KeepHall(); _link.Refresh(); }, kwhy, 230);
    }

    // ------------------------------------------------------------------ input and the clock

    public override void _Process(double delta)
    {
        if ((_clock += delta) > (_shown == null ? 0.15 : 1.0))
        {
            _clock = 0; _link.Refresh();
            if (!ReferenceEquals(_link.View(), _shown) || _status.Text != _link.Last()) Build();
        }
        if (ShotPath == null || ++_shotWait != 12) return;
        var img = GetViewport().GetTexture().GetImage();
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ShotPath) ?? ".");
        GD.Print($"[leisure] screenshot {ShotPath}: {img.SavePng(ShotPath)}");
        GetTree().Quit();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!Visible) return;
        bool handled = true;
        if (Actions.Pressed(e, "leisure.next_tab")) SetTab(_tab + 1);
        else if (Actions.Pressed(e, "leisure.prev_tab")) SetTab(_tab + 2);
        else if (Actions.Pressed(e, "leisure.up")) { _sel = Math.Max(0, _sel - 1); _runner = 0; Build(); }
        else if (Actions.Pressed(e, "leisure.down")) { _sel++; _runner = 0; Build(); }
        else
        {
            handled = false;
            foreach (var (id, (run, why)) in _keyed.ToList())
                if (Actions.Pressed(e, id)) { if (why == null) run(); handled = true; break; }
        }
        if (handled) GetViewport().SetInputAsHandled();
    }

    /// <summary>Dev (smoke, shots): a made-up view: two hives of the hero's, a swarm and a seller, an archery contest open to enter and a wrestling bracket, and a minstrel with a lute.</summary>
    public static LeisureScreenView Demo()
    {
        var hives = new List<HiveRow> { new(1, 0, "Saltmouth", 720, 5_400, true, 0, 9_800, 8_200, 820, 1), new(2, 0, "Saltmouth", 410, 3_100, true, -1, 5_600, 1_700, 170, 0) };
        var ents = new List<EntrantRow> { new("Ada Marsh", false, 340), new("Ewan Reed", false, 280), new("", true, 380) };
        var contests = new List<ContestRow>
        {
            new(1, ContestKind.Archery, 0, "Saltmouth", 85, 5, 1_200, 60, ents, false, true, false, -1, false, false, false, "", 0, false, [], 42),
            new(2, ContestKind.Wrestling, 0, "Saltmouth", 85, 5, 900, 60, ents, true, false, false, -1, true, false, false, "", 0, true, [new BoutRow(0, 0, "Ada Marsh", "", ""), new BoutRow(0, 1, "Ewan Reed", "Osric Thatcher", "Ewan Reed")], 55,
                new ContestBetRow(7, true, 640, [new RunnerRow(0, "Ada Marsh", false, 340, 200, 0, 588_235), new RunnerRow(1, "Ewan Reed", false, 280, 160, 0, 571_428), new RunnerRow(2, "", true, 380, 280, 100, 736_842)])),
        };
        var circuit = new List<CircuitStopRow> { new(1, "Northford", 9_000, true, false), new(2, "Reedham", 14_000, false, false), new(0, "Saltmouth", 20_000, false, true) };
        var m = new MinstrelRow(true, "lute", 42, 5, 310, -1, "", true, true, false, false, 120, circuit);
        return new LeisureScreenView(80, 21, 0, "Saltmouth", 31, 10, 39, false, hives, [new SwarmRow(1, 450, 3)], [new SellerRow(7, "Wynn Hale", 300)], 1, 300,
            [new YearRow(1, 980, 14, 90_000, 9_000, 12, 2)], contests, m, 5_000);
    }
}

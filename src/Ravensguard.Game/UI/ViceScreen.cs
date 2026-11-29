using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Ravensguard.Game.Inputs;
using Ravensguard.Game.UI.NewGame;
using Ravensguard.Sim.Vice;

namespace Ravensguard.Game.UI;

/// <summary>What the vice screen can do: each is a recorded hero command through the vice desk (<see cref="ViceDesk"/>), issued by the street view, and the street view keeps the latest answer line.</summary>
public sealed class ViceLink
{
    public required Func<ViceScreenView?> View { get; init; }
    /// <summary>The latest answer of the desk to a vice command (empty when none).</summary>
    public required Func<string> Last { get; init; }
    /// <summary>Person, tables (else dice), stake in mites, loaded dice or a palmed piece.</summary>
    public required Action<ulong, bool, long, bool> Play { get; init; }
    public required Action<int, int, long> Bet { get; init; }
    public required Action<ViceKind, ViceStance> SetLaw { get; init; }
    public required Action<ulong> Licence { get; init; }
    public required Action<ulong> Visit { get; init; }
    /// <summary>Asks for a fresh view soon (after an act).</summary>
    public Action Refresh { get; init; } = () => { };
}

/// <summary>
/// The vice screen (P8-LV-3's front end; gambling spec 1): four tabs over the barrier's <see cref="ViceScreenView"/>. Tables: dice or tables against a townsman at a stake, with loaded dice and the warning of what a seen
/// and an unseen cheat cost before it is played. Bets: the pools of the fair's bouts, the pits and the contests, the town's weights and what a stake would return. The law: what the place says of each vice and what the faith
/// thinks, and a lord's own order for his fief. Houses: the gaming houses and the baths of the region, the licence of the house that is his, and a visit to the baths (one line of text). Every act shows its key; Tab
/// turns the tabs; Esc goes back. A modal screen (the Vice context, alone with Global). It keeps no game state but the tab, the chosen row, the stake and whether the dice are loaded.
/// </summary>
public partial class ViceScreen : Control
{
    public const int StakeStep = 10, StakeMin = 10, StakeMax = 500;
    readonly ScreenRouter _router;
    readonly ViceLink _link;
    VBoxContainer _list = null!, _detail = null!;
    HFlowContainer _acts = null!, _tabs = null!;
    Label _head = null!, _status = null!, _pick = null!;
    ViceScreenView? _shown;
    int _tab, _sel, _shotWait;
    long _stake = 50;
    bool _cheat;
    double _clock;
    readonly Dictionary<string, (Action Run, string? Why)> _keyed = [];
    /// <summary>The action buttons of the shown tab by action id (the smoke reads them).</summary>
    public Dictionary<string, Button> ActButtons { get; } = [];
    public int Tab => _tab;
    public string? ShotPath { get; init; }
    public int StartTab { init => _tab = Math.Clamp(value, 0, 3); }

    public ViceScreen(ScreenRouter router, ViceLink link) { _router = router; _link = link; }

    public override void _Ready()
    {
        ActiveContexts.Enter(InputContext.Vice);
        var margin = UiKit.Margin(this, 12);
        var root = new VBoxContainer(); root.AddThemeConstantOverride("separation", 4); margin.AddChild(root);
        root.AddChild(UiKit.Title(L.T("vcu_title"), true));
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

    public override void _ExitTree() => ActiveContexts.Exit(InputContext.Vice);

    static string Money(long mites) => UiKit.Money(mites);
    static string Stance(ViceStance s) => L.T("vcu_stance_" + s.ToString().ToLowerInvariant());
    static string KindName(ViceKind k) => L.T(k == ViceKind.Gaming ? "vcu_kind_gaming" : "vcu_kind_stews");

    Button Act(string text, string action, Action run, string? why = null, int w = 170)
    {
        var b = UiKit.Key(text, action, w, 30); b.Disabled = why != null; if (why != null) b.TooltipText = why;
        b.Pressed += () => { if (why == null) run(); };
        _acts.AddChild(b); _keyed[action] = (run, why); ActButtons[action] = b;
        return b;
    }

    void Row(string line, int index, string? tip = null)
    {
        var b = new Button { Text = line, Alignment = HorizontalAlignment.Left, ClipText = true, ToggleMode = true, ButtonPressed = _sel == index, CustomMinimumSize = new Vector2(0, 26), SizeFlagsHorizontal = SizeFlags.ExpandFill, TooltipText = tip ?? line };
        int i = index; b.Pressed += () => { _sel = i; Build(); };
        _list.AddChild(b);
    }

    static void Clear(Node n) { foreach (var c in n.GetChildren()) { n.RemoveChild(c); c.QueueFree(); } }

    void Build()
    {
        _shown = _link.View();
        var v = _shown;
        Clear(_tabs); Clear(_list); Clear(_detail); Clear(_acts); _keyed.Clear(); ActButtons.Clear();
        string[] names = ["vcu_tab_tables", "vcu_tab_bets", "vcu_tab_law", "vcu_tab_houses"];
        for (int i = 0; i < names.Length; i++)
        {
            int ti = i;
            var b = new Button { Text = L.T(names[i]), ToggleMode = true, ButtonPressed = _tab == i, CustomMinimumSize = new Vector2(110, 28), ClipText = true };
            b.Pressed += () => SetTab(ti);
            _tabs.AddChild(b);
        }
        var prev = UiKit.Key(L.T("vcu_tab_prev"), "vice.prev_tab", 190, 28); prev.Pressed += () => SetTab(_tab + 3); _tabs.AddChild(prev);
        var next = UiKit.Key(L.T("vcu_tab_next"), "vice.next_tab", 190, 28); next.Pressed += () => SetTab(_tab + 1); _tabs.AddChild(next);
        _status.Text = _link.Last();
        _status.Visible = _status.Text.Length > 0;
        _pick.Text = L.F("vcu_pick_hint", InputBootstrap.Hint("vice.up"), InputBootstrap.Hint("vice.down"));
        if (v == null) { _head.Text = L.T("vcu_none"); return; }
        _head.Text = L.F("vcu_head", v.Place.Length > 0 ? v.Place : L.T("vcu_nowhere"), Money(v.CoinMites));
        Meet(v);
        switch (_tab)
        {
            case 0: BuildTables(v); break;
            case 1: BuildBets(v); break;
            case 2: BuildLaw(v); break;
            default: BuildHouses(v); break;
        }
        var back = UiKit.Key(L.T("UI_BACK"), "menu.back", 150, 30); back.Pressed += _router.Pop; _acts.AddChild(back);
    }

    void SetTab(int t) { _tab = (t % 4 + 4) % 4; _sel = 0; Build(); }

    /// <summary>
    /// P8-CL-2: the hero meets a vice (the hints on gambling and the stews wait for this, not for the world to hold one): the tables of a place where gaming is not banned, or a gaming house in the place, are gaming
    /// met; a bathhouse in the place, once the houses tab is open, is the stews met.
    /// </summary>
    void Meet(ViceScreenView v)
    {
        if (v.Place.Length == 0) return;
        if (v.Gaming != ViceStance.Banned || v.Houses.Any(h => h.Kind == ViceKind.Gaming && h.Place == v.Place)) Ravensguard.Game.Onboarding.HintRelay.Raise("gaming_seen");
        if (_tab == 3 && v.Houses.Any(h => h.Kind == ViceKind.Stews && h.Place == v.Place)) Ravensguard.Game.Onboarding.HintRelay.Raise("stews_seen");
    }

    void StakeAct()
    {
        Act(L.T("vcu_stake_less"), "vice.less", () => { _stake = Math.Max(StakeMin, _stake - StakeStep); Build(); }, _stake <= StakeMin ? L.T("vcu_why_min") : null, 150);
        Act(L.T("vcu_stake_more"), "vice.more", () => { _stake = Math.Min(StakeMax, _stake + StakeStep); Build(); }, _stake >= StakeMax ? L.T("vcu_why_max") : null, 150);
        _detail.AddChild(UiKit.Body(L.F("vcu_stake", Money(_stake), Money(StakeMax))));
    }

    // ------------------------------------------------------------------ tab 0: the tables

    OpponentView? Opp(ViceScreenView v) { if (v.Opponents.Count == 0) return null; _sel = Math.Clamp(_sel, 0, v.Opponents.Count - 1); return v.Opponents[_sel]; }

    void BuildTables(ViceScreenView v)
    {
        _list.AddChild(UiKit.Hint(L.F("vcu_law_line", Stance(v.Gaming)), true));
        if (v.Opponents.Count == 0) _list.AddChild(UiKit.Body(L.T("vcu_opp_none")));
        for (int i = 0; i < v.Opponents.Count; i++) { var o = v.Opponents[i]; Row(L.F("vcu_opp_row", o.Name, o.Age, o.TablesPm / 10), i); }
        _detail.AddChild(UiKit.Title(L.T("vcu_tab_tables")));
        var opp = Opp(v);
        bool banned = v.Gaming == ViceStance.Banned;
        if (banned) _detail.AddChild(UiKit.Body(L.T("vcu_banned_note")));
        if (opp != null)
        {
            _detail.AddChild(UiKit.Body(L.F("vcu_opp_detail", opp.Name, opp.TablesPm / 10, opp.DicePm / 10)));
            _detail.AddChild(UiKit.Hint(L.T("vcu_how_dice"), true));
            if (_cheat)
            {
                var warn = UiKit.Body(L.F("vcu_cheat_odds", opp.Name, opp.SeenPm / 10, opp.DiceCheatPm / 10, opp.TablesCheatPm / 10)); warn.AddThemeColorOverride("font_color", PixelTheme.Gold); _detail.AddChild(warn);
                _detail.AddChild(UiKit.Body(L.T("vcu_cheat_seen")));
                _detail.AddChild(UiKit.Body(L.T("vcu_cheat_unseen")));
            }
        }
        StakeAct();
        _detail.AddChild(UiKit.Hint(L.F("vcu_record", v.Games, Money(v.Won), Money(v.Lost), v.Cheats, v.Caught), true));
        string? why = banned ? L.T("vcu_banned_note") : opp == null ? L.T("vcu_opp_none") : v.CoinMites < _stake ? L.T("vcu_why_poor") : null;
        var o2 = opp;
        Act(L.T(_cheat ? "vcu_btn_dice_cheat" : "vcu_btn_dice"), "vice.dice", () => { if (o2 != null) { _link.Play(o2.Person, false, _stake, _cheat); _link.Refresh(); } }, why);
        Act(L.T(_cheat ? "vcu_btn_tables_cheat" : "vcu_btn_tables"), "vice.tables", () => { if (o2 != null) { _link.Play(o2.Person, true, _stake, _cheat); _link.Refresh(); } }, why);
        Act(L.T(_cheat ? "vcu_cheat_on" : "vcu_cheat_off"), "vice.cheat", () => { _cheat = !_cheat; Build(); }, null, 190);
    }

    // ------------------------------------------------------------------ tab 1: the pools

    PoolRow? Pool(ViceScreenView v) { if (v.Pools.Count == 0) return null; _sel = Math.Clamp(_sel, 0, v.Pools.Count - 1); return v.Pools[_sel]; }

    static string SideName(PoolRow p, int side)
    {
        string n = side == 0 ? p.SideA : p.SideB;
        if (n.Length > 0) return n;
        return L.T(p.Kind == PoolKind.Pit ? (side == 0 ? "vcu_bird_a" : "vcu_bird_b") : (side == 0 ? "vcu_side_a" : "vcu_side_b"));
    }

    void BuildBets(ViceScreenView v)
    {
        if (v.Pools.Count == 0) _list.AddChild(UiKit.Body(L.T("vcu_pool_none")));
        for (int i = 0; i < v.Pools.Count; i++) { var p = v.Pools[i]; Row(L.F("vcu_pool_row", L.T("vcu_pkind_" + p.Kind.ToString().ToLowerInvariant()), SideName(p, 0), SideName(p, 1)), i); }
        _detail.AddChild(UiKit.Title(L.T("vcu_tab_bets")));
        var pool = Pool(v);
        if (pool != null)
        {
            int ra = Math.Max(1, pool.RatingA), rb = Math.Max(1, pool.RatingB), pa = ra * 100 / (ra + rb);
            _detail.AddChild(UiKit.Body(L.F("vcu_pool_detail", L.T("vcu_pkind_" + pool.Kind.ToString().ToLowerInvariant()), pool.Place, SideName(pool, 0), pa, SideName(pool, 1), 100 - pa)));
            _detail.AddChild(UiKit.Body(L.F("vcu_pool_staked", Money(pool.StakedA), Money(pool.StakedB), Money(pool.HeroA), Money(pool.HeroB))));
            _detail.AddChild(UiKit.Hint(L.F("vcu_pool_pay", Money(_stake), Money(ViceScreenView.PayoutIfWin(pool, 0, _stake)), Money(ViceScreenView.PayoutIfWin(pool, 1, _stake)), ViceScreenView.DutyPct), true));
        }
        StakeAct();
        string? why = pool == null ? L.T("vcu_pool_none") : v.CoinMites < _stake ? L.T("vcu_why_poor") : null;
        var p2 = pool;
        Act(L.F("vcu_btn_back", p2 == null ? "" : SideName(p2, 0)), "vice.bet_a", () => { if (p2 != null) { _link.Bet(p2.Id, 0, _stake); _link.Refresh(); } }, why, 220);
        Act(L.F("vcu_btn_back", p2 == null ? "" : SideName(p2, 1)), "vice.bet_b", () => { if (p2 != null) { _link.Bet(p2.Id, 1, _stake); _link.Refresh(); } }, why, 220);
    }

    // ------------------------------------------------------------------ tab 2: the law

    void BuildLaw(ViceScreenView v)
    {
        _list.AddChild(UiKit.Title(L.F("vcu_law_head", v.Place.Length > 0 ? v.Place : L.T("vcu_nowhere")), true));
        _list.AddChild(UiKit.Body(L.F("vcu_law_gaming", Stance(v.Gaming), L.T("vcu_desc_" + v.Gaming.ToString().ToLowerInvariant()))));
        _list.AddChild(UiKit.Body(L.F("vcu_law_stews", Stance(v.Stews), L.T("vcu_desc_" + v.Stews.ToString().ToLowerInvariant()))));
        _list.AddChild(UiKit.Hint(L.F("vcu_licence_fee", Money(ViceLaw.LicenceOf(ViceKind.Gaming)), Money(ViceLaw.LicenceOf(ViceKind.Stews))), true));
        _detail.AddChild(UiKit.Title(L.T("vcu_faith_head")));
        _detail.AddChild(UiKit.Body(L.T("vcu_faith_" + v.Faith.ToString().ToLowerInvariant())));
        _detail.AddChild(UiKit.Body(L.T(v.HeroLord ? "vcu_law_lord" : "vcu_law_notlord")));
        string? why = v.HeroLord ? null : L.T("vcu_law_notlord");
        var next = (ViceStance)(((int)v.Gaming + 1) % 3); var nextS = (ViceStance)(((int)v.Stews + 1) % 3);
        Act(L.F("vcu_btn_law_gaming", Stance(next)), "vice.law_gaming", () => { _link.SetLaw(ViceKind.Gaming, next); _link.Refresh(); }, why, 220);
        Act(L.F("vcu_btn_law_stews", Stance(nextS)), "vice.law_stews", () => { _link.SetLaw(ViceKind.Stews, nextS); _link.Refresh(); }, why, 220);
    }

    // ------------------------------------------------------------------ tab 3: the houses

    HouseRowView? House(ViceScreenView v) { if (v.Houses.Count == 0) return null; _sel = Math.Clamp(_sel, 0, v.Houses.Count - 1); return v.Houses[_sel]; }

    void BuildHouses(ViceScreenView v)
    {
        if (v.Houses.Count == 0) _list.AddChild(UiKit.Body(L.T("vcu_house_none")));
        for (int i = 0; i < v.Houses.Count; i++) { var h = v.Houses[i]; Row(L.F("vcu_house_row", KindName(h.Kind), h.Place, Stance(h.Stance)) + (h.Hero ? " " + L.T("vcu_house_yours") : ""), i); }
        _detail.AddChild(UiKit.Title(L.T("vcu_tab_houses")));
        var house = House(v);
        if (house != null)
        {
            string lic = house.Stance == ViceStance.Free ? L.T("vcu_lic_none") : house.LicencePaid ? L.T("vcu_lic_paid") : L.F("vcu_lic_due", Money(house.LicenceMites));
            _detail.AddChild(UiKit.Body(L.F("vcu_house_detail", KindName(house.Kind), house.Place, Stance(house.Stance), lic)));
            _detail.AddChild(UiKit.Body(L.F("vcu_house_books", Money(house.BoxMites), Money(house.TakingsSeason), Money(house.TakingsTotal), house.Raids)));
            if (house.Sick > 0) _detail.AddChild(UiKit.Body(L.F("vcu_house_sick", house.Sick)));
            if (house.Kind == ViceKind.Stews) _detail.AddChild(UiKit.Hint(L.F("vcu_visit_note", Money(ViceEngine.BathFee)), true));
        }
        _detail.AddChild(UiKit.Hint(L.T("vcu_found_hint"), true));
        var h2 = house;
        string? lwhy = h2 == null ? L.T("vcu_house_none") : !h2.Hero ? L.T("vcu_not_yours") : h2.Stance != ViceStance.Licensed ? L.T("vcu_no_licence_needed") : h2.LicencePaid ? L.T("vcu_licence_held") : null;
        string? vwhy = h2 == null ? L.T("vcu_house_none") : h2.Kind != ViceKind.Stews ? L.T("vcu_not_baths") : v.CoinMites < ViceEngine.BathFee ? L.T("vcu_why_poor") : null;
        Act(L.T("vcu_btn_licence"), "vice.licence", () => { if (h2 != null) { _link.Licence(h2.Business); _link.Refresh(); } }, lwhy, 200);
        Act(L.T("vcu_btn_visit"), "vice.visit", () => { if (h2 != null) { _link.Visit(h2.Business); _link.Refresh(); } }, vwhy, 200);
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
        GD.Print($"[vice] screenshot {ShotPath}: {img.SavePng(ShotPath)}");
        GetTree().Quit();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!Visible) return;
        bool handled = true;
        if (Actions.Pressed(e, "vice.next_tab")) SetTab(_tab + 1);
        else if (Actions.Pressed(e, "vice.prev_tab")) SetTab(_tab + 3);
        else if (Actions.Pressed(e, "vice.up")) { _sel = Math.Max(0, _sel - 1); Build(); }
        else if (Actions.Pressed(e, "vice.down")) { _sel++; Build(); }
        else
        {
            handled = false;
            foreach (var (id, (run, why)) in _keyed.ToList())
                if (Actions.Pressed(e, id)) { if (why == null) run(); handled = true; break; }
        }
        if (handled) GetViewport().SetInputAsHandled();
    }

    /// <summary>Dev (smoke, shots): a made-up view of a small town: five townsfolk, a bout and a pit to bet on, the law, a gaming house and a bathhouse of the hero's.</summary>
    public static ViceScreenView Demo(bool lord = false)
    {
        var opps = new List<OpponentView>
        {
            new(1, "Ada Marsh", 34, 520, 500, 620, 650, 380), new(2, "Ewan Reed", 51, 470, 500, 570, 650, 610), new(3, "Hild Cooper", 28, 500, 500, 600, 650, 450),
            new(4, "Osric Thatcher", 40, 540, 500, 640, 650, 500), new(5, "Wulfric Fuller", 62, 490, 500, 590, 650, 700),
        };
        var pools = new List<PoolRow>
        {
            new(1, PoolKind.Bout, 0, "Saltmouth", 0, 1, "Godric Hale", "Aldous Penn", 112, 98, 220, 180, 50, 0),
            new(2, PoolKind.Pit, 0, "Saltmouth", 0, 0, "", "", 70, 55, 90, 140, 0, 0),
            new(3, PoolKind.Contest, 0, "Saltmouth", 0, 0, "", "", 1, 1, 0, 0, 0, 0),
        };
        var houses = new List<HouseRowView>
        {
            new(11, ViceKind.Stews, 0, "Saltmouth", true, ViceStance.Licensed, false, 1, 0, 1_240, 310, 2_450, ViceLaw.StewsLicence),
            new(12, ViceKind.Gaming, 0, "Saltmouth", false, ViceStance.Licensed, true, 0, 0, 2_800, 520, 4_100, ViceLaw.GamingLicence),
        };
        return new ViceScreenView(0, "Saltmouth", ViceStance.Licensed, ViceStance.Banned, ViceView.Frown, lord, 0, opps, pools, houses, 7, 420, 310, 2, 1, 5_000, 120);
    }
}

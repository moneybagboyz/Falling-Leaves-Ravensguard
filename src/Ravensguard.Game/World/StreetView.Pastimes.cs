using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Ravensguard.Game.UI;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Leisure;
using Ravensguard.Sim.Trade;
using Ravensguard.Sim.Vice;

namespace Ravensguard.Game.World;

/// <summary>
/// The street view's side of the pastimes (P8-LV-3 and P8-LV-5 front ends): the Q menu's two verbs, the vice screen over the view the barrier built (<see cref="ViceScreenBuilder"/>) with every act a recorded <c>vc:</c> hero
/// command, and the leisure screen over <see cref="LeisureScreens"/> with every act run on the tick worker between two hours through the leisure desk. The sim's answer is toasted once and kept as the screen's status line.
/// No state here but the latest views, answers and what is being asked.
/// </summary>
public partial class StreetView
{
    ViceScreenView? _viceView; Task<ViceScreenView?>? _viceTask; string _viceLast = ""; long _viceSeen;
    LeisureScreenView? _lzView; Task<LeisureScreenView?>? _lzTask; string _lzLast = ""; Task<(string Key, object[] Args)>? _lzAct;

    // ------------------------------------------------------------------ the vice screen

    ViceLink ViceLinkFor() => new()
    {
        View = () => _viceView,
        Last = () => _viceLast,
        Play = (p, tables, stake, cheat) => _heroLink?.Issue(tables ? ViceDesk.Tables(new EntityId(p), HeroSettlement(), stake, cheat, HeroNow()) : ViceDesk.Dice(new EntityId(p), HeroSettlement(), stake, cheat, HeroNow())),
        Bet = (pool, side, stake) => _heroLink?.Issue(ViceDesk.Bet(pool, side, stake, HeroNow())),
        SetLaw = (kind, stance) => _heroLink?.Issue(ViceDesk.SetLaw(HeroSettlement(), kind, stance, HeroNow())),
        Licence = b => _heroLink?.Issue(ViceDesk.Licence(new EntityId(b), HeroNow())),
        Visit = b => _heroLink?.Issue(ViceDesk.Visit(new EntityId(b), HeroNow())),
        Refresh = RefreshVice,
    };

    void RefreshVice()
    {
        if (_viceTask is { IsCompleted: true } t) { if (t.IsCompletedSuccessfully && t.Result != null) _viceView = t.Result; _viceTask = null; }
        if (_viceTask != null || Runtime is not { } rt || _heroLink == null) return;
        int s = HeroSettlement(), day = (int)(HeroNow() / 86400); long coin = _heroLink.View?.CoinMites ?? 0;
        _viceTask = Bar(rt, () => (ViceScreenView?)ViceScreenBuilder.Of(rt.State, s, day, coin));
    }

    void OpenVice(int tab)
    {
        if (_router == null || _heroLink == null || _router.Top is ViceScreen) return;
        RefreshVice();
        _router.Push(new ViceScreen(_router, ViceLinkFor()) { StartTab = tab });
    }

    // ------------------------------------------------------------------ the leisure screen

    LeisureActions LeisureActionsFor() => new()
    {
        View = () => _lzView,
        Last = () => _lzLast,
        Catch = id => LzAct(d => d.World.SkepCells().Where(c => !d.Book.Bees.Live.Any(h => h.HasCell && h.X == c.X && h.Y == c.Y && h.Z == c.Z)).Select(c => ((int X, int Y, int Z)?)c).FirstOrDefault() is { } cell
            ? (d.CatchSwarm(id, cell) != null ? Say("lvu_catch_ok") : Say("lvu_catch_fail")) : Say("lvu_skep_none")),
        Buy = keeper => LzAct(d => d.World.SkepCells().Where(c => !d.Book.Bees.Live.Any(h => h.HasCell && h.X == c.X && h.Y == c.Y && h.Z == c.Z)).Select(c => ((int X, int Y, int Z)?)c).FirstOrDefault() is { } cell
            ? (d.BuySwarm(keeper, cell) ? Say("lvu_buy_ok") : Say("lvu_buy_fail")) : Say("lvu_skep_none")),
        Enter = id => LzAct(d => d.Enter(id) ? Say("lvu_enter_ok") : Say("lvu_enter_fail")),
        Shoot = id => LzAct(d =>
        {
            if (!d.Shoot(id)) return Say("lvu_shoot_fail");
            var c = d.Book.Contests.Contests[id]; int i = c.Entrants.IndexOf(d.World.HeroId.Value);
            return Say("lvu_shoot_ok", i >= 0 && i < c.Scores.Count ? c.Scores[i] : 0);
        }),
        PlayTavern = () => { int s = HeroSettlement(); LzAct(d => PlaySay(d.PlayTavern(s))); },
        PlayFair = () => { int s = HeroSettlement(); LzAct(d => PlaySay(d.PlayFair(s))); },
        KeepHall = () => { int s = HeroSettlement(); LzAct(d => d.KeepInHall(d.World.FiefOf(s)) ? Say("lvu_keep_ok") : Say("lvu_keep_fail")); },
        Bet = (pool, side, stake) => _heroLink?.Issue(ViceDesk.Bet(pool, side, stake, HeroNow())),                // P8-CL-2: a bet on a contest is the vice desk's recorded command
        Refresh = RefreshLeisure,
    };

    /// <summary>What a night's playing says: what was paid, the gifts, the tales told, or why nothing was played.</summary>
    static (string Key, object[] Args) PlaySay(PlayResult r) => !r.Played ? Say("lvu_play_" + r.Why) : Say(r.Meal ? "lvu_play_meal" : "lvu_play_ok", r.PayMites, r.GiftMites, r.Tales);

    static (string Key, object[] Args) Say(string key, params object[] args) => (key, args);

    void LzAct(Func<LeisureDesk, (string Key, object[] Args)> job)
    {
        if (Runtime is not { } rt || _lzAct != null) return;
        var link = LeisureLink.Attach(rt);
        _lzAct = Watch(link.Do(job), "leisure act");
    }

    void RefreshLeisure()
    {
        if (_lzTask is { IsCompleted: true } t) { if (t.IsCompletedSuccessfully && t.Result != null) _lzView = t.Result; _lzTask = null; }
        if (_lzTask != null || Runtime is not { } rt || _heroLink == null) return;
        var link = LeisureLink.Attach(rt); int s = HeroSettlement(); long coin = _heroLink.View?.CoinMites ?? 0;
        _lzTask = Watch(link.Do(d => (LeisureScreenView?)d.Screen(s, coin)), "leisure view");
    }

    void OpenLeisure(int tab)
    {
        if (_router == null || _heroLink == null || Runtime == null || _router.Top is LeisureScreen) return;
        RefreshLeisure();
        _router.Push(new LeisureScreen(_router, LeisureActionsFor()) { StartTab = tab });
    }

    // ------------------------------------------------------------------ per frame

    double _pastimeClock;

    /// <summary>Per frame: the desk's answers to vice commands toasted once (and kept for the screen's status line), the leisure act's answer when it is in.</summary>
    void PastimeTick(double delta)
    {
        if (_heroLink?.View is { } v)
            foreach (var r in v.Results.Where(r => r.Kind == HeroCommandKind.Vice && r.Seq > _viceSeen))
            {
                _viceSeen = r.Seq; _viceLast = r.Text;
                if (_router?.Top is LeisureScreen) { _lzLast = r.Text; _lzTask = null; RefreshLeisure(); }
                else if (_router?.Top is not ViceScreen) _router?.ShowToast(r.Text, 5f);
            }
        if (_lzAct is { IsCompleted: true } a)
        {
            _lzAct = null;
            if (a.IsCompletedSuccessfully)
            {
                var (key, args) = a.Result; _lzLast = L.F(key, args);
                if (_router?.Top is not LeisureScreen) _router?.ShowToast(_lzLast, 5f);
                _lzTask = null; RefreshLeisure();
            }
        }
    }

    /// <summary>The Q menu: the pastimes of the place (dice, bets, the law, the baths; the hives, the fair's contests, the minstrel).</summary>
    void PastimeVerbs(List<QMenu.Verb> v)
    {
        if (_heroLink == null) return;
        string? why = HeroSettlement() < 0 ? L.T("vcu_no_town") : null;
        v.Add(new(L.T("vcu_q_open"), () => OpenVice(0), why));
        v.Add(new(L.T("lvu_q_open"), () => OpenLeisure(0), Runtime == null ? L.T("MAP_NONE") : null));
    }

    // ------------------------------------------------------------------ dev (--ng-shot, smoke)

#if DEBUG
    /// <summary>Dev: the vice screen (<paramref name="tab"/>) over a made-up town; the demo's acts do nothing.</summary>
    public void DebugVice(int tab = 0, string? shot = null, bool lord = false)
    {
        if (_router == null) return;
        var view = ViceScreen.Demo(lord);
        _router.Push(new ViceScreen(_router, new ViceLink { View = () => view, Last = () => "", Play = (_, _, _, _) => { }, Bet = (_, _, _) => { }, SetLaw = (_, _) => { }, Licence = _ => { }, Visit = _ => { } }) { StartTab = tab, ShotPath = shot });
    }
#endif

#if DEBUG
    /// <summary>Dev: the leisure screen (<paramref name="tab"/>) over a made-up view.</summary>
    public void DebugLeisure(int tab = 0, string? shot = null)
    {
        if (_router == null) return;
        var view = LeisureScreen.Demo();
        _router.Push(new LeisureScreen(_router, new LeisureActions { View = () => view, Last = () => "", Catch = _ => { }, Buy = _ => { }, Enter = _ => { }, Shoot = _ => { }, PlayTavern = () => { }, PlayFair = () => { }, KeepHall = () => { } }) { StartTab = tab, ShotPath = shot });
    }
#endif
}

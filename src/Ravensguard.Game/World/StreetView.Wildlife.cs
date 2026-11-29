using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Ravensguard.Game.Inputs;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Live;
using Ravensguard.Sim.Travel;
using RegionData = Ravensguard.Sim.WorldGen.Region.Region;

namespace Ravensguard.Game.World;

/// <summary>
/// P8-LV-1, living wildlife (docs/specs/phase8/19-living-wildlife.md): the animals of the bubble around the hero, promoted from the books by <see cref="WildlifeBridge"/>. This file feeds the bridge the
/// home region's records (the tile game stock, farming's livestock row, the settlements), steps it with the hero and the people as watchers, applies the wolves' kills to the stock, draws the animals,
/// turns the hunt key into tracking and stalking a real animal (the old hour of hunting stays for when none is near), and makes the road's wolves and bear live animals.
/// </summary>
public partial class StreetView
{
    WildlifeBridge? _wild;
    WildlifeSprites? _wildSprites;
    long _wildRefreshSec = long.MinValue;
    WildlifeRecords? _wildRec;
    readonly List<ulong> _roadBeasts = [];
    /// <summary>The hero is within bow reach of a game animal (metres) and the tracks within this are named.</summary>
    const int TrackM = 200;

    WildlifeRecords? WildRecords()
    {
        if (Runtime is not { } rt || _source?.Region is not { } rg || rt.State.Production?.Resources is not { } layer) return null;
        var home = rt.State.HomeRegion; var farm = rt.State.Farming;
        var settlements = new List<WildSettlement>();
        for (int i = 0; i < rg.Settlements.Count; i++)
        {
            var s = rg.Settlements[i]; var lv = farm?.Livestock;
            bool has = lv != null && i < lv.Sheep.Length;
            settlements.Add(new WildSettlement(i, s.CenterX, s.CenterY, s.Households, has ? lv!.Sheep[i] : 0, has ? lv!.Oxen[i] + lv.Cows[i] : 0));
        }
        return new WildlifeRecords(home.Id, home.OriginXM, home.OriginYM, rt.State.Seed, layer, t => rg.Biomes[t], settlements);
    }

    /// <summary>Once per sim tick: refreshes the live set every 10 game seconds, steps the animals, and hands the wolves' kills to the stock.</summary>
    void StepWildlife()
    {
        if (Runtime is not { } rt || _world.Streamer == null || _source?.Content is not { } db) return;
        _wild ??= new WildlifeBridge(db);
        long now = _world.Clock.Now.Seconds; var time = _world.Clock.Now;
        if (_wildRefreshSec == long.MinValue || now - _wildRefreshSec >= 10 || now < _wildRefreshSec) { _wildRec = WildRecords(); if (_wildRec != null) _wild.Refresh([_wildRec], LodCentres(), now, time.Season, time.Year); _wildRefreshSec = now; }
        if (_wildRec is not { } rec) return;
        var home = rt.State.HomeRegion; var (hx, hy) = _world.WorldMm;
        var watchers = new List<WildlifeBridge.Watcher> { new(rt.State.Party?.Hero ?? EntityId.None, home.OriginXM * 1000 + hx, home.OriginYM * 1000 + hy, Actions.Held("world.sneak"), Actions.Held("world.sprint")) };
        foreach (var p in _lod.People.Take(24)) watchers.Add(new(p.Id, p.XMm, p.YMm, false, false));
        int aware = _travel?.AwarenessM(watchers[0].Sneaking, watchers[0].Running, false, _wx.State is Ravensguard.Sim.Weather.WeatherState.HeavyRain or Ravensguard.Sim.Weather.WeatherState.Thunderstorm) ?? 30;
        bool hard = time.Season == Season.Winter && _wx.SnowCover >= 0.75f;
        _wild.Step(now, time.Season, watchers, aware, hard, rt.State.Seed);
        foreach (var k in _wild.TakeKills()) WildlifeBridge.ApplyPredation(rec.Layer, k, (int)(now / TimeConst.SecondsPerDay));
        foreach (var th in _wild.TakeThreats()) if (th.Person == watchers[0].Person) _router?.ShowToast(L.T("WILD_WOLF_CLOSE"), 4f);
    }

    void SyncWildlife()
    {
        if (_wild == null || Runtime is not { } rt) return;
        _wildSprites ??= new WildlifeSprites(_ysort);
        var home = rt.State.HomeRegion;
        _wildSprites.Sync(_wild.Animals, home.OriginXM, home.OriginYM, 1f, _band < Band.Field);
    }

    /// <summary>The road's wolves and bear are live animals while the encounter is open: placed at the spawn point, closing on the hero.</summary>
    void WildRoadBegin(EncounterEvent ev)
    {
        if (_wild == null || Runtime is not { } rt) return;
        string arch = ev.Id == "wolves" ? "wolf" : ev.Id == "bear" ? "bear" : "";
        if (arch.Length == 0) return;
        var home = rt.State.HomeRegion;
        _roadBeasts.AddRange(_wild.SpawnRoad(arch, Math.Max(1, ev.Cast.Length), home.OriginXM * 1000 + ev.SpawnXMm, home.OriginYM * 1000 + ev.SpawnYMm, _world.Clock.Now.Seconds));
    }

    void WildRoadEnd() { if (_wild != null && _roadBeasts.Count > 0) { _wild.Release(_roadBeasts); _roadBeasts.Clear(); } }

    /// <summary>
    /// The hunt key with a live animal about: a game animal within bow reach is shot at (the hero's skill, the weapon in hand, the same chances as the hour of hunting), and a kill is butchered into the
    /// pack from the tile's stock; with game further off the tracks are named (how far, which way). Returns false when no live game is about, and the old hour of hunting runs.
    /// </summary>
    bool HuntLive()
    {
        var t = _travel; var layer = Runtime?.State.Production?.Resources;
        if (_wild == null || t == null || layer == null || Runtime is not { } rt || t.PackStore?.Invoke() is not { } pack) return false;
        var home = rt.State.HomeRegion; var (hx, hy) = _world.WorldMm; long x = home.OriginXM * 1000 + hx, y = home.OriginYM * 1000 + hy;
        var tracks = _wild.Tracks(x, y, TrackM); if (tracks.Count == 0) return false;
        var near = tracks[0]; long now = _world.Clock.Now.Seconds;
        string dir = Math.Abs(near.DirX) >= Math.Abs(near.DirY) ? L.T(near.DirX < 0 ? "WILD_DIR_W" : "WILD_DIR_E") : L.T(near.DirY < 0 ? "WILD_DIR_N" : "WILD_DIR_S");
        string name = near.Species.Replace('_', ' ');
        if (near.DistM > (HeroArmed() ? WildlifeBridge.TakeBowM : WildlifeBridge.TakeMeleeM)) { _router?.ShowToast(L.F("WILD_TRACKS", name, near.DistM, dir), 4f); return true; }
        _rec.Action(Ravensguard.Sim.Diagnostics.HeroAction.Hunt, HeroTile(), now);
        var (res, car) = _wild.Take(near.Id, t, layer, x, y, 20, HeroArmed(), now);
        switch (res)
        {
            case TakeResult.Taken when car != null:
                var r = t.Butcher(car, pack, 50, now);
                string made = r == null ? "" : string.Join(", ", r.Made.Select(m => $"{m.Grams / 1000.0:0.#} kg {m.Good.Replace('_', ' ')}"));
                _router?.ShowToast(L.F("HUNT_GOT", car.Species.Replace('_', ' '), made), 4f); break;
            case TakeResult.Missed: _router?.ShowToast(L.T("WILD_SHOT_MISSED"), 3f); break;
            case TakeResult.Fled: _router?.ShowToast(L.T("WILD_RUNNING"), 3f); break;
            default: _router?.ShowToast(L.T("HUNT_NO_GAME"), 3f); break;
        }
        return true;
    }
}

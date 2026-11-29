using System;
using System.Linq;
using System.Threading.Tasks;
using Ravensguard.Sim.Carts;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.People;
using Ravensguard.Sim.Production;
using Ravensguard.Sim.Trade;
using Ravensguard.Sim.Travel;
using Ravensguard.Sim.Weather;
using RegionData = Ravensguard.Sim.WorldGen.Region.Region;

namespace Ravensguard.Game.World;

/// <summary>
/// P8-LV-2, fishing by hand (docs/specs/phase8/22-fishing-by-hand.md section 6). The fish key (Insert, Q > Fish) does one of three things: with a built fish trap, eel trap or fish weir within 4 m
/// it empties it; with water within a tile it begins an hour at the water's edge, as a camp job like the hour's hunt (the best gear in the pack, or the hero's own boat when he drives one afloat); with no water it
/// says so. The hour's catch comes off the tile's fish stock at the end of the hour (<see cref="TravelState.Fish"/>), and Fishing grows by use. The sim's work runs at the barrier (the pack, the stock, the boat's
/// well and the hero's skill book are its); this file asks for it and shows the answer.
/// </summary>
public partial class StreetView
{
    /// <summary>What the barrier answered: <c>none</c> (the toast says why), <c>start</c> (begin the hour), <c>cast</c> (the hour is over) or <c>piece</c> (a trap or the weir was emptied).</summary>
    sealed record FishOutcome(string Kind, string Why, long Grams, FishGear Gear, WaterKind Water, long LeftG, string Piece, int Tile);

    Task<FishOutcome>? _fishTask;

    /// <summary>The distance in metres within which the fish key finds a trap or the weir.</summary>
    const int FishPieceM = 4;

    void FishVerb()
    {
        var t = _travel; var layer = Runtime?.State.Production?.Resources;
        if (t == null || layer == null || Runtime is not { } rt || _heroLink == null) { _router?.ShowToast(L.T("FISH_NONE")); return; }
        if (_fishTask != null || t.CampJob != null) { _router?.ShowToast(L.T("FISH_BUSY")); return; }
        Raise("fish_water");                                                                                   // P8-CX-2: the manual's page on fishing by hand opens, with its hint
        long now = _world.Clock.Now.Seconds; int tile = HeroTile(); var (cx, cy) = _world.WorldCell; var season = _world.Clock.Now.Season;
        _fishTask = Bar(rt, () => FishStartJob(t, layer, tile, cx, cy, now, season));
    }

    /// <summary>At the barrier: a trap or the weir within reach is emptied; else the water is looked for and the hour is allowed to begin.</summary>
    FishOutcome FishStartJob(TravelState t, ResourceLayer layer, int tile, int cx, int cy, long now, Season season)
    {
        var pack = t.PackStore?.Invoke();
        if (pack == null) return new("none", "nopack", 0, FishGear.HandLine, WaterKind.Lake, 0, "", tile);
        if (BuildWorld is { } cw)
        {
            var near = cw.Book.Built.Values.Where(b => TravelState.IsFishPiece(b.Piece)).Select(b => (B: b, D: (long)(b.X - cx) * (b.X - cx) + (long)(b.Y - cy) * (b.Y - cy)))
                .Where(x => x.D <= FishPieceM * FishPieceM).OrderBy(x => x.D).ThenBy(x => x.B.SlotKey).Select(x => x.B).FirstOrDefault();
            if (near != null)
            {
                int ptile = RegionData.Index(Math.Clamp(near.X / RegionData.TileM, 0, RegionData.Size - 1), Math.Clamp(near.Y / RegionData.TileM, 0, RegionData.Size - 1));
                var r = t.EmptyPiece(layer, near.Piece, near.SlotKey, ptile, near.BuiltSec, season, now, pack);
                if (r.Why == "ok") t.Practise(_heroLink!.Context().Craft.State.Book, HeroId, r.Gear, now);
                return new("piece", r.Why, r.Grams, r.Gear, r.Water, r.StockLeftG, near.Piece, ptile);
            }
        }
        if (t.FishRow(layer, tile) < 0) return new("none", "nowater", 0, FishGear.HandLine, WaterKind.Lake, 0, "", tile);
        return new("start", "ok", 0, BoatNow() != null ? FishGear.Boat : t.BestGear(pack), WaterKind.Lake, 0, "", tile);
    }

    /// <summary>The hero's boat when he is driving one afloat (read at the barrier), else null.</summary>
    VehicleRow? BoatNow()
    {
        if (_ride == null) return null;
        lock (_ride.Gate) return _ride.DrivenVehicle is { } b && _ride.Vehicles.StatsOf(b).Boat && b.Water == WaterState.Afloat ? b : null;
    }

    /// <summary>The hour at the water is over (the camp job came due): the cast is taken off the stock at the barrier and the hero's skill is used.</summary>
    void FishDone(TravelState t)
    {
        var layer = Runtime?.State.Production?.Resources;
        if (layer == null || Runtime is not { } rt || _heroLink == null) return;
        long now = _world.Clock.Now.Seconds; int tile = HeroTile(); var season = _world.Clock.Now.Season; var weather = _wx.State;
        _fishTask = Bar(rt, () => FishCastJob(t, layer, tile, now, season, weather));
    }

    FishOutcome FishCastJob(TravelState t, ResourceLayer layer, int tile, long now, Season season, WeatherState weather)
    {
        var pack = t.PackStore?.Invoke();
        if (pack == null) return new("none", "nopack", 0, FishGear.HandLine, WaterKind.Lake, 0, "", tile);
        var book = _heroLink!.Context().Craft.State.Book; int skill = book.Level(HeroId, Skill.Fishing);
        var boat = BoatNow();
        var gear = boat != null ? FishGear.Boat : t.BestGear(pack);
        long boatDayG = boat != null && _ride != null ? _ride.Templates.Water.FishKgPerCrewDay * 1000L : 12_000;
        var r = t.Fish(layer, tile, gear, season, weather, skill, now, boat?.Cargo ?? pack, 1, boatDayG);
        if (r.Why is "ok" or "empty" or "full") t.Practise(book, HeroId, gear, now);
        return new("cast", r.Why, r.Grams, gear, r.Water, r.StockLeftG, "", tile);
    }

    /// <summary>Per frame: the barrier's answer, shown once it is in; an hour is begun the moment the sim allowed it.</summary>
    void PollFish()
    {
        if (_fishTask is not { IsCompleted: true } task) return;
        _fishTask = null;
        if (!task.IsCompletedSuccessfully) return;
        var o = task.Result; var t = _travel; if (t == null) return;
        string GearName(FishGear g) => L.T(g switch { FishGear.Rod => "FISH_G_ROD", FishGear.Net => "FISH_G_NET", FishGear.Boat => "FISH_G_BOAT", FishGear.FishTrap => "FISH_G_TRAP", FishGear.EelTrap => "FISH_G_EEL", FishGear.Weir => "FISH_G_WEIR", _ => "FISH_G_HANDLINE" });
        string WaterName(WaterKind w) => L.T(w switch { WaterKind.River => "FISH_W_RIVER", WaterKind.Sea => "FISH_W_SEA", _ => "FISH_W_LAKE" });
        string Kg(long g) => (g / 1000.0).ToString("0.0");
        switch (o.Kind)
        {
            case "start":
                _rec.Action(Ravensguard.Sim.Diagnostics.HeroAction.Fish, (long)o.Gear, o.Tile);
                StartCampJob(t, CampJobKind.Fish, 3600);
                _router?.ShowToast(L.F("FISH_BEGIN", GearName(o.Gear)), 3f);
                break;
            case "piece":
                _rec.Action(Ravensguard.Sim.Diagnostics.HeroAction.Fish, (long)o.Gear, o.Tile);
                _router?.ShowToast(o.Why switch
                {
                    "ok" => L.F("FISH_PIECE_GOT", GearName(o.Gear), Kg(o.Grams)), "wait" => L.T("FISH_PIECE_WAIT"), "nowater" => L.T("FISH_PIECE_DRY"), "full" => L.T("FISH_FULL"), _ => L.T("FISH_PIECE_EMPTY"),
                }, 4f);
                break;
            case "cast":
                _router?.ShowToast(o.Why switch
                {
                    "ok" => L.F("FISH_GOT", Kg(o.Grams), WaterName(o.Water), Kg(o.LeftG)), "weather" => L.T("FISH_WEATHER"), "full" => L.T("FISH_FULL"), "nowater" => L.T("FISH_NO_WATER"), _ => L.T("FISH_EMPTY"),
                }, 5f);
                _rec.SetWantedSpeed(SimSpeed.X1);
                break;
            default:
                _router?.ShowToast(L.T(o.Why == "nowater" ? "FISH_NO_WATER" : "FISH_NONE"), 3f);
                break;
        }
    }
}

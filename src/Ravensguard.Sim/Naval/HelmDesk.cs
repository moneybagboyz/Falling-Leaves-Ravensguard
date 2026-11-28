using Ravensguard.Sim.Animals;
using Ravensguard.Sim.Carts;
using Ravensguard.Sim.Core;

namespace Ravensguard.Sim.Naval;

/// <summary>
/// P8-LW-5 (leftovers 3.8, R5): the hero's helm on a live ship. <see cref="RideBook.PlanBoat"/> asks <see cref="Open"/> when he drives a boat: a sea ship (its design has sail or rowers and a sea hull plank,
/// <c>hull_plank_sea</c> or <c>hull_plank_long</c>) he owns or that nobody owns gets a <see cref="HeroHelm"/> over the ship's own frame (restored from the naval book's frames when it sailed before, else new at the vehicle's place,
/// bow east) and its state from naval key 9. <see cref="Save"/> writes the frame and the helm back each tick, so a save at sea resumes to the same position. A river boat gets no helm and keeps Phase 5's rowing.
/// </summary>
public static class HelmDesk
{
    /// <summary>Whether a vehicle is a sea ship by its design: sail or rowers, and a sea hull plank in its parts.</summary>
    public static bool IsSeaShip(RideBook rides, VehicleRow v)
    {
        if (!v.IsBoat) return false;
        var st = rides.Vehicles.StatsOf(v);
        if (st.SailM2 <= 0 && st.Rowers <= 0) return false;
        foreach (var p in v.Parts) if (rides.Templates.PartList[p.Part].Id is "hull_plank_sea" or "hull_plank_long") return true;
        return false;
    }

    /// <summary>The helm of a ship the hero commands (null for a river boat or a ship that is another's).</summary>
    public static HeroHelm? Open(RideBook rides, VehicleRow v, NavalBook book, SeaRules rules, EntityId hero)
    {
        if (!IsSeaShip(rides, v) || (v.Owner != hero && v.Owner != EntityId.None)) return null;
        var bp = rides.Vehicles.DesignOf(v); var cat = rides.Vehicles.Catalog;
        var ship = SeaShip.Of(v.Id, bp, (int)(rides.Vehicles.CargoKg(v)), Math.Max(1, rides.Vehicles.StatsOf(v).Rowers) + 1, rules, rides.Templates.Water);
        ship.SailM2 = 0;
        var fresh = ShipFrame.Of(v.Id, bp, cat, (int)v.XMm, (int)v.YMm, FrameMath.FromDegrees(0));
        var frame = book.Frames.TryGetValue(v.Id.Value, out var st) ? ShipFrame.Restore(st, fresh.Deck) : fresh;
        frame.SideMm = bp.Stats.HullDepthMm;
        var helm = new HeroHelm(ship, frame);
        if (book.Helm is { } saved) helm.Restore(saved);
        return helm;
    }

    /// <summary>Writes the helm's frame and state into the naval book (null when he leaves the helm: key 9 goes back to none, the frame stays where the ship lies).</summary>
    public static void Save(NavalBook book, HeroHelm? h)
    {
        if (h == null) { book.Helm = null; book.Touch(); return; }
        book.Frames[h.Frame.Id.Value] = h.Frame.Export(); book.Helm = h.Capture(); book.Touch();
    }

    /// <summary>Hooks the ride book to the naval book: the helm is opened for a sea ship he drives and saved each tick.</summary>
    public static void Attach(RideBook rides, Func<NavalBook> ensure, SeaRules rules, EntityId hero)
    {
        rides.SeaHelmFor = v => Open(rides, v, ensure(), rules, hero);
        rides.HelmSaved = h => Save(ensure(), h);
    }
}

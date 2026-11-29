using Ravensguard.Sim.Save;
using Ravensguard.Sim.Sites;

namespace Ravensguard.Sim.Codex;

/// <summary>
/// P8-CX-1: the events of the manual that no hint raises, read from the state of the world (codex spec 3.1, "by an event (first siege seen)"). The game calls <see cref="Poll"/> now and then (an in-game
/// hour is plenty); each event of <see cref="CodexBook.WatchEvents"/> is raised on the book once, the first time the state shows it. Nothing here writes to the sim or draws from it.
/// </summary>
public static class ManualWatch
{
    /// <summary>The events the world shows right now, in the order of <see cref="CodexBook.WatchEvents"/>.</summary>
    public static IReadOnlyList<string> Seen(WorldState st)
    {
        var l = new List<string>();
        if (st.Sieges is { } sg && sg.Sieges.Values.Any(s => s.Open)) l.Add("siege_seen");
        if (st.Armies is { } ar && (ar.Warbands.Count > 0 || ar.Marches.Count > 0)) l.Add("army_seen");
        if (st.Naval is { } nv && (nv.Frames.Count > 0 || nv.Raids.Count > 0 || nv.Trade.Count > 0)) l.Add("ship_seen");
        if (st.Battle != null) l.Add("battle_seen");
        if (st.Fight != null) l.Add("in_fight");
        if (st.Hero is { PersonIndex: >= 0 } h && st.Wounds is { } wl && h.PersonIndex < st.Population.People.Count
            && wl.Books.TryGetValue(st.Population.People.IdOf(h.PersonIndex).Value, out var wb) && wb.Records.Count > 0) l.Add("wounded");
        if (st.Disease is { } ds && ds.Plague != null) l.Add("plague_seen");
        if (st.Disease is { } di && di.Illnesses.Count > 0) l.Add("sick_seen");
        if (st.Law is { } lw && lw.Crimes.Count > 0) l.Add("crime_seen");
        if (st.Fire is { } fr && fr.Cells.Count > 0) l.Add("fire_seen");
        if (st.Church is { } ch && ch.Parishes.Count > 0) l.Add("church_seen");
        // P8-CX-2: the systems added since the manual was written (a world that has one: the first sight of it for the player is the first look at the world that holds it)
        if (st.Vice is { } vc && vc.Houses.Values.Any(h => h.Kind == Ravensguard.Sim.Vice.ViceKind.Gaming) || st.Vice is { Pits.Count: > 0 } || st.Vice is { Pools.Count: > 0 }) l.Add("gaming_seen");
        if (st.Vice is { } vs && vs.Houses.Values.Any(h => h.Kind == Ravensguard.Sim.Vice.ViceKind.Stews)) l.Add("stews_seen");
        if (st.Leisure is { } lz && (lz.Bees.Hives.Count > 0 || lz.Bees.Swarms.Count > 0)) l.Add("bees_seen");
        if (st.Leisure is { } lc && lc.Contests.Contests.Count > 0) l.Add("contest_seen");
        if (st.Leisure is { } lm && lm.Minstrels.Rows.Count > 0) l.Add("minstrel_seen");
        if (st.Population?.Region.TownWalls is { Count: > 0 }) l.Add("walls_seen");
        if (st.Naval is { } nh && nh.Harbours.Rows.Count > 0) l.Add("harbour_seen");
        return l;
    }

    /// <summary>What a look at the world found: the events it shows and the stage of each lair's monster. Taken on the sim's side (at a barrier), applied on the book's side.</summary>
    public sealed record Look(IReadOnlyList<string> Events, IReadOnlyList<(string Kind, LairMet Met)> Lairs);

    /// <summary>Reads the world (call it where the books may be read: at a barrier, or in a test).</summary>
    public static Look Take(WorldState st)
    {
        var lairs = new List<(string, LairMet)>();
        if (st.Sites is { } sites) lock (sites.Sync) foreach (var l in sites.Lairs.Values) lairs.Add((l.Kind, l.Met));
        return new Look(Seen(st), lairs);
    }

    /// <summary>Raises what the look found on the book (and moves the monsters' pages to their stages); returns the pages opened now.</summary>
    public static IReadOnlyList<CodexEntry> Apply(Look look, CodexBook book)
    {
        var opened = new List<CodexEntry>();
        foreach (var ev in look.Events) opened.AddRange(book.RaiseManual(ev));
        foreach (var (kind, met) in look.Lairs) if (book.NoteMonster(kind, met) is { } e && !opened.Contains(e)) opened.Add(e);
        return opened;
    }

    /// <summary>A look and its application at once (the tests, and callers already at a barrier).</summary>
    public static IReadOnlyList<CodexEntry> Poll(WorldState st, CodexBook book) => Apply(Take(st), book);
}

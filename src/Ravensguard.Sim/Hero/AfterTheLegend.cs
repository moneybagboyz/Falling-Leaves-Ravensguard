using Ravensguard.Content;
using Ravensguard.Sim.Characters;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.People;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Succession;
using Ravensguard.Sim.Trade;

namespace Ravensguard.Sim.Endings;

/// <summary>
/// P8-HR-1 (endings spec, "A per-run hero id"): a new character in an ended world. The ended hero stays exactly as the ending left him (a plain person on the NPC AI with his id, row, deeds, offices and
/// chronicle entries); the new hero is a new person with a fresh id from the world's allocator, his own row, purse, pack and record. Everything the sim keys on the hero (the purse, the wounds book, the
/// standing rows, the craft book, the autopilot row, the party's known people) is keyed on the new id, so none of it is the old hero's.
/// </summary>
public static class AfterTheLegend
{
    /// <summary>Whether <paramref name="st"/> is an ended world a new character can start in (it has people, an economy and an ended hero or ending).</summary>
    public static bool CanBegin(WorldState st) => st.Economy != null && st.Population != null && EndingDesk.IsEnded(st);

    /// <summary>
    /// Puts <paramref name="hero"/> into the ended world <paramref name="st"/> at <paramref name="sec"/>: returns the new hero's id, or null when the world is not ended. The record's <see cref="HeroRecord.PersonIndex"/>
    /// is set to his row. Deterministic in the state, the record and the second (no draw but the origin's kin, stream 0x560, keyed on the new id).
    /// <paramref name="startSettlement"/> -1 takes the origin's own start. Call it at a barrier or before a runtime exists.
    /// </summary>
    public static EntityId? Begin(WorldState st, ContentDatabase content, HeroRecord hero, long sec, int startSettlement = -1, Ravensguard.Sim.Abstract.SimWorld? sim = null)
    {
        if (!CanBegin(st)) return null;
        var econ = st.Economy!; var pop = st.Population; var pt = pop.People;
        int day = (int)(sec / TimeConst.SecondsPerDay);
        var legend = st.Party?.Hero ?? EconomyState.HeroOwner;

        // a fresh Person id above every row's, from the world's allocator (never 0: that is the default hero's)
        st.Ids.EnsureNext(IdKind.Person, pt.BaseCounter + (ulong)pt.Count);
        var heroId = st.Ids.Allocate(IdKind.Person);

        // the new hero's row, household and kin (an origin's kin as at a new game)
        hero.EndedAt = null; hero.EndingOffers.Clear();
        var links = new List<HeroKinLink>();
        sim ??= st.HomeRecords?.Sim;
        hero.PersonIndex = HeroPerson.Insert(pop, econ, content, hero, heroId, st.Seed, day, startSettlement, links, sim, st.Ids);
        // before a runtime exists there is no sim to count the new children: the abstract state's living count is what the runtime is made from
        if (sim == null && st.Abstract != null) st.Abstract.Vital.Alive += links.Count(l => l.Relation == KinRelation.Child);

        // his purse (the origin's crowns, a seed as at a new game) and his kit as item rows in the world
        econ.SeedHero(st.Difficulty.ScaleOriginCoin(hero.Coin), heroId);
        st.Party = HeroParty.Create(econ, content, st.Ids, hero, sec, heroId);
        st.Hero = hero;

        // the run's own books: nobody waits on the old hero's orders, the ended section is the old run's, the clock goes on from the ending
        st.Ending = null;
        st.Onboarding = null;
        st.HeroPending = [];
        st.Live = null;                                                  // the new hero stands at his origin's place, not where the old hero was last seen
        var book = st.Succession ??= new SuccessionBook();
        book.RunEnded = false; book.CurrentHero = heroId;
        book.Kin.Clear(); book.Kin.AddRange(links);

        // the entry that says it: a stranger came after the legend
        st.Chronicle.Add(new ChronicleEntry(st.Ids.Allocate(IdKind.Event), new GameTime(sec), "hero_after_legend", [heroId, legend], [],
            new Dictionary<string, string> { ["legend"] = legend.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) }, "ch_p8_after_legend", [ChronParam.Person("person", heroId), ChronParam.Person("legend", legend)]));

        // an origin with an estate (the widow's tannery) starts with it, as at a new game
        if (content.TryGet<OriginDef>(hero.Origin, out var origin) && origin.Inherits != null && hero.PersonIndex >= 0 && st.Production != null)
        {
            int home = pt.HomeSettlement[hero.PersonIndex];
            if (home >= 0) StartingEstate.Apply(st, content, origin, home, sec);
        }
        return heroId;
    }
}

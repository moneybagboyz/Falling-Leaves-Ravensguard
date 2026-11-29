using Ravensguard.Content;
using Ravensguard.Sim.Faith;
using Ravensguard.Sim.Law;
using Ravensguard.Sim.Production;
using Ravensguard.Sim.People;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Worlds;

namespace Ravensguard.Sim.Vice;

/// <summary>
/// Installs the vice book on the home region (P8-LV-3 hook in <see cref="WorldRuntime"/>): the world state's <see cref="ViceBook"/> (the "vice" section) goes into the sim's services for <see cref="ViceSystem"/>, and
/// the law of each continent culture (its culture row's <c>gaming</c> and <c>stews</c>, and the <c>vice_view</c> of its faith's doctrine) is read from the content. The book's delegates point at the running world:
/// the fairs' tournaments, the law's world and crime book, the hero and his businesses, a person's rating for a bout's odds.
/// </summary>
public static class ViceWiring
{
    public static ViceBook Attach(Worlds.RegionWorld home, WorldState state, ContentDatabase content)
    {
        var b = state.Vice ??= new ViceBook();
        Rules(b, content);
        b.Contracts = () => state.Contracts;
        b.LawFactory = () => LawWorld.From(state, content);
        b.Crimes = () => state.Law ??= new CrimeBook();
        b.Hero = () => state.Party?.Hero ?? EntityId.None;
        b.HeroOwns = id => home.Sim.Get<OwnershipWorld>() is { } ow && ow.BusinessOf(new EntityId(id)) is { } bz && ow.IsHeroOwner(bz);
        b.RatingOf = id =>
        {
            var pt = state.Population.People; int row = pt.IndexOf(new EntityId(id));
            if (row >= 0) return 60 + Math.Max(pt.SkillLevelOf(row, Skill.Melee), pt.SkillLevelOf(row, Skill.Blades));
            return state.Party != null && state.Party.Hero.Value == id && state.Hero != null ? 60 + state.Hero.Skill(Ravensguard.Sim.Characters.HeroRecord.SkillId(Skill.Blades)) : 100;
        };
        if (home.Sim.Get<OwnershipWorld>() is { } own) own.ViceStanceAt = (s, vice) => ViceLaw.KindOf(vice) is { } k ? (int)ViceLaw.StanceAt(b, state.Seed, state.Population.Region, s, k) : 0;
        home.Sim.Set(b);
        return b;
    }

    /// <summary>The law of each continent culture index and the faith's view, from the content (a culture with no row keeps the defaults: gaming licensed, the baths banned, the faith frowning).</summary>
    public static void Rules(ViceBook b, ContentDatabase content)
    {
        int n = Math.Max(1, content.All<NamePoolDef>().Count());
        var gaming = new ViceStance[n]; var stews = new ViceStance[n]; var view = new ViceView[n];
        var doctrines = content.All<DoctrineDef>().ToList(); var templates = content.All<ReligionTemplateDef>().ToList();
        for (int i = 0; i < n; i++)
        {
            var cu = ReligionBook.CultureOf(content, i);
            gaming[i] = ViceLaw.Parse(cu?.Gaming, ViceStance.Licensed); stews[i] = ViceLaw.Parse(cu?.Stews, ViceStance.Banned);
            var rel = cu == null ? null : templates.FirstOrDefault(t => t.Cultures.Contains(cu.Id));
            var doc = (rel == null ? null : doctrines.FirstOrDefault(d => d.Religion == rel.Id)) ?? doctrines.FirstOrDefault(d => d.Religion.Length == 0);
            view[i] = ViceLaw.ParseView(doc?.ViceView);
        }
        b.CultureGaming = gaming; b.CultureStews = stews; b.CultureView = view;
    }
}

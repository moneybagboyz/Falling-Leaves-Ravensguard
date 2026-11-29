using Ravensguard.Content;
using Ravensguard.Sim.Characters;

namespace Ravensguard.Sim.Onboarding;

/// <summary>What carrying the first hour into the start ambition came to: the steps done by what the hero really had, the steps the mentor's word carried, and the offer the finished ambition made.</summary>
public sealed record ChainResult(string Ambition, int Real, int Vouched, bool Finished, IReadOnlyList<string> Offer, string Chosen);

/// <summary>
/// P8-CX-2 (codex spec 3.3, S15 the first hour as one chain): the one authored link between the first hour and the tree. When the hero has been paid for the mentor's second contract
/// (<see cref="OnboardingBook.SecondDone"/>), the mentor's word stands for the rest of the start ambition: every condition of the steps still to do holds as far as the origin's first hour goes. Until then the steps
/// are done only by what the hero really has (coin, contracts, where he stands). The ambition then finishes by the ordinary rule and makes the offer, which is the first branch choice of the tree. No randomness here.
/// </summary>
public static class OnboardingChain
{
    private static int I(ConditionRefDef c, string k, int d) => c.Args.TryGetValue(k, out var v) && int.TryParse(v, out int i) ? i : d;
    private static string S(ConditionRefDef c, string k) => c.Args.TryGetValue(k, out var v) ? v : "";

    /// <summary>Makes a condition hold in <paramref name="f"/> (the mentor's word): the least that satisfies its progress rule. A <c>not</c> condition is left as it is (nothing here sets it).</summary>
    public static void Satisfy(AmbitionFacts f, ConditionRefDef c)
    {
        if (S(c, "not") == "true") return;
        switch (c.Id)
        {
            case "has_coin_at_least": if (c.Args.ContainsKey("mites")) f.CoinMites = Math.Max(f.CoinMites, I(c, "mites", 0)); else f.CoinPence = Math.Max(f.CoinPence, I(c, "pence", 0)); break;
            case "has_followers_at_least": f.Followers = Math.Max(f.Followers, I(c, "count", 1)); break;
            case "completed_contract_count": f.Contracts = Math.Max(f.Contracts, I(c, "count", 1)); break;
            case "has_proficiency": f.Skills[S(c, "skill")] = Math.Max(f.Skills.GetValueOrDefault(S(c, "skill")), I(c, "level", 0)); break;
            case "has_item": f.Items[S(c, "item")] = Math.Max(f.Items.GetValueOrDefault(S(c, "item")), I(c, "count", 1)); break;
            case "has_reputation_at_least": f.Reputation[S(c, "scope")] = Math.Max(f.Reputation.GetValueOrDefault(S(c, "scope")), I(c, "value", 0)); break;
            case "has_rank": f.Ranks.Add(S(c, "rank")); break;
            case "owns_building": f.BuildingKinds.Add(S(c, "kind")); break;
            case "is_in_place_kind": f.PlaceKinds.Add(S(c, "kind")); break;
            case "knows_person": f.Trust[S(c, "kind")] = Math.Max(f.Trust.GetValueOrDefault(S(c, "kind"), int.MinValue), I(c, "min_trust", 0)); break;
            case "holds_fief_rank": f.FiefRank = Math.Max(f.FiefRank, Math.Max(1, Array.IndexOf(AmbitionRules.FiefRanks, S(c, "rank")))); break;
            case "rules_realm": f.RulesRealm = true; break;
            case "founded_faction": f.FactionRecognisedBy = Math.Max(f.FactionRecognisedBy, I(c, "recognised", 1)); break;
            case "dynasty_generations": f.DynastyGenerations = Math.Max(f.DynastyGenerations, I(c, "count", 1)); break;
            case "slew_monster": f.MonsterTierSlain = Math.Max(f.MonsterTierSlain, I(c, "tier", 1)); break;
            case "owns_works_tier": f.WorksTier = Math.Max(f.WorksTier, I(c, "tier", 1)); break;
            case "holds_guild_office": f.GuildOffice = true; break;
            case "holds_church_office": f.ChurchOffice = S(c, "kind") is "" or "any" ? "abbot" : S(c, "kind"); break;
            case "owns_relic": f.OwnsRelic = true; break;
            case "wealth_at_least": f.WealthMites = Math.Max(f.WealthMites, long.TryParse(S(c, "mites"), out long m) ? m : 0); break;
            case "leads_men_at_least": f.MenLed = Math.Max(f.MenLed, I(c, "count", 1)); break;
            case "won_battles": f.BattlesWon = Math.Max(f.BattlesWon, I(c, "count", 1)); break;
        }
    }

    /// <summary>The mentor's word for the steps still to do of the hero's ambition (from the current step on): every condition of each holds in <paramref name="f"/>. Only the origin's start ambition is carried.</summary>
    public static void VouchRest(AmbitionTree tree, HeroRecord hero, string startAmbition, AmbitionFacts f)
    {
        if (hero.AmbitionId != startAmbition || hero.IsDone(startAmbition)) return;
        var amb = tree.Get(startAmbition); if (amb == null) return;
        for (int i = Math.Max(0, hero.Milestone); i < amb.Steps.Count; i++) foreach (var c in amb.Steps[i].Conditions) Satisfy(f, c);
    }

    /// <summary>
    /// Carries the start ambition as far as the first hour goes: each step done by <paramref name="real"/> is done; once the second contract is paid the rest are done by the mentor's word. When every step is done the ambition
    /// finishes, the offer is made, and (with <paramref name="choose"/>) the first branch is taken: the first ambition on offer. The hero's record is changed as the game's hourly check changes it.
    /// </summary>
    public static ChainResult Carry(AmbitionTree tree, HeroRecord hero, AmbitionFacts real, bool secondDone, int day, bool choose)
    {
        var amb = tree.Get(hero.AmbitionId);
        if (amb == null) return new ChainResult(hero.AmbitionId, 0, 0, false, [], "");
        int realN = 0, vouched = 0;
        for (var step = hero.CurrentStep(amb); step != null; step = hero.CurrentStep(amb))
        {
            if (AmbitionRules.StepDone(step, real)) { hero.CompleteMilestone(amb); realN++; continue; }
            if (!secondDone) break;
            foreach (var c in step.Conditions) Satisfy(real, c);
            hero.CompleteMilestone(amb); vouched++;
        }
        if (hero.Milestone < amb.Steps.Count) return new ChainResult(amb.Id, realN, vouched, false, [], "");
        var offer = tree.Offer(amb.Id, hero.AmbitionsDone.Select(d => d.Id).ToList(), null, real);
        hero.FinishAmbition(day, offer);
        string chosen = "";
        if (choose && offer.Count > 0) { chosen = offer[0]; hero.ChooseAmbition(chosen); }
        return new ChainResult(amb.Id, realN, vouched, true, offer, chosen);
    }
}

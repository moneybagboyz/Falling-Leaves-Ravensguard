using Ravensguard.Sim.Characters;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.People;
using Ravensguard.Sim.Production;
using Ravensguard.Sim.Save;

namespace Ravensguard.Sim.Vice;

/// <summary>A townsman who would sit down with the hero, with the odds the hero reads before he stakes: dice are even, tables follow the two heads, a loaded die or a palmed piece adds, and the chance (permille) the opponent sees it.</summary>
public sealed record OpponentView(ulong Person, string Name, int Age, int TablesPm, int DicePm, int TablesCheatPm, int DiceCheatPm, int SeenPm);

/// <summary>A pool a screen can bet on: the two sides by name (empty for a bird or a contest entrant: the screen says "the red bird"), the ratings the town weighs them by and what each side holds.</summary>
public sealed record PoolRow(int Id, PoolKind Kind, int Settlement, string Place, int Round, int Slot, string SideA, string SideB, int RatingA, int RatingB, long StakedA, long StakedB, long HeroA, long HeroB);

/// <summary>A gaming house or the baths as the hero sees it: where, whose, how the law stands, whether this season's licence is paid, what has happened to it.</summary>
public sealed record HouseRowView(ulong Business, ViceKind Kind, int Settlement, string Place, bool Hero, ViceStance Stance, bool LicencePaid, int Raids, int Sick, long BoxMites, long TakingsSeason, long TakingsTotal, long LicenceMites);

/// <summary>
/// What the vice screens read at a barrier (P8-LV-3 front end; read only, deterministic, no state change): the law of the hero's place and the faith's view of it, whether he may order it, the townsfolk who would
/// sit down, the open pools, the houses of the region and the hero's own counters. Built by <see cref="ViceScreenBuilder.Of"/>.
/// </summary>
public sealed record ViceScreenView(
    int Settlement, string Place, ViceStance Gaming, ViceStance Stews, ViceView Faith, bool HeroLord, int Fief,
    IReadOnlyList<OpponentView> Opponents, IReadOnlyList<PoolRow> Pools, IReadOnlyList<HouseRowView> Houses,
    int Games, long Won, long Lost, int Cheats, int Caught, long CoinMites, int Day)
{
    /// <summary>The betting duty a pool pays the town, in percent (the sim's own constant).</summary>
    public static int DutyPct => ViceEngine.DutyPct;

    /// <summary>What a stake would return if its side wins, as the pool stands now (the stakes in, less the duty, shared by size): a read of the same sum the settlement does.</summary>
    public static long PayoutIfWin(PoolRow p, int side, long stake)
    {
        long mine = side == 0 ? p.StakedA : p.StakedB, total = p.StakedA + p.StakedB + stake;
        long net = total - total * ViceEngine.DutyPct / 100;
        return net * stake / Math.Max(1, mine + stake);
    }
}

public static class ViceScreenBuilder
{
    /// <summary>Opponents listed at a table: a handful of the grown people of the town, a different few each day.</summary>
    public const int MaxOpponents = 8;

    public static ViceScreenView Of(WorldState st, int settlement, int day, long coinMites)
    {
        var book = st.Vice; var region = st.Population.Region; var pt = st.Population.People;
        int fief = (uint)settlement < (uint)region.Settlements.Count ? region.Settlements[settlement].FiefIndex : -1;
        string place = (uint)settlement < (uint)region.Settlements.Count ? region.Settlements[settlement].Name : "";
        var b = book ?? new ViceBook();
        ulong seed = st.Seed;
        var gaming = settlement >= 0 ? ViceLaw.StanceAt(b, seed, region, settlement, ViceKind.Gaming) : ViceStance.Banned;
        var stews = settlement >= 0 ? ViceLaw.StanceAt(b, seed, region, settlement, ViceKind.Stews) : ViceStance.Banned;
        var faith = (uint)settlement < (uint)region.Settlements.Count ? ViceLaw.ViewAt(b, region.Settlements[settlement].Culture) : ViceView.Frown;
        var hero = st.Party?.Hero ?? EntityId.None;
        bool lord = fief >= 0 && st.Party != null && st.Rule?.FiefOf(fief) is { Forfeited: false } fr && fr.Holder == (long)hero.Value;

        // the table: grown people of the town with a household, from a day-keyed start so the faces change but a day's list is stable
        var opps = new List<OpponentView>();
        if (settlement >= 0)
        {
            var rows = new List<int>();
            for (int i = 0; i < pt.Count; i++)
                if (pt.HomeSettlement[i] == settlement && pt.IsAlive(i) && pt.Household[i] >= 0 && pt.AgeYears(i, day) >= 16 && pt.IdOf(i) != hero) rows.Add(i);
            int heroTactics = st.Hero?.Skill(HeroRecord.SkillId(Skill.Tactics)) ?? 0, heroStealth = st.Hero?.Skill(HeroRecord.SkillId(Skill.Stealth)) ?? 0;
            for (int k = 0; k < rows.Count && opps.Count < MaxOpponents; k++)
            {
                int i = rows[(day + k) % rows.Count];
                int tables = ViceDesk.EvenPm + Math.Clamp((heroTactics - pt.SkillLevelOf(i, Skill.Tactics)) * ViceDesk.SkillSwingPm, -ViceDesk.SkillSwingMax, ViceDesk.SkillSwingMax);
                int seen = Math.Clamp(ViceDesk.SeenBasePm + ViceDesk.SeenPerPoint * (pt.Attribute(i, PersonTable.PerceptionIdx) - heroStealth), 50, 950);
                opps.Add(new OpponentView(pt.IdOf(i).Value, pt.FullName(i), pt.AgeYears(i, day), tables, ViceDesk.EvenPm, tables + ViceDesk.PalmedPiecePm, ViceDesk.EvenPm + ViceDesk.LoadedDicePm, seen));
            }
        }

        string NameOf(ulong id, PoolKind kind) { if (kind == PoolKind.Pit) return ""; int r = pt.IndexOf(new EntityId(id)); return r >= 0 ? pt.FullName(r) : ""; }
        var pools = new List<PoolRow>();
        foreach (var p in b.Pools.Values)
        {
            if (p.Settled || p.Kind == PoolKind.Contest) continue;                                 // a contest's book has a runner for each entrant: the leisure screen takes its bets (P8-CL-2)
            long a = 0, bb = 0, ha = 0, hb = 0;
            foreach (var s in p.Stakes)
            {
                bool mine = s.PurseKind == (byte)PurseKind.Person && s.Bettor == hero.Value;
                if (s.Side == 0) { a += s.Mites; if (mine) ha += s.Mites; } else { bb += s.Mites; if (mine) hb += s.Mites; }
            }
            string pn = (uint)p.Settlement < (uint)region.Settlements.Count ? region.Settlements[p.Settlement].Name : "";
            pools.Add(new PoolRow(p.Id, p.Kind, p.Settlement, pn, p.Round, p.Slot, NameOf(p.SideA, p.Kind), NameOf(p.SideB, p.Kind), p.RatingA, p.RatingB, a, bb, ha, hb));
        }
        pools.Sort((x, y) => (x.Settlement == settlement ? 0 : 1).CompareTo(y.Settlement == settlement ? 0 : 1) is var c && c != 0 ? c : x.Id.CompareTo(y.Id));

        var houses = new List<HouseRowView>();
        if (st.Production is { } prod && st.Economy is { } econ)
            foreach (var bz in prod.Businesses)
            {
                if (bz.State != BusinessState.Open || ViceLaw.KindOf(prod.KindOf(bz).Vice) is not { } kind) continue;
                b.Houses.TryGetValue(bz.Id.Value, out var row);
                var stance = ViceLaw.StanceAt(b, seed, region, bz.Settlement, kind);
                bool paid = stance == ViceStance.Free || row != null && row.LicenceSeason == ViceEngine.SeasonOf(day);
                bool mineHouse = row?.Hero ?? b.HeroOwns(bz.Id.Value);
                string hp = (uint)bz.Settlement < (uint)region.Settlements.Count ? region.Settlements[bz.Settlement].Name : "";
                houses.Add(new HouseRowView(bz.Id.Value, kind, bz.Settlement, hp, mineHouse, stance, paid, row?.Raids ?? 0, row?.Sick ?? 0, econ.Ledger.Balance(bz.Purse).Mites, row?.TakingsSeason ?? 0, row?.TakingsTotal ?? 0, ViceLaw.LicenceOf(kind)));
            }
        houses.Sort((x, y) => (x.Hero ? 0 : 1).CompareTo(y.Hero ? 0 : 1) is var c && c != 0 ? c : (x.Settlement == settlement ? 0 : 1).CompareTo(y.Settlement == settlement ? 0 : 1) is var d && d != 0 ? d : x.Business.CompareTo(y.Business));
        return new ViceScreenView(settlement, place, gaming, stews, faith, lord, fief, opps, pools, houses, b.HeroGames, b.HeroWon, b.HeroLost, b.HeroCheats, b.HeroCaught, coinMites, day);
    }
}

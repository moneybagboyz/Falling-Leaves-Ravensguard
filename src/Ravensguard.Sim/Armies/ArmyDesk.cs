using System.Globalization;
using Ravensguard.Sim.Abstract;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Rule;
using Ravensguard.Sim.Siege;
using Ravensguard.Sim.Trade;
using Ravensguard.Sim.WarSupply;

namespace Ravensguard.Sim.Armies;

/// <summary>
/// P8-CL-5: the hero's side of the armies at the barrier (the <c>ar:</c> family of <see cref="HeroCommandKind.Army"/>, recorded and replayed like every hero command, applied by <see cref="HeroDesk"/>). The tag names the verb:
/// <c>call|point</c> (a ruler calls his levy to a point; -1 is the town of his realm nearest the enemy), <c>siege|host|place</c> (the host he leads marches on an enemy-held walled place and lays siege on arrival; -1 is the nearest one in reach),
/// <c>lift|host</c>, <c>storm|host</c>, <c>plunder|host</c> and <c>burn|host</c> (the suburbs outside the circuit), <c>release|host</c> (the levy goes home). Every verb calls the rules the lords' hosts use (<see cref="ArmyWorld.Lead"/>,
/// <see cref="SiegeWorld.Invest"/> through the campaign, <see cref="SiegeWorld.HeroStorm"/>, <see cref="SiegeWorld.Plunder"/>), so supply, engines, breaches and the outcome are the existing siege rules' and every step is a chronicle entry with its cause.
/// </summary>
public static class ArmyDesk
{
    public const string Prefix = "ar:";
    /// <summary>What a host the hero calls is worth to him (the lords' brain scores a campaign; the hero's is his own war): enough that the host is held for the harvest and paid on, until he releases it.</summary>
    public const long HeroWorth = 1_000_000_000;

    private static HeroCommand C(string tag, long sec) => new() { Kind = HeroCommandKind.Army, IssuedSec = sec, Origin = CommandOrigin.Human, Tag = Prefix + tag };
    private static string N(long v) => v.ToString(CultureInfo.InvariantCulture);
    public static HeroCommand Call(int point, long sec) => C("call|" + N(point), sec);
    public static HeroCommand Siege(int host, int place, long sec) => C("siege|" + N(host) + "|" + N(place), sec);
    public static HeroCommand Lift(int host, long sec) => C("lift|" + N(host), sec);
    public static HeroCommand Storm(int host, long sec) => C("storm|" + N(host), sec);
    public static HeroCommand Plunder(int host, long sec) => C("plunder|" + N(host), sec);
    public static HeroCommand Burn(int host, long sec) => C("burn|" + N(host), sec);
    public static HeroCommand Release(int host, long sec) => C("release|" + N(host), sec);

    private static HeroResult R(HeroCommand c, HeroResultCode code, string key, params object[] args) => new(c.Seq, c.Kind, code, HeroText.Of(key, args), 0, 0, c.IssuedSec);

    public static HeroResult Apply(HeroContext ctx, HeroCommand c)
    {
        if (!c.Tag.StartsWith(Prefix, StringComparison.Ordinal)) return R(c, HeroResultCode.Invalid, "HERO_UNKNOWN_COMMAND");
        var st = ctx.State; var sim = st.HomeRecords?.Sim; var aw = sim?.Get<ArmyWorld>();
        if (sim == null || aw == null || st.Party == null) return R(c, HeroResultCode.Refused, "ars_no_army");
        var f = c.Tag[Prefix.Length..].Split('|');
        long A(int i) => f.Length > i && long.TryParse(f[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out long v) ? v : long.MinValue;
        var env = new ArmyEnv(sim, null, c.Hour + 1, RuleChron.Of(st.Chronicle, st.Ids));
        string Name(int p) => (uint)p < (uint)aw.Region.Settlements.Count ? aw.Region.Settlements[p].Name : "";
        if (f[0] == "call") return A(1) == long.MinValue ? R(c, HeroResultCode.Invalid, "HERO_MAKES_NO_SENSE") : Call(ctx, c, aw, env, (int)A(1), Name);
        if (f[0] is not ("siege" or "lift" or "storm" or "plunder" or "burn" or "release") || A(1) == long.MinValue) return R(c, HeroResultCode.Invalid, "HERO_MAKES_NO_SENSE");
        var host = aw.Book.Hosts.Values.FirstOrDefault(h => h.Id == (int)A(1) && aw.IsHero(h.Commander));
        if (host == null) return R(c, HeroResultCode.Refused, "ars_no_host");
        var sw = sim.Get<SiegeWorld>();
        if (f[0] == "release") return Release(c, aw, env, host);
        if (f[0] == "siege") return A(2) == long.MinValue ? R(c, HeroResultCode.Invalid, "HERO_MAKES_NO_SENSE") : SiegeOf(c, aw, sw, env, host, (int)A(2), Name);
        if (sw == null) return R(c, HeroResultCode.Refused, "ars_no_siege");
        SiegeWorld.HeroAnswer ans;
        switch (f[0])
        {
            case "lift": ans = sw.HeroLift(env, host.Id); break;
            case "storm": ans = sw.HeroStorm(env, host.Id); break;
            default:
                if (sw.OpenOf(host.Id) is not { } row) { ans = new(false, "ars_no_siege"); break; }
                ans = f[0] == "plunder" ? sw.Plunder(env, row) : sw.Burn(env, row); break;
        }
        return Answer(c, ans, Name);
    }

    private static HeroResult Answer(HeroCommand c, SiegeWorld.HeroAnswer a, Func<int, string> name)
        => a.Ok ? R(c, HeroResultCode.Ok, a.Key, name(a.Place), a.Days) : R(c, HeroResultCode.Refused, a.Key, name(a.Place), a.Days);

    /// <summary>The ruler calls his levy: the lords' own call (<see cref="ArmyWorld.CallMuster"/>) with the hero as commander.</summary>
    private static HeroResult Call(HeroContext ctx, HeroCommand c, ArmyWorld aw, ArmyEnv env, int point, Func<int, string> name)
    {
        var st = ctx.State; int realm = WarScreens.HeroRealm(st); var hero = ctx.Party.Hero.Value;
        if (realm < 0 || aw.Rule == null || !aw.Rule.Rulers.TryGetValue(realm, out long ruler) || (ulong)ruler != hero) return R(c, HeroResultCode.Refused, "ars_not_ruler");
        if (aw.Book.HostOfRealm(realm) != null) return R(c, HeroResultCode.Refused, "ars_have_host");
        var war = aw.Politics?.WarOf(realm); if (war == null) return R(c, HeroResultCode.Refused, "ars_no_war");
        if (point < 0) point = aw.MusterPointFor(realm, war.Attacker == realm ? war.Defender : war.Attacker);
        if ((uint)point >= (uint)aw.Region.Settlements.Count) return R(c, HeroResultCode.Refused, "ars_no_place");
        var host = aw.CallMuster(env, new MusterCall(realm, point, HeroWorth, hero));
        return host == null ? R(c, HeroResultCode.Refused, "ars_no_levy") : R(c, HeroResultCode.Ok, "ars_called", name(point));
    }

    private static HeroResult Release(HeroCommand c, ArmyWorld aw, ArmyEnv env, ArmyHost host)
    {
        var hs = aw.Supply; if (hs == null || host.State == HostState.Disbanding) return R(c, HeroResultCode.Refused, "ars_no_host");
        if (host.State is HostState.Besieging or HostState.Engaged) return R(c, HeroResultCode.Refused, "ars_host_busy");
        aw.Release(env, hs, host, "ch_note_am_service_over");
        return R(c, HeroResultCode.Ok, "ars_released");
    }

    /// <summary>
    /// The siege order: the host stands camped (not on the march, not in a fight, not already besieging), the place is held by a realm at war with the hero's, has walls (a generated circuit or the walls built there) and a road within the reach of a
    /// campaign (<see cref="CampaignConfig.ReachDays"/>), and nobody besieges it; the host then marches by the campaign's own march (<see cref="ArmyWorld.Lead"/>) and lays the siege on arrival (<see cref="SiegeHook"/>).
    /// </summary>
    private static HeroResult SiegeOf(HeroCommand c, ArmyWorld aw, SiegeWorld? sw, ArmyEnv env, ArmyHost host, int place, Func<int, string> name)
    {
        var hs = aw.Supply; var pb = aw.Politics;
        if (sw == null || hs == null || pb == null || sw.WallsOf == null) return R(c, HeroResultCode.Refused, "ars_no_siege");
        if (host.State != HostState.Camped || sw.OpenOf(host.Id) != null) return R(c, HeroResultCode.Refused, "ars_host_busy");
        if (place < 0)
        {
            int best = -1, bd = int.MaxValue, bm = int.MaxValue;
            for (int p = 0; p < aw.Region.Settlements.Count; p++)
            {
                if (Why(aw, sw, hs, pb, host, p) != null) continue;
                int days = aw.WalkDays(host.Point, p), d = aw.DistM(host.Point, p);
                if (days < bd || (days == bd && d < bm)) { bd = days; bm = d; best = p; }
            }
            if (best < 0) return R(c, HeroResultCode.Refused, "ars_no_target");
            place = best;
        }
        else if ((uint)place >= (uint)aw.Region.Settlements.Count) return R(c, HeroResultCode.Refused, "ars_no_place");
        if (Why(aw, sw, hs, pb, host, place) is { } why) return R(c, HeroResultCode.Refused, why, name(place), aw.WalkDays(host.Point, place));
        int walk = aw.WalkDays(host.Point, place);
        return aw.Lead(env, host, place) ? R(c, HeroResultCode.Ok, "ars_marching", name(place), walk) : R(c, HeroResultCode.Refused, "ars_no_road", name(place), walk);
    }

    /// <summary>Why a place cannot be besieged by this host (a text key), or null when it can.</summary>
    public static string? Why(ArmyWorld aw, SiegeWorld sw, HostSupply hs, Ravensguard.Sim.Politics.PoliticsBook pb, ArmyHost host, int p)
    {
        int realm = hs.RealmOf(p);
        if (realm < 0 || realm == host.Realm) return "ars_not_enemy";
        if (pb.WarOf(host.Realm, realm) == null) return "ars_no_war";
        if (sw.Peek?.OfPlace(p) != null) return "ars_besieged";
        if (sw.WallsOf!(p) == null) return "ars_open_place";
        if (aw.PathOf(host.Point, p) == null) return "ars_no_road";
        if (aw.WalkDays(host.Point, p) > CampaignConfig.ReachDays) return "ars_far";
        return null;
    }
}

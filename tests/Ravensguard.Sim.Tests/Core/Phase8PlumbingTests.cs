using Ravensguard.Sim.Abstract;
using Ravensguard.Sim.Autopilot;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Travel;
using Xunit;

namespace Ravensguard.Sim.Tests.Core;

/// <summary>P8-0A (Phase 8 overview 3, 6, 7, 8): the shared plumbing. Enums grow append-only, the 0x800 streams are registered, the new slots, the save registry and the empty trail.</summary>
public class Phase8PlumbingTests
{
    private static void Appended<T>(T lastOld, params string[] added) where T : struct, Enum
    {
        var names = Enum.GetNames<T>();
        int at = Array.IndexOf(names, lastOld.ToString());
        Assert.True(at >= 0);
        Assert.Equal(added, names.Skip(at + 1).Take(added.Length));
        Assert.Equal(at + 1 + added.Length, names.Length);
        for (int i = 0; i < added.Length; i++) Assert.Equal(at + 1 + i, Convert.ToInt32(Enum.Parse<T>(added[i])));
    }

    [Fact]
    public void EnumAppends_FollowOverview8_InOrder()
    {
        Appended(InterruptKind.WatchOver, "BellRung", "AmbitionChoice", "AmbitionStuck", "EndingOffered");
        Appended(CauseKind.Naval, "WarFlight", "WarReturn", "MonsterLair");
        Appended(DirectiveState.Blocked, "SubDirective");
        Appended(SourceReason.Immigrate, "DevOnly");
        Assert.Equal(26, (int)InterruptKind.WatchOver); Assert.Equal(31, InterruptBus.KindCount); Assert.Equal(InterruptBus.KindCount, Enum.GetValues<InterruptKind>().Length);
        Assert.Equal(31, AutopilotState.DefaultPolicies().Length);
        Assert.Equal(Enum.GetValues<SourceReason>().Length, Ledger.SourceReasons);
    }

    [Fact]
    public void Phase8Streams_AreRegistered_AndTheReserveStaysEmpty()
    {
        var all = typeof(RngStreams).GetFields().Where(f => f.IsLiteral && f.FieldType == typeof(uint)).Select(f => (uint)f.GetRawConstantValue()!).ToArray();
        uint[] table = [0x800, 0x810, 0x820, 0x828, 0x830, 0x831, 0x832, 0x838, 0x850, 0x851, 0x858, 0x859, 0x860, 0x861, 0x862, 0x880, 0x881, 0x8A0, 0x8B0, 0x8B1, 0x8B2, 0x8C0, 0x8C1, 0x8C2, 0x8C3, 0x8C4, 0x8C5, 0x8C6, 0x8C7, 0x8D0, 0x8D1, 0x8D2, 0x8D3, 0x8D4, 0x8D5, 0x8D6, 0x8D7, 0x8E0, 0x8E1, 0x8E2, 0x8E3, 0x8E4];      // P8-EA-1: 0x8A0, the prospectors' finds; P8-TW-1: 0x8B0, a town wall unit's state from its history; P8-LV-1: 0x8C0 to 0x8C5, living wildlife ; P8-LV-5: 0x8E0 to 0x8E4, bees, contests and minstrels ; P8-LV-3: 0x8D0..0x8D7, gambling and the stews ; P8-LV-2: 0x8C6, 0x8C7, fishing by hand ; P8-LV-4: 0x8B1, 0x8B2, castles
        Assert.Equal(table, all.Where(v => v is >= 0x800u and <= 0x8FFu).Order().ToArray());
        Assert.Equal(0x800u, RngStreams.AmbitionMeansTies); Assert.Equal(0x831u, RngStreams.LairMonsterBehaviour); Assert.Equal(0x881u, RngStreams.WarReturn);
    }

    [Fact]
    public void SystemOrder_HoldsThePhase8Slots_InsideTheirPhases()
    {
        Assert.True(SystemOrder.ArmiesDaily < SystemOrder.WarTollHour && SystemOrder.WarTollHour < SystemOrder.Production);
        Assert.True(SystemOrder.MarketDaily < SystemOrder.AmbitionHourly && SystemOrder.AmbitionHourly < SystemOrder.DailyGlobalsFarming);
        Assert.True(SystemOrder.SiegesDaily < SystemOrder.AmbitionPlanner && SystemOrder.AmbitionPlanner < SystemOrder.S1Farming);
        Assert.True(SystemOrder.S11War < SystemOrder.WarTollSeason && SystemOrder.WarTollSeason < SystemOrder.Outbox);
        var slices = new[] { SystemOrder.SliceGrowth, SystemOrder.SliceContinentTrade, SystemOrder.SliceWeatherPrewarm, SystemOrder.SliceCaravans };
        Assert.Equal(slices.Order(), slices);
        Assert.Equal(4, slices.Distinct().Count());
    }

    [Fact]
    public void SaveRegistry_HasTheEndingSection_AndTrailIsEmptyUntilFilled()
    {
        Assert.Equal(["ending", "hero.id", "vice", "leisure"], Phase8Saves.SectionNames);           // P8-HR-1 hero.id, P8-LV-3 vice, P8-LV-5 leisure
        Assert.Equal(10, Phase8Saves.AdditiveKeys.Length);
        Assert.True(Phase8Saves.HasAnySection(["meta", "ending"])); Assert.True(Phase8Saves.HasAnySection(["meta", "hero.id"])); Assert.False(Phase8Saves.HasAnySection(["meta"]));
        Assert.Empty(Ravensguard.Sim.Diagnostics.Phase8Trail.Parts(Ravensguard.Sim.Tests.Economy.EconFixture.WorldWith(null)));      // P8-PF-3: a world with no lairs has no part (Phase7TrailTests runs the filled trail)
    }
}

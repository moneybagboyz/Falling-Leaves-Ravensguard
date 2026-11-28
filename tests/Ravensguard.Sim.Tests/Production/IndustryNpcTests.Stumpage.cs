using Ravensguard.Sim.Production.Industry;
using Xunit;

namespace Ravensguard.Sim.Tests.Production;

/// <summary>P8-EA-1b: stumpage. A works' felling stage buys the right to cut of the owner of the standing timber (the lord of the fief, or the holder of the parcel), a share of the log's price at the book; common and waste land with no owner stays free.</summary>
public partial class IndustryNpcTests
{
    [Fact]
    public void Stumpage_TheFellingStagePaysTheWoodlandsOwner_TheCoinIsConserved_AndTheBalanceShowsItAsRoyalties()
    {
        using var rig = new Rig();
        rig.FreeHands(60);
        var works = rig.Found("wood", WoodCrew);
        var coin0 = rig.Audit().Coin;
        for (int d = 1; d <= 30; d++) rig.RunDay();
        var pr = rig.State.Production!;
        output.WriteLine($"30 days: {pr.StumpagePaidMites} mites paid on {pr.StumpageOwnedG / 1000} kg felled on owned land, {pr.StumpageFreeG / 1000} kg on land nobody owns");
        Assert.True(pr.StumpageOwnedG > 0, "the stage felled logs on somebody's land");
        Assert.True(pr.StumpagePaidMites > 0);
        Assert.Equal(pr.StumpagePaidMites, works.Stages.Sum(s => s.Sum(WorkStage.Royalties, rig.Day, WorkStage.RingDays)));      // the balance sheet's royalties row is what was paid, and nothing else was
        var (coin, mass) = rig.Audit();
        Assert.Equal(coin0, coin);
        Assert.True(mass);
    }

    [Fact]
    public void Stumpage_OnLandNobodyOwns_IsFree()
    {
        using var rig = new Rig();
        rig.FreeHands(60);
        var works = rig.Found("wood", WoodCrew);
        var pr = rig.State.Production!; pr.TimberOwner = _ => -1;
        for (int d = 1; d <= 20; d++) rig.RunDay();
        Assert.Equal(0, pr.StumpagePaidMites);
        Assert.True(pr.StumpageFreeG > 0);
        Assert.Equal(0, works.Stages.Sum(s => s.Sum(WorkStage.Royalties, rig.Day, WorkStage.RingDays)));
    }
}

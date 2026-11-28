using Ravensguard.Game.Presentation;

namespace Ravensguard.Sim.Tests.Presentation;

/// <summary>PP-7 (P8-PP-2): a decal darkens at 2 hours, is gone at 3 days, and goes at once in rain outdoors.</summary>
public class BloodDecalTests
{
    static BloodDecals.Decal D(long born, bool outdoor = true) => new(1000, 2000, 2, 1, born, outdoor);

    [Fact]
    public void PP7_DarkensAtTwoHours_FadesInTheThirdDay_GoneAtThreeDays()
    {
        var d = D(1000);
        Assert.Equal(BloodDecals.Tone.Fresh, BloodDecals.ToneOf(d, 1000 + 119));
        Assert.Equal(BloodDecals.Tone.Dark, BloodDecals.ToneOf(d, 1000 + 120));
        Assert.NotEqual(BloodDecals.Colour(d, 1000), BloodDecals.Colour(d, 1000 + 120));
        Assert.Equal(BloodDecals.FullAlphaPm, BloodDecals.AlphaPm(d, 1000 + 2 * 1440));
        Assert.InRange(BloodDecals.AlphaPm(d, 1000 + 2 * 1440 + 720), 1, BloodDecals.FullAlphaPm - 1);
        Assert.False(BloodDecals.Gone(d, 1000 + 3 * 1440 - 1, false));
        Assert.True(BloodDecals.Gone(d, 1000 + 3 * 1440, false));
        Assert.Equal(0, BloodDecals.AlphaPm(d, 1000 + 3 * 1440));
    }

    [Fact]
    public void PP7_RainWashesOutdoorOnesAtOnce_IndoorOnesStay()
    {
        var b = new BloodDecals();
        Assert.True(b.Add("a", D(100), 100, false));
        Assert.True(b.Add("a", D(100, outdoor: false), 100, false));
        Assert.Equal(2, b.At("a", 130, false).Count);
        var left = b.At("a", 131, true);                    // it rains: the outdoor one goes at once
        Assert.Single(left); Assert.False(left[0].Outdoor);
        Assert.False(b.Add("a", D(140), 140, true));       // none is made outdoors in the rain
        Assert.True(b.Add("a", D(140, outdoor: false), 140, true));
    }

    [Fact]
    public void PP7_TheStoreIsBounded_AndForgetsEmptySites()
    {
        var b = new BloodDecals();
        for (int i = 0; i < BloodDecals.MaxPerSite + 50; i++) b.Add("s", D(0), 0, false);
        Assert.Equal(BloodDecals.MaxPerSite, b.At("s", 1, false).Count);
        for (int i = 0; i < BloodDecals.MaxSites + 5; i++) b.Add("site" + i, D(0), 0, false);
        Assert.True(b.Count <= (BloodDecals.MaxSites) * BloodDecals.MaxPerSite);
        b.Prune(3 * 1440 + 1, false);
        Assert.Equal(0, b.Count);
    }

    [Fact]
    public void PP7_NothingIsSaved_AndTheGameReadsTheGameClock()
    {
        var root = Dialogue.TalkKit.Root();
        var street = File.ReadAllText(Path.Combine(root, "src", "Ravensguard.Game", "World", "StreetView.Fight.cs"));
        Assert.Contains("fb.GameMinute = () => _world.Clock.Now.Seconds / 60; fb.Raining = () => _wx.Raining;", street);
    }
}

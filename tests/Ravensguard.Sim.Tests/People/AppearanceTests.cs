using Ravensguard.Sim.People;

namespace Ravensguard.Sim.Tests.People;

public class AppearanceTests
{
    [Fact]
    public void SameInputsSameLook()
    {
        for (ulong id = 1; id < 500; id++)
            Assert.Equal(Appearance.Of(id * 7919, Sex.Female, 31), Appearance.Of(id * 7919, Sex.Female, 31));
    }

    [Fact]
    public void EveryStyleColourAndToneAppears()
    {
        var styles = new HashSet<int>(); var colours = new HashSet<int>(); var skins = new HashSet<int>();
        for (ulong id = 1; id <= 4000; id++)
        {
            foreach (var (sex, age) in new[] { (Sex.Male, 30), (Sex.Female, 25), (Sex.Male, 62), (Sex.Female, 80) })
            {
                var l = Appearance.Of(id * 2654435761UL, sex, age);
                styles.Add(l.HairStyle); colours.Add(l.HairColour); skins.Add(l.Skin);
            }
        }
        Assert.Equal(6, styles.Count); Assert.Equal(8, colours.Count); Assert.Equal(5, skins.Count);
    }

    [Fact]
    public void WomenWearLongHairAndTheOldGoGrey()
    {
        int longish = 0, women = 0, greyOld = 0, old = 0, childBald = 0;
        for (ulong id = 1; id <= 3000; id++)
        {
            var w = Appearance.Of(id * 40503, Sex.Female, 28);
            women++; if (w.HairStyle is Appearance.Long or Appearance.Braided or Appearance.Tied) longish++;
            var o = Appearance.Of(id * 40503, Sex.Male, 75);
            old++; if (o.HairColour is Appearance.Grey or Appearance.White) greyOld++;
            if (Appearance.Of(id * 40503, Sex.Male, 9).HairStyle == Appearance.Bald) childBald++;
        }
        Assert.True(longish * 100 / women >= 80, $"{longish}/{women}");
        Assert.True(greyOld * 100 / old >= 90, $"{greyOld}/{old}");
        Assert.Equal(0, childBald);
    }
}

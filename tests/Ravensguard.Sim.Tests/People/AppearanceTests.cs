using Ravensguard.Content;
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

    [Fact]
    public void NoBiasIsThePlainMixAndABiasIsStable()
    {
        var blonde = Appearance.Bias.FromMaps(new Dictionary<string, int> { ["blonde"] = 1 }, new Dictionary<string, int> { ["dark"] = 1 });
        for (ulong id = 1; id <= 600; id++)
        {
            Assert.Equal(Appearance.Of(id * 7, Sex.Male, 25), Appearance.Of(id * 7, Sex.Male, 25, null));
            var a = Appearance.Of(id * 7, Sex.Female, 25, blonde);
            Assert.Equal(a, Appearance.Of(id * 7, Sex.Female, 25, blonde));
            Assert.Equal(5, a.HairColour); Assert.Equal(4, a.Skin);            // young: no greying, so only the weighted entries come up
            Assert.Equal(Appearance.Of(id * 7, Sex.Female, 25).HairStyle, a.HairStyle);   // the style does not depend on the culture
        }
        // an empty bias falls back to the plain mix
        var none = Appearance.Bias.FromMaps(null, null);
        for (ulong id = 1; id <= 200; id++) Assert.Equal(Appearance.Of(id, Sex.Male, 30), Appearance.Of(id, Sex.Male, 30, none));
    }

    [Fact]
    public void CultureLooksInContentNameRealColoursAndTonesAndShiftTheMix()
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        var r = new ModLoader(ContentTypeRegistry.Default).Load([Path.Combine(root, "content", "base")]);
        Assert.True(r.Success, r.Report.ToString());
        var with = r.Database.All<CultureDef>().Where(c => c.Looks != null).ToList();
        Assert.True(with.Count >= 2);
        foreach (var c in with)
        {
            foreach (var k in c.Looks!.Hair.Keys) Assert.Contains(k, Appearance.HairColours);
            foreach (var k in c.Looks.Skin.Keys) Assert.Contains(k, Appearance.SkinTones);
        }
        var north = Appearance.Bias.FromMaps(r.Database.Get<CultureDef>("north").Looks!.Hair, r.Database.Get<CultureDef>("north").Looks!.Skin);
        var coast = Appearance.Bias.FromMaps(r.Database.Get<CultureDef>("coast").Looks!.Hair, r.Database.Get<CultureDef>("coast").Looks!.Skin);
        int northBlonde = 0, coastBlonde = 0, northDark = 0, coastDark = 0;
        for (ulong id = 1; id <= 2000; id++)
        {
            if (Appearance.Of(id * 2654435761UL, Sex.Male, 25, north).HairColour == 5) northBlonde++;
            if (Appearance.Of(id * 2654435761UL, Sex.Male, 25, coast).HairColour == 5) coastBlonde++;
            if (Appearance.Of(id * 2654435761UL, Sex.Male, 25, north).Skin >= 3) northDark++;
            if (Appearance.Of(id * 2654435761UL, Sex.Male, 25, coast).Skin >= 3) coastDark++;
        }
        Assert.True(northBlonde > coastBlonde * 2, $"{northBlonde} v {coastBlonde}");
        Assert.True(coastDark > northDark + 300, $"{coastDark} v {northDark}");
    }
}

using Ravensguard.Sim.Combat.Flavour;
using Ravensguard.Sim.Combat.Melee2;
using Ravensguard.Sim.Tests.Combat.Flavour;

namespace Ravensguard.Sim.Tests.Presentation;

/// <summary>PP-6 (P8-PP-2): a parry-riposte kill by the hero slows to 0.3x for 0.6 real seconds; with the Motion (slow motion) setting off it does not.</summary>
public class SlowMotionTests(FlavourFixture fx) : IClassFixture<FlavourFixture>
{
    static void Add(Synth s, FightEventKind k, int tick, int actor, int target)
        => s.Log.Add(new FightLine { Tick = tick, Kind = k, Actor = (short)actor, Target = (short)target, Blow = -1, Severity = (sbyte)(k == FightEventKind.Death ? 4 : 0) });

    static List<FightLine> RiposteKill(Synth s, bool riposte)
    {
        if (riposte) Add(s, FightEventKind.Riposte, 100, 0, 1);
        Add(s, FightEventKind.Windup, 104, 0, 1);
        Add(s, FightEventKind.Hit, 110, 0, 1);
        Add(s, FightEventKind.Death, 110, 1, -1);
        return [.. s.Log.Lines];
    }

    static HitFeedback DeathPlan(FeedbackPlanner p, List<FightLine> lines)
    {
        HitFeedback last = default;
        foreach (var l in lines) last = p.Plan(l, near: true);
        return last;
    }

    [Fact]
    public void PP6_AHeroRiposteKillAsksForTheDeeperMoment()
    {
        var s = new Synth().Person(0, "Aldric", 0).Person(1, "Bram", 1);
        var f = DeathPlan(new FeedbackPlanner(s.Log, fx.Audio, new FeedbackSettings()), RiposteKill(s, riposte: true));
        Assert.True(f.RiposteKill && f.SlowMotion);

        // an ordinary kill (no parry before it) is the ordinary moment, not the riposte one
        var s2 = new Synth().Person(0, "Aldric", 0).Person(1, "Bram", 1);
        Assert.False(DeathPlan(new FeedbackPlanner(s2.Log, fx.Audio, new FeedbackSettings()), RiposteKill(s2, riposte: false)).RiposteKill);

        // slow motion off: nothing
        var s3 = new Synth().Person(0, "Aldric", 0).Person(1, "Bram", 1);
        var f3 = DeathPlan(new FeedbackPlanner(s3.Log, fx.Audio, new FeedbackSettings(SlowMotionOn: false)), RiposteKill(s3, riposte: true));
        Assert.False(f3.RiposteKill); Assert.False(f3.SlowMotion);

        // a foe killed by someone else's blow is not the hero's riposte kill
        var s4 = new Synth().Person(0, "Aldric", 0).Person(1, "Bram", 1).Person(2, "Cuth", 1);
        Add(s4, FightEventKind.Riposte, 100, 0, 1); Add(s4, FightEventKind.Windup, 104, 0, 1); Add(s4, FightEventKind.Missed, 108, 0, 1); Add(s4, FightEventKind.Death, 110, 2, -1);
        Assert.False(DeathPlan(new FeedbackPlanner(s4.Log, fx.Audio, new FeedbackSettings()), [.. s4.Log.Lines]).RiposteKill);
    }

    [Fact]
    public void PP6_TheMomentIsPointThreeForSixTenthsOfASecond_AndOffWhenTheSettingIsOff()
    {
        var g = new SlowMotionGovernor();
        Assert.False(g.RequestRiposte(1000, allowed: false));
        Assert.Equal(1000, g.Scale(1100));                       // off: no moment at all
        Assert.True(g.RequestRiposte(1000, true));
        Assert.Equal(300, g.Scale(1300));                        // 0.3x
        Assert.True(g.Active(1599)); Assert.Equal(1000, g.Scale(1600)); // 0.6 real s
        Assert.InRange(g.Scale(1040), 300, 999);                 // eases in
        // it replaces an ordinary moment the killing blow asked for a tick before, cooldown or not
        var h = new SlowMotionGovernor();
        Assert.True(h.Request(5000, true));
        Assert.True(h.RequestRiposte(5010, true));
        Assert.Equal(300, h.Scale(5300));
        Assert.Equal(300, h.Scale(5400));                        // still held past the ordinary 0.4 s
    }

    [Fact]
    public void PP6_TheGameWiringGoesThroughTheFacade()
    {
        var src = File.ReadAllText(Path.Combine(Dialogue.TalkKit.Root(), "src", "Ravensguard.Game", "World", "Combat", "FightFeedback.cs"));
        Assert.Contains("RequestRiposte((long)(_clock * 1000), Accessibility.SlowMotionEnabled)", src);
    }
}

using Ravensguard.Sim.Access;
using Ravensguard.Sim.Combat;
using Ravensguard.Sim.Combat.Flavour;
using Ravensguard.Sim.Combat.Melee2;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Tests.Combat.Flavour;
using Ravensguard.Sim.Tests.Combat.Melee2;

namespace Ravensguard.Sim.Tests.Access;

/// <summary>AX-4 (a whole fight with the motion toggles off) and AX-6 (the parry assist), on the real fight world.</summary>
[Collection("fight")]
public class AccessFightTests(FightFixture fx)
{
    private static readonly WeaponInstance Slow = new("great_axe", "steel");           // a long wind-up, so a block raised 9 ticks early still has an attacker to meet

    private static int Swing(FightWorld w, Fighter a, Fighter b)
    {
        a.Cmd.Start = new AttackReq { Attack = 0, Target = b.Id, Part = b.Plan.IndexOf("upper_body"), Gap = -1, Auto = true };
        w.Step();
        Assert.Equal(FAct.Windup, a.Act);
        return a.ImpactAt;
    }

    /// <summary>How many of 60 seeds parry when the defender raises his guard <paramref name="k"/> ticks before the impact.</summary>
    private int Parried(int k, int assistPm, bool defenderIsPlayer)
    {
        int parried = 0;
        for (ulong seed = 1; seed <= 60; seed++)
        {
            var w = fx.World(seed);
            var a = w.Add(fx.Kit("A", 0, 0, weapon: Slow, skill: 50), true);
            var b = w.Add(fx.Kit("B", 1, 1600, skill: 100), defenderIsPlayer);            // the hero's window is scaled; a nobody's is not
            w.ParryAssistPm = assistPm;
            int imp = Swing(w, a, b);
            Assert.True(imp >= 12, $"wind-up of {imp} ticks");
            while (w.Tick < imp) { if (w.Tick + 1 == imp - k) b.Cmd.Block = true; w.Step(); }
            parried += w.Events.Count(e => e.Kind == FightEventKind.Parried);
        }
        return parried;
    }

    // ------------------------------------------------------------------ AX-6 parry assist

    [Fact]
    public void AX6_At2000TheHerosParryWindowIsTwiceTheTicks_At1500SixTicks_NpcsAreUnchanged()
    {
        var (w0, _, hero0) = fx.Duel(1, aPlayer: true, bPlayer: true);
        var (_, _, npcB) = fx.Duel(1);
        Assert.Equal(4, w0.ParryWindowOf(hero0));                                          // the calibrated four ticks (0.20 s)
        w0.ParryAssistPm = 1500; Assert.Equal(6, w0.ParryWindowOf(hero0));
        w0.ParryAssistPm = 2000; Assert.Equal(8, w0.ParryWindowOf(hero0));
        Assert.Equal(4, w0.ParryWindowOf(npcB));                                           // an NPC (not a player's fighter) keeps four
        // the window decides parries: pressed k ticks before the blow, a parry is possible for k below the window
        for (int k = 0; k <= 9; k++)
        {
            int normal = Parried(k, 1000, true), wide = Parried(k, 2000, true), mid = Parried(k, 1500, true);
            if (k <= 3) Assert.True(normal > 40 && mid > 40 && wide > 40, $"k={k}: {normal}/{mid}/{wide}"); else Assert.Equal(0, normal);
            if (k <= 5) Assert.True(mid > 40, $"1500 at k={k}: {mid}"); else Assert.Equal(0, mid);
            if (k <= 7) Assert.True(wide > 40, $"2000 at k={k}: {wide}"); else Assert.Equal(0, wide);
        }
        // and not for anyone else: the assist is on the world but the defender is no player's fighter
        for (int k = 4; k <= 9; k++) Assert.Equal(0, Parried(k, 2000, false));
        // the assist is the run's, set by the game when it opens a fight, and is not part of the fight's own saved record
        Assert.Equal(1000, new FightWorld(fx.C, 1).ParryAssistPm);
    }

    // ------------------------------------------------------------------ AX-4 motion off

    [Fact]
    public void AX4_WithShakeAndFlashesOff_AFightProducesNoCameraOffsetAndNoFlashFrames_AndOnItDoes()
    {
        var f = new FlavourFixture();
        int shakeOn = 0, flashOn = 0, lines = 0, slowOn = 0;
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var (_, r) = f.Duel(seed, weaponB: "great_axe", matB: "steel", heroPlayer: false);
            var off = new FeedbackPlanner(r.Log, f.Audio, new FeedbackSettings(ShakeOn: false, FlashesOn: false, SlowMotionOn: false));
            var on = new FeedbackPlanner(r.Log, f.Audio, new FeedbackSettings());
            foreach (var line in r.Log.Lines)
            {
                lines++;
                var o = off.Plan(line, near: true);
                Assert.Equal(0, o.ShakePx); Assert.Equal(0, o.ShakeMs); Assert.Equal(0, o.FlashMs); Assert.Equal(0, o.TintMs); Assert.Equal(0, o.HitStopMs); Assert.False(o.SlowMotion);
                var n = on.Plan(line, near: true);
                if (n.ShakePx > 0) shakeOn++;
                if (n.FlashMs > 0) flashOn++;
                if (n.SlowMotion) slowOn++;
            }
        }
        Assert.True(lines > 100, $"{lines} lines");
        Assert.True(shakeOn > 0 && flashOn > 0, $"on: {shakeOn} shakes, {flashOn} flashes, {slowOn} slow moments; the control run shows nothing, so the off run proves nothing");
        // low shake is 40 percent of the amplitude and never more than on
        Assert.Equal(0, MotionPolicy.ShakePx(8, ShakeLevel.Off)); Assert.True(MotionPolicy.ShakePx(8, ShakeLevel.Low) < MotionPolicy.ShakePx(8, ShakeLevel.On));
        // and the game reads the off switch through the facade for the camera offset (FL-12 keeps it from reading the setting itself)
        var fb = File.ReadAllText(Path.Combine(Dialogue.TalkKit.Root(), "src", "Ravensguard.Game", "World", "Combat", "FightFeedback.cs"));
        Assert.Contains("Accessibility.ShakeScale(f.ShakePx)", fb); Assert.Contains("Accessibility.FlashScale(1f) > 0f", fb);
    }
}

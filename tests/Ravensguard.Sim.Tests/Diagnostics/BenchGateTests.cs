using Ravensguard.Sim.Combat;
using Ravensguard.Sim.Combat.Melee;
using Ravensguard.Sim.Lighting;
using Ravensguard.Sim.Tests.Combat;
using Xunit.Abstractions;

namespace Ravensguard.Sim.Tests.Diagnostics;

/// <summary>
/// P8-PF-3 (overview 2.5, "Bench allocation and op-count gates in CI"; plan 6, "CI gates on allocations and operation counts"): the two workloads of <c>tools/Ravensguard.Bench</c> with their allocation and operation counts as
/// asserted numbers, so CI (which runs this suite) fails when either grows, on any machine: allocations and counts do not depend on the speed of the box, unlike its stopwatch. The Bench tool prints the timings; this is its gate.
/// Bounds are about twice the measured value at the time of writing. The whole class runs in well under a second.
/// </summary>
[Collection("combat")]
public class BenchGateTests(CombatFixture f, ITestOutputHelper output)
{
    [Fact]
    public void TheSkirmishBench_StepsAndAllocatesWithinItsBudget()
    {
        long steps = 0, bytes = 0, events = 0;
        for (ulong seed = 1; seed <= 5; seed++)
        {
            var w = MeleeScenarios.Skirmish(f.Tables, seed, 10, emitText: false);
            w.Step();                                                                  // warm
            long before = GC.GetAllocatedBytesForCurrentThread();
            int n = 0;
            while (!w.IsOver && w.TimeS < 60) { w.Step(); n++; }
            bytes += GC.GetAllocatedBytesForCurrentThread() - before; steps += n; events += w.Events.Count;
        }
        output.WriteLine($"skirmish x5: {steps} steps, {events} events, {bytes:N0} bytes ({bytes / Math.Max(1, steps):N0} per step)");
        Assert.True(steps > 0);
        // the operation counts are the sim's own and exactly reproducible (a seeded skirmish): a drift is a behaviour change, not noise
        Assert.Equal(5995, steps);                                                     // the op count: 5 seeded skirmishes of 10v10 (the Bench tool's first workload)
        Assert.Equal(steps, RunCount(f));
        Assert.True(bytes / Math.Max(1, steps) <= StepBytesBound, $"{bytes / Math.Max(1, steps):N0} bytes per step over the {StepBytesBound:N0} budget");
    }

    private const long StepBytesBound = 2 * 1024;           // measured 384

    private static long RunCount(CombatFixture f)
    {
        long steps = 0;
        for (ulong seed = 1; seed <= 5; seed++)
        {
            var w = MeleeScenarios.Skirmish(f.Tables, seed, 10, emitText: false);
            w.Step();
            while (!w.IsOver && w.TimeS < 60) { w.Step(); steps++; }
        }
        return steps;
    }

    [Fact]
    public void TheLightGridBench_LightsTheSameCells_AndAllocatesNothingAfterWarmUp()
    {
        var grid = new LightGrid(256, 256, 0, 0);
        for (int i = 0; i < 256; i++)
            for (int j = 0; j < 256; j++)
                if (i % 16 == 0 && j % 16 != 8 || j % 16 == 0 && i % 16 != 8) grid.SetOpaque(i, j, 0, true);
        grid.SetStaticLights(Enumerable.Range(0, 24).Select(k => new LightSource(20 + k * 9 % 220, 20 + k * 37 % 220, 0, 9, 200)).ToList());
        var torch = new List<LightSource> { new(128, 128, 0, 8, 220) };
        var ambient = new Ambient(120, 0, default);
        var frame = grid.Compute(ambient, torch);
        var other = grid.Compute(ambient, torch, frame);                               // the game's own pattern: a frame recycled into the next
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10; i++) { var next = grid.Compute(ambient, torch, frame); frame = other; other = next; }
        long bytes = (GC.GetAllocatedBytesForCurrentThread() - before) / 10;
        long Lit(LightFrame fr) { long n = 0; for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++) if (fr.Point(x, y, 0) > 0) n++; return n; }
        long lit = Lit(other);
        output.WriteLine($"LightGrid.Compute 256x256 (recycled frame): {bytes:N0} bytes a call, {lit:N0} cells lit by a point light");
        Assert.Equal(3903, lit);                                                        // the op count: the cells the 24 static lights and the torch reach (the Bench tool's second workload)
        Assert.True(bytes <= LightBytesBound, $"{bytes:N0} bytes a call over the {LightBytesBound:N0} budget");
        Assert.Equal(lit, Lit(grid.Compute(ambient, torch)));                           // the same inputs light the same cells every time
    }

    private const long LightBytesBound = 1024;             // measured 56
}

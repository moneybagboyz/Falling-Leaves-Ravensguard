using System.Collections.Generic;
using System.Threading.Tasks;
using Ravensguard.Game.Platform;
using Ravensguard.Sim.Platform;

namespace Ravensguard.Game.World;

/// <summary>
/// The street view's side of the achievements (P8-RL-1, release spec 3.2): every ten real seconds the world is looked at from the tick worker's barrier (<see cref="AchievementWatch"/> reads, never writes) and the
/// answer is applied on the main thread, where the book is saved and the toast shown. The sim does not know the achievements exist.
/// </summary>
public partial class StreetView
{
    double _achClock;
    Task<(IReadOnlyList<string> Earned, int Day, bool Ironman)>? _achLook;

    void AchievementTick(double delta)
    {
        if (_achLook is { IsCompleted: true } done)
        {
            _achLook = null;
            if (done.IsCompletedSuccessfully) AchievementService.Apply(done.Result.Earned, done.Result.Day, done.Result.Ironman, _router);
        }
        if ((_achClock += delta) < 10 || _achLook != null || _ap == null || Runtime is not { } rt) return;
        var defs = AchievementService.Defs;
        if (defs.Count == 0) return;
        _achClock = 0;
        var ap = _ap;
        _achLook = Bar(rt, () =>
        {
            var facts = AchievementWatch.Take(rt.State, defs, ap.Tree, ap.FactsOf(HeroId));
            return ((IReadOnlyList<string>)AchievementRules.Earned(defs, facts), (int)(rt.State.Clock.Now.Seconds / 86400), rt.State.Difficulty.Ironman);
        });
    }
}

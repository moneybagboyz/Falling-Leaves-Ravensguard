using Ravensguard.Sim.Construction;
using Ravensguard.Sim.Worlds;

namespace Ravensguard.Sim.Leisure;

/// <summary>
/// The leisure systems' hook on the running world's hours (docs/specs/phase8/21-bees-contests-minstrels.md): runs on the tick worker after the hour's own passes, as the contracts' hook does. Hour 0: the bee
/// yards' and the minstrels' day; every hour of a fair day with an open contest: the contests' draw, play and pay.
/// </summary>
public sealed class LeisureLink
{
    public WorldRuntime Runtime { get; }
    private LeisureLink(WorldRuntime rt) { Runtime = rt; }

    public static LeisureLink Attach(WorldRuntime rt)
        => rt.LinkOnce(() => { var l = new LeisureLink(rt); rt.AfterHour += l.OnHour; return l; });

    /// <summary>Runs a job of the hero's on the tick worker between two hours, over the leisure world as it stands (the books are made if there are none): what the screens call to catch a swarm, enter a contest or play.</summary>
    public Task<T> Do<T>(Func<LeisureDesk, T> job) => Runtime.AtBarrier(() =>
    {
        var st = Runtime.State; var cw = Runtime.Records.HomeWorld?.Sim.Get<ConstructionWorld>();
        var w = LeisureWiring.From(st, st.Content, Runtime.Services.Weather, cw, (int)(Runtime.HourDone / 24));
        var book = st.Leisure ??= new LeisureBook();
        return job(new LeisureDesk(w, book, (int)(Runtime.HourDone / 24)));
    });

    private void OnHour(long hour)
    {
        var st = Runtime.State;
        var cw = Runtime.Records.HomeWorld?.Sim.Get<ConstructionWorld>();
        LeisureWiring.OnHour(st, st.Content, Runtime.Services.Weather, cw, hour);
    }
}

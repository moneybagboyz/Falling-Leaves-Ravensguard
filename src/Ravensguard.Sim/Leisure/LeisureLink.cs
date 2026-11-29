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

    private void OnHour(long hour)
    {
        var st = Runtime.State;
        var cw = Runtime.Records.HomeWorld?.Sim.Get<ConstructionWorld>();
        LeisureWiring.OnHour(st, st.Content, Runtime.Services.Weather, cw, hour);
    }
}

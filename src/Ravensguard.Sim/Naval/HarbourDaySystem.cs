using Ravensguard.Sim.Abstract;
using Ravensguard.Sim.Core;

namespace Ravensguard.Sim.Naval;

/// <summary>
/// P8-LW-5b (harbours 3.3): the harbours' day (H5 hour 0, after the running sea's day): every seeded or generated harbour with no business gets the lord's, a live harbour is kept for every row, and the season's customs line
/// starts again on a season's first day. The opening is written to the chronicle (a root: a lord putting his quay to work). A no-op until the naval host is attached and while the naval book holds no harbour.
/// </summary>
[AbstractSystem]
public sealed class HarbourDaySystem : AbstractSystem
{
    public HarbourDaySystem() : base("harbour_day", TickPhase.H5DailyGlobals, SystemOrder.Ships + 2) { }

    public override void Step(TickContext ctx)
    {
        if (ctx.HourOfDay != 0) return;
        var ops = HarbourOps.For(ctx.World); if (ops == null || ops.Peek is not { Harbours.Rows.Count: > 0 }) return;
        var region = ctx.World.Population.Region;
        foreach (var row in ops.Daily(ctx.IsSeasonStartDay))
        {
            var place = region.Settlements[row.Settlement].Id;
            var lord = ctx.World.Population.People.IdOf(ops.Economy.Production.ById(new EntityId(row.Business))!.Owner);
            ctx.Outbox.Chronicle(ctx.Time, "harbour_opened", "ch_hb_opened", [ChronParam.Place("place", place), ChronParam.Person("lord", lord), ChronParam.Count("moorings", row.Moorings.Count)],
                [place, lord], [Why.Of(CauseKind.Trade, "ch_note_hb_opened")], ("harbour", row.Id.ToString()));
        }
    }
}

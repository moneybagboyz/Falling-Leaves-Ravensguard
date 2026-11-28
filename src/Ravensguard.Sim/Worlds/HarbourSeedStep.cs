using Ravensguard.Content;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Land;
using Ravensguard.Sim.Naval;
using Ravensguard.Sim.WorldGen.Region;

namespace Ravensguard.Sim.Worlds;

/// <summary>
/// P8-LW-5 (harbours 3.7): the <c>harbours</c> step of Phase 7's seeding pass. In a world with harbour placer 1 it makes the rows of the generated harbours (a mooring for each module, from the quay's front, a crane, an abstract
/// warehouse made when the harbour is built); in an older world (placer 0) it gives each coastal town a seeded harbour from <see cref="Beaches.Moorings"/> (up to four, no crane, an abstract warehouse). Either way the holder of the quay
/// is the lord's household (else the fief's treasury) and the id is <c>1 + settlement x 8</c>. A pure function of the world seed's region and its settlements, in settlement index order. It runs at <see cref="NewGameWorld.Create"/> and when a
/// loaded save has no harbour rows (the <see cref="Present"/> override: the <c>naval</c> section may exist for its raids and still lack harbours).
/// </summary>
public sealed class HarbourSeedStep : IPhase7SeedStep
{
    public string Name => "harbours";
    public string Section => "naval";

    public bool Present(Phase7SeedContext ctx, IReadOnlyCollection<string> sections) => sections.Contains(Section) && ctx.State.Naval is { } n && n.Harbours.Rows.Count > 0;

    public bool Seed(Phase7SeedContext ctx)
    {
        var state = ctx.State; var pop = state.Population; var region = pop.Region;
        var book = (state.Naval ??= new NavalBook()).Harbours;
        int before = book.Rows.Count;
        var rules = ctx.Content != null ? SeaRules.From(ctx.Content) : SeaRules.Default;
        if (region.HarbourVersion >= 1)
        {
            var placed = region.Harbours ?? HarbourPlacer.Place(region);
            foreach (var p in placed)
            {
                long id = HarbourBook.SettlementId(p.Settlement);
                if (book.Rows.ContainsKey(id)) continue;
                var row = new HarbourRow { Id = id, Settlement = p.Settlement, Source = HarbourSource.Generated, Crane = true, QuayX = p.X, QuayY = p.Y };
                for (int m = 0; m < p.Modules; m++) { var (x, y) = p.MooringPoint(m); row.Moorings.Add(new Mooring { XMm = x * 1000 + 500, YMm = y * 1000 + 500 }); }
                SetHolder(pop, row);
                book.Rows[id] = row;
            }
        }
        else
        {
            var all = Beaches.Of(region, rules);
            for (int si = 0; si < region.Settlements.Count; si++)
            {
                var st = region.Settlements[si];
                if (st.Class != SettlementClass.Town && st.Class != SettlementClass.Village) continue;
                long id = HarbourBook.SettlementId(si);
                if (book.Rows.ContainsKey(id)) continue;
                var moor = Beaches.Moorings(all, st.CenterX, st.CenterY, 4);
                if (moor.Count == 0) continue;
                var row = new HarbourRow { Id = id, Settlement = si, Source = HarbourSource.Seeded };
                int S = Region.Size, T = Region.TileM;
                foreach (var b in moor) row.Moorings.Add(new Mooring { XMm = ((b.Tile % S) * T + T / 2) * 1000, YMm = ((b.Tile / S) * T + T / 2) * 1000 });
                var first = moor[0]; row.QuayX = (first.Tile % S) * T + T / 2; row.QuayY = (first.Tile / S) * T + T / 2;
                SetHolder(pop, row);
                book.Rows[id] = row;
            }
        }
        return book.Rows.Count != before;
    }

    private static void SetHolder(Ravensguard.Sim.People.Population pop, HarbourRow row)
    {
        var (id, kind) = LandRegistry.LordOf(pop, row.Settlement);
        row.Holder = id; row.HolderKind = kind;
    }
}

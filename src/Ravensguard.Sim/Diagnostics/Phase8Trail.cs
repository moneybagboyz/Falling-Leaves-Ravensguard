using Ravensguard.Sim.Save;

namespace Ravensguard.Sim.Diagnostics;

/// <summary>
/// The Phase 8 trail (overview 3, P8-0A; the <c>phase8_trail</c> line of <c>WorldTool hashes</c>, compared across Linux and Windows by CI). P8-PF-3 fills it from the world the Phase 7 trail ended in
/// (<see cref="Phase7TrailReport.State"/>: one run serves both lines): each Phase 8 section's hash joins <see cref="Parts"/> once non-empty. Today that is <c>LairHash</c>, the site book's monster lairs (kind, legend, how far each is known),
/// in site-id order. <c>AmbitionHash</c> and <c>TollHash</c> have nothing to hash on this base (the ambitions book is a later part's, and a toll is a transfer through the ledger, not a book), so they join when those exist.
/// </summary>
public static class Phase8Trail
{
    /// <summary>The hash parts, in order, of the Phase 8 books <paramref name="st"/> holds non-empty (name, hash).</summary>
    public static IReadOnlyList<(string Name, string Hash)> Parts(WorldState st)
    {
        var parts = new List<(string, string)>();
        if (st.Sites is { } sites)
        {
            var lairs = sites.LairsHash();
            if (lairs.Length > 0) parts.Add(("LairHash", lairs));
        }
        return parts;
    }

    /// <summary>The trail's one hash: empty while no part is filled (the tool then prints no line), else a SHA-256 of the parts in order.</summary>
    public static string Hash(WorldState st) => Phase7Trail.Fold(Parts(st));
}

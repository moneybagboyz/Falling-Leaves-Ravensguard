using Ravensguard.Sim.Core;

namespace Ravensguard.Sim.Naval;

/// <summary>
/// P8-LW-5b (leftovers 3.10, R4): a lot that rides a barge instead of changing hands at once. The goods are in the barge's hold (or still in the seller's store, <see cref="Aboard"/> false, while the barge is away); the buyer's
/// book lists them when the voyage reaches that end. Saved as naval key 10.
/// </summary>
public sealed class BargeLot
{
    /// <summary>The barge (a vehicle id value).</summary>
    public ulong Barge;
    /// <summary>The books (settlement indices) the lot was bought from and goes to.</summary>
    public int SellerBook, BuyerBook;
    /// <summary>The seller's and the buyer's parties (business or person ids; 0 for none) so the lot can be listed to the buyer and the freight paid by him.</summary>
    public ulong Buyer;
    public ushort Good;
    public long Units;
    /// <summary>Freight due, mites: the crew's wages for the leg shared by mass.</summary>
    public long FreightMites;
    /// <summary>The goods are in the barge's hold.</summary>
    public bool Aboard;
}

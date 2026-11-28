using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Goods;

namespace Ravensguard.Sim.Naval;

/// <summary>Where a calling ship stands (harbours 3.4). Append only.</summary>
public enum CallState : byte { Approach, Moored, Held, Hauling, Loading, Gone }

/// <summary>What a call needs from the world: the ledger, who takes the customs and the fees, the realm's rate by good and direction, what a kilogram of a good is worth, and the sea numbers.</summary>
public sealed record CallEnv(Ledger Ledger, PurseId Holder, PurseId? Business, Func<ushort, bool, int> RatePct, Func<ushort, long> MitesPerKg, GoodCatalog Goods, SeaRules Rules)
{
    /// <summary>P8-LW-5b: the declared value in mites of a quantity of a good, where the world knows a price better than whole mites a kilogram (null: mass times <see cref="MitesPerKg"/>).</summary>
    public Func<ushort, long, long>? ValueOf { get; init; }
    public long Value(ushort g, long q) => ValueOf != null ? ValueOf(g, q) : Goods.MassG(g, q) * MitesPerKg(g) / 1000;
}

/// <summary>
/// P8-LW-5 (harbours 3.4, 3.5): one ship's call at a harbour, a small state machine over seconds. The ship warps the last 100 m (0.3 m/s) and moors in the nearest free mooring; the duty on the declared value of what it
/// brings and takes (the realm's rate, by good and direction) goes to the holder of the quay's land; the hold is hauled to the warehouse by the porters and the crane (<see cref="Harbour.Unload"/>), the back-haul consignment
/// is hauled aboard (<see cref="Harbour.Load"/>), and the ship leaves when its hold holds only the back-haul and its duty is paid (<see cref="Harbour.MayLeave"/>). A ship that cannot pay does not unload and leaves after
/// <c>unpaid_leave_days</c> with its hold. The business takes quayage (150 mites a ship a day moored or part of one), porterage (30 a tonne the porters moved) and cranage (20 a tonne the crane moved). Integer only.
/// </summary>
public sealed class ShipCall
{
    public long Id;
    public EntityId Ship;
    public Store Hold = null!;
    public PurseId ShipPurse;
    /// <summary>The back-haul bought for the ship, set out at the quay (a sub-store keyed by the call): hauled aboard once the hold is empty.</summary>
    public Store Consignment = null!;
    public CallState State;
    public long ArriveSec, MooredSec, HeldSince = -1;
    public int XMm, YMm;
    public bool DutyPaid;
    public long DutyMites, FeesMites, InG, OutG, CraneG;
    /// <summary>What the call declares: imports the ship brings and exports it takes, value in mites by good (set at the start).</summary>
    public long InboundValue, OutboundValue, DutyDue;
    public long ImportDuty, ExportDuty;
    /// <summary>P8-LW-5b: the harbour the call is at, the owners of the hold and the consignment (stores of the economy, found again on a load), the goods to take on from the warehouse when it is done ((good, quantity) pairs) and the sea crew's pay already paid (mites).</summary>
    public long Harbour; public EntityId HoldOwner, ConsignOwner; public long[] Picks = []; public long FreightMites;
    /// <summary>The caravan whose trip the ship came for (a <see cref="EntityId"/> value; 0 for a call made by hand).</summary>
    public ulong Caravan;

    /// <summary>Starts a call: the ship is at (xMm, yMm) <paramref name="approachMm"/> from its mooring and arrives after the warp (<see cref="Harbour.WarpSeconds"/>).</summary>
    public static ShipCall Start(long id, EntityId ship, Store hold, Store consignment, PurseId purse, Harbour h, CallEnv env, long nowSec, int xMm, int yMm, long approachMm)
    {
        var c = new ShipCall { Id = id, Ship = ship, Hold = hold, Consignment = consignment, ShipPurse = purse, XMm = xMm, YMm = yMm, State = CallState.Approach };
        c.ArriveSec = nowSec + h.WarpSeconds(approachMm);
        foreach (var (g, q) in hold.Rows()) { long v = env.Value(g, q); c.InboundValue += v; c.ImportDuty += v * env.RatePct(g, false) / 100; }
        foreach (var (g, q) in consignment.Rows()) { long v = env.Value(g, q); c.OutboundValue += v; c.ExportDuty += v * env.RatePct(g, true) / 100; }
        c.DutyDue = c.ImportDuty + c.ExportDuty;
        return c;
    }

    /// <summary>Advances the call by <paramref name="seconds"/> to <paramref name="nowSec"/>; returns true while the call is still running.</summary>
    public bool Step(Harbour h, CallEnv env, long nowSec, int seconds)
    {
        var d = env.Rules.D;
        switch (State)
        {
            case CallState.Approach:
                if (nowSec < ArriveSec) return true;
                if (h.Moor(Ship, XMm, YMm) == null) return true;                    // every mooring taken: the ship lies off (a trip is planned only for a day a mooring is free)
                MooredSec = nowSec; State = CallState.Moored; goto case CallState.Moored;
            case CallState.Moored:
            case CallState.Held:
                if (!DutyPaid)
                {
                    bool paid = DutyDue == 0 || env.Ledger.Transfer(ShipPurse, env.Holder, new Coin(DutyDue), TransferReason.Customs);
                    if (paid) { DutyPaid = true; DutyMites = DutyDue; if (h.Row != null) h.Row.DutySeason += DutyDue; State = CallState.Hauling; }
                    else
                    {
                        if (HeldSince < 0) HeldSince = nowSec; State = CallState.Held;
                        if (nowSec - HeldSince >= (long)d.UnpaidLeaveDays * 86400) { Leave(h, env, nowSec); return false; }       // an unpaid duty unloads nothing and the ship goes home with its hold
                        return true;
                    }
                }
                State = CallState.Hauling;
                goto case CallState.Hauling;
            case CallState.Hauling:
                {
                    long moved = h.Unload(Hold, seconds);
                    InG += moved; CraneG += h.CraneShareG(moved);
                    if (Hold.TotalMassG() == 0) State = CallState.Loading;
                    return true;
                }
            case CallState.Loading:
                {
                    long moved = h.Load(Hold, seconds, Consignment);
                    OutG += moved; CraneG += h.CraneShareG(moved);
                    if (Consignment.TotalMassG() > 0) return true;
                    Leave(h, env, nowSec); return false;
                }
        }
        return State != CallState.Gone;
    }

    private void Leave(Harbour h, CallEnv env, long nowSec)
    {
        var d = env.Rules.D;
        if (State != CallState.Approach && env.Business is { } biz)
        {
            long days = Math.Max(1, (nowSec - MooredSec + 86399) / 86400);
            long porterG = InG + OutG - CraneG;
            long fee = days * d.QuayageMitesPerShipDay + porterG * d.PorterageMitesPerT / 1_000_000 + CraneG * d.CranageMitesPerT / 1_000_000;
            if (fee > 0 && env.Ledger.Transfer(ShipPurse, biz, new Coin(fee), TransferReason.Fee)) FeesMites = fee;
        }
        h.Release(Ship);
        if (h.Row != null) { h.Row.CallsIn++; h.Row.CallsOut++; }
        State = CallState.Gone;
    }
}

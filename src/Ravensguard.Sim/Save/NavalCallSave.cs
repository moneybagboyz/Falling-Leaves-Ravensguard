using MessagePack;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Naval;

namespace Ravensguard.Sim.Save;

/// <summary>P8-LW-5b: one ship's call under way (key 7 of <see cref="NavalSave"/>): the state machine's numbers; the hold and the consignment are stores of the economy (saved with it) found again by their owners.</summary>
[MessagePackObject]
public sealed class ShipCallSave
{
    [Key(0)] public long Id { get; set; }
    [Key(1)] public ulong Ship { get; set; }
    [Key(2)] public long Harbour { get; set; }
    [Key(3)] public int ShipPurse { get; set; }
    [Key(4)] public byte State { get; set; }
    [Key(5)] public long ArriveSec { get; set; }
    [Key(6)] public long MooredSec { get; set; }
    [Key(7)] public long HeldSince { get; set; }
    [Key(8)] public int XMm { get; set; }
    [Key(9)] public int YMm { get; set; }
    [Key(10)] public bool DutyPaid { get; set; }
    [Key(11)] public long DutyMites { get; set; }
    [Key(12)] public long FeesMites { get; set; }
    [Key(13)] public long InG { get; set; }
    [Key(14)] public long OutG { get; set; }
    [Key(15)] public long CraneG { get; set; }
    [Key(16)] public long InboundValue { get; set; }
    [Key(17)] public long OutboundValue { get; set; }
    [Key(18)] public long DutyDue { get; set; }
    [Key(19)] public long ImportDuty { get; set; }
    [Key(20)] public long ExportDuty { get; set; }
    [Key(21)] public ulong HoldOwner { get; set; }
    [Key(22)] public ulong ConsignOwner { get; set; }
    [Key(23)] public long[] Picks { get; set; } = [];
    [Key(24)] public long FreightMites { get; set; }
    [Key(25)] public ulong Caravan { get; set; }

    public static ShipCallSave Of(ShipCall c) => new()
    {
        Id = c.Id, Ship = c.Ship.Value, Harbour = c.Harbour, ShipPurse = c.ShipPurse.Index, State = (byte)c.State, ArriveSec = c.ArriveSec, MooredSec = c.MooredSec, HeldSince = c.HeldSince, XMm = c.XMm, YMm = c.YMm,
        DutyPaid = c.DutyPaid, DutyMites = c.DutyMites, FeesMites = c.FeesMites, InG = c.InG, OutG = c.OutG, CraneG = c.CraneG, InboundValue = c.InboundValue, OutboundValue = c.OutboundValue, DutyDue = c.DutyDue,
        ImportDuty = c.ImportDuty, ExportDuty = c.ExportDuty, HoldOwner = c.HoldOwner.Value, ConsignOwner = c.ConsignOwner.Value, Picks = c.Picks, FreightMites = c.FreightMites, Caravan = c.Caravan,
    };

    /// <summary>The call as saved; its stores and purse are bound by the harbour world when it first steps the call.</summary>
    public ShipCall ToCall() => new()
    {
        Id = Id, Ship = new EntityId(Ship), Harbour = Harbour, ShipPurse = new PurseId(ShipPurse), State = (CallState)State, ArriveSec = ArriveSec, MooredSec = MooredSec, HeldSince = HeldSince, XMm = XMm, YMm = YMm,
        DutyPaid = DutyPaid, DutyMites = DutyMites, FeesMites = FeesMites, InG = InG, OutG = OutG, CraneG = CraneG, InboundValue = InboundValue, OutboundValue = OutboundValue, DutyDue = DutyDue,
        ImportDuty = ImportDuty, ExportDuty = ExportDuty, HoldOwner = new EntityId(HoldOwner), ConsignOwner = new EntityId(ConsignOwner), Picks = Picks, FreightMites = FreightMites, Caravan = Caravan,
    };
}

/// <summary>P8-LW-5b: one lot riding a barge (key 10 of <see cref="NavalSave"/>).</summary>
[MessagePackObject]
public sealed class BargeLotSave
{
    [Key(0)] public ulong Barge { get; set; }
    [Key(1)] public int SellerBook { get; set; }
    [Key(2)] public int BuyerBook { get; set; }
    [Key(3)] public ulong Buyer { get; set; }
    [Key(4)] public ushort Good { get; set; }
    [Key(5)] public long Units { get; set; }
    [Key(6)] public long FreightMites { get; set; }
    [Key(7)] public bool Aboard { get; set; }

    public static BargeLotSave Of(BargeLot l) => new() { Barge = l.Barge, SellerBook = l.SellerBook, BuyerBook = l.BuyerBook, Buyer = l.Buyer, Good = l.Good, Units = l.Units, FreightMites = l.FreightMites, Aboard = l.Aboard };
    public BargeLot ToLot() => new() { Barge = Barge, SellerBook = SellerBook, BuyerBook = BuyerBook, Buyer = Buyer, Good = Good, Units = Units, FreightMites = FreightMites, Aboard = Aboard };
}

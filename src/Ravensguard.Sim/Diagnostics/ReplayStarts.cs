using MessagePack;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Trade;

namespace Ravensguard.Sim.Diagnostics;

/// <summary>A start record kept for a replay: what it starts (a fight or battle id, a site id), the live tick it began at and its bytes.</summary>
[MessagePackObject]
public sealed class StartRow
{
    [Key(0)] public ulong Id { get; set; }
    [Key(1)] public long Tick { get; set; }
    [Key(2)] public byte[] Bytes { get; set; } = [];
    /// <summary>A site start: the wound ledger as the hero entered (the "wounds" section's bytes), so the members' books are the same ones; empty for a fight.</summary>
    [Key(3)] public byte[] Wounds { get; set; } = [];
}

/// <summary>A hero command as the replay needs it: the live tick it was issued at and every field of it (the trace itself keeps only a digest).</summary>
[MessagePackObject]
public sealed class CommandRow
{
    [Key(0)] public long Tick { get; set; }
    [Key(1)] public HeroCommandSave Cmd { get; set; } = new();
}

/// <summary>
/// P8-PF-3 (PF-9, PF-10, phase-4 S10 and S11, phase-5 S1): everything a replay needs besides the trace and the autosave, kept by the <see cref="SessionRecorder"/> for its window and written to a report as <c>replay.starts</c>.
/// <list type="bullet">
/// <item>the starting record of each fight and battle begun in the window (by fight id: two bouts never share one, see <see cref="Ravensguard.Sim.Combat.Melee2.FightSerials"/>), so the factories rebuild them where they began;</item>
/// <item>the starting "sites" section (the book as the hero entered, with the crawl) of each site entered in the window, in order, so a crawl rebuilds (<see cref="Ravensguard.Sim.Live.LiveWorld.SiteFactory"/>);</item>
/// <item>every hero command in full (trade, craft, vehicle site, commission, voyage...), so a replay that holds the world's records as well can issue it again;</item>
/// <item>the tick worker's own side as a hash per game hour (the vehicle rows, sites, commissions and voyages, see <see cref="WorkerTrail"/>): a barrier lands at no fixed live tick, so the hours are the keys, not the ticks.</item>
/// </list>
/// Additive: a report without the file replays as before.
/// </summary>
[MessagePackObject]
public sealed class ReplayStarts
{
    public const string FileName = "replay.starts";
    [Key(0)] public int Version { get; set; } = 1;
    [Key(1)] public List<StartRow> Fights { get; set; } = [];
    [Key(2)] public List<StartRow> Battles { get; set; } = [];
    [Key(3)] public List<StartRow> Sites { get; set; } = [];
    [Key(4)] public List<CommandRow> Commands { get; set; } = [];
    [Key(5)] public long[] WorkerHours { get; set; } = [];
    [Key(6)] public ulong[] WorkerHashes { get; set; } = [];

    [IgnoreMember] public bool IsEmpty => Fights.Count == 0 && Battles.Count == 0 && Sites.Count == 0 && Commands.Count == 0 && WorkerHours.Length == 0;

    public byte[] ToBytes() => SaveCodec.SerializeCompressed(this);
    public static ReplayStarts FromBytes(byte[] b) => SaveCodec.DeserializeCompressed<ReplayStarts>(b);

    public StartRow? Fight(ulong id) => Fights.FirstOrDefault(r => r.Id == id);
    public StartRow? Battle(ulong id) => Battles.FirstOrDefault(r => r.Id == id);
}

/// <summary>
/// The tick worker's side of the world as one hash per finished game hour (phase-5 review S1): the vehicle rows with their sites, commissions and voyages (<see cref="Ravensguard.Sim.Carts.VehicleHash.Of(Ravensguard.Sim.Animals.RideBook)"/>)
/// (a few rows an hour; no ledger pass). Taken by a <see cref="Ravensguard.Sim.Worlds.WorldRuntime.BeforeHour"/> hook, at the start of the hour, on the worker, keyed by the hour: the same hour has the same
/// hash in the live run and in a replay, whatever live tick the barrier fell at.
/// </summary>
public sealed class WorkerTrail
{
    private readonly SortedDictionary<long, ulong> _hours = [];
    private readonly object _gate = new();

    /// <summary>The hash of the worker's side now (call at a barrier).</summary>
    public static ulong HashOf(WorldState st)
    {
        using var h = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        void L(long v) { Span<byte> s = stackalloc byte[8]; BitConverter.TryWriteBytes(s, v); h.AppendData(s); }
        if (st.Mounts is { } b) { lock (b.Gate) h.AppendData(System.Text.Encoding.ASCII.GetBytes(Ravensguard.Sim.Carts.VehicleHash.Of(b))); }
        L(st.Mounts == null ? 0 : 1);
        return BitConverter.ToUInt64(h.GetHashAndReset(), 0);
    }

    /// <summary>Hooks <paramref name="rt"/>: the state at the start of every hour from now on is hashed (attach in any order: it reads before the hour's systems and the desk).</summary>
    public void Attach(Ravensguard.Sim.Worlds.WorldRuntime rt) => rt.BeforeHour += h => { ulong x = HashOf(rt.State); lock (_gate) _hours[h] = x; };

    public void Clear() { lock (_gate) _hours.Clear(); }
    public void Add(long hour, ulong hash) { lock (_gate) _hours[hour] = hash; }
    public IReadOnlyList<(long Hour, ulong Hash)> Items { get { lock (_gate) return [.. _hours.Select(kv => (kv.Key, kv.Value))]; } }
    public bool TryGet(long hour, out ulong hash) { lock (_gate) return _hours.TryGetValue(hour, out hash); }
}

using System.Security.Cryptography;
using System.Text;
using Ravensguard.Content;
using Ravensguard.Sim.Characters;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.People;
using Ravensguard.Sim.Production.Industry;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Trade;
using Ravensguard.Sim.WorldGen;
using Ravensguard.Sim.WorldGen.History;
using Ravensguard.Sim.WorldGen.Region;
using Ravensguard.Sim.Worlds;

namespace Ravensguard.Sim.Diagnostics;

/// <summary>What the Phase 7 trail did: its hash parts in order, the one hash, a line per scene and the world it ended in (the runtime is disposed; the books stay readable).</summary>
public sealed class Phase7TrailReport
{
    public List<(string Name, string Hash)> Parts { get; } = [];
    public List<string> Scenes { get; } = [];
    public string Hash = "";
    public WorldState? State;
}

/// <summary>
/// The Phase 7 trail (overview 7; the <c>phase7_trail</c> line of <c>WorldTool hashes</c>, compared across Linux and Windows by CI). P8-PF-3 (PF-12) fills it: a new game of the seed's world with every hourly link the game attaches
/// (<see cref="Phase6Links.AttachAll"/>: talk, law, family, contracts and the leisure link, whose bee yards, fair contests and minstrels sit beside the runtime's own wildlife, fishing, vice, harbour, town wall and castle systems) run through
/// the whole runtime for <see cref="Days"/> game days, with the hero founding an iron works on the first day. At the end it hashes the books of Phase 7 in order, each only once non-empty (so a world in which a book was never touched adds
/// nothing, as the trail has always done): <c>ArmyHash</c>, <c>SoldierHash</c>, <c>SiegeHash</c>, <c>NavalHash</c>, <c>CoinHash</c>, <c>ScaleHash</c>, <c>WorksHash</c>, <c>IndustryHash</c>, <c>SupplyHash</c>; and then the
/// <c>Sections</c> part, the SHA-256 of every section of the save in name order (the same fold <see cref="Phase6Trail"/> ends with), which carries every system that has no hash of its own.
/// <b>War scenes (P8-CL-4, <see cref="Phase7War"/>):</b> on day 1 the hero hires a mercenary company (advance to escrow, wages, the service settled on day 16); on the night of day 3 raiders come on its camp and the company fights them in a live battle that
/// opens after dusk; <c>saveMidBattle</c> saves the world in the middle of that battle and carries on from the loaded copy in a fresh runtime, which must give the same hash. The <c>WarScenes</c> part hashes their lines. <b>Not scripted:</b> a war, a siege and a sea raid
/// (OV-8's rig-built scenes: the army, siege and sea test rigs are not production code; the war soak and <c>Ov8TrailTests</c> run them).
/// </summary>
public static class Phase7Trail
{
    public const int Days = 20;

    public static Phase7TrailReport Run(ContentDatabase db, Continent continent, WorldHistory history, ContinentSettings cs, HistorySettings hs, RegionSettings rs, int cellX, int cellY, Population pop, bool saveMidBattle = false)
    {
        var report = new Phase7TrailReport();
        var origin = db.All<OriginDef>().OrderBy(o => o.Order).First();
        var hero = HeroRecord.FromOrigin("Aldric Vane", false, origin);
        var st = NewGameWorld.Create(db, continent, history, cs, hs, rs, cellX, cellY, pop.CloneOnGeneratedRegion(), hero, null);
        st.Content = db;
        var rt = new WorldRuntime(st, db, new MemoryRegionPager());
        try
        {
        Phase6Links.AttachAll(rt, db);
        var ctx = new HeroContext(st, st.Party!, db);
        var desk = new HeroDesk();
        long h0 = rt.HourDone + (24 - rt.HourDone % 24) % 24;
        rt.AdvanceTo(GameTime.FromGameHours(h0 + 1));
        // day 1: the hero founds an iron works (the industry book's first row), paid from the purse the scene fills
        st.Economy!.Ledger.Mint(ctx.Purse, new Coin(4_000_000), SourceReason.Seed);
        long sec = rt.HourDone * 3600;
        var cmd = desk.Issue(IndustryDesk.Found("iron", 0, 1_000_000, sec));
        desk.ApplyDue(ctx, rt.HourDone + 1);
        report.Scenes.Add("works: " + desk.View!.Results.Last(r => r.Seq == cmd.Seq).Code);
        // P8-CL-4: the war scenes OV-9 needs. A mercenary company is hired on day 1; on the night of day 3 raiders come on its camp and the company fights them in a live battle that opens after dusk; with
        // saveMidBattle the world is saved in the middle of that battle, loaded into a fresh runtime and the battle goes on from the loaded copy (the trail must come out the same); the contract runs its fifteen days and is settled.
        var war = new List<string>();
        var co = Phase7War.Hire(st, db, ctx.Purse, rt.HourDone, war);
        if (co != null)
        {
            int contractId = co.ContractId; long nightHour = h0 + Phase7War.NightDay * 24L + Phase7War.NightHour;
            rt.AdvanceTo(GameTime.FromGameHours(nightHour));
            var fc = new Ravensguard.Sim.Combat.Abstract.AbstractBattleService(db).Fight;
            var bub = Phase7War.OpenNight(st, db, co, nightHour, war);
            var ledger = st.Wounds!;
            for (int i = 0; i < Phase7War.MidSteps && !bub.Closed; i++) Phase7War.Step(ledger, bub);
            lock (ledger.Sync) ledger.AdvanceTo(bub.W.GameSec);                                                      // the live tier's next act: the books stand at the second the fight stands at
            if (saveMidBattle && !bub.Closed)
            {
                var live = bub;
                st.FightSource = () => FightRecord.Capture(live.W, "raid", "battle"); st.BattleSource = () => BattleRecord.Capture(live);
                var bytes = SaveCodec.Encode(WorldSave.Capture(st, "h", "0.1")); st.FightSource = null; st.BattleSource = null;
                var back = WorldSave.Restore(SaveCodec.Decode(bytes), db, "h", null, continent, history); back.Content = db;
                var fight = back.Fight!.Restore(fc, back.Wounds);
                bub = Ravensguard.Sim.Battle.BattleBubble.Restore(fight, back.Battle!); back.Fight = null; back.Battle = null;
                lock (back.Wounds!.Sync) back.Wounds.AdvanceTo(bub.W.GameSec);
                rt.Dispose(); rt = new WorldRuntime(back, db, new MemoryRegionPager()); Phase6Links.AttachAll(rt, db);
                st = back; ledger = back.Wounds; co = st.Soldiers!.Companies[co.Id];
            }
            for (int i = 0; i < Phase7War.MaxSteps && !bub.Closed; i++) Phase7War.Step(ledger, bub);
            war.Add(bub.Closed ? Phase7War.Ended(bub) : "night battle: not closed");
            rt.AdvanceTo(GameTime.FromGameHours(h0 + Days * 24L));
            war.Add(Phase7War.Settled(st, co, contractId));
        }
        else rt.AdvanceTo(GameTime.FromGameHours(h0 + Days * 24L));
        report.Scenes.AddRange(war);

        var file = WorldSave.Capture(st, "h", "0.1");
        void Part(string name, string hash) { if (hash.Length > 0 && hash != "0") report.Parts.Add((name, hash)); }
        static string X(ulong v) => v == 0 ? "" : v.ToString("X16");
        Part("ArmyHash", X(st.Armies?.Hash() ?? 0));
        Part("SoldierHash", X(st.Soldiers?.Hash() ?? 0));
        Part("SiegeHash", st.Sieges is { IsEmpty: false } sg ? X(sg.Hash()) : "");
        Part("NavalHash", st.Naval is { IsEmpty: false } nv ? X(nv.Hash()) : "");
        Part("CoinHash", st.Coinage?.Hash() ?? "");
        Part("ScaleHash", X(st.Scale?.Hash() ?? 0));
        Part("WorksHash", X(st.Works?.Hash() ?? 0));
        Part("IndustryHash", X(st.Industry?.Hash() ?? 0));
        if (war.Count > 0) Part("WarScenes", Phase7War.Hash(war));
        Part("SupplyHash", st.WarSupply is { IsEmpty: false } ws ? ws.Hash() : "");
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var name in file.Sections.Keys.Order(StringComparer.Ordinal))
        {
            if (name == WorldSave.MetaSection) continue;
            var bytes = file.Sections[name];
            sha.AppendData(Encoding.UTF8.GetBytes(name)); sha.AppendData([0]); sha.AppendData(BitConverter.GetBytes(bytes.Length)); sha.AppendData(bytes.Span);
        }
        report.Parts.Add(("Sections", Convert.ToHexString(sha.GetHashAndReset())[..16]));
        report.Hash = Fold(report.Parts);
        report.State = st;
        return report;
        }
        finally { rt.Dispose(); }
    }

    /// <summary>The trail's one hash: a SHA-256 of the parts in order (empty with none).</summary>
    public static string Fold(IReadOnlyList<(string Name, string Hash)> parts)
    {
        if (parts.Count == 0) return "";
        var text = string.Join("|", parts.Select(p => p.Name + "=" + p.Hash));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];
    }
}

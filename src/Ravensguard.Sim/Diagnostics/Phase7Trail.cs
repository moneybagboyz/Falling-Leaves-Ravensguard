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
/// <b>Not scripted:</b> a war, a siege, a sea raid, a night attack, a mid-battle save and a mercenary contract (OV-8); those need the army, siege and sea test rigs, which are not production code. The war soak (<c>WarSoak</c>) and
/// the OV-8 test (<c>Ov8TrailTests</c>) run them; here a book they would fill is simply absent while the world never made it.
/// </summary>
public static class Phase7Trail
{
    public const int Days = 20;

    public static Phase7TrailReport Run(ContentDatabase db, Continent continent, WorldHistory history, ContinentSettings cs, HistorySettings hs, RegionSettings rs, int cellX, int cellY, Population pop)
    {
        var report = new Phase7TrailReport();
        var origin = db.All<OriginDef>().OrderBy(o => o.Order).First();
        var hero = HeroRecord.FromOrigin("Aldric Vane", false, origin);
        var st = NewGameWorld.Create(db, continent, history, cs, hs, rs, cellX, cellY, pop.CloneOnGeneratedRegion(), hero, null);
        st.Content = db;
        using var rt = new WorldRuntime(st, db, new MemoryRegionPager());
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
        rt.AdvanceTo(GameTime.FromGameHours(h0 + Days * 24L));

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

    /// <summary>The trail's one hash: a SHA-256 of the parts in order (empty with none).</summary>
    public static string Fold(IReadOnlyList<(string Name, string Hash)> parts)
    {
        if (parts.Count == 0) return "";
        var text = string.Join("|", parts.Select(p => p.Name + "=" + p.Hash));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];
    }
}

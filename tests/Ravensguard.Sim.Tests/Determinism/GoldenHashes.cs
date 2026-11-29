using Ravensguard.Content;
using Ravensguard.Sim.WorldGen;
using Ravensguard.WorldTool;

namespace Ravensguard.Sim.Tests.Determinism;

/// <summary>
/// Pinned hashes of everything the generators make for seeds 1 and 1234: continent, history, embark pick, region, landmarks, weather, Codex, people,
/// four sample chunks, the continental road gates and a 2 x 2 block of region squares (seamless continent). They are the same lines the `hashes` tool prints (and CI compares between Linux and Windows).
///
/// If one of these fails you either broke determinism (a floating-point or ordering bug: fix the code) or changed world generation on purpose
/// (new rule, new content, a tuned setting). In the second case run
///
///     dotnet run --project tools/Ravensguard.WorldTool -c Release -- hashes --seeds 1,1234
///
/// and paste the printed lines for each seed into <see cref="Expected"/> below. Say in the commit that existing saves and worlds stop loading
/// (the world is regenerated from the seed and checked against the saved hashes), and bump the generator version if chunks changed.
/// </summary>
public class GoldenHashes
{
    // phase5_trail and phase6_trail re-pinned at P7-AE3 (both seeds; were E00B88F78BCCB91A / 17D04C5193FE18F6 and D2A2DC97BBDDA99F / 82CA4287A0B0A30F): content only. The new craft recipe forge_scrap
    // (10 kg of scrap_iron and 6 kg of charcoal into 8 kg of bar, recipes_munition.jsonc; AE-18) joins the recipe table the trail's crafting and price days read, so the days that follow it move. Reverting the recipe alone restores
    // both old values; every generated and history line is unchanged, and the warsupply section's new optional key (the arms book, absent while empty) moved nothing.
    // phase6_trail re-pinned at P7-AW-D (both seeds): the armies section carries three appended optional keys (17 count hosts, 18 next id, 19 ledger), so its saved bytes (a MessagePack
    // array of 20 where there were 17) differ; nothing generated and no game state moved (phase5_trail and every generated and history line are unchanged, ArmyHash too: the count book is absent while empty).
    // phase5_trail and phase6_trail re-pinned at P7-SG-E (both seeds): the content gained five vehicle parts, two vehicle templates (war wagon, war chariot) and five craft recipes, and the two trails run the
    // vehicle and craft content, so their hashes follow the catalogs. No generated or history line moved, and nothing in a save changed (v8, no new section or key).
    // landmarks re-pinned at P8-LM-1 (both seeds; were 29C6388C290BE1D1 / 7CDDE132D5D5FF67): new worlds use landmark placer v2 (2 to 5 a region, 3 km apart, 40 templates, draws on stream 0x820; landmark spec 3.1).
    // The old placer is its own pinned line, landmarks_v1, which holds the old values and never moves (a world saved before P8-LM-1 regenerates its landmarks with it). The codex line and the four block
    // lines move with it only because they hold the placed landmarks (a Codex page each; the block lines carry the landmarks hash). Region, people, history, continent, chunk and both trail lines are unchanged.
    // harbours added at P8-LW-5 (both seeds; new lines, nothing re-pinned): the generated harbours of placer v1 (HarbourPlacer, outside Region.ComputeHash), 0 of them in both embark regions (neither has a coastal town), so the hash is the empty list's;
    // generated harbours stamp nothing in the chunks, so no chunk line moved and no chunk_h line is needed. phase6_trail alone was re-pinned (phase5_trail did not move).
    // phase5_trail and phase6_trail re-pinned at P8-LW-5b (both seeds): R4 gives each barge of the running sea a crew of two men of the village nearest its upstream end (their occupation becomes Sailor; naval trade keys 6 and 7), so the
    // people the two trails run through are employed differently from the first sea day (phase5_trail moves for that alone: with the crew call off seed 1 gives its old D248DDFCBA4F7ED2 again); phase6_trail also moves with the content (the
    // harbour_opened chronicle type, the warehouse plan's two posts) and the harbours' and barges' new daily and hourly systems, which find nothing to do in the inland embark regions. Nothing generated moved: every other line, the chunk
    // lines included (no pinned chunk holds a harbour stamp, so no chunk_h line is needed), is unchanged.
    // phase6_trail re-pinned at P8-TW-1 (both seeds; were 39A62BD9E193F24A / 639E95ECD179E9B6; phase5_trail did not move): the trail's world is a new world, so it has generated town walls: the lords' wall planner and its daily top-up are new systems, the
    // towns' markets take murage while a wall is below its generated tier or a lord's works are open, and the siege world reads the circuits (an AI host may now invest a walled town). Nothing generated moved: the continent, history, region, people,
    // landmark, harbour and the four sample chunk lines are unchanged.
    // townwalls added at P8-TW-1 (both seeds; new lines, nothing re-pinned): the generated town walls of placer v1 (TownWallPlacer, outside Region.ComputeHash), 3 circuits in each embark region. The region, people and history lines and the four
    // sample chunks do not move (no pinned chunk holds a wall stamp, so no chunk_h line is needed).
    // castles added at P8-LV-4 (both seeds; new lines, nothing re-pinned): the generated castles of placer v1 (CastlePlacer, outside Region.ComputeHash), 2 in each embark region (both beside a walled town's seat). Barn scale 1 changes only the plan a
    // barn lot stamps, so no plan, region or people line moves, and no pinned chunk holds a castle or a barn stamp, so the four sample chunks do not move either (no chunk_c line is needed). phase5_trail and phase6_trail did not move: neither trail
    // runs a castle, a barn or a siege of one.
    // phase7_trail and phase8_trail added at P8-PF-3 (both seeds; new lines, nothing re-pinned): the Phase 7 trail (twenty game days of the whole runtime with every hourly link of the game, an iron works founded, the Phase 7 books' hashes and every
    // save section) and the Phase 8 trail (the site book's lairs). Both are compared between Linux and Windows by CI with every other line. phase5_trail and phase6_trail did not move.
    // phase7_trail re-pinned at P8-CL-2 (both seeds; phase5, phase6 and phase8 did not move, nor did any generated line): the fair's contests open a betting pool in the vice book at the announcement, the townsfolk lay stakes on the runners at the
    // draw (coin moves purse to purse, no Mint) and the contest's settlement pays the pool, so the trail's twenty days, which run the leisure link through a fair, hold one more purse and its transfers. The trails that attach no leisure link are unmoved.
    // phase7_trail re-pinned at P8-CL-4 (both seeds; phase8_trail and every other line did not move): the trail hires a mercenary company on day 1 (advance to escrow, wages, service settled on day 16), and on the night of day 3 the company fights raiders
    // in a live battle that opens at 22:10 (the light model's night, the camp alarm's wake times), so the wound books, the soldiers' and coinage's books and every save section hold the war; WarScenes joins the trail's parts.
    private static readonly Dictionary<ulong, string[]> Expected = new()
    {
        [1] =
        [
        "seed 1 continent D5EEA79D51E94F1B6FC4265F1D6ED1A7ABD0BB5619621F3E08FA1A0B7292B944",
        "seed 1 history 57C88F0A21F5FBDDD38FA23607021879E9C902E4F5F03DD50511C7C90C96AA52",
        "seed 1 embark 128,96 score 931",
        "seed 1 region 58DA40004189BFD39AD3D841FA1DFA111832280D096C607FA0AD99F39334B443",
        "seed 1 landmarks 2 CBF093A18F855BDD35257E8EDBFD8F3BE9089148BAFA034720324CC47540D963",
        "seed 1 landmarks_v1 4 29C6388C290BE1D100AFAF0E1D27F0BE6A9E598A526B75DD17BB5DFFDAD74208",
        "seed 1 harbours 0 AF5570F5A1810B7AF78CAF4BC70A660F0DF51E42BAF91D4DE5B2328DE0E83DFC",
        "seed 1 townwalls 3 7D9FBFEA3FDF264491F324401035E5ADAEA9B187B8F99DE1A7F46FB13EC22F97",
        "seed 1 castles 2 54CFE37A287140F122760A7CB71C98AE10BDF38E6C9452026A281A1F1AF6C6E3",
        "seed 1 weather D277983325156D3E05192DD3FB5660B5E7ED0DA536D5D02C9B16425CC70C08F0",
        "seed 1 codex BE1E6B9884D0A38BCA446FA8EE9B13E3A746646227E88BFF10F514ACC935DCA5",
        "seed 1 people A5D02BE736F4FA6D87AE701202A472E1B9757F09EB49823BEE60504192ABFCC4",
        "seed 1 chunk 223,655 1C8647BC979C9D563B6F42AD8B99AFD4",
        "seed 1 chunk 100,100 99640E563D05BAEC4E396FA0083A38C8",
        "seed 1 chunk 500,500 EB4F5AE3D7DEE0CBCB3DA03656153DE0",
        "seed 1 chunk 900,300 7A5329B682D73457D4D7E7C9AB46FC7D",
        "seed 1 gates 297 3605F4389964D04725F6832E64DC26CA190CCFA94F1D6078A3EE1FAD6FE6D5DA",
        "seed 1 block R(8,6) region 58DA40004189BFD39AD3D841FA1DFA111832280D096C607FA0AD99F39334B443 landmarks 2 CBF093A18F855BDD35257E8EDBFD8F3BE9089148BAFA034720324CC47540D963 people A5D02BE736F4FA6D87AE701202A472E1B9757F09EB49823BEE60504192ABFCC4",
        "seed 1 block R(9,6) region D0A65481E7E01F6D01E35CABA33654E83D45EC1D3B7E6AD8F0DF6DB2339B15E1 landmarks 5 C2E2A169237B66A9AB633A6CE40BFD3160CAB013EA0DFABBA432AEC0049BE402 people BBDE2C6000F7FA2D2058BB256FD1180A8600B61D4F32E6CB8D415A26EA86AA42",
        "seed 1 block R(8,7) region 57DC24C144738C27DDEEA5DBE79BBF699F490A09792617B775DC4205122D1E47 landmarks 5 6FBABEB58919070D95F06412B446B87B983BACF6F1BA3F241D3CBEB596C6540E people 213ED33D4506A8C3D4F1D4973894804CF284EE26FF1695F92671CCF1C8A4C64F",
        "seed 1 block R(9,7) region FFD5935A11F52DE6FDC9F0EB416A995F94D27C84D22257BC36E80AABBC3CE122 landmarks 3 D842120B1BDC6E42E0BC674AF7F98BA9306A686A919C8ECCF56FD370D332DF44 people EFDD99C79D681F65DB41C2C6DD0D66311FC19DC21E47C7786E3ECE142C430B00",
        "seed 1 fight 1001F8BDF105658D active 7",
        "seed 1 captive 2BF23152278072D8 estate 20F5B004168F4EF4",
        "seed 1 vehicles 57BDDD5370F59C1F",
        "seed 1 phase5_trail C3BA806C004E2868",       // P8-LV-2 (was 35AECA3E63CEC599): fishing by hand, content only (new goods, recipes and pieces shift the sorted ids). P8-LV-5 (was A0713E57A9008948): content only. Eight new goods (honey, beeswax, yeast, mead, wax_candles, fiddle, lute, harp), two craft recipes and two build pieces join the catalogs the trail's market, craft and price days read, so the days that follow move. The trail attaches its own links, not the leisure link, so no leisure system runs in it. No generated or history line moved and nothing in a save changed. Before that: P8-EA-1e (was D8B53E62E1CF6470): the parish dole is three days' ration (charity_days 3, a household fed at once rises over its three days of food), so the days after the first hungry household move; the value before this was the week's dole (charity_days 7)      //       // P8-LW-5b (was D248DDFCBA4F7ED2): barge crews, see the comment above the table;       // P8-EA-1 (was 447C96B718D382A5): the economy and growth audit's prospectors (Growth/GrowthSystem.Resources.cs): the year's first day falls inside seed 1's ten trail days and a prospector's find opens a mine there (two chronicle entries, a business and its works, stream 0x8A0), so the people, ownership and chronicle the trail hashes differ; seed 1234's trails (no year start in their days; its salt mines' crews now follow their book) and every generated and history line are unchanged; then P8 CI fix (was 9358DF331A267C3F): the NPC land market no longer reads a household with no dwelling (a unique NPC put in at new game) as crowded, so no wanderer buys a plot on day one; then P8-LM-2 (was 07BA01F25700F032): the unique NPCs join a new game (each a person row with a household of its own, so the people, the ownership and the chronicle the trail hashes differ), and the trail now runs on a copy of the region as generated (Population.CloneOnGeneratedRegion): a trail no longer meets the lots the trail before it grew into the shared region, which a marriage vacancy search over a changed matching exposed (an index past the per-lot arrays); every generated and history line is unchanged; then P8-LM-3 (was 586CFD04DA17B127): four monster plans, their materials and eight site templates join the content, and lair states join the site book; then P8-LW-4 (was BD1B560EDB67AA49): content (the fire_arrow ammo, four ship parts with recipes) and the running sea (a coastal village's fishing boat and sailors, ferries at wide fords and barges on shuttle voyages make real vehicles, fish and fares) and soldiers who drill gain Strength and Toughness; no generated or history line moved
        "seed 1 phase6_trail 008C18A2746FE19F",       // P8-LV-2 (was E91E6F3EC79129C5): fishing by hand, content only (new goods, recipes and pieces shift the sorted ids). merge of P8-LV-3 (gambling and the stews: the vice system and its content; LV-3 alone 9EDD50D9C4304604) onto TW-1 and LV-5 (was 385ED8888F214877). merge of P8-TW-1 and P8-LV-5 (TW-1 alone 3730F8DFF8BF584D, LV-5 alone A09F41B20E3F4BF4): the walled towns and the new content together. P8-LV-5 (was 39A62BD9E193F24A): content only, as phase5_trail above. Before that: P8-EA-1e (was B3EAB564DBA0CD85): the parish dole is three days' ration (charity_days 3, a household fed at once rises over its three days of food), so the days after the first hungry household move; the value before this was the week's dole (charity_days 7)      //       // P8-LW-5b merged onto P8-EA-1b (was 81695C836E4A2175 on LW-5b alone, 3CA035EE2E5F25FB on EA-1b alone): the living gate of marriage and the barge crews together; then P8-LW-5b (was 27478D4D8F06483D): barge crews, see the comment above the table;       // P8-LW-5 (was D106C2F4CB5B73C3): content (the harbour pieces, room type, plans and the harbour business kind) and the Phase 7 seeding pass's new harbours step; the embark region has no coastal town, and no generated or history line moved; then P8-EA-1 (was 3B5B33003D67185F): the economy and growth audit's prospectors (Growth/GrowthSystem.Resources.cs): the year's first day falls inside seed 1's ten trail days and a prospector's find opens a mine there (two chronicle entries, a business and its works, stream 0x8A0), so the people, ownership and chronicle the trail hashes differ; seed 1234's trails (no year start in their days; its salt mines' crews now follow their book) and every generated and history line are unchanged; then P8 CI fix (was 6C79AAEAFC7B1045): the same land-market rule; then P8-LM-2 (was 5E0AA673F30D4909): the unique NPCs join a new game (each a person row with a household of its own, so the people, the ownership and the chronicle the trail hashes differ), and the trail now runs on a copy of the region as generated (Population.CloneOnGeneratedRegion): a trail no longer meets the lots the trail before it grew into the shared region, which a marriage vacancy search over a changed matching exposed (an index past the per-lot arrays); every generated and history line is unchanged; then P8-LM-3 (was B0220EB1B9C38791): four monster plans, their materials and eight site templates join the content, and lair states join the site book; then P8-PF-2 + P8-BL-1 re-pin (PF-2 alone 5711C10C93AAFB57 / 368E8E5630FECA71): the people section gains optional key 47 (dropped dead rows); the households' own hands do the soil work of their fields in idle hours (D13). PF-2:
        "seed 1 phase7_trail F370E0BFCB2A02D2",       // P8-CL-4 (was FF7A14648FCF613F, P8-CL-2): the trail now hires a mercenary company, fights a night battle after dusk (saved and resumed mid-battle in the test) and settles the contract; before that P8-CL-2 (was 4C692125C6ED6123): a fair's contest now opens a betting pool in the vice book (its own chest purse, the townsfolk's stakes at the draw, the pool settled by the contest), and the trail runs the leisure link through a fair; with the pool's hook off the old value returns
        "seed 1 phase8_trail FACBE7814C57213E",
        // P6-F (history v1, HR-10): a new world is made with the Phase 6 history rules; its own pinned lines, added after the frozen v0 lines above (which did not move). Seeds 7 and 42 ride on seed 1 so CI compares three seeds.
        "seed 1 history_v1 46690A566E512EC4FC1D99E8CE0961BA4164AA58C8E222C9808783F0232FA8B2",
        "seed 7 history_v1 36D906FA56393D75832B7797F357BFCC37AA08E8FF257070504F7F70CDE796DC",
        "seed 42 history_v1 792B714AA1603F294A3ADC86817894CF960F96550D3DD32C6A450AE9231EB7EC",
        ],
        [1234] =
        [
        "seed 1234 continent ABEA0BC4D62AA53DB1B0ED57333D00E041281C0EC38D168C9F37702580B52326",
        "seed 1234 history D0753933E4B3CFCE5B08089AC6BEC39AE846446B3EFEEEEE17026899DC8912F9",
        "seed 1234 embark 208,128 score 993",
        "seed 1234 region 0B578B53359028747E77BA81567410184B8D79F492B52AFF7C476FED3A45E978",
        "seed 1234 landmarks 3 881044E6C348D253D611649C718121DA0D6524A5D41ED7F44A195DB561AD7550",
        "seed 1234 landmarks_v1 4 7CDDE132D5D5FF67F6606C15F9F5BF10DF47E0289884340759627F311937EF32",
        "seed 1234 harbours 0 AF5570F5A1810B7AF78CAF4BC70A660F0DF51E42BAF91D4DE5B2328DE0E83DFC",
        "seed 1234 townwalls 3 BF307B94A05BDF1F6F8A96D94E3A5FE66578BAE408BA8B6B84770720045EC5A7",
        "seed 1234 castles 2 AC33A6666ED943D54CC51AB072A0D3EE774F99F511AF37C3B44B56294FDDC37B",
        "seed 1234 weather B221DC56D4D2A37D4E4B1021441760F12D99417360812465DE461A56769A5D3F",
        "seed 1234 codex CDD23617C7FE05096161C5BDA1FE409AB07DA5B18A563D8F5EC1990B85732AB9",
        "seed 1234 people 581E4F035CDA1F384F95EBB204A42F81B69AE8BF081A04042197EB26BA08B643",
        "seed 1234 chunk 531,653 DF4B085F3E2F499A98C10DE583F1B127",
        "seed 1234 chunk 100,100 79889339BE01CF0A01F4D0FDD5F8ED87",
        "seed 1234 chunk 500,500 43B81C622C35BB74DA83C3353D71CF82",
        "seed 1234 chunk 900,300 30727D3D1ECABAA1BE2E412E3EEEEBBE",
        "seed 1234 gates 409 18E56F16887D6FE69F4BD7A04711E53B508AACAFEE3F33F160CEE3CF9038A12F",
        "seed 1234 block R(13,8) region 0B578B53359028747E77BA81567410184B8D79F492B52AFF7C476FED3A45E978 landmarks 3 881044E6C348D253D611649C718121DA0D6524A5D41ED7F44A195DB561AD7550 people 581E4F035CDA1F384F95EBB204A42F81B69AE8BF081A04042197EB26BA08B643",
        "seed 1234 block R(14,8) region 62528FD6165AC9EFA690F88DC6EFA62C47FB4C198573B0E4958E2A5D8B9B1696 landmarks 2 B43405A93967A1C916980EE0766627A34B435021A23E5626E73A4BEFCBDC9256 people B22BE80E55F9CAF51702B31C6B44CCADA7D218043E0441425933DC18E3405ACA",
        "seed 1234 block R(13,9) region FF9DFE462D0D8F48490BD35C407E35AABD5447801855F76DF1AA13D4DE7313EA landmarks 3 FA97E48572364B7AEEB55A2B7EE698911F0D530C879FB7202107BDE910BF8FA5 people D5249ED385A3392ED000F5980A065E9F556329BB23A51E62AA659613D2495BD9",
        "seed 1234 block R(14,9) region D2051676FDF8CE71302EB500D368655146DC77F1F50431FFA0076F7D6EE3E810 landmarks 3 5BABE002884B2503FA159888C1EABA4C834D66A12E7984A0CE2B316433A86EFC people 85BE62E38A7556DC0E1A88F6312DB8BCE4FEDE2C2A3B5834391B801963F4CE3B",
        "seed 1234 fight 8BAC3738BE098914 active 7",
        "seed 1234 captive 05B4A3623841628E estate AE4BCB2FFDF537FD",
        "seed 1234 vehicles 1BDD9643F168AD56",
        "seed 1234 phase5_trail 78360E6D02BB8A85",       // P8-LV-2 (was B62065F500CEBA27): fishing by hand, content only (new goods, recipes and pieces shift the sorted ids). merge of P8-LV-3 (the vice system's season; LV-3 alone F44CC262F15B8507) onto LV-5 (was 736DA4E5E573FCF6). P8-LV-5 (was DE7709F941BE4BE4): content only, as seed 1's phase5_trail above (eight new goods, two craft recipes, two build pieces). Before that: P8-EA-1e (was 21B38F69B6FE6224): the parish dole is three days' ration (charity_days 3, a household fed at once rises over its three days of food), so the days after the first hungry household move; the value before this was the week's dole (charity_days 7)      //       // P8-LW-5b (was 64FE3B5475C0BD1F): barge crews, see the comment above the table;       // P8 CI fix (was 11C27E324C666C26): the same land-market rule; then P8-LM-2 (was 985B05BBDE17A2C3): the unique NPCs join a new game (each a person row with a household of its own, so the people, the ownership and the chronicle the trail hashes differ), and the trail now runs on a copy of the region as generated (Population.CloneOnGeneratedRegion): a trail no longer meets the lots the trail before it grew into the shared region, which a marriage vacancy search over a changed matching exposed (an index past the per-lot arrays); every generated and history line is unchanged; then P8-LM-3 (was 9399CBF29D0D3EA5): four monster plans, their materials and eight site templates join the content, and lair states join the site book; then P8-LW-4 (was 58D9CA77051B212F): content (the fire_arrow ammo, four ship parts with recipes) and the running sea (a coastal village's fishing boat and sailors, ferries at wide fords and barges on shuttle voyages make real vehicles, fish and fares) and soldiers who drill gain Strength and Toughness; no generated or history line moved
        "seed 1234 phase6_trail 7B93A3DE3B6036DC",       // P8-LV-2 (was 03F32699239ED1B9): fishing by hand, content only (new goods, recipes and pieces shift the sorted ids). merge of P8-LV-3 (LV-3 alone 8D1979F0D0D50397) onto TW-1 and LV-5 (was EACBB769D0396C62). merge of P8-TW-1 and P8-LV-5 (TW-1 alone F298FA7EAF739DD8, LV-5 alone 9D8B83CD94F03498): the walled towns and the new content together. P8-LV-5 (was 639E95ECD179E9B6): content only, as phase5_trail above. Before that: P8-EA-1e (was 3F712585F0ABAB26): the parish dole is three days' ration (charity_days 3, a household fed at once rises over its three days of food), so the days after the first hungry household move; the value before this was the week's dole (charity_days 7)      //       // P8-LW-5b merged onto P8-EA-1b (was 0C25C9718DABDF1E on LW-5b alone, C42B531E6FEA7304 on EA-1b alone): the living gate of marriage and the barge crews together; then P8-LW-5b (was D0AB7029C85E72B5): barge crews, see the comment above the table;       // P8-LW-5 (was 16EDC08971C052EE): content (the harbour pieces, room type, plans and the harbour business kind) and the Phase 7 seeding pass's new harbours step; the embark region has no coastal town, and no generated or history line moved; then P8 CI fix (was 1B21F564D7A796A8): the same land-market rule; then P8-LM-2 (was 7CB765BDE73AF1FC): the unique NPCs join a new game (each a person row with a household of its own, so the people, the ownership and the chronicle the trail hashes differ), and the trail now runs on a copy of the region as generated (Population.CloneOnGeneratedRegion): a trail no longer meets the lots the trail before it grew into the shared region, which a marriage vacancy search over a changed matching exposed (an index past the per-lot arrays); every generated and history line is unchanged; then P8-LM-3 (was 4F9C8DA572571592): four monster plans, their materials and eight site templates join the content, and lair states join the site book; then P8-PF-2 + P8-BL-1 re-pin (PF-2 alone 5711C10C93AAFB57 / 368E8E5630FECA71): the people section gains optional key 47 (dropped dead rows); the households' own hands do the soil work of their fields in idle hours (D13). PF-2:
        "seed 1234 phase7_trail 197C66C4D6319BD9",       // P8-CL-4 (was 1C3057BC4996E5C0): the same cause as seed 1 (the war scenes); before that P8-CL-2 (was E3E7BE0C3383DCB9): the same cause as seed 1 (the contest pools); nothing else moved
        "seed 1234 phase8_trail C85E0F318163B334",
        "seed 1234 history_v1 8CF81C29ACB043EC9A3983F884C4AFD4A09E4025FB9B0A6AA4D0738B79866BC2",     // P6-F: see seed 1
        ],
    };

    public static IEnumerable<object[]> Seeds => Expected.Keys.Select(s => new object[] { s });

    [Theory, MemberData(nameof(Seeds))]
    public void Generated_layers_match_the_pinned_hashes(ulong seed)
    {
        var dir = ContinentSettings.FindBaseContent()!;
        var db = new ModLoader(ContentTypeRegistry.Default).Load([dir]).Database;
        var actual = HashesCommand.Lines(seed, dir, db);
        var expected = Expected[seed];
        var diff = actual.Zip(expected, (a, e) => (a, e)).Where(p => p.a != p.e).ToList();
        string how = "\nWorld generation changed. If that is intended, run\n  dotnet run --project tools/Ravensguard.WorldTool -c Release -- hashes --seeds 1,1234\n"
            + "and paste the lines for this seed into the Expected table in tests/Ravensguard.Sim.Tests/Determinism/GoldenHashes.cs (see the comment above it). "
            + "If it is not intended, a generator lost determinism: find what changed.\n";
        Assert.True(diff.Count == 0 && actual.Count == expected.Length,
            how + "First differences:\n" + string.Join("\n", diff.Take(4).Select(p => $"  expected {p.e}\n  actual   {p.a}")) + "\nAll lines now:\n" + string.Join("\n", actual));
    }
}

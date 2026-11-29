using Ravensguard.Content;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Crafting;
using Ravensguard.Sim.Goods;
using Ravensguard.Sim.People;
using Ravensguard.Sim.Production;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Tests.Economy;
using Ravensguard.Sim.Trade;
using Ravensguard.Sim.Travel;
using Ravensguard.Sim.Weather;

namespace Ravensguard.Sim.Tests.Travel;

/// <summary>P8-LV-2, fishing by hand (docs/specs/phase8/22-fishing-by-hand.md): LV2-1 to LV2-15.</summary>
public class FishingByHandTests
{
    private static ContentDatabase Db => EconFixture.Content;
    private const int Lake = 1234, River = 2500, Sea = 3000;

    private static TravelState NewState(ulong seed = 11)
    {
        var goods = EconFixture.Catalog();
        return new TravelState(Db, seed, goods, new MassLedger(goods.Count)) { HeroId = EntityId.Make(IdKind.Person, 1) };
    }

    private static ResourceLayer Water(long lake = 150_000, long river = 40_000, long sea = 200_000)
    {
        var l = new ResourceLayer();
        l.Add(Lake, ResourceKind.Fish, lake, 150_000); l.Add(River, ResourceKind.Fish, river, 40_000); l.Add(Sea, ResourceKind.Fish, sea, 200_000);
        return l;
    }

    private static Store Pack(TravelState t) => t.StoreOf(EntityId.Make(IdKind.Person, 5));
    private static long Fish(TravelState t, Store pack) => pack.Qty(t.Goods!.IdOf("fish_fresh"));
    private static readonly long Noon = 5 * 86400L + 12 * 3600;

    [Fact]
    public void LV2_1_TheContentIsThere_AndFreshFishStillRotsInAboutThreeDays()
    {
        var g = EconFixture.Catalog();
        foreach (var id in new[] { "fish_smoked", "fishing_rod", "fishing_net", "fish_fresh", "fish_salted" }) Assert.True(g.TryIdOf(id, out _), id);
        foreach (var id in new[] { "fish_trap", "eel_trap", "fish_weir" }) Assert.Contains(Db.All<BuildPieceDef>(), p => p.Id == id);
        foreach (var id in new[] { "salt_fish_hand", "smoke_fish", "make_fishing_rod", "make_fishing_net" }) Assert.Contains(Db.All<CraftRecipeDef>(), r => r.Id == id);
        Assert.Equal(300_000, Db.All<SpoilClassDef>().First(s => s.Id == "fish_fresh").HousePpm);                    // about a third a day: gone in about 3 days
        Assert.DoesNotContain("relish", Db.All<GoodDef>().First(d => d.Id == "fish_smoked").Tags);                  // the households' needs book is unchanged
    }

    [Fact]
    public void LV2_2_TheHourIsTheShoreRate_ByGear_Season_Skill_StockAndWater()
    {
        var t = NewState();
        Assert.Equal(4000, Db.All<ExtractionDef>().First(e => e.Id == "fishing_shore").RateGPerWorkerDay);          // the fisheries' tuning is read, never changed
        long Cast(FishGear g, Season s = Season.Summer, int skill = 50, long stock = 150_000, WaterKind w = WaterKind.Lake, WeatherState wx = WeatherState.Clear) => t.CastGrams(g, s, wx, skill, stock, 150_000, w, 1000);
        Assert.Equal(500, Cast(FishGear.Rod));                                // 4,000 / 8, skill 50 reads 1000
        Assert.Equal(300, Cast(FishGear.HandLine)); Assert.Equal(900, Cast(FishGear.Net));
        Assert.Equal(200, Cast(FishGear.Rod, Season.Winter));                 // winter x0.4
        Assert.Equal(400, Cast(FishGear.Rod, skill: 0));                      // 800 + 4 x skill
        Assert.Equal(600, Cast(FishGear.Rod, skill: 100));
        Assert.Equal(450, Cast(FishGear.Rod, w: WaterKind.River)); Assert.Equal(550, Cast(FishGear.Rod, w: WaterKind.Sea));
        Assert.Equal(350, Cast(FishGear.Rod, wx: WeatherState.HeavyRain));
        Assert.Equal(0, Cast(FishGear.Rod, wx: WeatherState.Blizzard));
        Assert.Equal(250, Cast(FishGear.Rod, stock: 22_500));                 // 15% of the cap against the 30% floor: half
        Assert.Equal(0, Cast(FishGear.Rod, stock: 0));
        Assert.Equal(1500, Cast(FishGear.Boat));                              // the boat crew's 12 kg a day (BoatMath.FishGramsPerDay) by the hour
        Assert.Equal(3000, t.CastGrams(FishGear.Boat, Season.Summer, WeatherState.Clear, 50, 150_000, 150_000, WaterKind.Lake, 1000, crew: 2));
        Assert.Equal(12_000, 8 * Cast(FishGear.Boat));                        // and winter is the same x0.4 row
    }

    [Fact]
    public void LV2_3_TheCatchComesOffTheStock_AndIsTheSameGrams_OneBook()
    {
        var t = NewState(); var layer = Water(); var pack = Pack(t); int row = layer.Find(Lake, ResourceKind.Fish);
        long before = layer.StockG(row), made = 0;
        for (int h = 0; h < 8; h++)
        {
            var r = t.Fish(layer, Lake, FishGear.Rod, Season.Summer, WeatherState.Clear, 50, Noon + h * 3600, pack);
            Assert.Equal("ok", r.Why); Assert.Equal(WaterKind.Lake, r.Water); made += r.Grams;
        }
        Assert.InRange(made, 3000, 4800);                                    // about one shore worker's 4 kg a day, the luck 850 to 1150
        Assert.Equal(made, Fish(t, pack)); Assert.Equal(before - made, layer.StockG(row));
        Assert.Equal(made, t.Ledger!.Created(t.Goods!.IdOf("fish_fresh"), CreateReason.Caught));
    }

    [Fact]
    public void LV2_4_NoWater_AFishedOutWater_AndABlizzard_GiveNothingAndTakeNothing()
    {
        var t = NewState(); var layer = Water(); var pack = Pack(t);
        Assert.Equal("nowater", t.Fish(layer, 77, FishGear.Rod, Season.Summer, WeatherState.Clear, 50, Noon, pack).Why);
        Assert.Equal("weather", t.Fish(layer, Lake, FishGear.Net, Season.Summer, WeatherState.Blizzard, 50, Noon, pack).Why);
        var dry = Water(lake: 0);
        Assert.Equal("empty", t.Fish(dry, Lake, FishGear.Rod, Season.Summer, WeatherState.Clear, 50, Noon, pack).Why);
        Assert.Equal(0, Fish(t, pack));
        Assert.Equal(150_000, layer.StockG(layer.Find(Lake, ResourceKind.Fish)));
    }

    [Fact]
    public void LV2_5_WaterOnlyAnAdjacentTileStillCounts_ButTwoTilesOffDoesNot()
    {
        var t = NewState(); var layer = Water(); var pack = Pack(t);
        Assert.Equal("ok", t.Fish(layer, Lake + 1, FishGear.HandLine, Season.Summer, WeatherState.Clear, 20, Noon, pack).Why);                 // the bank beside the lake tile
        Assert.Equal("ok", t.Fish(layer, Lake + Ravensguard.Sim.WorldGen.Region.Region.Size, FishGear.HandLine, Season.Summer, WeatherState.Clear, 20, Noon + 3600, pack).Why);       // the tile below it
        Assert.Equal("nowater", t.Fish(layer, Lake + 2, FishGear.HandLine, Season.Summer, WeatherState.Clear, 20, Noon + 7200, pack).Why);
    }

    [Fact]
    public void LV2_6_AHeavyFisherThinsTheWater_TheCatchFallsAsItNearsTheFloor_AndItRegrows()
    {
        var t = NewState(); var layer = Water(); var pack = Pack(t); int row = layer.Find(River, ResourceKind.Fish);       // 40 kg: the floor is 12 kg
        var perHour = new List<long>();
        for (int h = 0; h < 600; h++) perHour.Add(t.Fish(layer, River, FishGear.Net, Season.Summer, WeatherState.Clear, 50, Noon + h * 3600, pack).Grams);
        Assert.True(layer.StockG(row) >= 0); Assert.True(layer.StockG(row) < 12_000);                                        // below the floor, never below nothing
        Assert.True(perHour.Take(10).Average() > 3 * perHour.Skip(590).Average());                                          // and the hour's catch is much less than at the start
        Assert.Equal(40_000 - layer.StockG(row), Fish(t, pack));
        long low = layer.StockG(row);
        layer.Regrow(GameTime.FromCalendar(2, Season.Spring, 1), new ResourceSettingsDef { Id = "r" });                      // +25% of the deficit a season
        Assert.Equal(low + (40_000 - low) * 25 / 100, layer.StockG(row));
    }

    [Fact]
    public void LV2_7_TheCastIsDeterministic_AndTheLuckStaysInItsBand()
    {
        long Run(ulong seed, long sec) { var t = NewState(seed); var l = Water(); return t.Fish(l, Lake, FishGear.Rod, Season.Summer, WeatherState.Clear, 50, sec, Pack(t)).Grams; }
        Assert.Equal(Run(11, Noon), Run(11, Noon));
        var set = Enumerable.Range(0, 60).Select(h => Run(11, Noon + h * 3600)).ToList();
        Assert.All(set, g => Assert.InRange(g, 425, 575)); Assert.True(set.Distinct().Count() > 5);
    }

    [Fact]
    public void LV2_8_ATrapHoldsAtMostItsHours_TheCatchIsOffTheStock_AndTheClockRestarts()
    {
        var t = NewState(); var layer = Water(); var pack = Pack(t); int row = layer.Find(River, ResourceKind.Fish);
        long cell = 12345, built = Noon;
        long holds10 = t.PieceHolds(layer, "fish_trap", cell, River, built, Season.Summer, built + 10 * 3600);
        Assert.Equal(1500L * 10 / 24 * 1100 / 1000, holds10);                              // 1.5 kg a day, the river's 1100
        var r = t.EmptyPiece(layer, "fish_trap", cell, River, built, Season.Summer, built + 10 * 3600, pack);
        Assert.Equal("ok", r.Why); Assert.InRange(r.Grams, holds10 * 85 / 100, holds10 * 115 / 100 + 1);
        Assert.Equal(r.Grams, Fish(t, pack)); Assert.Equal(40_000 - r.Grams, layer.StockG(row));
        Assert.Equal("wait", t.EmptyPiece(layer, "fish_trap", cell, River, built, Season.Summer, built + 10 * 3600 + 600, pack).Why);
        Assert.Equal(built + 10 * 3600, t.FishEmptied[cell]);
        long week = t.PieceHolds(layer, "fish_trap", cell, River, built, Season.Summer, built + 10 * 3600 + 7 * 86400);
        Assert.Equal(t.PieceHolds(layer, "fish_trap", cell, River, built, Season.Summer, built + 10 * 3600 + 48 * 3600), week);   // a trap holds 48 hours' catch
        long wk = t.PieceHolds(layer, "fish_weir", 99, River, built, Season.Summer, built + 7 * 86400);
        Assert.Equal(6000L * 72 / 24 * 1100 / 1000 * Extraction.StockFactor(40_000 - r.Grams, 40_000, 30) / 1000, wk);            // the weir holds 72 hours
    }

    [Fact]
    public void LV2_9_ThePiecesDifferByKindSeasonAndWater()
    {
        var t = NewState(); var layer = Water(); long b = Noon, e = Noon + 24 * 3600;
        long H(string p, Season s, int tile) => t.PieceHolds(layer, p, 1, tile, b, s, e);
        Assert.Equal(1500, H("eel_trap", Season.Autumn, Lake));                                     // 1 kg a day x 1500 in the eel run
        Assert.Equal(200, H("eel_trap", Season.Winter, Lake));
        Assert.Equal(1000, H("eel_trap", Season.Summer, Lake)); Assert.Equal(500, H("eel_trap", Season.Summer, Sea));
        Assert.Equal(600, H("fish_trap", Season.Winter, Lake));                                                               // 1.5 kg x 0.4
        Assert.Equal(3000, H("fish_weir", Season.Summer, Lake)); Assert.Equal(6600, H("fish_weir", Season.Summer, River));
        Assert.True(H("fish_weir", Season.Summer, River) > 3 * H("fish_trap", Season.Summer, River));
    }

    [Fact]
    public void LV2_10_ANoWaterPieceGivesNothing_ChangesNothing_AndKeepsItsClock()
    {
        var t = NewState(); var layer = Water(); var pack = Pack(t);
        var r = t.EmptyPiece(layer, "eel_trap", 5, 77, Noon, Season.Summer, Noon + 86400, pack);
        Assert.Equal("nowater", r.Why); Assert.Empty(t.FishEmptied); Assert.Equal(0, Fish(t, pack));
    }

    [Fact]
    public void LV2_11_FishingGrowsByUse_AndStopsAtItsCapAndWhenTheWorkIsTooEasy()
    {
        var t = NewState(); var book = new SkillBook(); var hero = t.HeroId;
        Assert.Equal(UseOutcome.Gained, t.Practise(book, hero, FishGear.Rod, Noon).Outcome);
        long m1 = book.Micro(hero, Skill.Fishing); Assert.True(m1 > 0);
        long total = 0; for (int h = 1; h < 30; h++) total += t.Practise(book, hero, FishGear.Rod, Noon + h * 3600).GainMicro;
        Assert.True(book.Micro(hero, Skill.Fishing) > m1 + total / 2);
        book.Set(hero, Skill.Fishing, 80L * CraftMath.MicroPerLevel);
        Assert.Equal(UseOutcome.AtCap, t.Practise(book, hero, FishGear.Net, Noon + 99 * 3600).Outcome);
        book.Set(hero, Skill.Fishing, 60L * CraftMath.MicroPerLevel);                                                         // 60 against a hand line's 15: too easy
        Assert.Equal(UseOutcome.TooEasy, t.Practise(book, hero, FishGear.HandLine, Noon + 100 * 3600).Outcome);
        Assert.True(t.TaskDifficulty(FishGear.Net) > t.TaskDifficulty(FishGear.Rod) && t.TaskDifficulty(FishGear.Rod) > t.TaskDifficulty(FishGear.HandLine));
    }

    [Fact]
    public void LV2_12_TheBestGearInThePackIsTheNet_ThenTheRod_ElseAHandLine()
    {
        var t = NewState(); var pack = Pack(t);
        Assert.Equal(FishGear.HandLine, t.BestGear(pack)); Assert.Equal(FishGear.HandLine, t.BestGear(null));
        pack.Create(t.Goods!.IdOf("fishing_rod"), 1, CreateReason.Crafted); Assert.Equal(FishGear.Rod, t.BestGear(pack));
        pack.Create(t.Goods!.IdOf("fishing_net"), 1, CreateReason.Crafted); Assert.Equal(FishGear.Net, t.BestGear(pack));
    }

    [Fact]
    public void LV2_13_AFullPackLeavesTheFishInTheWater_AndTheTrapKeepsItsClock()
    {
        var goods = EconFixture.Catalog(); var ledger = new MassLedger(goods.Count);
        var t = new TravelState(Db, 11, goods, ledger) { HeroId = EntityId.Make(IdKind.Person, 1) };
        var tiny = new Store(goods, ledger, StoreKind.House, EntityId.Make(IdKind.Person, 9), 1000, 0, enforce: true);
        tiny.Create(goods.IdOf("fish_fresh"), 1000, CreateReason.Seed);                                                        // a kilo of room, all of it taken
        var layer = Water(); int row = layer.Find(Lake, ResourceKind.Fish);
        var r = t.Fish(layer, Lake, FishGear.Net, Season.Summer, WeatherState.Clear, 50, Noon, tiny);
        Assert.Equal(0, r.Grams); Assert.Equal(150_000, layer.StockG(row)); Assert.Equal("full", r.Why); Assert.Equal(1000, tiny.Qty(goods.IdOf("fish_fresh")));
        var p = t.EmptyPiece(layer, "fish_trap", 7, Lake, Noon - 20 * 3600, Season.Summer, Noon, tiny);
        Assert.Equal("full", p.Why); Assert.Empty(t.FishEmptied); Assert.Equal(150_000, layer.StockG(row));
    }

    [Fact]
    public void LV2_14_TheTravelSaveCarriesTheTrapClocks_AndSaveLoadSaveIsByteIdentical()
    {
        var t = NewState(); var layer = Water(); var pack = Pack(t);
        t.EmptyPiece(layer, "fish_trap", 111, River, Noon - 30 * 3600, Season.Summer, Noon, pack); t.EmptyPiece(layer, "fish_weir", 222, Lake, Noon - 30 * 3600, Season.Summer, Noon + 3600, pack);
        Assert.False(t.IsEmpty);
        var s = TravelSave.Capture(t); var bytes = MessagePack.MessagePackSerializer.Serialize(s);
        var t2 = NewState(); MessagePack.MessagePackSerializer.Deserialize<TravelSave>(bytes).Restore(t2);
        Assert.Equal(t.FishEmptied, t2.FishEmptied);
        Assert.Equal(bytes, MessagePack.MessagePackSerializer.Serialize(TravelSave.Capture(t2)));
        Assert.Null(TravelSave.Capture(NewState()).FishKeys);                                                                // an untouched state adds nothing
    }

    [Fact]
    public void LV2_15_SaltingAndSmokingKeepTheFisheriesRatios_AndConserveMass()
    {
        var recipes = Db.All<CraftRecipeDef>().ToDictionary(r => r.Id);
        var tub = recipes["salt_fish"]; var hand = recipes["salt_fish_hand"]; var smoke = recipes["smoke_fish"];
        double R(CraftRecipeDef r, string good) => r.Components.SelectMany(c => c).First(o => o.Good == good).Kg;
        Assert.Equal(R(tub, "salt") / R(tub, "fish_fresh"), R(hand, "salt") / R(hand, "fish_fresh"), 6);                       // the tub's 20 to 100
        Assert.Equal(tub.Results[0].Kg / R(tub, "fish_fresh"), hand.Results[0].Kg / R(hand, "fish_fresh"), 6);                // and its 85 from 100
        Assert.Equal(2.7, smoke.Results[0].Kg); Assert.True(smoke.Results[0].Kg < R(smoke, "fish_fresh"));
        var g = Db.All<GoodDef>().ToDictionary(d => d.Id);
        Assert.Equal("cured", g["fish_smoked"].SpoilClass); Assert.Equal("cured", g["fish_salted"].SpoilClass);
    }
}

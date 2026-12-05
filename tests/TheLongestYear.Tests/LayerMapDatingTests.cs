using System;
using System.Collections.Generic;
using System.Text.Json;
using TheLongestYear.Core;
using TheLongestYear.Core.Availability;
using TheLongestYear.Core.Lexicon;
using TheLongestYear.Core.Obtainability;
using Xunit;

namespace TheLongestYear.Tests;

/// <summary>Seven Deadly Sins support (2026-11-05): a layer can say what the maps' own doors do not.
/// The mod lists Midnight Carp with no season in a cave whose door stands behind a paid bundle; read
/// from the door alone the cave was open in week 1, so a Summer goal could ask for the carp. And its
/// Eastern Forest is entered by touch-action warp tiles, which the walk does not see, so its fish
/// were never placed.</summary>
public class LayerMapDatingTests
{
    private const string Cave = "Custom_SDS.Cave7";
    private const string Inner = "Custom_SDS.Caveroom";
    private const string Forest = "Custom_SDS.EasternForest_main";

    private static readonly RawLocationLink[] Doors =
    {
        new("Farm", "Backwoods"), new("Backwoods", "Mountain"),
        new("Mountain", "Custom_SDS.Cavebase"), new("Custom_SDS.Cavebase", Cave), new(Cave, Inner),
        new("Farm", "Forest"), new("Forest", "Woods"),
    };

    private static ObtainSource Fish(params string[] requires)
        => new(SourceKind.Fish, DayTable.Always, Reliability.Dependable, ObtainConditions.None with { Requires = requires }, "test");

    [Fact]
    public void A_map_reads_as_week_one_from_its_door_alone()
    {
        LocationWeeks walk = LocationWeeks.Build(Doors, _ => false);
        Assert.True(walk.TryGet(Cave, out PlaceWeek week));
        Assert.Equal(1, week.Week);
    }

    [Fact]
    public void A_layer_week_holds_the_map_and_every_map_behind_it()
    {
        LocationWeeks walk = LocationWeeks.Build(Doors, _ => false,
            openingWeeks: new Dictionary<string, int> { [Cave] = 10 });
        Assert.True(walk.TryGet(Cave, out PlaceWeek cave));
        Assert.Equal(new PlaceWeek(10, 10, 10), cave);
        Assert.True(walk.TryGet(Inner, out PlaceWeek inner));
        Assert.Equal(10, inner.Week);
        Assert.True(walk.TryGet("Custom_SDS.Cavebase", out PlaceWeek cavebase));
        Assert.Equal(1, cavebase.Week);
    }

    [Fact]
    public void A_layer_week_never_opens_a_map_earlier_than_its_own_gate()
    {
        LocationWeeks walk = LocationWeeks.Build(Doors, _ => false,
            openingWeeks: new Dictionary<string, int> { ["Woods"] = 2 });
        Assert.True(walk.TryGet("Woods", out PlaceWeek woods));
        Assert.Equal(LocationGating.WeekFor("Woods"), woods.Week);
    }

    [Fact]
    public void A_warp_only_villagers_take_is_not_a_way_in()
    {
        // East Scarp: the Village's NPCWarp entries lead villagers into a waiting room and on to the
        // suburb the player reaches by bus. GameLocation.updateWarps reads Warp and NPCWarp into one
        // list; isCollidingWithWarp skips an npcOnly warp for the farmer.
        var links = new List<RawLocationLink>(Doors)
        {
            new("Mountain", "EastScarp_Village"),
            new("EastScarp_Village", "EastScarp_WaitingRoom", NpcOnly: true),
            new("EastScarp_WaitingRoom", "EastScarp_ZuzuBurb", NpcOnly: true),
        };
        LocationWeeks walk = LocationWeeks.Build(links, _ => false);
        Assert.True(walk.TryGet("EastScarp_Village", out _));
        Assert.False(walk.TryGet("EastScarp_WaitingRoom", out _));
        Assert.False(walk.TryGet("EastScarp_ZuzuBurb", out _));
    }

    [Fact]
    public void The_bus_reaches_the_Desert_though_the_Bus_Stop_warp_is_for_villagers()
    {
        // Vanilla: BusStop's warp to the Desert is an NPCWarp; the player rides the bus, a way made in code.
        var links = new RawLocationLink[]
        {
            new("Farm", "BusStop"), new("BusStop", "Desert", NpcOnly: true), new("Desert", "SandyHouse"), new("Desert", "SkullCave"),
        };
        LocationWeeks walk = LocationWeeks.Build(links, _ => false);
        Assert.True(walk.TryGet("SandyHouse", out PlaceWeek sandy));
        Assert.Equal(LocationGating.WeekFor("Desert"), sandy.Week);
        Assert.True(walk.TryGet("SkullCave", out _));
    }

    [Fact]
    public void A_player_way_beside_a_villager_way_still_counts()
    {
        var links = new List<RawLocationLink>(Doors)
        {
            new("Mountain", Forest, NpcOnly: true),
            new("Mountain", Forest),
        };
        Assert.True(LocationWeeks.Build(links, _ => false).TryGet(Forest, out PlaceWeek week));
        Assert.Equal(1, week.Week);
    }

    [Fact]
    public void A_door_that_spells_its_map_in_another_case_reaches_that_map()
    {
        // Game1.getLocationFromName looks maps up without regard to case (Game1.cs 2087), so a door
        // to "EastScarp_JojaBreakroom" opens the map named "EastScarp_JojaBreakRoom".
        var links = new List<RawLocationLink>(Doors) { new("Mountain", "custom_sds.easternforest_MAIN") };
        LocationWeeks walk = LocationWeeks.Build(links, _ => false, mapNames: new[] { "Farm", "Mountain", Forest });
        Assert.True(walk.TryGet(Forest, out PlaceWeek week));
        Assert.Equal(1, week.Week);
        Assert.DoesNotContain("custom_sds.easternforest_MAIN", walk.Reached.Keys);
    }

    [Fact]
    public void A_map_with_no_door_is_reached_through_a_layer_link()
    {
        Assert.False(LocationWeeks.Build(Doors, _ => false).TryGet(Forest, out _));
        var withLink = new List<RawLocationLink>(Doors) { new("Forest", Forest) };
        LocationWeeks walk = LocationWeeks.Build(withLink, _ => false,
            openingWeeks: new Dictionary<string, int> { [Forest] = 9 });
        Assert.True(walk.TryGet(Forest, out PlaceWeek week));
        Assert.Equal(9, week.Week);
    }

    [Fact]
    public void A_route_at_a_layer_dated_map_lands_no_earlier_than_its_week()
    {
        var weeks = new Dictionary<string, int> { [Cave] = 10 };
        int day = MapWeekGate.FirstDayOf(10);
        ObtainSource gated = MapWeekGate.Apply(Fish("location:" + Cave), weeks);
        Assert.Equal(day, gated.Lands.Lands(1));
        Assert.Equal(day + 5, gated.Lands.Lands(day + 5));
        // Without the layer, and for any other map, the route is untouched.
        Assert.Equal(1, MapWeekGate.Apply(Fish("location:" + Cave)).Lands.Lands(1));
        Assert.Equal(1, MapWeekGate.Apply(Fish("location:Town"), weeks).Lands.Lands(1));
    }

    [Fact]
    public void The_later_of_a_layer_week_and_the_built_in_gate_counts()
    {
        Assert.Equal(MapWeekGate.WoodsOpeningDay,
            MapWeekGate.Apply(Fish("location:Woods"), new Dictionary<string, int> { ["Woods"] = 2 }).Lands.Lands(1));
        Assert.Equal(MapWeekGate.FirstDayOf(9),
            MapWeekGate.Apply(Fish("location:Woods"), new Dictionary<string, int> { ["Woods"] = 9 }).Lands.Lands(1));
    }

    private const string Head = "{\"UniqueId\": \"ModA\", \"CheckedVersion\": \"1.0.0\", ";

    [Fact]
    public void A_layer_pins_the_row_of_a_fish_the_mod_rewrites_by_season()
    {
        // East Scarp: a nudibranch is a rod fish in its season and a crab pot row in the others.
        const string Rod = "Ornate Nudibranch/80/floater/1/3/1000 1800/spring/both/683 .2 689 .4/4/.1/.25/0";
        const string Trap = "Ornate Nudibranch/trap/.05/688 .45 689 .35 690 .35/estidepools/2/20/false";
        LayerInputs read = LayerFile.ReadInputs(Head + "\"FishData\": {\"ModA_Nudibranch\": \"" + Rod + "\"}}");
        LayerSet set = LayerSet.Compose(null, new[] { read }, Array.Empty<LayerAnswers>(), _ => { });
        Assert.Equal(Rod, set.FishData["ModA_Nudibranch"]);

        var summer = new Dictionary<string, string> { ["ModA_Nudibranch"] = Trap, ["128"] = "Pufferfish/80" };
        Dictionary<string, string> pinned = PinnedFishData.Apply(summer, set.FishData);
        Assert.Equal(Rod, pinned["ModA_Nudibranch"]);
        Assert.Equal("Pufferfish/80", pinned["128"]);
        Assert.Equal(Trap, summer["ModA_Nudibranch"]);                                   // the game's own data is untouched
        Assert.DoesNotContain("ModA_Missing", PinnedFishData.Apply(summer, new Dictionary<string, string> { ["ModA_Missing"] = Rod }).Keys);

        // The tags the game derives from the live row differ by season; a pinned fish drops them.
        var springTags = new[] { "category_fish", "fish_difficulty_hard", "fish_favor_weather_both", "fish_motion_floater", "fish_nudibranch" };
        var summerTags = new[] { "category_fish", "fish_trap_location_estidepools", "fish_nudibranch" };
        Assert.Equal(PinnedFishData.Tags("ModA_Nudibranch", springTags, set.FishData), PinnedFishData.Tags("ModA_Nudibranch", summerTags, set.FishData));
        Assert.Equal(springTags, PinnedFishData.Tags("128", springTags, set.FishData));

        Assert.Throws<System.Text.Json.JsonException>(() => LayerFile.ReadInputs(Head + "\"FishData\": {\"ModA_Nudibranch\": \" \"}}"));
    }

    [Fact]
    public void A_layer_names_the_unlock_a_letter_gives_a_recipe()
    {
        // Alchemistry: the Mana Extractor's crafting unlock is "null" (a letter after Fishing 2) and
        // Polaritea's cooking unlock is "mail" (a letter at Clint's 2 hearts).
        LayerInputs read = LayerFile.ReadInputs(Head + "\"RecipeUnlocks\": {"
            + "\"Data/CraftingRecipes\": {\"ModA_Extractor\": \"s Fishing 2\"}, "
            + "\"Data/CookingRecipes\": {\"ModA_Tea\": \"f Clint 2\", \"ModA_Missing\": \"default\"}}}");
        LayerSet set = LayerSet.Compose(null, new[] { read }, Array.Empty<LayerAnswers>(), _ => { });

        var crafting = new Dictionary<string, string>
        {
            ["ModA_Extractor"] = "80 5 334 5/Home/ModA_Extractor/true/null/Mana Extractor",
            ["Chest"] = "388 50/Home/130/true/default/",
        };
        Dictionary<string, string> pinned = PinnedRecipeUnlocks.Apply(PinnedRecipeUnlocks.CraftingAsset, crafting, set.RecipeUnlocks[PinnedRecipeUnlocks.CraftingAsset]);
        Assert.Equal("80 5 334 5/Home/ModA_Extractor/true/s Fishing 2/Mana Extractor", pinned["ModA_Extractor"]);
        Assert.Equal(crafting["Chest"], pinned["Chest"]);
        Assert.EndsWith("/true/null/Mana Extractor", crafting["ModA_Extractor"]);             // the game's own data is untouched

        var cooking = new Dictionary<string, string> { ["ModA_Tea"] = "378 5/25 5/ModA_Tea/mail" };
        var tea = PinnedRecipeUnlocks.Apply(PinnedRecipeUnlocks.CookingAsset, cooking, set.RecipeUnlocks[PinnedRecipeUnlocks.CookingAsset]);
        Assert.Equal("378 5/25 5/ModA_Tea/f Clint 2", tea["ModA_Tea"]);
        Assert.DoesNotContain("ModA_Missing", tea.Keys);
        // Each asset's own field: the crafting unlock pinned on a cooking row would land on the name.
        Assert.Same(cooking, PinnedRecipeUnlocks.Apply(PinnedRecipeUnlocks.CookingAsset, cooking, set.RecipeUnlocks[PinnedRecipeUnlocks.CraftingAsset]));

        Assert.Throws<JsonException>(() => LayerFile.ReadInputs(Head + "\"RecipeUnlocks\": {\"Data/Objects\": {\"a\": \"default\"}}}"));
        Assert.Throws<JsonException>(() => LayerFile.ReadInputs(Head + "\"RecipeUnlocks\": {\"Data/CookingRecipes\": {\"a\": \"x/y\"}}}"));
    }

    /// <summary>Archaeology Skill: SpaceCore teaches "moonslime.Archaeology 3" at Archaeology 3, so the
    /// dish is dated like a vanilla skill-level dish; a word that is not a SpaceCore skill stays unread.</summary>
    [Fact]
    public void A_recipe_unlocked_by_a_spacecore_skill_level_is_read_as_a_skill_unlock()
    {
        var cooking = new Dictionary<string, string>
        {
            ["ModA_Delight"] = "78 2 245 1//ModA_Delight/moonslime.Archaeology 3/",
            ["ModA_Stew"] = "78 2//ModA_Stew/Cooking 3/",
            ["Salad"] = "20 1 22 1 419 1/25 5/196/f Emily 3/",
        };
        Dictionary<string, string> read = PinnedRecipeUnlocks.ReadCustomSkillUnlocks(
            PinnedRecipeUnlocks.CookingAsset, cooking, new[] { "moonslime.Archaeology" });
        Assert.Equal("78 2 245 1//ModA_Delight/s moonslime.Archaeology 3/", read["ModA_Delight"]);
        Assert.Equal(cooking["ModA_Stew"], read["ModA_Stew"]);
        Assert.Equal(cooking["Salad"], read["Salad"]);
        Assert.EndsWith("/moonslime.Archaeology 3/", cooking["ModA_Delight"]);              // the game's own data is untouched
        Assert.Equal(AvailabilityWeeks.MachineLevelWeek(3),
            CookedDishAvailability.CraftingRecipeWeek("s moonslime.Archaeology 3", "(O)ModA_Delight", new EffortData(), DifficultyStep.Normal));

        var crafting = new Dictionary<string, string> { ["ModA_Path"] = "881 2/Field/ModA_Path 3/false/moonslime.Archaeology 2" };
        Assert.EndsWith("/s moonslime.Archaeology 2", PinnedRecipeUnlocks.ReadCustomSkillUnlocks(
            PinnedRecipeUnlocks.CraftingAsset, crafting, new[] { "moonslime.Archaeology" })["ModA_Path"]);
        Assert.Same(crafting, PinnedRecipeUnlocks.ReadCustomSkillUnlocks(PinnedRecipeUnlocks.CraftingAsset, crafting, Array.Empty<string>()));
        // SpaceCore matches the skill id as written, so another spelling teaches nothing.
        Assert.Same(crafting, PinnedRecipeUnlocks.ReadCustomSkillUnlocks(PinnedRecipeUnlocks.CraftingAsset, crafting, new[] { "Moonslime.ARCHAEOLOGY" }));
    }

    /// <summary>Cooking Skill Redux: SpaceCore teaches a level-0 recipe on load, so "moonslime.Cooking 0" is
    /// known from day 1, as the game's "default".</summary>
    [Fact]
    public void A_recipe_at_level_zero_of_a_spacecore_skill_is_known_from_the_start()
    {
        var crafting = new Dictionary<string, string> { ["Cookout Kit"] = "388 4 390 10/Field/926/false/moonslime.Cooking 0/" };
        Dictionary<string, string> read = PinnedRecipeUnlocks.ReadCustomSkillUnlocks(
            PinnedRecipeUnlocks.CraftingAsset, crafting, new[] { "moonslime.Cooking" });
        Assert.Equal("388 4 390 10/Field/926/false/default/", read["Cookout Kit"]);
    }

    [Fact]
    public void A_layer_names_the_station_that_alone_makes_a_dish()
    {
        LayerInputs read = LayerFile.ReadInputs(Head +
            "\"ExclusiveCookingStations\": {\"(BC)ModA_Cauldron\": [\"ModA_Lye\", \"ModA_Tea\"]}}");
        LayerSet set = LayerSet.Compose(null, new[] { read }, Array.Empty<LayerAnswers>(), _ => { });
        Assert.Equal("(BC)ModA_Cauldron", set.CookingStations["ModA_Lye"]);
        Assert.Equal("(BC)ModA_Cauldron", set.CookingStations["ModA_Tea"]);
        Assert.Throws<JsonException>(() => LayerFile.ReadInputs(Head +
            "\"ExclusiveCookingStations\": {\"(BC)A\": [\"ModA_Lye\"], \"(BC)B\": [\"ModA_Lye\"]}}"));
        Assert.Throws<JsonException>(() => LayerFile.ReadInputs(Head + "\"ExclusiveCookingStations\": {\"(BC)A\": []}}"));
        Assert.Throws<JsonException>(() => LayerFile.ReadInputs(Head + "\"ExclusiveCookingStations\": {\"ModA_Cauldron\": [\"ModA_Lye\"]}}"));
    }

    [Fact]
    public void A_layer_rules_items_out_of_year_one_and_names_festival_stalls()
    {
        LayerInputs read = LayerFile.ReadInputs(Head +
            "\"NotYearOne\": [\"(O)ModA_Flower\"], \"FestivalShops\": {\"ModA_Stall\": \"winter8\"}}");
        LayerSet set = LayerSet.Compose(null, new[] { read }, Array.Empty<LayerAnswers>(), _ => { });
        Assert.Contains("(O)ModA_Flower", set.Marks.NotYearOne);
        Assert.Equal("winter8", set.Marks.FestivalShops["ModA_Stall"]);
        // The cart's year 2 slot may sell it, with no year ruling written.
        Assert.Equal(YearRuling.YearTwo, set.YearRuling("(O)ModA_Flower"));
        Assert.Null(set.YearRuling("(O)ModA_Other"));
        Assert.Throws<System.Text.Json.JsonException>(() => LayerFile.ReadInputs(Head + "\"NotYearOne\": [\" \"]}"));
        Assert.Throws<System.Text.Json.JsonException>(() => LayerFile.ReadInputs(Head + "\"FestivalShops\": {\"ModA_Stall\": \"\"}}"));
    }

    [Fact]
    public void A_layer_names_queries_no_loop_can_satisfy()
    {
        LayerInputs read = LayerFile.ReadInputs(Head + "\"ClosedQueries\": [\"APEX_HAS_FISH_M2\"]}");
        LayerSet set = LayerSet.Compose(null, new[] { read }, Array.Empty<LayerAnswers>(), _ => { });
        Assert.Contains("APEX_HAS_FISH_M2", set.ClosedQueries);
        Assert.Throws<JsonException>(() => LayerFile.ReadInputs(Head + "\"ClosedQueries\": [\"APEX_HAS_FISH_M2 Current\"]}"));
        Assert.Throws<JsonException>(() => LayerFile.ReadInputs(Head + "\"ClosedQueries\": [\"!APEX_HAS_FISH_M2\"]}"));
    }

    private sealed class FakeCrop
    {
        public int RegrowDays = -1;
        public string HarvestItemId = "268";
        public int Price { get; set; } = 100;
    }

    [Fact]
    public void A_layer_pins_a_field_the_mod_changes_after_an_event()
    {
        // East Scarp: Starfruit regrows every 7 days once event 57871109 is seen. The layer pins the new farm's value.
        LayerInputs read = LayerFile.ReadInputs(Head +
            "\"DataFields\": {\"Data/Crops\": {\"486\": {\"RegrowDays\": -1, \"Price\": 100, \"NoSuchField\": 1}, \"Missing\": {\"RegrowDays\": 3}}}}");
        LayerSet set = LayerSet.Compose(null, new[] { read }, Array.Empty<LayerAnswers>(), _ => { });
        var pins = set.DataFields["Data/Crops"];

        var afterEvent = new FakeCrop { RegrowDays = 7, Price = 175 };
        var other = new FakeCrop { RegrowDays = 4 };
        var live = new Dictionary<string, FakeCrop> { ["486"] = afterEvent, ["24"] = other };
        var pinned = (Dictionary<string, FakeCrop>)PinnedDataFields.Apply(live, pins);
        Assert.Equal(-1, pinned["486"].RegrowDays);
        Assert.Equal(100, pinned["486"].Price);
        Assert.Equal("268", pinned["486"].HarvestItemId);
        Assert.Same(other, pinned["24"]);
        Assert.Equal(2, pinned.Count);
        Assert.Equal(7, afterEvent.RegrowDays);                                   // the game's own entry is untouched
        Assert.NotSame(live, pinned);

        // Before the event the pinned reading equals the live one field for field, so both saves hash alike.
        var beforeEvent = new Dictionary<string, FakeCrop> { ["486"] = new FakeCrop(), ["24"] = other };
        var same = (Dictionary<string, FakeCrop>)PinnedDataFields.Apply(beforeEvent, pins);
        Assert.Equal(pinned["486"].RegrowDays, same["486"].RegrowDays);
        Assert.Equal(pinned["486"].Price, same["486"].Price);

        // Nothing to pin: the game's dictionary itself.
        Assert.Same(live, PinnedDataFields.Apply(live, set.DataFields.GetValueOrDefault("Data/Objects")));
        Assert.Throws<System.Text.Json.JsonException>(() => LayerFile.ReadInputs(Head + "\"DataFields\": {\"Data/Crops\": {\"486\": {}}}}"));
    }

    [Fact]
    public void A_combination_inputs_file_applies_only_with_every_mod_it_names_and_adds_no_mod()
    {
        // Cornucopia's spawn groups on East Scarp's maps exist only with both installed.
        LayerInputs a = LayerFile.ReadInputs("{\"UniqueId\": \"ModA\", \"CheckedVersion\": \"1.0.0\", \"WeekRulings\": {\"(O)X\": 3}}");
        LayerInputs b = LayerFile.ReadInputs("{\"UniqueId\": \"ModB\", \"CheckedVersion\": \"2.0.0\"}");
        LayerInputs both = LayerFile.ReadInputs("{\"UniqueId\": \"ModA+ModB\", \"CheckedVersion\": \"\", " +
            "\"WeekRulings\": {\"(O)X\": 5}, \"MapLinks\": [{\"From\": \"Forest\", \"To\": \"" + Forest + "\"}]}");
        Assert.True(both.IsCombination);
        Assert.Equal(new[] { "ModA", "ModB" }, both.Mods);
        var warns = new List<string>();

        // Listed first, as its file name sorts first: it is still laid on last.
        var (onlyA, _) = LayerSet.Active(new[] { both, a, b }, Array.Empty<LayerAnswers>(), id => id == "ModA", _ => "1.0.0", warns.Add);
        Assert.Equal(new[] { "ModA" }, onlyA.Select(i => i.UniqueId));

        var (all, _) = LayerSet.Active(new[] { both, a, b }, Array.Empty<LayerAnswers>(), _ => true, id => id == "ModA" ? "1.0.0" : "2.0.0", warns.Add);
        Assert.Equal(new[] { "ModA", "ModB", "ModA+ModB" }, all.Select(i => i.UniqueId));
        Assert.Empty(warns);                                                       // no version WARN for the combination

        LayerSet set = LayerSet.Compose(null, all, Array.Empty<LayerAnswers>(), _ => { });
        Assert.Equal(new[] { "ModA", "ModB" }, set.Ids);
        Assert.Equal(new[] { "ModA+ModB" }, set.UnmappedPairs);                  // the pair, once: the combination is no third mod
        Assert.Equal(5, set.WeekRulings["(O)X"]);
        Assert.Single(set.Marks.MapLinks);
    }

    [Fact]
    public void A_layer_names_where_a_shop_opens()
    {
        // East Scarp swaps one counter tile between two shops by weekday; the layer names the place of both.
        LayerInputs read = LayerFile.ReadInputs(Head +
            "\"ShopPlacements\": [{\"ShopId\": \"ModA_Stall\", \"LocationName\": \"Custom_Village\"}]}");
        Assert.Equal(new RawShopPlacement("ModA_Stall", "Custom_Village"), Assert.Single(read.ShopPlacements));
        LayerSet set = LayerSet.Compose(null, new[] { read }, Array.Empty<LayerAnswers>(), _ => { });
        Assert.Equal(new RawShopPlacement("ModA_Stall", "Custom_Village"), Assert.Single(set.Marks.ShopPlacements));
        Assert.Throws<System.Text.Json.JsonException>(() => LayerFile.ReadInputs(Head + "\"ShopPlacements\": [{\"ShopId\": \"ModA_Stall\"}]}"));
    }

    [Fact]
    public void An_inputs_file_carries_map_weeks_and_links_into_the_marks()
    {
        LayerInputs read = LayerFile.ReadInputs(Head +
            "\"MapWeeks\": {\"" + Cave + "\": 10}, \"MapLinks\": [{\"From\": \"Forest\", \"To\": \"" + Forest + "\"}]}");
        Assert.Equal(10, read.MapWeeks[Cave]);
        Assert.Equal(new RawLocationLink("Forest", Forest), Assert.Single(read.MapLinks));

        LayerSet set = LayerSet.Compose(null, new[] { read }, Array.Empty<LayerAnswers>(), _ => { });
        Assert.Equal(10, set.Marks.MapWeeks[Cave]);
        Assert.Equal(new RawLocationLink("Forest", Forest), Assert.Single(set.Marks.MapLinks));

        LayerInputs back = LayerFile.ReadInputs(LayerFile.WriteInputs(read));
        Assert.Equal(10, back.MapWeeks[Cave]);
        Assert.Single(back.MapLinks);
    }

    [Fact]
    public void An_inputs_file_without_them_reads_as_none()
    {
        LayerInputs read = LayerFile.ReadInputs("{\"UniqueId\": \"ModA\", \"CheckedVersion\": \"1.0.0\"}");
        Assert.Empty(read.MapWeeks);
        Assert.Empty(read.MapLinks);
        Assert.Empty(YearTwoMarks.None.MapWeeks);
        Assert.Empty(YearTwoMarks.None.MapLinks);
    }

    [Theory]
    [InlineData("\"MapWeeks\": {\"Custom_X\": 0}")]
    [InlineData("\"MapWeeks\": {\"Custom_X\": 17}")]
    [InlineData("\"MapLinks\": [{\"From\": \"Forest\"}]")]
    [InlineData("\"MapLinks\": [null]")]
    public void A_bad_map_week_or_link_is_refused(string member)
        => Assert.Throws<JsonException>(() => LayerFile.ReadInputs(Head + member + "}"));
}

/// <summary>A map a layer calls year 2 closes its spawn rows whatever the walks say (Nexus bug
/// 1166150: the Midnight Carp row with no season in a cave that has a door and warps both ways).</summary>
public class LayerClosedMapSpawnTests
{
    private const string Cave = "Custom_SDS.Cave7";

    private static readonly RawLocationLink[] Links =
    {
        new("Farm", "Mountain"), new("Mountain", "Custom_SDS.Cavebase"), new("Custom_SDS.Cavebase", Cave),
        new(Cave, "Custom_SDS.Cavebase"),
    };

    private static readonly RawSpawnEntry[] CarpRows =
    {
        new("(O)269", Season.Fall, null, "Mountain"),
        new("(O)269", Season.Winter, null, "Mountain"),
        new("(O)269", null, null, Cave),
    };

    private static SpawnPlaceRule Rule(IReadOnlySet<string>? closed)
    {
        var all = new[] { "Farm", "Mountain", "Custom_SDS.Cavebase", Cave };
        return new SpawnPlaceRule(
            ReachabilityGraph.UnreachableLocations(Links, all, _ => false),
            LocationWeeks.Build(Links, name => closed != null && closed.Contains(name)),
            closed);
    }

    [Fact]
    public void Read_by_its_doors_the_cave_row_stays()
    {
        SpawnRowSplit split = Rule(null).Split(CarpRows);
        Assert.Equal(3, split.Kept.Count);
    }

    [Fact]
    public void A_layer_closed_map_drops_its_rows()
    {
        SpawnRowSplit split = Rule(new HashSet<string> { Cave }).Split(CarpRows);
        Assert.Equal(2, split.Kept.Count);
        Assert.All(split.Kept, row => Assert.Equal("Mountain", row.Location));
        Assert.Equal(Cave, Assert.Single(split.Dropped).Location);
    }
}

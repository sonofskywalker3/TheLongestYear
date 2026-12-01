using System.Linq;
using TheLongestYear.Core;
using Xunit;

namespace TheLongestYear.Tests;

[Collection("i18n")]
public class UpgradeCatalogTests
{
    [Fact]
    public void Catalog_is_non_empty_and_ids_are_unique()
    {
        var all = UpgradeCatalog.All;
        Assert.NotEmpty(all);
        Assert.Equal(all.Count, all.Select(u => u.Id).Distinct().Count());
    }

    [Theory]
    [InlineData(UpgradeCategory.Loadout)]
    [InlineData(UpgradeCategory.Carryover)]
    [InlineData(UpgradeCategory.Efficiency)]
    [InlineData(UpgradeCategory.Obtainability)]
    [InlineData(UpgradeCategory.Foresight)]
    [InlineData(UpgradeCategory.Stash)]
    [InlineData(UpgradeCategory.Buildings)]
    [InlineData(UpgradeCategory.Gifts)]
    [InlineData(UpgradeCategory.Animals)]
    [InlineData(UpgradeCategory.Gear)]
    public void Every_category_has_at_least_one_entry(UpgradeCategory category)
        => Assert.NotEmpty(UpgradeCatalog.ByCategory(category));

    [Fact]
    public void Start_with_animal_upgrades_carry_a_species_meta_requirement()
    {
        var starters = UpgradeCatalog.All
            .Where(u => u.Id.StartsWith("start_"))
            .ToList();
        Assert.NotEmpty(starters);
        foreach (UpgradeDefinition u in starters)
            Assert.StartsWith("species:", u.MetaRequirement ?? "");
    }

    [Fact]
    public void Start_with_animal_upgrades_require_corresponding_housing()
    {
        // Every Start with [animal] entry must list a Keep [Coop|Barn] upgrade as its prerequisite
        // (the player can't keep an animal without first paying for the building).
        foreach (UpgradeDefinition u in UpgradeCatalog.All.Where(u => u.Id.StartsWith("start_")))
        {
            Assert.NotNull(u.PrerequisiteId);
            Assert.StartsWith("keep_", u.PrerequisiteId!);
        }
    }

    [Fact]
    public void Keep_silo_is_an_animals_keep_gated_on_building_a_silo()
    {
        // khauser13 + Dusklight7 (2026-07): the silo was missing from the keep-building options.
        var silo = UpgradeCatalog.All.SingleOrDefault(u => u.Id == "keep_silo");
        Assert.NotNull(silo);
        Assert.Equal(UpgradeCategory.Animals, silo!.Category);
        Assert.Equal("building:Silo", silo.RunReachRequirement);
        Assert.Null(silo.PrerequisiteId);
    }

    [Fact]
    public void Every_prerequisite_points_to_a_real_upgrade_id()
    {
        var allIds = UpgradeCatalog.All.Select(u => u.Id).ToHashSet();
        foreach (UpgradeDefinition u in UpgradeCatalog.All)
            if (u.PrerequisiteId != null)
                Assert.Contains(u.PrerequisiteId, allIds);
    }

    [Fact]
    public void Costs_are_all_positive()
        => Assert.All(UpgradeCatalog.All, u => Assert.True(u.Cost > 0, $"{u.Id} cost must be > 0"));

    [Fact]
    public void TryGet_returns_definition_or_null()
    {
        Assert.NotNull(UpgradeCatalog.TryGet("backpack_1"));
        Assert.Null(UpgradeCatalog.TryGet("not-a-real-id"));
    }

    [Fact]
    public void Weather_sage_chain_has_six_tiers()
    {
        // Capped at 6: the first revealed day is tomorrow, so 6 days (days 2-7) is the full
        // useful horizon. The old 7th "full week" tier was dropped.
        var weather = UpgradeCatalog.ByCategory(UpgradeCategory.Foresight)
            .Where(u => u.Id.StartsWith("weather_sage_"))
            .ToList();
        Assert.Equal(6, weather.Count);
    }

    [Theory]
    [InlineData("keep_hoe_")]
    [InlineData("keep_pickaxe_")]
    [InlineData("keep_axe_")]
    [InlineData("keep_watering_can_")]
    public void Tool_keep_chains_have_four_tiers_each(string prefix)
    {
        var rows = UpgradeCatalog.All.Where(u => u.Id.StartsWith(prefix)).ToList();
        Assert.Equal(4, rows.Count);
        Assert.Equal(new[] { prefix + "1", prefix + "2", prefix + "3", prefix + "4" },
            rows.Select(r => r.Id));
        Assert.All(rows, r => Assert.Equal(UpgradeCategory.Loadout, r.Category));
    }

    [Theory]
    [InlineData("keep_hoe_")]
    [InlineData("keep_pickaxe_")]
    [InlineData("keep_axe_")]
    [InlineData("keep_watering_can_")]
    public void Tool_keep_chains_are_prerequisite_chained(string prefix)
    {
        Assert.Null(UpgradeCatalog.TryGet(prefix + "1")!.PrerequisiteId);
        Assert.Equal(prefix + "1", UpgradeCatalog.TryGet(prefix + "2")!.PrerequisiteId);
        Assert.Equal(prefix + "2", UpgradeCatalog.TryGet(prefix + "3")!.PrerequisiteId);
        Assert.Equal(prefix + "3", UpgradeCatalog.TryGet(prefix + "4")!.PrerequisiteId);
    }

    [Fact]
    public void Fishing_rod_keep_chain_has_three_tiers_chained()
    {
        var t0 = UpgradeCatalog.TryGet("keep_fishing_rod_0");
        var t1 = UpgradeCatalog.TryGet("keep_fishing_rod_1");
        var t2 = UpgradeCatalog.TryGet("keep_fishing_rod_2");
        Assert.NotNull(t0);
        Assert.NotNull(t1);
        Assert.NotNull(t2);
        Assert.Null(t0!.PrerequisiteId);
        Assert.Equal("keep_fishing_rod_0", t1!.PrerequisiteId);
        Assert.Equal("keep_fishing_rod_1", t2!.PrerequisiteId);
        Assert.Equal(UpgradeCategory.Loadout, t0.Category);
        Assert.Equal(UpgradeCategory.Loadout, t1.Category);
        Assert.Equal(UpgradeCategory.Loadout, t2.Category);
    }

    [Fact]
    public void Tool_keep_tier_costs_climb_monotonically()
    {
        foreach (string prefix in new[] { "keep_hoe_", "keep_pickaxe_", "keep_axe_", "keep_watering_can_" })
        {
            long c1 = UpgradeCatalog.TryGet(prefix + "1")!.Cost;
            long c2 = UpgradeCatalog.TryGet(prefix + "2")!.Cost;
            long c3 = UpgradeCatalog.TryGet(prefix + "3")!.Cost;
            long c4 = UpgradeCatalog.TryGet(prefix + "4")!.Cost;
            Assert.True(c1 < c2 && c2 < c3 && c3 < c4,
                $"{prefix} costs must strictly increase: got {c1},{c2},{c3},{c4}");
        }
    }

    [Theory]
    [InlineData("keep_farming_level_")]
    [InlineData("keep_mining_level_")]
    [InlineData("keep_foraging_level_")]
    [InlineData("keep_fishing_level_")]
    [InlineData("keep_combat_level_")]
    public void Skill_level_keep_chains_have_ten_tiers_chained(string prefix)
    {
        for (int level = 1; level <= 10; level++)
        {
            var def = UpgradeCatalog.TryGet(prefix + level);
            Assert.NotNull(def);
            Assert.Equal(UpgradeCategory.Carryover, def!.Category);
            Assert.Equal(
                level == 1 ? null : prefix + (level - 1),
                def.PrerequisiteId);
        }
    }

    [Fact]
    public void Skill_level_keep_chains_add_fifty_total_entries()
    {
        int count = UpgradeCatalog.All.Count(u => u.Id.Contains("_level_"));
        Assert.Equal(50, count);
    }

    [Fact]
    public void Skill_level_keep_costs_climb_monotonically_and_jump_at_5_and_10()
    {
        long c4 = UpgradeCatalog.TryGet("keep_farming_level_4")!.Cost;
        long c5 = UpgradeCatalog.TryGet("keep_farming_level_5")!.Cost;
        long c9 = UpgradeCatalog.TryGet("keep_farming_level_9")!.Cost;
        long c10 = UpgradeCatalog.TryGet("keep_farming_level_10")!.Cost;
        Assert.True(c5 > c4 * 1.5, $"L5 should noticeably exceed L4 (profession unlock): {c4} → {c5}");
        Assert.True(c10 > c9 * 1.5, $"L10 should noticeably exceed L9 (profession unlock): {c9} → {c10}");
    }

    [Fact]
    public void Mine_elevator_keep_chain_has_twelve_entries_in_steps_of_ten()
    {
        for (int floor = 10; floor <= 120; floor += 10)
        {
            var def = UpgradeCatalog.TryGet($"keep_mine_elevator_{floor}");
            Assert.NotNull(def);
            Assert.Equal(UpgradeCategory.Carryover, def!.Category);
        }
        Assert.Equal(12, UpgradeCatalog.All.Count(u => u.Id.StartsWith("keep_mine_elevator_")));
    }

    [Fact]
    public void Mine_elevator_keep_chain_is_prerequisite_chained()
    {
        Assert.Null(UpgradeCatalog.TryGet("keep_mine_elevator_10")!.PrerequisiteId);
        for (int floor = 20; floor <= 120; floor += 10)
            Assert.Equal(
                $"keep_mine_elevator_{floor - 10}",
                UpgradeCatalog.TryGet($"keep_mine_elevator_{floor}")!.PrerequisiteId);
    }

    [Fact]
    public void Mine_elevator_keep_costs_climb_monotonically()
    {
        long prev = 0;
        for (int floor = 10; floor <= 120; floor += 10)
        {
            long cost = UpgradeCatalog.TryGet($"keep_mine_elevator_{floor}")!.Cost;
            Assert.True(cost > prev, $"floor {floor} cost {cost} should exceed prev {prev}");
            prev = cost;
        }
    }

    [Fact]
    public void Deprecated_carry_xp_entries_have_been_removed()
    {
        Assert.Null(UpgradeCatalog.TryGet("carry_xp_25"));
        Assert.Null(UpgradeCatalog.TryGet("carry_xp_50"));
    }

    [Theory]
    [InlineData("cookbook_1", "Cookbook I",   UpgradeCategory.Carryover, 150, null)]
    [InlineData("cookbook_2", "Cookbook II",  UpgradeCategory.Carryover, 350, "cookbook_1")]
    [InlineData("cookbook_3", "Cookbook III", UpgradeCategory.Carryover, 700, "cookbook_2")]
    [InlineData("cookbook_4", "Cookbook IV",  UpgradeCategory.Carryover, 1200, "cookbook_3")]
    [InlineData("craftbook_1", "Craftbook I",   UpgradeCategory.Carryover, 150, null)]
    [InlineData("craftbook_2", "Craftbook II",  UpgradeCategory.Carryover, 350, "craftbook_1")]
    [InlineData("craftbook_3", "Craftbook III", UpgradeCategory.Carryover, 700, "craftbook_2")]
    [InlineData("craftbook_4", "Craftbook IV",  UpgradeCategory.Carryover, 1200, "craftbook_3")]
    public void Cookbook_craftbook_entries_have_correct_id_name_category_cost_prereq(
        string id, string name, UpgradeCategory category, long cost, string? prereqId)
    {
        var def = UpgradeCatalog.TryGet(id);
        Assert.NotNull(def);
        Assert.Equal(name,     def!.DisplayName);
        Assert.Equal(category, def.Category);
        Assert.Equal(cost,     def.Cost);
        Assert.Equal(prereqId, def.PrerequisiteId);
    }

    [Fact]
    public void CookbookSlotCount_is_4_free_plus_4_per_tier()
    {
        Assert.Equal(4,  UpgradeCatalog.CookbookSlotCount(0));
        Assert.Equal(8,  UpgradeCatalog.CookbookSlotCount(1));
        Assert.Equal(12, UpgradeCatalog.CookbookSlotCount(2));
        Assert.Equal(16, UpgradeCatalog.CookbookSlotCount(3));
        Assert.Equal(20, UpgradeCatalog.CookbookSlotCount(4));
    }

    [Fact]
    public void CraftbookSlotCount_is_4_free_plus_4_per_tier()
    {
        Assert.Equal(4,  UpgradeCatalog.CraftbookSlotCount(0));
        Assert.Equal(8,  UpgradeCatalog.CraftbookSlotCount(1));
        Assert.Equal(12, UpgradeCatalog.CraftbookSlotCount(2));
        Assert.Equal(16, UpgradeCatalog.CraftbookSlotCount(3));
        Assert.Equal(20, UpgradeCatalog.CraftbookSlotCount(4));
    }

    [Fact]
    public void BookSlotCount_matches_the_stash_ladder_then_adds_a_fourth_tier()
    {
        var s = new MetaState();
        Assert.Equal(s.StashSlotCount, UpgradeCatalog.CookbookSlotCount(0));
        s.OwnedUpgrades.Add("stash_3");
        Assert.Equal(s.StashSlotCount, UpgradeCatalog.CookbookSlotCount(3));
        Assert.Equal(s.StashSlotCount, UpgradeCatalog.CraftbookSlotCount(3));
        Assert.Equal(4, UpgradeCatalog.BookMaxTier);
        Assert.Equal(s.StashSlotCount + UpgradeCatalog.BookSlotsPerTier, UpgradeCatalog.CookbookSlotCount(UpgradeCatalog.BookMaxTier));
    }

    [Fact]
    public void BookSlotCount_clamps_out_of_range_tiers()
    {
        Assert.Equal(4,  UpgradeCatalog.CookbookSlotCount(-1));
        Assert.Equal(20, UpgradeCatalog.CookbookSlotCount(9));
        Assert.Equal(20, UpgradeCatalog.CraftbookSlotCount(9));
    }

    [Fact]
    public void Tool_keeps_carry_a_tool_reach_requirement()
    {
        foreach (UpgradeDefinition u in UpgradeCatalog.All
                     .Where(u => u.Id.StartsWith("keep_") &&
                            (u.Id.StartsWith("keep_hoe_") || u.Id.StartsWith("keep_pickaxe_") ||
                             u.Id.StartsWith("keep_axe_") || u.Id.StartsWith("keep_watering_can_"))))
        {
            Assert.NotNull(u.RunReachRequirement);
            Assert.StartsWith("tool:", u.RunReachRequirement!);
        }
    }

    [Fact]
    public void Skill_level_keeps_carry_a_skill_reach_requirement()
    {
        var skillKeeps = UpgradeCatalog.All.Where(u => u.Id.Contains("_level_") && u.Id.StartsWith("keep_")).ToList();
        Assert.NotEmpty(skillKeeps);
        foreach (UpgradeDefinition u in skillKeeps)
            Assert.StartsWith("skill:", u.RunReachRequirement ?? "");
    }

    [Fact]
    public void Mine_elevator_keeps_carry_a_mine_reach_requirement()
    {
        foreach (UpgradeDefinition u in UpgradeCatalog.All.Where(u => u.Id.StartsWith("keep_mine_elevator_")))
            Assert.Equal($"mine:{u.Id.Substring("keep_mine_elevator_".Length)}", u.RunReachRequirement);
    }

    [Fact]
    public void Fishing_rod_chain_starts_with_bamboo_and_is_reach_gated()
    {
        UpgradeDefinition bamboo = UpgradeCatalog.TryGet("keep_fishing_rod_0")!;
        Assert.NotNull(bamboo);
        Assert.Equal("Keep Bamboo Pole", bamboo.DisplayName);
        Assert.Equal(25, bamboo.Cost);
        Assert.Null(bamboo.PrerequisiteId);
        Assert.Equal("rod:0", bamboo.RunReachRequirement);

        UpgradeDefinition fiberglass = UpgradeCatalog.TryGet("keep_fishing_rod_1")!;
        Assert.Equal("keep_fishing_rod_0", fiberglass.PrerequisiteId);
        Assert.Equal("rod:2", fiberglass.RunReachRequirement);

        UpgradeDefinition iridium = UpgradeCatalog.TryGet("keep_fishing_rod_2")!;
        Assert.Equal("keep_fishing_rod_1", iridium.PrerequisiteId);
        Assert.Equal("rod:3", iridium.RunReachRequirement);
    }

    [Fact]
    public void Backpack_keeps_are_reach_gated()
    {
        Assert.Equal("backpack:1", UpgradeCatalog.TryGet("backpack_1")!.RunReachRequirement);
        Assert.Equal("backpack:2", UpgradeCatalog.TryGet("backpack_2")!.RunReachRequirement);
    }

    [Fact]
    public void Golden_scythe_keep_exists_and_is_reach_gated()
    {
        UpgradeDefinition gs = UpgradeCatalog.TryGet("keep_golden_scythe")!;
        Assert.NotNull(gs);
        Assert.Equal(UpgradeCategory.Loadout, gs.Category);
        Assert.Null(gs.PrerequisiteId);
        Assert.Equal("scythe:golden", gs.RunReachRequirement);
    }

    [Fact]
    public void Mastery_chain_has_five_reach_gated_tiers()
    {
        for (int n = 1; n <= 5; n++)
        {
            UpgradeDefinition m = UpgradeCatalog.TryGet($"keep_mastery_{n}")!;
            Assert.NotNull(m);
            Assert.Equal(UpgradeCategory.Carryover, m.Category);
            Assert.Equal($"mastery:{n}", m.RunReachRequirement);
            Assert.Equal(n == 1 ? null : $"keep_mastery_{n - 1}", m.PrerequisiteId);
        }
    }

    [Fact]
    public void Keep_bus_unlocked_requires_the_bus_repaired()
    {
        UpgradeDefinition? def = UpgradeCatalog.TryGet(VaultRules.KeepBusUnlockedId);
        Assert.NotNull(def);
        Assert.Equal(VaultRules.BusReachMetric, def!.RunReachRequirement);
    }

    /// <summary>Exp Boost I to V and Mastery Boost I and II (Jeff, 2026-10-26) replace the 20
    /// per-skill rows and Junimo Insight, which can no longer be bought.</summary>
    [Theory]
    [InlineData("exp_boost_1", 150, null)]
    [InlineData("exp_boost_2", 350, "exp_boost_1")]
    [InlineData("exp_boost_3", 650, "exp_boost_2")]
    [InlineData("exp_boost_4", 1000, "exp_boost_3")]
    [InlineData("exp_boost_5", 2000, "exp_boost_4")]
    [InlineData("mastery_boost_1", 500, null)]
    [InlineData("mastery_boost_2", 1000, "mastery_boost_1")]
    public void ExpAndMasteryBoost_RowsPricesAndChain(string id, long cost, string? prereq)
    {
        var def = UpgradeCatalog.TryGet(id);
        Assert.NotNull(def);
        Assert.Equal(UpgradeCategory.Efficiency, def!.Category);
        Assert.Equal(cost, def.Cost);
        Assert.Equal(prereq, def.PrerequisiteId);
        Assert.Null(def.MetaRequirement);
    }

    [Fact]
    public void RetiredXpRows_AreGoneFromTheShop()
    {
        Assert.DoesNotContain(UpgradeCatalog.All, u => u.Id.StartsWith("xp_mult", System.StringComparison.Ordinal));
        Assert.Equal(5, UpgradeCatalog.All.Count(u => u.Id.StartsWith("exp_boost_", System.StringComparison.Ordinal)));
        Assert.Equal(2, UpgradeCatalog.All.Count(u => u.Id.StartsWith("mastery_boost_", System.StringComparison.Ordinal)));
    }

    [Fact]
    public void Start_ostrich_needs_a_barn_because_ostriches_live_in_barns()
        => Assert.Equal("keep_barn", UpgradeCatalog.TryGet("start_ostrich")!.PrerequisiteId);

    [Theory]
    [InlineData("herdbook_1", 750, null, HerdSlotKind.Chicken)]
    [InlineData("herdbook_2", 600, "herdbook_1", HerdSlotKind.Cow)]
    [InlineData("herdbook_3", 750, "herdbook_2", HerdSlotKind.Cow)]
    [InlineData("herdbook_4", 750, "herdbook_3", HerdSlotKind.Duck)]
    [InlineData("herdbook_5", 950, "herdbook_4", HerdSlotKind.Duck)]
    [InlineData("herdbook_6", 750, "herdbook_5", HerdSlotKind.Goat)]
    [InlineData("herdbook_7", 950, "herdbook_6", HerdSlotKind.Goat)]
    [InlineData("herdbook_8", 1050, "herdbook_7", HerdSlotKind.Rabbit)]
    [InlineData("herdbook_9", 1300, "herdbook_8", HerdSlotKind.Rabbit)]
    [InlineData("herdbook_10", 900, "herdbook_9", HerdSlotKind.Sheep)]
    [InlineData("herdbook_11", 1150, "herdbook_10", HerdSlotKind.Sheep)]
    [InlineData("herdbook_12", 1050, "herdbook_11", HerdSlotKind.Pig)]
    [InlineData("herdbook_13", 1300, "herdbook_12", HerdSlotKind.Pig)]
    [InlineData("herdbook_14", 900, "herdbook_13", HerdSlotKind.VoidChicken)]
    [InlineData("herdbook_15", 1500, "herdbook_14", HerdSlotKind.GoldenChicken)]
    [InlineData("herdbook_16", 1350, "herdbook_15", HerdSlotKind.Dinosaur)]
    [InlineData("herdbook_17", 2250, "herdbook_16", HerdSlotKind.Ostrich)]
    public void Herd_book_rows_have_the_designed_price_chain_and_slot(string id, long cost, string? prereq, HerdSlotKind adds)
    {
        var def = UpgradeCatalog.TryGet(id);
        Assert.NotNull(def);
        Assert.Equal(UpgradeCategory.Animals, def!.Category);
        Assert.Equal(cost, def.Cost);
        Assert.Equal(prereq, def.PrerequisiteId);
        Assert.Null(def.MetaRequirement);
        Assert.Null(def.RunReachRequirement);
        int tier = int.Parse(id.Substring(UpgradeCatalog.HerdBookPrefix.Length));
        Assert.Equal(adds, UpgradeCatalog.HerdBookSlots(tier)[tier]);
    }

    [Fact]
    public void Herd_book_has_seventeen_tiers_after_the_free_slot()
    {
        Assert.Equal(17, UpgradeCatalog.HerdBookMaxTier);
        Assert.Equal(HerdSlotRules.LadderLength - 1, UpgradeCatalog.HerdBookMaxTier);
        Assert.Null(UpgradeCatalog.TryGet("herdbook_0"));
        Assert.Null(UpgradeCatalog.TryGet("herdbook_18"));
    }

    [Fact]
    public void Trash_can_keep_chain_has_four_priced_chained_reach_gated_tiers()
    {
        long[] costs = { 50, 100, 175, 300 };
        for (int t = 1; t <= 4; t++)
        {
            var u = UpgradeCatalog.TryGet($"keep_trash_can_{t}");
            Assert.NotNull(u);
            Assert.Equal(UpgradeCategory.Loadout, u!.Category);
            Assert.Equal(costs[t - 1], u.Cost);
            Assert.Equal(t == 1 ? null : $"keep_trash_can_{t - 1}", u.PrerequisiteId);
            Assert.Equal($"trash_can:{t}", u.RunReachRequirement);
            Assert.Equal(t, RunReachRequirement.Parse(u.RunReachRequirement)!.Threshold);
        }
        Assert.Null(UpgradeCatalog.TryGet("keep_trash_can_5"));
    }
}

/// <summary>Changes the shared catalog, so it runs alone, after the parallel tests.</summary>
[CollectionDefinition(nameof(CatalogMutation), DisableParallelization = true)]
public class CatalogMutation { }

[Collection(nameof(CatalogMutation))]
public class UpgradeCatalogCustomSkillRowsTests
{
    [Fact]
    public void Custom_skill_rows_follow_the_vanilla_skill_keeps_and_ladders_see_them_until_cleared()
    {
        var entries = CustomSkillKeeps.Assign(new[] { new CustomSkillInfo("moonslime.Cooking", "Cooking", new[] { 1, 2, 3 }, new int[0]) });
        int before = UpgradeCatalog.All.Count;
        try
        {
            UpgradeCatalog.SetCustomSkillRows(CustomSkillKeeps.Rows(entries));

            var ids = UpgradeCatalog.All.Select(u => u.Id).ToList();
            int last = ids.IndexOf("keep_combat_level_10");
            Assert.Equal("keep_modskill_moonslime_cooking_level_1", ids[last + 1]);
            Assert.Equal(before + 3, ids.Count);
            Assert.NotNull(UpgradeCatalog.TryGet("keep_modskill_moonslime_cooking_level_3"));
            Assert.Equal(3, KeepLadder.Tiers("keep_modskill_moonslime_cooking_level_1").Count);
        }
        finally
        {
            UpgradeCatalog.SetCustomSkillRows(System.Array.Empty<UpgradeDefinition>());
        }
        Assert.Equal(before, UpgradeCatalog.All.Count);
        Assert.Null(UpgradeCatalog.TryGet("keep_modskill_moonslime_cooking_level_1"));
        Assert.Empty(KeepLadder.Tiers("keep_modskill_moonslime_cooking_level_1"));
    }

    [Fact]
    public void Custom_book_rows_follow_the_vanilla_book_keeps_beside_custom_skill_rows_until_cleared()
    {
        var skills = CustomSkillKeeps.Assign(new[] { new CustomSkillInfo("moonslime.Cooking", "Cooking", new[] { 1 }, new int[0]) });
        var books = CustomBookKeeps.Select(new[]
        {
            new KeyValuePair<string, int>("Author.Mod_BookOfTides", CustomBookKeeps.BookCategory),
            new KeyValuePair<string, int>("Author.Mod_Hat", -95),
        });
        int before = UpgradeCatalog.All.Count;
        try
        {
            UpgradeCatalog.SetCustomSkillRows(CustomSkillKeeps.Rows(skills));
            UpgradeCatalog.SetCustomBookRows(CustomBookKeeps.Rows(books));

            var ids = UpgradeCatalog.All.Select(u => u.Id).ToList();
            Assert.Equal(before + 2, ids.Count);
            Assert.Equal("keep_modbook_author_mod-5f-bookoftides", ids[ids.IndexOf(BookKeepTable.Entries[^1].UpgradeId) + 1]);
            Assert.Equal("keep_modskill_moonslime_cooking_level_1", ids[ids.IndexOf("keep_combat_level_10") + 1]);

            UpgradeDefinition row = UpgradeCatalog.TryGet("keep_modbook_author_mod-5f-bookoftides")!;
            Assert.Equal(UpgradeCategory.Carryover, row.Category);
            Assert.Equal(CustomBookKeeps.Cost, row.Cost);
            Assert.Null(row.PrerequisiteId);
            // The reach is the vanilla book reach keyed by the item id, the stat the game sets on reading.
            RunReachRequirement reach = RunReachRequirement.Parse(row.RunReachRequirement)!;
            Assert.Equal(BookKeepTable.ReachMetric, reach.Metric);
            Assert.Equal("Author.Mod_BookOfTides", reach.Key);

            // Clearing one group leaves the other in place.
            UpgradeCatalog.SetCustomSkillRows(System.Array.Empty<UpgradeDefinition>());
            Assert.NotNull(UpgradeCatalog.TryGet("keep_modbook_author_mod-5f-bookoftides"));
        }
        finally
        {
            UpgradeCatalog.SetCustomSkillRows(System.Array.Empty<UpgradeDefinition>());
            UpgradeCatalog.SetCustomBookRows(System.Array.Empty<UpgradeDefinition>());
        }
        Assert.Equal(before, UpgradeCatalog.All.Count);
    }

    [Theory]
    [InlineData("Author.Mod_BookOfTides", -102, true)]
    // Not in the book category.
    [InlineData("Author.Mod_BookOfTides", -103, false)]
    [InlineData("Author.Mod_Hat", 0, false)]
    // Vanilla books: their own rows, or not powers.
    [InlineData("Book_Speed", -102, false)]
    [InlineData("Book_QueenOfSauce", -102, false)]
    [InlineData("PurpleBook", -102, false)]
    [InlineData("SkillBook_2", -102, false)]
    // An id the reach format cannot carry.
    [InlineData("Author:Book", -102, false)]
    [InlineData("", -102, false)]
    public void IsCustomBook_takes_only_other_mods_power_books(string itemId, int category, bool expected)
        => Assert.Equal(expected, CustomBookKeeps.IsCustomBook(itemId, category));

    [Fact]
    public void A_kept_custom_book_is_in_the_baselines_book_stats_only_while_the_book_exists()
    {
        var meta = new MetaState();
        meta.OwnedUpgrades.Add(CustomBookKeeps.KeepId("Author.Mod_BookOfTides"));
        Assert.Equal(new[] { "Author.Mod_BookOfTides" },
            CustomBookKeeps.KeptStats(meta, new[] { "Author.Mod_BookOfTides", "Author.Mod_Unowned" }));
        Assert.Empty(CustomBookKeeps.KeptStats(meta, new string[0]));
    }
}

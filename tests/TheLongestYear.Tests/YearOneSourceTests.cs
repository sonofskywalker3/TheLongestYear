using System;
using System.Collections.Generic;
using TheLongestYear.Core;
using TheLongestYear.Core.Availability;
using Xunit;

namespace TheLongestYear.Tests;

/// <summary>Nexus post Thrippa, 2026-09-25: Cornucopia's Spring Rose was asked for in a year-1
/// loop. Its starter is sold only by ALL_ITEMS item-query shop lines behind "YEAR 2", which TLY
/// could not read, so the starter looked source-less and was allowed. These pin the rules that
/// read such lines the way any mod might write them.</summary>
public class YearOneSourceTests
{
    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("SEASON spring", true)]
    [InlineData("YEAR 1", true)]
    [InlineData("SEASON spring, YEAR 1 1", true)]
    [InlineData("!YEAR 2", true)]
    [InlineData("!YEAR 2, SEASON winter", true)]
    [InlineData("YEAR 2", false)]
    [InlineData("SEASON spring, YEAR 2", false)]
    [InlineData("year 2", false)]
    [InlineData("YEAR 25, SYNCED_RANDOM day teaset .05", false)]
    [InlineData("YEAR 2 3", false)]
    [InlineData("!YEAR 1", false)]
    [InlineData("ANY \"YEAR 2\" \"SEASON spring\"", true)]   // an OR: only top-level clauses decide
    [InlineData("SEASON spring, ANY \"YEAR 2, SEASON fall\" \"DAY_OF_MONTH 3\"", true)]
    public void Year_one_reads_only_top_level_year_clauses(string? condition, bool allowed)
        => Assert.Equal(allowed, YearOneCondition.Allows(condition));

    [Theory]
    [InlineData("(O)24", ShopItemQueryKind.PlainId)]
    [InlineData("24", ShopItemQueryKind.PlainId)]
    [InlineData("Cornucopia_RoseSpringSeeds", ShopItemQueryKind.PlainId)]
    [InlineData("ALL_ITEMS (O)", ShopItemQueryKind.Resolve)]
    [InlineData("ALL_ITEMS", ShopItemQueryKind.Resolve)]
    [InlineData("FLAVORED_ITEM Wine (O)398", ShopItemQueryKind.Resolve)]
    [InlineData("ALL_ITEMS (F)", ShopItemQueryKind.Skip)]             // not objects
    [InlineData("ALL_ITEMS (O) @isRandomSale", ShopItemQueryKind.Skip)]
    [InlineData("RANDOM_ITEMS (O)", ShopItemQueryKind.Skip)]          // a lottery, not a listing
    [InlineData("RANDOM_ITEMS (O) 2 789 @requirePrice @isRandomSale", ShopItemQueryKind.Skip)]
    [InlineData("DISH_OF_THE_DAY", ShopItemQueryKind.Skip)]
    [InlineData("(BC)211", ShopItemQueryKind.Skip)]
    [InlineData("", ShopItemQueryKind.Skip)]
    public void Item_query_kinds(string itemId, ShopItemQueryKind kind)
        => Assert.Equal(kind, ItemQueryRules.Classify(itemId));

    private const string CornucopiaRareSeeds =
        "ITEM_CONTEXT_TAG Target cornucopia_crop_seed, ITEM_CONTEXT_TAG Target cornucopia_rarity_rare, !ITEM_CONTEXT_TAG Target traveling_cart_banned";

    /// <summary>Cornucopia's cart seed lines draw from a tag-filtered set; they are listed as random
    /// picks. Vanilla's own cart draw (@isRandomSale) and an unfiltered draw are not.</summary>
    [Theory]
    [InlineData("RANDOM_ITEMS (O)", CornucopiaRareSeeds, true)]
    [InlineData("RANDOM_ITEMS (O)", null, false)]
    [InlineData("RANDOM_ITEMS (O) 2 789 @requirePrice @isRandomSale", "ITEM_CATEGORY Target -74", false)]
    [InlineData("RANDOM_ITEMS (F)", CornucopiaRareSeeds, false)]
    [InlineData("ALL_ITEMS (O)", CornucopiaRareSeeds, false)]
    [InlineData("Cornucopia_KiwiSeeds", null, false)]
    public void Filtered_random_picks(string itemId, string? perItemCondition, bool pick)
        => Assert.Equal(pick, ItemQueryRules.IsFilteredRandomPick(itemId, perItemCondition));

    /// <summary>A random pick is no route: it neither condemns nor clears an item.</summary>
    [Fact]
    public void A_random_pick_listing_is_not_a_reachability_route()
    {
        static bool Unreachable(bool randomPick) => new SourceReachability(
            new HashSet<string>(StringComparer.Ordinal) { "IslandSouth" },
            new[] { new RawShopListing("(O)Mod_Seed", "Custom_IslandShop", RandomPick: randomPick) },
            new[] { new RawShopPlacement("Custom_IslandShop", "IslandSouth") },
            Array.Empty<RawCropEntry>(), Array.Empty<RawRecipeEntry>(),
            new HashSet<string>(StringComparer.Ordinal)).IsUnreachable("(O)Mod_Seed");
        Assert.True(Unreachable(randomPick: false));
        Assert.False(Unreachable(randomPick: true));
    }

    private const string Town = "SeedShop";
    private static readonly RawShopPlacement[] Placements = { new("Pierre", Town) };

    private static SourceReachability Build(params RawShopListing[] listings) => new(
        new HashSet<string>(StringComparer.Ordinal), listings, Placements,
        new[] { new RawCropEntry("(O)Cornucopia_RoseSpring", new[] { Season.Spring }, null, "Cornucopia_RoseSpringSeeds") },
        Array.Empty<RawRecipeEntry>(), new HashSet<string>(StringComparer.Ordinal));

    [Fact]
    public void Seed_sold_only_from_year_two_condemns_its_crop()
    {
        var rule = Build(new RawShopListing("(O)Cornucopia_RoseSpringSeeds", "Pierre", LockedAfterYearOne: true));
        Assert.True(rule.IsUnreachable("(O)Cornucopia_RoseSpringSeeds"));
        Assert.True(rule.IsUnreachable("(O)Cornucopia_RoseSpring"));
    }

    [Fact]
    public void A_year_one_listing_beside_the_locked_one_keeps_it()
    {
        var rule = Build(
            new RawShopListing("(O)Cornucopia_RoseSpringSeeds", "Pierre", LockedAfterYearOne: true),
            new RawShopListing("(O)Cornucopia_RoseSpringSeeds", "Pierre"));
        Assert.False(rule.IsUnreachable("(O)Cornucopia_RoseSpring"));
    }

    [Fact]
    public void An_unplaced_seller_still_gives_the_benefit_of_the_doubt()
    {
        var rule = Build(
            new RawShopListing("(O)Cornucopia_RoseSpringSeeds", "Pierre", LockedAfterYearOne: true),
            new RawShopListing("(O)Cornucopia_RoseSpringSeeds", "SomeModShop"));
        Assert.False(rule.IsUnreachable("(O)Cornucopia_RoseSpring"));
    }

    [Fact]
    public void Tly_unlocks_its_own_year_two_seeds()
    {
        Assert.Contains("(O)476", YearTwoCrops.TlyUnlockedSeedIds);
        Assert.Contains("(O)485", YearTwoCrops.TlyUnlockedSeedIds);
        Assert.Contains("(O)489", YearTwoCrops.TlyUnlockedSeedIds);
        Assert.DoesNotContain("(O)273", YearTwoCrops.TlyUnlockedSeedIds);
    }

    /// <summary>Qi Bean was placed as a year-1 artifact-spot drop: the Default spot's Qi Bean row
    /// only drops while Qi's DROP_QI_BEANS rule is active, and only Qi's Walnut Room orders grant
    /// it (2026-09-29). A rule granted by no reachable order closes the row.</summary>
    [Theory]
    [InlineData("PLAYER_SPECIAL_ORDER_RULE_ACTIVE Current DROP_QI_BEANS", false)]
    [InlineData("SEASON fall, PLAYER_SPECIAL_ORDER_RULE_ACTIVE Current LEGENDARY_FAMILY", false)]
    [InlineData("!PLAYER_SPECIAL_ORDER_RULE_ACTIVE Current DROP_QI_BEANS", true)]
    [InlineData("PLAYER_SPECIAL_ORDER_RULE_ACTIVE Current SOME_TOWN_RULE", true)]
    [InlineData("ANY \"PLAYER_SPECIAL_ORDER_RULE_ACTIVE Current DROP_QI_BEANS\" \"SEASON fall\"", true)]
    public void A_special_order_rule_only_Qi_grants_closes_the_row(string condition, bool allowed)
    {
        var closed = new HashSet<string>(StringComparer.Ordinal) { "DROP_QI_BEANS", "LEGENDARY_FAMILY" };
        Assert.Equal(allowed, YearOneCondition.Allows(condition, closed));
    }

    [Fact]
    public void Without_closed_rules_a_special_order_clause_stays_open()
        => Assert.True(YearOneCondition.Allows("PLAYER_SPECIAL_ORDER_RULE_ACTIVE Current DROP_QI_BEANS"));

    [Fact]
    public void Rules_only_Qi_orders_grant_are_closed()
    {
        var orders = new[]
        {
            new RawSpecialOrder("QiChallenge2", "Qi", new[] { "DROP_QI_BEANS", "QI_BEANS" }),
            new RawSpecialOrder("TownThing", "", new[] { "QI_BEANS", "TOWN_RULE" }),
        };
        var closed = YearOneCondition.RulesOnlyQiGrants(orders);
        Assert.Contains("DROP_QI_BEANS", closed);
        Assert.DoesNotContain("QI_BEANS", closed);
        Assert.DoesNotContain("TOWN_RULE", closed);
    }

    /// <summary>Apex Mastery copies every fish row with no season under its own query APEX_HAS_FISH_M2, a
    /// perk that needs two prestiges; a layer names the query closed, and such a row is not read.</summary>
    [Theory]
    [InlineData("APEX_HAS_FISH_M2", true)]
    [InlineData("SEASON fall, APEX_HAS_FISH_M2", true)]
    [InlineData("!APEX_HAS_FISH_M2", false)]
    [InlineData("ANY \"APEX_HAS_FISH_M2\" \"SEASON fall\"", false)]
    [InlineData("APEX_HAS_FORAGE_A2", false)]
    [InlineData(null, false)]
    public void A_row_gated_on_a_closed_mod_query_is_not_read(string? condition, bool closed)
    {
        var queries = new HashSet<string>(StringComparer.Ordinal) { "APEX_HAS_FISH_M2" };
        Assert.Equal(closed, YearOneCondition.Closed(condition, queries));
        Assert.Equal(!closed, YearOneCondition.Allows(condition, null, queries));
        Assert.False(YearOneCondition.Closed(condition, null));
    }
}

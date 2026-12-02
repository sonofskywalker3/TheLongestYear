using System.Linq;
using TheLongestYear.Core;
using Xunit;

namespace TheLongestYear.Tests;

[Collection("i18n")]
public class ThemeModifiersTests
{
    [Theory]
    [InlineData(Theme.Foraging)]
    [InlineData(Theme.Farming)]
    [InlineData(Theme.Fishing)]
    [InlineData(Theme.Mining)]
    [InlineData(Theme.Mixed)]
    [InlineData(Theme.Spelunking)]
    [InlineData(Theme.Artisan)]
    [InlineData(Theme.Kitchen)]
    public void Every_theme_has_a_distinct_nonempty_bonus_and_liability(Theme theme)
    {
        var (bonus, liability) = ThemeModifiers.For(theme);
        Assert.False(string.IsNullOrWhiteSpace(bonus));
        Assert.False(string.IsNullOrWhiteSpace(liability));
        Assert.NotEqual(bonus, liability);
    }

    [Theory]
    [InlineData("forage_yield_up",      "20% chance to find an extra foraged item")]
    [InlineData("forage_off",           "All foraging items removed")]
    [InlineData("crop_growth_up",       "20% chance per crop per day to grow an extra day")]
    [InlineData("crop_growth_down",     "20% chance per crop per day to grow nothing")]
    [InlineData("fish_bite_up",         "Fish bite 30% sooner")]
    [InlineData("fish_bite_down",       "Fish bite 30% slower")]
    [InlineData("mine_drops_up",        "20% chance for mined resources to drop +1")]
    [InlineData("mines_closed",         "Mine entrance closed all week")]
    [InlineData("all_drops_up",         "10% chance for any drop to be +1")]
    [InlineData("all_sell_prices_down", "All sell prices cut in half")]
    [InlineData("monster_drops_double", "10% chance a slain monster drops everything twice")]
    [InlineData("machines_slow",        "Machines run 25% slower")]
    [InlineData("machines_fast",        "Machines finish 25% sooner")]
    [InlineData("cooked_food_weak",     "Cooked food restores half its energy and health and gives no buffs")]
    [InlineData("animal_double_product", "20% chance an animal gives a second product each day")]
    [InlineData("monster_damage_up",    "Monsters deal 25% more damage")]
    public void DisplayNameFor_maps_known_ids(string id, string expected)
        => Assert.Equal(expected, ThemeModifiers.DisplayNameFor(id));

    [Theory]
    [InlineData(Theme.Foraging, "forage_yield_up", "mines_closed")]
    [InlineData(Theme.Farming,  "crop_growth_up",  "fish_bite_down")]
    [InlineData(Theme.Fishing,  "fish_bite_up",    "crop_growth_down")]
    [InlineData(Theme.Mining,   "mine_drops_up",   "forage_off")]
    [InlineData(Theme.Mixed,    "all_drops_up",    "all_sell_prices_down")]
    [InlineData(Theme.Spelunking, "monster_drops_double", "machines_slow")]
    [InlineData(Theme.Artisan,    "machines_fast",        "cooked_food_weak")]
    [InlineData(Theme.Kitchen,    "animal_double_product", "monster_damage_up")]
    public void For_returns_correct_signed_off_ids(Theme theme, string expectedBonus, string expectedLiability)
    {
        var (bonus, liability) = ThemeModifiers.For(theme);
        Assert.Equal(expectedBonus, bonus);
        Assert.Equal(expectedLiability, liability);
    }

    [Fact]
    public void Every_liability_lands_on_a_different_activity_than_its_bonus_and_each_new_activity_is_bitten_once()
    {
        var pairs = new[] { Theme.Spelunking, Theme.Artisan, Theme.Kitchen }.Select(ThemeModifiers.For).ToList();
        Assert.Equal(new[] { "machines_slow", "cooked_food_weak", "monster_damage_up" }, pairs.Select(p => p.LiabilityId));
        Assert.Equal(3, pairs.Select(p => p.LiabilityId).Distinct().Count());
        Assert.Equal(3, pairs.Select(p => p.BonusId).Distinct().Count());
    }

    [Fact]
    public void DisplayNameFor_falls_through_to_raw_id_when_unknown()
        => Assert.Equal("not-a-real-id", ThemeModifiers.DisplayNameFor("not-a-real-id"));

    private static readonly ItemFacts Leek = new(ItemKind.Other, -81, false, false, true);
    private static readonly ItemFacts Parsnip = new(ItemKind.Other, -75, true, false, false);
    private static readonly ItemFacts CaveFish = new(ItemKind.Other, -4, false, true, false);
    private static readonly ItemFacts Egg = new(ItemKind.Egg, -5, false, false, false);
    private static readonly ItemFacts MakiRoll = new(ItemKind.Cooking, -7, false, false, false);
    private static readonly ItemFacts CopperOre = new(ItemKind.Other, -15, false, false, false);
    private static readonly ItemFacts Slime = new(ItemKind.MonsterLoot, -28, false, false, false);

    /// <summary>Every theme's bonus bears on some item, and its drawback on some item or the Vault,
    /// except weak cooked food, which changes no route.</summary>
    [Fact]
    public void Every_bonus_and_drawback_bears_on_something_but_weak_food()
    {
        var all = new[] { Leek, Parsnip, CaveFish, Egg, MakiRoll, new ItemFacts(ItemKind.ArtisanGood, -26, false, false, false),
            new ItemFacts(ItemKind.MonsterLoot, -28, false, false, false) };
        foreach (Theme theme in System.Enum.GetValues<Theme>())
        {
            (string bonus, string drawback) = ThemeModifiers.For(theme);
            Assert.True(all.Any(ModifierReach.For(bonus).Bears), bonus);
            ModifierReach hurt = ModifierReach.For(drawback);
            Assert.Equal(drawback != "cooked_food_weak", all.Any(hurt.Bears) || hurt.Vault);
        }
    }

    /// <summary>The item's own route decides, not the theme it shares: doubled animal products help
    /// an egg and not a dish; the closed mine hurts a mine-only fish, ore found elsewhere too, and monster drops.</summary>
    [Theory]
    [InlineData("animal_double_product", new[] { false, false, false, true, false, false, false })]
    [InlineData("crop_growth_down", new[] { false, true, false, false, false, false, false })]
    [InlineData("mines_closed", new[] { false, false, true, false, false, true, true })]
    [InlineData("fish_bite_up", new[] { false, false, true, false, false, false, false })]
    [InlineData("forage_yield_up", new[] { true, false, false, false, false, false, false })]
    public void A_modifier_bears_on_the_items_whose_route_it_changes(string id, bool[] expected)
    {
        ModifierReach reach = ModifierReach.For(id);
        Assert.Equal(expected, new[] { Leek, Parsnip, CaveFish, Egg, MakiRoll, CopperOre, Slime }.Select(reach.Bears));
    }

    [Fact]
    public void Halved_sell_prices_bear_on_the_vault_only()
    {
        ModifierReach reach = ModifierReach.For("all_sell_prices_down");
        Assert.True(reach.Vault);
        Assert.False(reach.BearsOnItems);
    }
}

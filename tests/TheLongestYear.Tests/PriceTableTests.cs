using System.Collections.Generic;
using System.Linq;
using TheLongestYear.Core;
using Xunit;

namespace TheLongestYear.Tests;

/// <summary>The player's price file (Jeff, 2026-12-21): only the prices the player changed, each one the
/// Normal price, with the difficulty price factor still applied. Every test passes its table in, so the
/// table in use by the rest of the suite is never touched.</summary>
public class PriceTableTests
{
    private const double Normal = 1.0;
    private const double Dearer = 1.5;

    private static PriceTable Table(params (string Key, long Price)[] rows)
        => PriceTable.From(rows.Select(r => new KeyValuePair<string, long>(r.Key, r.Price)), out _);

    [Fact]
    public void A_price_the_player_set_replaces_the_normal_one_and_the_difficulty_factor_still_scales_it()
    {
        UpgradeDefinition coop = UpgradeCatalog.TryGet("keep_coop")!;
        PriceTable table = Table(("keep_coop", 300));

        Assert.Equal(300, UpgradePricing.EffectiveCost(coop, Normal, state: null!, table));
        Assert.Equal(450, UpgradePricing.EffectiveCost(coop, Dearer, state: null!, table));
        Assert.Equal(coop.Cost, UpgradePricing.EffectiveCost(coop, Normal, state: null!, PriceTable.Empty));
    }

    [Fact]
    public void A_gift_priced_in_the_file_climbs_from_that_price_and_the_other_gifts_are_untouched()
    {
        var state = new MetaState();
        state.OwnedUpgrades.Add(GiftLadder.KeepMinecartsId);
        UpgradeDefinition greenhouse = UpgradeCatalog.TryGet(GiftLadder.KeepGreenhouseId)!;
        UpgradeDefinition bridge = UpgradeCatalog.TryGet(GiftLadder.KeepQuarryBridgeId)!;
        PriceTable table = Table((GiftLadder.KeepGreenhouseId, 400));

        Assert.Equal(800, UpgradePricing.EffectiveCost(greenhouse, Normal, state, table));
        Assert.Equal(GiftLadder.CostFor(state), UpgradePricing.EffectiveCost(bridge, Normal, state, table));
    }

    [Fact]
    public void A_boost_takes_its_price_from_the_file_and_a_ring_power_still_climbs_from_it()
    {
        var run = new RunState();
        var ctx = new BoostContext(1, false, new[] { 0, 0, 0, 0, 0 }, 0, Skill: 0);
        PriceTable table = Table(("boost_rain_dance", 5), ("boost_residual_luminance", 100));

        Assert.Equal(5, BoostPricing.CostOf(BoostCatalog.Get(BoostId.RainDance), run, ctx, table));
        Assert.Equal(RingPowers.Cost(100, RingPowers.BoughtThisLoop(run)),
            BoostPricing.CostOf(BoostCatalog.Get(BoostId.ResidualLuminance), run, ctx, table));
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(2, 80)]
    public void The_reroll_price_starts_from_the_file_and_doubles_as_before(int rerollsSoFar, long expected)
        => Assert.Equal(expected, RerollPricing.CostOf(RerollMode.CostsJp, rerollsSoFar, Table((PriceKeys.Reroll, 20))));

    [Fact]
    public void A_huge_reroll_price_stops_at_the_cap_and_never_overflows()
        => Assert.Equal(RerollPricing.MaxCost,
            RerollPricing.CostOf(RerollMode.CostsJp, 40, Table((PriceKeys.Reroll, PriceTable.MaxPrice))));

    [Fact]
    public void Each_banish_step_is_priced_on_its_own()
    {
        PriceTable table = Table((PriceKeys.Banish(2), 10));

        Assert.Equal(BanishLadder.Costs[0], BanishLadder.CostFor(0, Normal, table));
        Assert.Equal(10, BanishLadder.CostFor(1, Normal, table));
        Assert.Equal(15, BanishLadder.CostFor(1, Dearer, table));
    }

    [Fact]
    public void A_price_below_zero_or_past_the_cap_is_refused_and_named_and_zero_is_free()
    {
        PriceTable table = PriceTable.From(new Dictionary<string, long>
        {
            ["keep_coop"] = -5,
            ["keep_barn"] = PriceTable.MaxPrice + 1,
            ["keep_silo"] = 0,
        }, out IReadOnlyList<string> refused);

        Assert.Equal(new[] { "keep_barn", "keep_coop" }, refused.OrderBy(k => k));
        Assert.False(table.Has("keep_coop"));
        Assert.Equal(0, table.BaseFor("keep_silo", 100));
    }

    [Fact]
    public void The_file_is_read_with_comments_and_anything_that_is_not_a_whole_number_is_refused()
    {
        const string text = "{ // my prices\n \"keep_coop\": 300, \"keep_barn\": \"cheap\", \"keep_silo\": 1.5, \"reroll\": 20, }";

        PriceTable table = PriceTable.Parse(text, out IReadOnlyList<string> refused, out string? error);

        Assert.Null(error);
        Assert.Equal(300, table.BaseFor("keep_coop", 0));
        Assert.Equal(2, table.Count);
        Assert.Equal(new[] { "keep_barn", "keep_silo" }, refused.OrderBy(k => k));
    }

    [Theory]
    [InlineData("{ \"keep_coop\": 300")]
    [InlineData("[300]")]
    [InlineData("")]
    public void A_file_that_cannot_be_read_changes_no_price_and_says_why(string text)
    {
        PriceTable table = PriceTable.Parse(text, out _, out string? error);

        Assert.Same(PriceTable.Empty, table);
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void A_key_that_names_nothing_sold_is_reported_and_a_real_one_is_not()
    {
        PriceTable table = Table(("keep_coop", 300), ("keep_cooop", 300), (PriceKeys.Reroll, 20));

        Assert.Equal(new[] { "keep_cooop" }, table.UnknownKeys(PriceKeys.Reference().Select(r => r.Key)));
    }

    [Fact]
    public void The_reference_list_names_every_row_once_with_its_normal_price_and_leaves_out_computed_boosts()
    {
        IReadOnlyList<PriceReferenceRow> rows = PriceKeys.Reference();

        Assert.Equal(rows.Count, rows.Select(r => r.Key).Distinct().Count());
        Assert.Contains(rows, r => r.Key == "keep_coop" && r.NormalPrice == UpgradeCatalog.TryGet("keep_coop")!.Cost);
        Assert.Contains(rows, r => r.Key == PriceKeys.Reroll && r.NormalPrice == RerollPricing.BaseCost);
        Assert.Contains(rows, r => r.Key == PriceKeys.Banish(BanishLadder.Costs.Count) && r.NormalPrice == BanishLadder.Costs[^1]);
        Assert.Contains(rows, r => r.Key == "boost_rain_dance");
        Assert.DoesNotContain(rows, r => r.Key == "boost_crash_course" || r.Key == "boost_elevator_pass");
        Assert.All(UpgradeCatalog.All, u => Assert.Contains(rows, r => r.Key == u.Id));
    }
}

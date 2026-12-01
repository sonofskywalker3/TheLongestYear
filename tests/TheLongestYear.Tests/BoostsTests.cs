using System.Collections.Generic;
using System.Linq;
using TheLongestYear.Core;
using Xunit;

namespace TheLongestYear.Tests;

public class BoostsTests
{
    private static MetaState Meta(long jp = 1000) => new() { JunimoPoints = jp };

    [Fact]
    public void Catalog_has_the_roster_in_spec_order_with_spec_prices()
    {
        string[] ids = BoostCatalog.All.Select(b => b.Id.ToString()).ToArray();
        Assert.Equal(new[]
        {
            "RainDance", "StormCall", "FortunesFavor", "SecondWind",
            "Overgrowth", "FeedingFrenzy", "GrowthSpurt", "RichVeins", "Windfall", "DoubleTrouble", "FullSteam", "DoubleYolk", "QuickFeet", "YearTwoSeeds",
            "SpringReturns", "SummerReturns", "FallReturns",
            "Haggler", "FastFriends", "IronLungs", "SneakPeek",
            "CrashCourse", "ElevatorPass",
            "ResidualLuminance", "ResidualMagnetism", "ResidualFortune", "ResidualCharm",
            "ResidualForce", "ResidualGuard", "ResidualFocus", "ResidualEdge", "ResidualHaste", "ResidualFury",
            "ResidualShell", "ResidualWard", "ResidualValor", "ResidualThirst", "ResidualSavagery", "ResidualBlast",
            "ResidualGrace", "ResidualResolve", "ResidualThorns",
        }, ids);
        Assert.Equal(25, BoostCatalog.Get(BoostId.RainDance).Cost);
        Assert.Equal(150, BoostCatalog.Get(BoostId.FastFriends).Cost);
        Assert.Equal("forage_yield_up", BoostCatalog.Get(BoostId.Overgrowth).ModifierId);
        Assert.Equal(BoostDuration.Loop, BoostCatalog.Get(BoostId.ElevatorPass).Duration);
        Assert.Equal(new[]
        {
            "517:200", "519:200", "859:300", "520:400",
            "529:150", "530:150", "531:150", "532:150", "533:150", "534:150",
            "810:200", "887:200", "521:250", "522:250", "523:250", "811:250",
            "524:250", "525:200", "839:250",
        }, RingPowers.All.Select(b => $"{b.RingId}:{b.Cost}"));
        Assert.All(RingPowers.All, b => Assert.Equal(BoostDuration.Loop, b.Duration));
    }

    [Theory]
    [InlineData(BoostDuration.Instant, 10, 11)]
    [InlineData(BoostDuration.Week, 10, 14)]
    [InlineData(BoostDuration.Season, 10, 28)]
    [InlineData(BoostDuration.Loop, 10, 112)]
    public void Expiry_by_duration_class(BoostDuration d, int day, int expected)
        => Assert.Equal(expected, BoostExpiry.LastDayFor(d, day));

    [Fact]
    public void Second_wind_expires_the_same_day()
    {
        var run = new RunState();
        Assert.Equal(BoostPurchase.Result.Success, BoostPurchase.TryBuy(Meta(), run, BoostId.SecondWind, BoostContext.Simple(5)));
        Assert.Equal(5, run.ActiveBoosts.Single().ExpiresAfterDay);
    }

    [Fact]
    public void Buying_a_week_row_spends_jp_and_is_active_through_the_week()
    {
        var meta = Meta(100); var run = new RunState();
        Assert.Equal(BoostPurchase.Result.Success, BoostPurchase.TryBuy(meta, run, BoostId.Overgrowth, BoostContext.Simple(9)));
        Assert.Equal(50, meta.JunimoPoints);
        Assert.True(BoostState.IsActive(run, BoostId.Overgrowth, 14));
        Assert.False(BoostState.IsActive(run, BoostId.Overgrowth, 15));
        Assert.Equal(BoostPurchase.Result.AlreadyActive, BoostPurchase.TryBuy(meta, run, BoostId.Overgrowth, BoostContext.Simple(10)));
        Assert.Equal(BoostPurchase.Result.Success, BoostPurchase.TryBuy(meta, run, BoostId.Overgrowth, BoostContext.Simple(15)));
    }

    [Fact]
    public void A_reuse_row_collides_with_another_boost_on_the_same_modifier_only()
    {
        var run = new RunState();
        Assert.Equal(BoostPurchase.Result.Success, BoostPurchase.TryBuy(Meta(), run, BoostId.Windfall, BoostContext.Simple(3)));
        // Windfall binds all_drops_up; Rich Veins binds mine_drops_up: no collision.
        Assert.Equal(BoostPurchase.Result.Success, BoostPurchase.TryBuy(Meta(), run, BoostId.RichVeins, BoostContext.Simple(3)));
        Assert.Equal(new[] { "all_drops_up", "mine_drops_up" }, BoostState.ActiveModifierIds(run, 3).OrderBy(s => s));
    }

    [Fact]
    public void Not_enough_jp_is_reported_and_spends_nothing()
    {
        var meta = Meta(10); var run = new RunState();
        Assert.Equal(BoostPurchase.Result.NotEnoughJp, BoostPurchase.TryBuy(meta, run, BoostId.Windfall, BoostContext.Simple(1)));
        Assert.Equal(10, meta.JunimoPoints);
        Assert.Empty(run.ActiveBoosts);
    }

    [Fact]
    public void Storm_call_refuses_in_winter_and_weather_rows_before_a_festival()
    {
        var run = new RunState();
        Assert.Equal(BoostPurchase.Result.NotAvailable, BoostPurchase.TryBuy(Meta(), run, BoostId.StormCall, BoostContext.Simple(90)));   // Winter
        var festival = new BoostContext(12, TomorrowIsFestival: true, new[] { 0, 0, 0, 0, 0 }, 0);
        Assert.Equal(BoostPurchase.Result.NotAvailable, BoostPurchase.TryBuy(Meta(), run, BoostId.StormCall, festival));
        Assert.Equal(BoostPurchase.Result.Success, BoostPurchase.TryBuy(Meta(), run, BoostId.RainDance, BoostContext.Simple(12)));
        Assert.Equal(13, run.WeatherOverrideDay);
        Assert.Equal("Rain", run.WeatherOverride);
    }

    /// <summary>Green rain is never overwritten (vanilla turns the written weather into green
    /// rain, and TLY keeps it), so a weather buy the day before would spend JP for nothing.</summary>
    [Theory]
    [InlineData(BoostId.RainDance)]
    [InlineData(BoostId.StormCall)]
    public void Weather_rows_refuse_the_day_before_green_rain(BoostId id)
    {
        var run = new RunState();
        var meta = Meta();
        long before = meta.JunimoPoints;
        var greenRainEve = new BoostContext(33, TomorrowIsFestival: false, new[] { 0, 0, 0, 0, 0 }, 0, TomorrowIsGreenRain: true);
        Assert.Equal(BoostPurchase.Result.NotAvailable, BoostPurchase.TryBuy(meta, run, id, greenRainEve));
        Assert.Equal(before, meta.JunimoPoints);
        Assert.Null(run.WeatherOverride);
    }

    /// <summary>Jeff, 2026-09-24: Rain Dance works in Winter, so a past season's rain fish is a JP
    /// cost under a *Returns boost rather than a wall.</summary>
    [Fact]
    public void Rain_dance_can_be_bought_in_winter()
    {
        var run = new RunState();
        Assert.Equal(BoostPurchase.Result.Success, BoostPurchase.TryBuy(Meta(), run, BoostId.RainDance, BoostContext.Simple(90)));
        Assert.Equal("Rain", run.WeatherOverride);
    }

    [Fact]
    public void Storm_call_after_rain_dance_replaces_the_override_and_expires_the_first_entry()
    {
        var run = new RunState();
        BoostPurchase.TryBuy(Meta(), run, BoostId.RainDance, BoostContext.Simple(12));
        Assert.Equal(BoostPurchase.Result.Success, BoostPurchase.TryBuy(Meta(), run, BoostId.StormCall, BoostContext.Simple(12)));
        Assert.Equal("Storm", run.WeatherOverride);
        Assert.Single(run.ActiveBoosts, b => b.IsActiveOn(13));
        Assert.Equal(BoostPurchase.Result.AlreadyActive, BoostPurchase.TryBuy(Meta(), run, BoostId.StormCall, BoostContext.Simple(12)));
    }

    [Fact]
    public void Weather_rows_refuse_on_day_28_because_vanilla_forces_sun_on_day_1()
    {
        Assert.Equal(BoostPurchase.Result.NotAvailable, BoostPurchase.TryBuy(Meta(), new RunState(), BoostId.RainDance, BoostContext.Simple(28)));
        Assert.Equal(BoostPurchase.Result.Success, BoostPurchase.TryBuy(Meta(), new RunState(), BoostId.RainDance, BoostContext.Simple(27)));
    }

    [Fact]
    public void Fortunes_favor_can_be_rebought_on_its_payout_day_for_the_next_one()
    {
        var run = new RunState();
        Assert.Equal(BoostPurchase.Result.Success, BoostPurchase.TryBuy(Meta(), run, BoostId.FortunesFavor, BoostContext.Simple(10)));
        Assert.Equal(BoostPurchase.Result.AlreadyActive, BoostPurchase.TryBuy(Meta(), run, BoostId.FortunesFavor, BoostContext.Simple(10)));
        Assert.Equal(BoostPurchase.Result.Success, BoostPurchase.TryBuy(Meta(), run, BoostId.FortunesFavor, BoostContext.Simple(11)));
        Assert.True(BoostState.IsActive(run, BoostId.FortunesFavor, 12));
    }

    [Fact]
    public void Year_two_seeds_cannot_be_bought_in_winter()
        => Assert.Equal(BoostPurchase.Result.NotAvailable,
            BoostPurchase.TryBuy(Meta(), new RunState(), BoostId.YearTwoSeeds, BoostContext.Simple(100)));

    /// <summary>Fall Mixed Seeds already grow Artichoke 25% of the time (Jeff, 2026-09-24).</summary>
    [Fact]
    public void Year_two_seeds_cannot_be_bought_in_fall()
        => Assert.Equal(BoostPurchase.Result.NotAvailable,
            BoostPurchase.TryBuy(Meta(), new RunState(), BoostId.YearTwoSeeds, BoostContext.Simple(60)));

    [Fact]
    public void Prune_drops_only_entries_that_ended_before_today()
    {
        var run = new RunState();
        BoostPurchase.TryBuy(Meta(), run, BoostId.Overgrowth, BoostContext.Simple(3));   // through day 7
        BoostPurchase.TryBuy(Meta(), run, BoostId.Haggler, BoostContext.Simple(3));      // through day 28
        Assert.Equal(0, BoostState.Prune(run, 7));
        Assert.Equal(1, BoostState.Prune(run, 8));
        Assert.Equal("Haggler", run.ActiveBoosts.Single().Id);
    }

    [Fact]
    public void Legacy_flags_migrate_once_into_the_list()
    {
        var run = new RunState { YearTwoSeedsWeek = 2, SneakPeekSeason = 0 };
        BoostState.MigrateLegacy(run, dayOfYear: 10);
        Assert.True(BoostState.YearTwoSeedsActive(run, 10));
        Assert.False(BoostState.YearTwoSeedsActive(run, 15));
        Assert.True(BoostState.SneakPeekActive(run, 28));
        Assert.False(BoostState.SneakPeekActive(run, 29));
        Assert.Equal(-1, run.YearTwoSeedsWeek);
        Assert.Equal(-1, run.SneakPeekSeason);
    }

    [Fact]
    public void A_new_run_clears_everything()
    {
        var run = new RunState();
        BoostPurchase.TryBuy(Meta(), run, BoostId.Haggler, BoostContext.Simple(3));
        BoostPurchase.TryBuy(Meta(), run, BoostId.RainDance, BoostContext.Simple(3));
        run.ActiveBoosts.Add(new ActiveBoost { Id = nameof(BoostId.ResidualFury), BoughtDay = 3, ExpiresAfterDay = 112 });
        Assert.Equal(1, RingPowers.BoughtThisLoop(run));
        run.BeginNewRun(1);
        Assert.Empty(run.ActiveBoosts);
        Assert.Equal(0, RingPowers.BoughtThisLoop(run));
        Assert.Equal(0, run.SkillLevelsBoughtTotal);
        Assert.Equal(-1, run.WeatherOverrideDay);
    }

    [Fact]
    public void StateOf_agrees_with_TryBuy_and_mutates_nothing()
    {
        var meta = Meta(100); var run = new RunState(); var ctx = BoostContext.Simple(3);
        Assert.Equal(BoostPurchase.Result.Success, BoostPurchase.StateOf(meta, run, BoostId.RichVeins, ctx));
        Assert.Equal(100, meta.JunimoPoints);
        Assert.Empty(run.ActiveBoosts);
    }

    [Fact]
    public void Run_state_with_boosts_round_trips_through_json()
    {
        var run = new RunState();
        BoostPurchase.TryBuy(Meta(), run, BoostId.IronLungs, BoostContext.Simple(40));
        string json = System.Text.Json.JsonSerializer.Serialize(run);
        RunState back = System.Text.Json.JsonSerializer.Deserialize<RunState>(json)!;
        Assert.Equal(56, back.ActiveBoosts.Single().ExpiresAfterDay);
        Assert.Empty(System.Text.Json.JsonSerializer.Deserialize<RunState>("{}")!.ActiveBoosts);
    }

    [Theory]
    [InlineData(Season.Spring, "476")]
    [InlineData(Season.Summer, "485")]
    [InlineData(Season.Fall, null)]
    [InlineData(Season.Winter, null)]
    public void Seed_per_season(Season season, string? expected) => Assert.Equal(expected, YearTwoSeeds.SeedIdFor(season));

    [Fact]
    public void Ring_owned_this_loop_is_locked_until_the_next()
    {
        var meta = new MetaState { CompletedResets = 2 };
        Assert.True(RingPowers.Record(meta, "(O)517"));
        Assert.False(RingPowers.IsUnlocked(meta, "517"));
        meta.CompletedResets = 3;
        Assert.False(RingPowers.Record(meta, "517"));   // the first loop is kept
        Assert.Equal(2, meta.RingsFirstOwnedLoop["517"]);
        Assert.True(RingPowers.IsUnlocked(meta, "517"));
    }

    /// <summary>Small Glow, the combined rings and anything else without a power leave no record.</summary>
    [Theory]
    [InlineData("516")]
    [InlineData("(O)888")]
    [InlineData("(O)72")]
    public void Rings_without_a_power_are_not_recorded(string itemId)
    {
        var meta = new MetaState();
        Assert.False(RingPowers.Record(meta, itemId));
        Assert.Empty(meta.RingsFirstOwnedLoop);
    }

    [Theory]
    [InlineData("517", new[] { "888" }, true)]
    [InlineData("517", new[] { "880", "517", "534" }, true)]   // inside a combined ring
    [InlineData("519", new[] { "527" }, true)]
    [InlineData("517", new[] { "516" }, false)]                // Small Glow stacks
    [InlineData("519", new[] { "518" }, false)]                // Small Magnet stacks
    [InlineData("534", new[] { "527" }, false)]                // Iridium Band's attack stacks with Fury
    [InlineData("534", new[] { "534" }, true)]
    [InlineData("534", new string[0], false)]
    public void A_power_is_covered_by_a_worn_ring_with_the_same_effect(string power, string[] worn, bool covered)
        => Assert.Equal(covered, RingPowers.IsCovered(power, worn));

    [Fact]
    public void A_ring_power_is_sold_only_after_its_ring_was_owned_in_an_earlier_loop()
    {
        var meta = new MetaState { JunimoPoints = 1000, CompletedResets = 1 };
        var run = new RunState();
        Assert.Equal(BoostPurchase.Result.NotAvailable, BoostPurchase.TryBuy(meta, run, BoostId.ResidualFury, BoostContext.Simple(5)));
        Assert.Equal(1000, meta.JunimoPoints);
        meta.RingsFirstOwnedLoop["534"] = 0;
        Assert.Equal(BoostPurchase.Result.Success, BoostPurchase.TryBuy(meta, run, BoostId.ResidualFury, BoostContext.Simple(5)));
        Assert.Equal(850, meta.JunimoPoints);
        Assert.Equal(112, run.ActiveBoosts.Single().ExpiresAfterDay);
        Assert.Equal(BoostPurchase.Result.AlreadyActive, BoostPurchase.StateOf(meta, run, BoostId.ResidualFury, BoostContext.Simple(6)));
    }
}

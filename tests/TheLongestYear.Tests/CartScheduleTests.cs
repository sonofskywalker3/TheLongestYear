using System;
using System.Collections.Generic;
using System.Linq;
using TheLongestYear.Core;
using Xunit;

namespace TheLongestYear.Tests;

public class CartScheduleTests
{
    [Fact]
    public void Vanilla_days_are_friday_and_sunday()
        => Assert.Equal(new[] { 5, 7 }, CartSchedule.VanillaDaysInWeek(1));

    /// <summary>A rolled week has exactly two different cart days, inside the week and never on a festival,
    /// not the same two every week; with fewer free days it has as many as there are.</summary>
    [Fact]
    public void A_rolled_week_has_exactly_two_days_that_change_from_week_to_week()
    {
        IReadOnlyCollection<int> blocked = CartSchedule.BlockedDays(0);
        var seen = new HashSet<string>();
        for (int seed = 0; seed < 300; seed++)
        {
            IReadOnlyList<int> days = CartSchedule.RolledDaysInWeek(seed, 2, 8, blocked, hikeTrail: false);
            Assert.Equal(2, days.Distinct().Count());
            Assert.Equal(2, days.Count);
            Assert.All(days, d => Assert.InRange(d, 8, 14));
            Assert.DoesNotContain(days, d => blocked.Contains(d));
            Assert.Equal(days, CartSchedule.RolledDaysInWeek(seed, 2, 8, blocked, hikeTrail: false));
            seen.Add(string.Join(",", days));
        }
        Assert.True(seen.Count > 5);
        Assert.Equal(new[] { 12 }, CartSchedule.RolledDaysInWeek(1, 2, 8, new[] { 8, 9, 10, 11, 13, 14 }, hikeTrail: false));
        Assert.Empty(CartSchedule.RolledDaysInWeek(1, 2, 8, Enumerable.Range(8, 7).ToList(), hikeTrail: false));
    }

    [Fact]
    public void Off_gives_vanilla_days()
        => Assert.Equal(new[] { 12, 14 }, CartSchedule.ForWeek(new RunState(), 0, 10, random: false));

    [Fact]
    public void A_rolled_week_is_stored_and_reused()
    {
        var run = new RunState();
        var first = CartSchedule.ForWeek(run, 1, 10, random: true);
        Assert.Equal(6, run.CartDaysWeek);
        run.CartDays = new List<int> { 20 };
        Assert.Equal(new[] { 20 }, CartSchedule.ForWeek(run, 1, 10, random: true));
        Assert.NotNull(first);
    }

    [Fact]
    public void Two_calls_on_one_date_agree_and_store_under_the_dates_own_week()
    {
        var run = new RunState { Seed = 77, DayOfMonth = 1 }; // WeekOfYear lags: must be ignored
        var a = CartSchedule.ForWeek(run, 2, 22, random: true).ToList();
        var b = CartSchedule.ForWeek(run, 2, 22, random: true).ToList();
        Assert.Equal(a, b);
        Assert.Equal(Calendar.WeekOfYear(2, 22), run.CartDaysWeek);
        Assert.All(a, d => Assert.InRange(d, 22, 28));
    }

    [Fact]
    public void Night_market_and_desert_festival_are_blocked()
    {
        Assert.Contains(15, CartSchedule.BlockedDays(3));
        Assert.Contains(16, CartSchedule.BlockedDays(0));
    }

    /// <summary>With Ridgeside's Hike Trail cart, every week's Wednesday is a cart day beside the week's own;
    /// without it nothing changes.</summary>
    [Theory]
    [InlineData(1, 3)]
    [InlineData(8, 10)]
    [InlineData(22, 24)]
    public void The_hike_trail_cart_adds_the_weeks_wednesday(int weekStart, int wednesday)
    {
        IReadOnlyList<int> own = CartSchedule.VanillaDaysInWeek(weekStart);
        Assert.DoesNotContain(wednesday, own);
        IReadOnlyList<int> with = CartSchedule.WithHikeTrailCart(own, weekStart, hikeTrailCart: true);
        Assert.Equal(own.Count + 1, with.Count);
        Assert.Contains(wednesday, with);
        Assert.Equal(with.OrderBy(d => d), with);
        Assert.Same(own, CartSchedule.WithHikeTrailCart(own, weekStart, hikeTrailCart: false));
        Assert.Same(with, CartSchedule.WithHikeTrailCart(with, weekStart, hikeTrailCart: true));
    }

    /// <summary>With a second place to stand, a rolled week has exactly three different cart days, none on a
    /// festival, and each day has a place that the same seed, week and day always give again. A week with
    /// fewer than three free days has as many as there are.</summary>
    [Fact]
    public void With_the_hike_trail_a_week_rolls_exactly_three_days_each_with_a_place()
    {
        var places = new HashSet<int>();
        IReadOnlyCollection<int> blocked = CartSchedule.BlockedDays(1);
        for (int seed = 0; seed < 400; seed++)
        {
            var run = new RunState { Seed = seed };
            IReadOnlyList<int> days = CartSchedule.ForWeek(run, 1, 10, random: true, hikeTrail: true);
            Assert.Equal(3, days.Distinct().Count());
            Assert.Equal(3, days.Count);
            Assert.All(days, d => Assert.InRange(d, 8, 14));
            Assert.DoesNotContain(days, d => blocked.Contains(d));
            Assert.Equal(days.OrderBy(d => d), days);
            Assert.Equal(days.Count, run.CartPlaces.Count);
            foreach (int day in days)
            {
                Assert.Equal(CartSchedule.PlaceFor(seed, run.CartDaysWeek, day), CartSchedule.PlaceOn(run, day));
                places.Add(CartSchedule.PlaceOn(run, day));
            }
        }
        Assert.Equal(new[] { 9, 12 }, CartSchedule.RolledDaysInWeek(5, 2, 8, new[] { 8, 10, 11, 13, 14 }, hikeTrail: true));
        Assert.Equal(new[] { CartSchedule.ForestPlace, CartSchedule.HikeTrailPlace }, places.OrderBy(p => p));
    }

    /// <summary>A day counts as a Hike Trail cart visit when the cart was rolled there, or, with nothing
    /// rolled, on Ridgeside's own Wednesday; a Wednesday rolled elsewhere does not count.</summary>
    [Theory]
    [InlineData(true, true, 5, true)]
    [InlineData(true, false, 3, false)]
    [InlineData(false, false, 3, true)]
    [InlineData(false, false, 24, true)]
    [InlineData(false, false, 5, false)]
    public void A_hike_trail_day_is_the_rolled_place_or_the_fixed_wednesday(bool placesRolled, bool rolledHere, int day, bool expected)
        => Assert.Equal(expected, CartSchedule.HikeTrailCartToday(placesRolled, rolledHere, day));

    /// <summary>A week rolled before the second place existed keeps its days, all in the Forest: the cart is
    /// not moved in the middle of a week. A day with no cart is the Forest's too.</summary>
    [Fact]
    public void A_stored_week_keeps_its_days_and_stays_in_the_forest()
    {
        var run = new RunState { Seed = 12 };
        List<int> before = CartSchedule.ForWeek(run, 1, 10, random: true).ToList();
        Assert.Empty(run.CartPlaces);
        Assert.All(before, day => Assert.Equal(CartSchedule.ForestPlace, CartSchedule.PlaceOn(run, day)));

        Assert.Equal(before, CartSchedule.ForWeek(run, 1, 10, random: true, hikeTrail: true));
        Assert.All(before, day => Assert.Equal(CartSchedule.ForestPlace, CartSchedule.PlaceOn(run, day)));
        Assert.Equal(CartSchedule.ForestPlace, CartSchedule.PlaceOn(run, 99));

        run.BeginNewRun(seed: 3);
        Assert.Empty(run.CartPlaces);
    }

    /// <summary>What the Hike Trail's corner must show over what Ridgeside draws there itself: on a rolled day
    /// that is not Wednesday the open cart, then the shut one from 20:00 as Ridgeside's own goes; on a
    /// Wednesday that was not rolled no cart at all, day or night; and nothing to change on a rolled
    /// Wednesday or on any other day. The grass is cleared under the cart's two front rows only.</summary>
    [Theory]
    [InlineData(true, 5, 900, CartSchedule.HikeTrailTiles.Cart)]
    [InlineData(true, 5, 1950, CartSchedule.HikeTrailTiles.Cart)]
    [InlineData(true, 5, 2000, CartSchedule.HikeTrailTiles.Closed)]
    [InlineData(true, 3, 900, CartSchedule.HikeTrailTiles.Leave)]
    [InlineData(true, 3, 2100, CartSchedule.HikeTrailTiles.Leave)]
    [InlineData(false, 3, 900, CartSchedule.HikeTrailTiles.Bare)]
    [InlineData(false, 10, 1950, CartSchedule.HikeTrailTiles.Bare)]
    [InlineData(false, 10, 2000, CartSchedule.HikeTrailTiles.Bare)]
    [InlineData(false, 5, 900, CartSchedule.HikeTrailTiles.Leave)]
    public void The_hike_trail_corner_shows_the_cart_only_on_its_rolled_days(bool rolledHere, int day, int time, CartSchedule.HikeTrailTiles expected)
    {
        Assert.Equal(expected, CartSchedule.HikeTrailTilesFor(rolledHere, day, time));
        Assert.True(CartSchedule.IsUnderHikeTrailCart(48, 23) && CartSchedule.IsUnderHikeTrailCart(56, 24));
        Assert.False(CartSchedule.IsUnderHikeTrailCart(47, 23) || CartSchedule.IsUnderHikeTrailCart(50, 22) || CartSchedule.IsUnderHikeTrailCart(50, 25));
    }
}

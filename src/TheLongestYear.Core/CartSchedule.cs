using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core;

/// <summary>
/// Which days the Traveling Cart is in town. Vanilla is <c>dayOfMonth % 7 % 5 == 0</c> (Fri and
/// Sun). With Random Cart Days each day of a week rolls independently, festivals are skipped,
/// and a week never comes up empty unless every day in it is a festival.
/// </summary>
public static class CartSchedule
{
    private const int Salt = 0x4A2D;
    private const int DaysPerWeek = 7;
    private const int VisitChanceOutOf = 7;
    private const int VisitChanceHits = 2;
    private const int SeedMultiplier = 31;
    private const int WeekMultiplier = 7919;
    private const int VanillaMod = 7;
    private const int VanillaModSecond = 5;
    private const int PassiveFestivalFirstDay = 15;
    private const int PassiveFestivalLastDay = 17;
    private const int SpringIndex = 0;
    private const int WinterIndex = 3;

    /// <summary>First day (1, 8, 15 or 22) of the week containing <paramref name="dayOfMonth"/>.</summary>
    /// <summary>Wednesday's offset from a week's first day (Monday).</summary>
    private const int WednesdayOffset = 2;

    /// <summary>A week's cart days with the Wednesday added on which Ridgeside Village opens the Traveling
    /// Cart on its Hike Trail, 6:00 to 19:50, every week of the year (Jeff, 2026-11-28: "count it as a
    /// day"). The cart's days in the Forest are not changed by it.</summary>
    public static IReadOnlyList<int> WithHikeTrailCart(IReadOnlyList<int> days, int weekStartDay, bool hikeTrailCart)
    {
        int wednesday = weekStartDay + WednesdayOffset;
        if (!hikeTrailCart || days.Contains(wednesday)) return days;
        var all = new List<int>(days) { wednesday };
        all.Sort();
        return all;
    }

    /// <summary>The cart stands in the Forest, where the game puts it.</summary>
    public const int ForestPlace = 0;

    /// <summary>The cart stands on Ridgeside Village's Hike Trail, where that mod puts it on Wednesdays.</summary>
    public const int HikeTrailPlace = 1;

    private const int PlaceCount = 2;
    private const int PlaceSalt = 0x51C7;
    private const int DayMultiplier = 104729;
    private const int HikeTrailVisitChanceHits = 3;
    private const int WednesdayDayOfWeek = 3;

    /// <summary>The time the cart leaves the Hike Trail, as Ridgeside's own Wednesday cart does.</summary>
    public const int HikeTrailClosingTime = 2000;

    /// <summary>How many days in seven a rolled week gives the cart: two, or three when it has two places
    /// to stand (Jeff, 2026-11-28: with Ridgeside "randomize all 3 cart days and locations").</summary>
    public static int HitsFor(bool hikeTrail) => hikeTrail ? HikeTrailVisitChanceHits : VisitChanceHits;

    /// <summary>The place rolled for a cart day: the same answer for the same seed, week and day.</summary>
    public static int PlaceFor(int seed, int weekOfYear, int dayOfMonth)
        => new Random(unchecked(seed * SeedMultiplier + weekOfYear * WeekMultiplier + dayOfMonth * DayMultiplier) ^ PlaceSalt)
            .Next(PlaceCount);

    /// <summary>Where the cart stands on a day of the stored week: the Forest unless a place was rolled.</summary>
    public static int PlaceOn(RunState run, int dayOfMonth)
    {
        int index = run?.CartDays?.IndexOf(dayOfMonth) ?? -1;
        return index >= 0 && run!.CartPlaces != null && index < run.CartPlaces.Count && run.CartPlaces[index] == HikeTrailPlace
            ? HikeTrailPlace
            : ForestPlace;
    }

    public static bool IsWednesday(int dayOfMonth) => dayOfMonth % DaysPerWeek == WednesdayDayOfWeek;

    /// <summary>What the Hike Trail's cart corner must show against what Ridgeside itself puts there
    /// (its cart every Wednesday until <see cref="HikeTrailClosingTime"/>, nothing otherwise).</summary>
    public enum HikeTrailTiles { Leave, Cart, Empty }

    /// <param name="rolledHere">Today's cart was rolled for the Hike Trail.</param>
    public static HikeTrailTiles HikeTrailTilesFor(bool rolledHere, int dayOfMonth, int timeOfDay)
    {
        if (timeOfDay >= HikeTrailClosingTime) return HikeTrailTiles.Leave;   // Ridgeside has cleared it, or never drew it
        bool wednesday = IsWednesday(dayOfMonth);
        if (rolledHere) return wednesday ? HikeTrailTiles.Leave : HikeTrailTiles.Cart;
        return wednesday ? HikeTrailTiles.Empty : HikeTrailTiles.Leave;
    }

    public static int WeekStartOf(int dayOfMonth) => ((dayOfMonth - 1) / DaysPerWeek) * DaysPerWeek + 1;

    public static IReadOnlyList<int> VanillaDaysInWeek(int weekStartDay)
    {
        var days = new List<int>();
        for (int d = weekStartDay; d < weekStartDay + DaysPerWeek; d++)
            if (d % VanillaMod % VanillaModSecond == 0)
                days.Add(d);
        return days;
    }

    public static IReadOnlyList<int> RandomDaysInWeek(int seed, int weekOfYear, int weekStartDay, IReadOnlyCollection<int> blockedDays,
        int hits = VisitChanceHits)
    {
        // One Random drawn in day order; reseeding per day gives near-identical first draws.
        var rng = new Random(unchecked(seed * SeedMultiplier + weekOfYear * WeekMultiplier) ^ Salt);
        var days = new List<int>();
        var open = new List<int>();
        for (int d = weekStartDay; d < weekStartDay + DaysPerWeek; d++)
        {
            bool hit = rng.Next(VisitChanceOutOf) < hits;
            if (blockedDays.Contains(d)) continue;
            open.Add(d);
            if (hit) days.Add(d);
        }
        if (days.Count == 0 && open.Count > 0)
            days.Add(open[rng.Next(open.Count)]);
        days.Sort();
        return days;
    }

    public static IReadOnlyList<int> BlockedDays(int seasonIndex)
    {
        var blocked = new List<int>(WeatherScheduler.FestivalDays(seasonIndex));
        // Desert Festival and Night Market (which keeps its own boat cart).
        if (seasonIndex == SpringIndex || seasonIndex == WinterIndex)
            for (int d = PassiveFestivalFirstDay; d <= PassiveFestivalLastDay; d++)
                blocked.Add(d);
        return blocked;
    }

    /// <summary>The cart days for the week containing the given game date. Week number and start
    /// come from the date itself (never from RunState.WeekOfYear, which lags at day start).</summary>
    /// <param name="hikeTrail">The cart has a second place to stand (Ridgeside Village's Hike Trail): three
    /// days are rolled in place of two, and a place for each. A week whose days were stored without places
    /// keeps them, all in the Forest: the cart is not moved in the middle of a week.</param>
    public static IReadOnlyList<int> ForWeek(RunState run, int seasonIndex, int dayOfMonth, bool random, bool hikeTrail = false)
    {
        int weekStartDay = WeekStartOf(dayOfMonth);
        if (!random) return VanillaDaysInWeek(weekStartDay);
        int weekOfYear = Calendar.WeekOfYear(seasonIndex, dayOfMonth);
        if (run.CartDaysWeek != weekOfYear || run.CartDays == null)
        {
            run.CartDays = RandomDaysInWeek(run.Seed, weekOfYear, weekStartDay, BlockedDays(seasonIndex), HitsFor(hikeTrail)).ToList();
            run.CartDaysWeek = weekOfYear;
            run.CartPlaces = hikeTrail
                ? run.CartDays.Select(day => PlaceFor(run.Seed, weekOfYear, day)).ToList()
                : new List<int>();
        }
        return run.CartDays;
    }
}

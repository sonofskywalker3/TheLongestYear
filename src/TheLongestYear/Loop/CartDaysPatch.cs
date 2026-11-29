using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using StardewValley;
using StardewValley.Locations;
using TheLongestYear.Core;

namespace TheLongestYear.Loop
{
    /// <summary>
    /// Random Cart Days: replaces the vanilla Fri/Sun rule in
    /// <c>Forest.ShouldTravelingMerchantVisitToday</c> with the week's rolled days. Dormant when no
    /// TLY run is active or the week's Randomizer snapshot has the option off. The week always comes
    /// from the game date: vanilla calls this during the night transition, before TLY advances
    /// Run.WeekOfYear.
    /// </summary>
    [HarmonyPatch(typeof(Forest), nameof(Forest.ShouldTravelingMerchantVisitToday))]
    internal static class CartDaysPatch
    {
        internal static Func<RunState> RunProvider;

        /// <summary>Settings for a week of year (RunController.RandomizerForWeekPeek).</summary>
        internal static Func<int, RandomizerSettings> Settings;

        /// <summary>True when the week containing this date has random cart days on.</summary>
        internal static bool RandomOn(int seasonIndex, int dayOfMonth) => RunActivation.IsActive
            && RunProvider != null && Settings != null && RunProvider() != null
            && (Settings(Calendar.WeekOfYear(seasonIndex, dayOfMonth))?.RandomCartDays ?? false);

        /// <summary>True when the cart has a second place to stand: Ridgeside Village's Hike Trail
        /// (set by ModEntry: the mod is installed). Null = no.</summary>
        internal static Func<bool> HikeTrail;

        /// <summary>True when the week containing this date rolls a place for each cart day.</summary>
        internal static bool PlacesOn(int seasonIndex, int dayOfMonth)
            => RandomOn(seasonIndex, dayOfMonth) && HikeTrail?.Invoke() == true;

        /// <summary>Cart days for the week containing the date (stored roll).</summary>
        internal static IReadOnlyList<int> DaysFor(int seasonIndex, int dayOfMonth)
            => CartSchedule.ForWeek(RunProvider(), seasonIndex, dayOfMonth, random: true, hikeTrail: HikeTrail?.Invoke() == true);

        /// <summary>True when the cart's rolled place on this date is the Hike Trail and its tiles can be
        /// had; when they cannot, the day falls back to the Forest.</summary>
        internal static bool AtHikeTrail(int seasonIndex, int dayOfMonth)
            => PlacesOn(seasonIndex, dayOfMonth)
               && DaysFor(seasonIndex, dayOfMonth).Contains(dayOfMonth)
               && CartSchedule.PlaceOn(RunProvider(), dayOfMonth) == CartSchedule.HikeTrailPlace
               && HikeTrailCart.TilesAvailable;

        /// <summary>True when the cart stands on the Hike Trail today, by a roll or on Ridgeside's own
        /// Wednesday; false without Ridgeside or off a run.</summary>
        internal static bool HikeTrailCartToday(int seasonIndex, int dayOfMonth)
        {
            if (!RunActivation.IsActive || HikeTrail?.Invoke() != true) return false;
            bool rolled = PlacesOn(seasonIndex, dayOfMonth);
            return CartSchedule.HikeTrailCartToday(rolled, rolled && AtHikeTrail(seasonIndex, dayOfMonth), dayOfMonth);
        }

        // ReSharper disable once InconsistentNaming — Harmony convention.
        // ReSharper disable once UnusedMember.Local — discovered by PatchAll.
        private static void Postfix(ref bool __result)
        {
            if (!RandomOn(Game1.seasonIndex, Game1.dayOfMonth)) return;
            __result = DaysFor(Game1.seasonIndex, Game1.dayOfMonth).Contains(Game1.dayOfMonth)
                       && !AtHikeTrail(Game1.seasonIndex, Game1.dayOfMonth);
        }
    }

    /// <summary>
    /// A cart day on Ridgeside Village's Hike Trail counts toward the year-1 Red Cabbage Seeds guarantee
    /// as a Forest day does. The game counts the visits down in <c>Forest.DayUpdate</c>, once a night on
    /// the host, only when the cart is in the Forest; this counts the same night when it stands on the
    /// Hike Trail. The guaranteed line is a condition on that count in the cart's own shop data, so it is
    /// in the stock wherever the cart is opened.
    /// </summary>
    [HarmonyPatch(typeof(Forest), nameof(Forest.DayUpdate))]
    internal static class HikeTrailCartVisitPatch
    {
        private const string NightMarketId = "NightMarket";

        // ReSharper disable once UnusedMember.Local — discovered by PatchAll.
        private static void Postfix(Forest __instance)
        {
            if (!Game1.IsMasterGame || Game1.netWorldState.Value.VisitsUntilY1Guarantee < 0) return;
            if (__instance.ShouldTravelingMerchantVisitToday()) return;   // the game has counted this one itself
            if (Utility.IsPassiveFestivalDay(NightMarketId)) return;       // and counts each Night Market day itself
            if (!CartDaysPatch.HikeTrailCartToday(Game1.seasonIndex, Game1.dayOfMonth)) return;
            Game1.netWorldState.Value.VisitsUntilY1Guarantee--;
            PatchLog.Trace($"Hike Trail cart: day {Game1.dayOfMonth} counts as a cart visit; {Game1.netWorldState.Value.VisitsUntilY1Guarantee} left before the year-1 guarantee.");
        }
    }
}

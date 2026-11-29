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

        // ReSharper disable once InconsistentNaming — Harmony convention.
        // ReSharper disable once UnusedMember.Local — discovered by PatchAll.
        private static void Postfix(ref bool __result)
        {
            if (!RandomOn(Game1.seasonIndex, Game1.dayOfMonth)) return;
            __result = DaysFor(Game1.seasonIndex, Game1.dayOfMonth).Contains(Game1.dayOfMonth)
                       && !AtHikeTrail(Game1.seasonIndex, Game1.dayOfMonth);
        }
    }
}

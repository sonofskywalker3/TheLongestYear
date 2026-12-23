using System;
using HarmonyLib;
using StardewValley;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;
using TheLongestYear.Integration;
using TheLongestYear.Loop;

namespace TheLongestYear.Patches
{
    /// <summary>Year 2's Friendship and Walnuts weeks change what a gift is worth (<see cref="YearTwoPay.Gift"/>),
    /// and a power stops hearts fading overnight. Talking, quests and scenes are untouched.</summary>
    // ReSharper disable InconsistentNaming - Harmony convention.
    // ReSharper disable UnusedMember.Local - discovered by the manual PatchClassProcessor scan.
    [HarmonyPatch]
    internal static class YearTwoGiftPatches
    {
        private static string _giving;
        private static bool _fading;

        [HarmonyPrefix, HarmonyPatch(typeof(NPC), nameof(NPC.receiveGift))]
        private static void BeforeGift(NPC __instance) => _giving = GrandpaShrineReadout.Active ? __instance.Name : null;

        [HarmonyFinalizer, HarmonyPatch(typeof(NPC), nameof(NPC.receiveGift))]
        private static void AfterGift() => _giving = null;

        /// <summary>The night takes a little from everyone who was not spoken to, unless the player bought that off.</summary>
        [HarmonyPrefix, HarmonyPatch(typeof(Farmer), nameof(Farmer.resetFriendshipsForNewDay))]
        private static void BeforeNight() => _fading = GrandpaShrineReadout.Active && ParrotJobGlue.Meta().HasUpgrade(YearTwoPowers.HeartsStay);

        [HarmonyFinalizer, HarmonyPatch(typeof(Farmer), nameof(Farmer.resetFriendshipsForNewDay))]
        private static void AfterNight() => _fading = false;

        [HarmonyPrefix, HarmonyPatch(typeof(Farmer), nameof(Farmer.changeFriendship))]
        private static void BeforeChange(ref int amount, NPC n)
        {
            if (_fading && amount < 0) amount = 0;
            if (_giving == null || n?.Name != _giving || ParrotJobGlue.Run() is not { } run) return;
            amount = YearTwoPay.Gift(amount,
                run.YearTwoGoals.Exists(g => g.Kind == WeekGoalKind.Hearts && string.Equals(g.Subject, _giving, StringComparison.Ordinal)),
                ActiveEffectsProvider.ActiveBonus(YearTwoPay.GiftsUp), ActiveEffectsProvider.ActiveLiability(YearTwoPay.GiftsDown));
        }
    }
}
